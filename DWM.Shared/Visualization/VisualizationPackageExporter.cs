using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.VisualBasic.FileIO;

namespace DWM.Shared.Visualization;

public sealed record VisualizationProject(string Id, string Name, string Description, string Version, string Application);
public sealed record VisualizationParameter(string Name, object? Value, string Unit);
public sealed record VisualizationBlock(string Id, string Name, string Type, string Version, IReadOnlyDictionary<string, object?> Properties)
{
    public IReadOnlyList<VisualizationParameter> Parameters { get; init; } = Array.Empty<VisualizationParameter>();
}
public sealed record VisualizationRelationship(string Source, string Target, string Kind);
public sealed record VisualizationAsset(string BlockId, string Path, string Role);
public sealed record VisualizationAnalysis(string Id, string Name, string Type, string Version);
public sealed record VisualizationSnapshot(VisualizationProject Project, IReadOnlyList<VisualizationBlock> Blocks,
    IReadOnlyList<VisualizationRelationship> Relationships, IReadOnlyList<VisualizationAsset> Assets,
    IReadOnlyList<VisualizationAnalysis> Analyses);
public sealed record VisualizationResultInput(string Path, string BlockId, string AnalysisId, string AnalysisVersion);
public sealed record VisualizationFile(string SourcePath, string? PackagePath, string Status, string? Sha256, long? Bytes);
public sealed record VisualizationExportResult(string Path, int Blocks, int ResultSources, IReadOnlyList<string> Warnings);

