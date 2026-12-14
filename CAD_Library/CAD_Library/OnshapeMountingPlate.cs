using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace CAD.Onshape;

public sealed record MountingPlateDimensions(
    double PlateLength = 120, double PlateWidth = 80, double Thickness = 6, double HoleDiameter = 6,
    int Columns = 3, int Rows = 2, double EdgeX = 12, double EdgeY = 12)
{
    public void Validate()
    {
        CheckRange(PlateLength, 1, 10000, "Plate length");
        CheckRange(PlateWidth, 1, 10000, "Plate width");
        CheckRange(Thickness, 0.1, 1000, "Thickness");
        CheckRange(HoleDiameter, 0.1, 1000, "Hole diameter");
        CheckRange(EdgeX, 0.1, 5000, "Lengthwise edge offset");
        CheckRange(EdgeY, 0.1, 5000, "Widthwise edge offset");
        CheckRange(Columns, 1, 12, "Columns");
        CheckRange(Rows, 1, 12, "Rows");
        CheckAxis(PlateLength, Columns, EdgeX, "length");
        CheckAxis(PlateWidth, Rows, EdgeY, "width");
    }

    private static void CheckRange(double value, double min, double max, string name)
    {
        if (!double.IsFinite(value) || value < min || value > max)
            throw new ArgumentException(FormattableString.Invariant($"{name} must be between {min} and {max}."));
    }

    private void CheckAxis(double span, int count, double inset, string axis)
    {
        var centerOffset = count == 1 ? span / 2 : inset;
        if (centerOffset <= HoleDiameter / 2)
            throw new ArgumentException($"Holes must clear the plate edges along its {axis}.");
        if (count > 1 && (span - 2 * inset) / (count - 1) <= HoleDiameter)
            throw new ArgumentException($"Hole spacing along the plate's {axis} must exceed the hole diameter.");
    }

    internal object[] ToOnshapeParameters() =>
    [
        Quantity("plateLength", Millimetres(PlateLength)),
        Quantity("plateWidth", Millimetres(PlateWidth)),
        Quantity("thickness", Millimetres(Thickness)),
        Quantity("holeDiameter", Millimetres(HoleDiameter)),
        Quantity("columns", Columns.ToString(CultureInfo.InvariantCulture), true),
        Quantity("rows", Rows.ToString(CultureInfo.InvariantCulture), true),
        Quantity("edgeX", Millimetres(EdgeX)),
        Quantity("edgeY", Millimetres(EdgeY))
    ];

    private static string Millimetres(double value) => value.ToString("G", CultureInfo.InvariantCulture) + " mm";
    private static object Quantity(string id, string expression, bool integer = false) =>
        new { btType = "BTMParameterQuantity-147", parameterId = id, expression, isInteger = integer };
}

public static class MountingPlateFeatureScript
{
    public const string FeatureType = "mountingPlate";
    public const string DisplayName = "Mounting plate";
    public const string FileName = "MountingPlate.fs";

    public static string ReadSource()
    {
        using var stream = typeof(MountingPlateFeatureScript).Assembly.GetManifestResourceStream("CAD.Onshape.MountingPlate.fs")
            ?? throw new InvalidOperationException("The mounting plate FeatureScript resource is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

public sealed record OnshapeFeatureResult(string FeatureId, string? RegenerationStatus);

public sealed partial class OnshapeRestClient
{
    public async Task<OnshapeFeatureResult> AddMountingPlateAsync(OnshapeModelReference template,
        OnshapeModelReference target, MountingPlateDimensions dimensions, CancellationToken cancellationToken = default)
    {
        dimensions.Validate();
        var sourcePath = PartStudioFeaturesPath(template);
        var targetPath = PartStudioFeaturesPath(target);
        if (target.Document.Selector != "w" || target.PartId is not null)
            throw new ArgumentException("Choose an entire Part Studio in a writable workspace.");
        if (template.Document != target.Document || template.ElementId == target.ElementId)
            throw new ArgumentException("Choose a separate template Part Studio in the same document and workspace.");

        var source = await SendAsync(HttpMethod.Get, sourcePath, null, cancellationToken);
        var candidates = source.GetProperty("features").EnumerateArray()
            .Where(feature => Text(feature, "featureType") == MountingPlateFeatureScript.FeatureType)
            .ToArray();
        if (candidates.Length != 1 || Text(candidates[0], "namespace") is not { Length: > 0 } featureNamespace)
            throw new InvalidOperationException("The template Part Studio must contain exactly one custom Mounting plate feature.");

        var destination = await SendAsync(HttpMethod.Get, targetPath, null, cancellationToken);
        var request = new Dictionary<string, object>
        {
            ["btType"] = "BTFeatureDefinitionCall-1406",
            ["feature"] = new
            {
                btType = "BTMFeature-134",
                @namespace = featureNamespace,
                featureType = MountingPlateFeatureScript.FeatureType,
                name = MountingPlateFeatureScript.DisplayName,
                parameters = dimensions.ToOnshapeParameters()
            }
        };
        if (Text(destination, "serializationVersion") is { Length: > 0 } serialization)
            request["serializationVersion"] = serialization;
        if (Text(destination, "sourceMicroversion") is { Length: > 0 } microversion)
        {
            request["sourceMicroversion"] = microversion;
            request["rejectMicroversionSkew"] = true;
        }

        var response = await SendAsync(HttpMethod.Post, targetPath, request, cancellationToken);

        if (!response.TryGetProperty("feature", out var result) || Text(result, "featureId") is not { Length: > 0 } featureId)
            throw new InvalidDataException("Onshape did not confirm a feature ID. Inspect the target before retrying.");

        string? status = null;
        if (response.TryGetProperty("featureState", out var state))
            status = Text(state, "featureStatus");
        return new(featureId, status);
    }

    private string PartStudioFeaturesPath(OnshapeModelReference reference)
    {
        var context = Context(reference.Document);
        if (reference.Kind != OnshapeElementKind.PartStudio || !OnshapeDocument.IsId(reference.ElementId))
            throw new ArgumentException("Select a valid Onshape Part Studio.");
        return $"/api/v10/partstudios/{context}/e/{reference.ElementId}/features";
    }

    private static string? Text(JsonElement json, string property) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(property, out var value) &&
        value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