/// <summary>Creates an atomic, portable visualization snapshot without running tools or manufacturing results.</summary>
public sealed class VisualizationPackageExporter
{
    public const int SchemaVersion = 2;
    public VisualizationExportResult Export(string destination, VisualizationSnapshot snapshot,
        IReadOnlyList<VisualizationResultInput> results, bool includeReferencedFiles = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshot.Project.Id);
        if (snapshot.Blocks.Select(b => b.Id).Distinct(StringComparer.Ordinal).Count() != snapshot.Blocks.Count)
            throw new ArgumentException("Component identifiers must be unique.");
        var blockIds = snapshot.Blocks.Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
        var analysisIds = snapshot.Analyses.Select(a => a.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var result in results)
        {
            if (!blockIds.Contains(result.BlockId) || !analysisIds.Contains(result.AnalysisId))
                throw new ArgumentException("Choose a project component and analysis for each result file.");
            ArgumentException.ThrowIfNullOrWhiteSpace(result.AnalysisVersion);
        }
        destination = System.IO.Path.GetFullPath(destination);
        if (snapshot.Assets.Select(a => a.Path).Concat(results.Select(r => r.Path))
            .Where(System.IO.Path.IsPathFullyQualified).Any(p => string.Equals(System.IO.Path.GetFullPath(p), destination, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("The export destination cannot replace a referenced source file.");
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(destination)!);
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var database = temporary + ".db";
        var warnings = new List<string>();
        var files = new List<VisualizationFile>();
        var resultManifest = new List<object>();
        try
        {
            using (var archive = ZipFile.Open(temporary, ZipArchiveMode.Create))
            using (var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database, Pooling = false }.ToString()))
            {
                db.Open();
                using var tx = db.BeginTransaction();
                void Sql(string sql, params (string, object?)[] values)
                {
                    using var command = db.CreateCommand(); command.Transaction = tx; command.CommandText = sql;
                    foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value ?? DBNull.Value);
                    command.ExecuteNonQuery();
                }
                Sql("""
                    CREATE TABLE WorldInfo(WorldId TEXT PRIMARY KEY,Name TEXT,Description TEXT,SchemaVersion INTEGER,ProjectVersion TEXT,Application TEXT,ExportedUtc TEXT);
                    CREATE TABLE Blocks(BlockId TEXT PRIMARY KEY,Name TEXT,BlockType TEXT,Version TEXT);
                    CREATE TABLE Parameters(BlockId TEXT,Name TEXT,Value REAL,Unit TEXT,PRIMARY KEY(BlockId,Name));
                    CREATE TABLE PropertyValues(BlockId TEXT,Name TEXT,ValueJson TEXT,Unit TEXT,PRIMARY KEY(BlockId,Name));
                    CREATE TABLE Relationships(SourceId TEXT,TargetId TEXT,Kind TEXT);
                    CREATE TABLE AssetBindings(BlockId TEXT,AssetPath TEXT,AssetType TEXT,Role TEXT,Status TEXT,OriginalPath TEXT);
                    CREATE TABLE Analyses(AnalysisId TEXT PRIMARY KEY,Name TEXT,AnalysisType TEXT,Version TEXT);
                    CREATE TABLE ResultSources(SourceId TEXT PRIMARY KEY,BlockId TEXT,AnalysisId TEXT,AnalysisVersion TEXT,SourcePath TEXT,PackagePath TEXT,Sha256 TEXT,SourceModifiedUtc TEXT,TimeUnit TEXT);
                    CREATE TABLE ResultChannels(SourceId TEXT,Channel TEXT,Unit TEXT,PRIMARY KEY(SourceId,Channel));
                    CREATE TABLE ResultSamples(SourceId TEXT,Channel TEXT,Time REAL,Value REAL,PRIMARY KEY(SourceId,Channel,Time));
                    CREATE TABLE SimSamples(BlockId TEXT,Time REAL,Position REAL,Velocity REAL,PRIMARY KEY(BlockId,Time));
                    """);
                var exported = DateTimeOffset.UtcNow.ToString("O");
                Sql("INSERT INTO WorldInfo VALUES($id,$name,$description,$schema,$version,$app,$utc)",
                    ("$id", snapshot.Project.Id), ("$name", snapshot.Project.Name), ("$description", snapshot.Project.Description),
                    ("$schema", SchemaVersion), ("$version", snapshot.Project.Version), ("$app", snapshot.Project.Application), ("$utc", exported));
                foreach (var block in snapshot.Blocks)
                {
                    Sql("INSERT INTO Blocks VALUES($id,$name,$type,$version)", ("$id", block.Id), ("$name", block.Name), ("$type", block.Type), ("$version", block.Version));
                    foreach (var (name, value) in block.Properties)
                    {
                        Sql("INSERT INTO PropertyValues VALUES($id,$name,$value,'unspecified')", ("$id", block.Id), ("$name", name), ("$value", JsonSerializer.Serialize(value)));
                        var numericText = value is JsonElement { ValueKind: JsonValueKind.Number } jsonNumber ? jsonNumber.GetRawText() : value is long or int or double or float or decimal ? Convert.ToString(value, CultureInfo.InvariantCulture) : null;
                        if (numericText is not null && double.TryParse(numericText, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number))
                            Sql("INSERT INTO Parameters VALUES($id,$name,$value,'unspecified')", ("$id", block.Id), ("$name", name), ("$value", number));
                    }
                    foreach (var parameter in block.Parameters)
                    {
                        var name = "parameter:" + parameter.Name;
                        var unit = string.IsNullOrWhiteSpace(parameter.Unit) ? "unspecified" : parameter.Unit;
                        Sql("INSERT OR REPLACE INTO PropertyValues VALUES($id,$name,$value,$unit)", ("$id", block.Id), ("$name", name), ("$value", JsonSerializer.Serialize(parameter.Value)), ("$unit", unit));
                        var text = parameter.Value is JsonElement element ? element.ToString() : Convert.ToString(parameter.Value, CultureInfo.InvariantCulture);
                        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number))
                            Sql("INSERT OR REPLACE INTO Parameters VALUES($id,$name,$value,$unit)", ("$id", block.Id), ("$name", name), ("$value", number), ("$unit", unit));
                    }
                }
                foreach (var relation in snapshot.Relationships)
                    if (blockIds.Contains(relation.Source) && blockIds.Contains(relation.Target))
                        Sql("INSERT INTO Relationships VALUES($a,$b,$kind)", ("$a", relation.Source), ("$b", relation.Target), ("$kind", relation.Kind));
                foreach (var analysis in snapshot.Analyses)
                    Sql("INSERT INTO Analyses VALUES($id,$name,$type,$version)", ("$id", analysis.Id), ("$name", analysis.Name), ("$type", analysis.Type), ("$version", analysis.Version));
                var packaged = new Dictionary<string, VisualizationFile>(StringComparer.OrdinalIgnoreCase);
                var entries = new HashSet<string>(StringComparer.Ordinal);
                VisualizationFile Pack(string source, bool include, string folder)
                {
                    if (source.StartsWith("/Engine/", StringComparison.Ordinal) || source.StartsWith("/Game/", StringComparison.Ordinal))
                    { var reference = new VisualizationFile(source, null, "UnrealReference", null, null); files.Add(reference); return reference; }
                    if (packaged.TryGetValue(source, out var previous)) return previous;
                    VisualizationFile file;
                    if (!System.IO.Path.IsPathFullyQualified(source) || !File.Exists(source))
                    {
                        file = new(source, null, "Missing", null, null); warnings.Add("Missing referenced file: " + source);
                    }
                    else if (!include)
                    {
                        file = new(source, null, "External", null, new FileInfo(source).Length); warnings.Add("Referenced file was not included: " + source);
                    }
                    else
                    {
                        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
                        var hash = Convert.ToHexString(SHA256.HashData(input)); input.Position = 0;
                        var filename = System.IO.Path.GetFileName(source);
                        filename = Regex.Replace(filename, "[^A-Za-z0-9._-]", "_");
                        var relative = folder + "/" + hash + "/" + filename;
                        if (entries.Add(relative))
                        {
                            using var output = archive.CreateEntry(relative, CompressionLevel.Optimal).Open(); input.CopyTo(output);
                        }
                        file = new(source, relative, "Included", hash, input.Length);
                    }
                    packaged.Add(source, file); files.Add(file); return file;
                }
                foreach (var asset in snapshot.Assets)
                {
                    if (!blockIds.Contains(asset.BlockId)) continue;
                    var file = Pack(asset.Path, includeReferencedFiles, "assets");
                    Sql("INSERT INTO AssetBindings VALUES($block,$path,$type,$role,$status,$original)",
                        ("$block", asset.BlockId), ("$path", file.PackagePath ?? asset.Path), ("$type", System.IO.Path.GetExtension(asset.Path)), ("$role", asset.Role), ("$status", file.Status), ("$original", asset.Path));
                    if (file.Status == "UnrealReference") warnings.Add("Unreal content must be available in the viewer: " + asset.Path);
                }
                var legacyBlocks = new HashSet<string>();
                foreach (var result in results)
                {
                    var file = Pack(result.Path, true, "results");
                    if (file.Status != "Included") throw new FileNotFoundException("The selected result file is missing.", result.Path);
                    var id = "result-" + resultManifest.Count;
                    // Parse the archived bytes so provenance and numeric samples describe exactly the same file.
                    // Zip entries cannot be read in create mode; retain a separately guarded stream and confirm its hash.
                    using var csvStream = new FileStream(result.Path, FileMode.Open, FileAccess.Read, FileShare.Read);
                    if (Convert.ToHexString(SHA256.HashData(csvStream)) != file.Sha256) throw new IOException("Result file changed during export: " + result.Path);
                    csvStream.Position = 0;
                    using var parser = new TextFieldParser(csvStream, Encoding.UTF8, true, true) { TextFieldType = FieldType.Delimited, HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = true };
                    parser.SetDelimiters(",");
                    var header = parser.ReadFields() ?? throw new InvalidDataException("Result CSV is empty.");
                    var channels = header.Select(ParseHeader).ToArray();
                    if (channels.Length < 2 || channels.Select(c => c.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != channels.Length)
                        throw new InvalidDataException("CSV needs unique channel names and at least one result channel.");
                    if (!channels[0].Name.Equals("Time", StringComparison.OrdinalIgnoreCase) || channels[0].Unit is not ("" or "s"))
                        throw new InvalidDataException("The first CSV column must be Time or Time[s], in seconds.");
                    Sql("INSERT INTO ResultSources VALUES($id,$block,$analysis,$version,$source,$path,$hash,$utc,'s')",
                        ("$id", id), ("$block", result.BlockId), ("$analysis", result.AnalysisId), ("$version", result.AnalysisVersion.Trim()), ("$source", result.Path), ("$path", file.PackagePath), ("$hash", file.Sha256), ("$utc", File.GetLastWriteTimeUtc(result.Path).ToString("O")));
                    foreach (var channel in channels.Skip(1))
                    {
                        var unit = channel.Unit.Length == 0 ? "unspecified" : channel.Unit;
                        if (unit == "unspecified") warnings.Add($"Unspecified unit for {channel.Name} in {System.IO.Path.GetFileName(result.Path)}.");
                        Sql("INSERT INTO ResultChannels VALUES($id,$name,$unit)", ("$id", id), ("$name", channel.Name), ("$unit", unit));
                    }
                    var position = Array.FindIndex(channels, c => c.Name.Equals("Position", StringComparison.OrdinalIgnoreCase) && c.Unit == "rad");
                    var velocity = Array.FindIndex(channels, c => c.Name.Equals("Velocity", StringComparison.OrdinalIgnoreCase) && c.Unit == "rad/s");
                    var legacy = position > 0 && velocity > 0 && legacyBlocks.Add(result.BlockId);
                    double previous = double.NegativeInfinity; int count = 0;
                    while (!parser.EndOfData)
                    {
                        var values = parser.ReadFields()!;
                        if (values.Length != channels.Length) throw new InvalidDataException("CSV row has a different number of columns from its header.");
                        var numeric = values.Select(v => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && double.IsFinite(x) ? x : throw new InvalidDataException("CSV samples must contain finite numeric values.")).ToArray();
                        if (numeric[0] <= previous) throw new InvalidDataException("CSV time must increase strictly within each result file.");
                        previous = numeric[0]; count++;
                        for (int i = 1; i < numeric.Length; i++)
                            Sql("INSERT INTO ResultSamples VALUES($id,$channel,$time,$value)", ("$id", id), ("$channel", channels[i].Name), ("$time", numeric[0]), ("$value", numeric[i]));
                        if (legacy) Sql("INSERT INTO SimSamples VALUES($block,$time,$position,$velocity)", ("$block", result.BlockId), ("$time", numeric[0]), ("$position", numeric[position]), ("$velocity", numeric[velocity]));
                    }
                    if (count == 0) throw new InvalidDataException("Result CSV has no numeric samples.");
                    resultManifest.Add(new { Id = id, result.BlockId, result.AnalysisId, result.AnalysisVersion, file.SourcePath, file.PackagePath, file.Sha256, Samples = count, TimeUnit = "s", Channels = channels.Skip(1) });
                }
                if (snapshot.Blocks.Any(b => b.Properties.Count > 0)) warnings.Add("Saved component property units are unspecified unless explicitly supplied by the source; no unit conversions were applied.");
                warnings.Add("Referenced files are included individually. Native CAD and Unreal project dependencies are not collected recursively.");
                tx.Commit(); db.Close();
                archive.CreateEntryFromFile(database, "world.db", CompressionLevel.Optimal);
                void Text(string path, string contents) { using var writer = new StreamWriter(archive.CreateEntry(path).Open(), new UTF8Encoding(false)); writer.Write(contents); }
                Text("manifest.json", JsonSerializer.Serialize(new { Format = "DWM Visualization Package", SchemaVersion, ExportedUtc = exported,
                    snapshot.Project, Blocks = snapshot.Blocks.Count, snapshot.Analyses, Results = resultManifest, Files = files,
                    Warnings = warnings.Distinct().ToArray() }, new JsonSerializerOptions { WriteIndented = true }));
                Text("README.md", """
                    # DWM Visualization Package
                    Extract this ZIP before opening world.db. manifest.json lists provenance, SHA-256 hashes, packaged paths and missing/external references.
                    This is a saved visualization snapshot, not a complete project backup. It contains no generated or fallback simulation data.
                    world.db retains WorldInfo, Blocks, Parameters, AssetBindings and SimSamples, and adds PropertyValues, Relationships, Analyses, ResultSources, ResultChannels and ResultSamples.
                    Resolve Included asset paths relative to the extracted package. Missing, External and UnrealReference bindings need source content supplied separately.
                    Result samples are grouped by source and channel; time is seconds. Channel units come from bracketed CSV headers, otherwise they are explicitly unspecified. No unit conversions are performed.
                    SimSamples is populated only for explicitly labelled Position[rad] and Velocity[rad/s] data, using the first such source for each block. General channels require a viewer that supports the added result tables; the existing pendulum viewer does not animate arbitrary channels or import native CAD formats automatically.
                    AnalysisVersion is the version/run label supplied during export. ProjectVersion identifies the project snapshot. All times in provenance metadata are UTC.
                    Dependencies inside CAD/Unreal project files are not recursively bundled. Use the manifest to check portability and prepare the required runtime assets.
                    """);
            }
            File.Move(temporary, destination, true);
            return new(destination, snapshot.Blocks.Count, results.Count, warnings.Distinct().ToArray());
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); if (File.Exists(database)) File.Delete(database); }
    }

    public sealed record Channel(string Name, string Unit);
    private static Channel ParseHeader(string value)
    {
        var match = Regex.Match(value.Trim(), @"^(?<name>[^\[\]]+?)(?:\[(?<unit>[^\[\]]+)\])?$");
        if (!match.Success || string.IsNullOrWhiteSpace(match.Groups["name"].Value)) throw new InvalidDataException("Invalid CSV channel header.");
        return new(match.Groups["name"].Value.Trim(), match.Groups["unit"].Value.Trim());
    }
}
