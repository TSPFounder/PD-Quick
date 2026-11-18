using System.IO;
using System.Text.Json;
using DWM.Shared.Visualization;
using Microsoft.Data.Sqlite;
using PDQStudio.Models;

namespace PDQStudio.Services;

/// <summary>Reads only saved records belonging to the selected project. Never initializes or migrates source tables.</summary>
public static class VisualizationProjectSnapshot
{
    public static VisualizationSnapshot Load(WorldProject project, string application, string? databasePath = null)
    {
        var root = "project:" + project.WorldId;
        var blocks = new List<VisualizationBlock> { new(root, project.Name, "Project", project.Version, new Dictionary<string, object?>()) };
        var assets = new List<VisualizationAsset>(); var links = new List<VisualizationRelationship>(); var analyses = new List<VisualizationAnalysis>();
        void Asset(string id, string path, string role) { if (!string.IsNullOrWhiteSpace(path)) assets.Add(new(id, path, role)); }
        Asset(root, project.FusionDocumentPath, "CAD model"); Asset(root, project.SimulinkModelPath, "Simulation model"); Asset(root, project.FeaDeckPath, "FEA input deck");
        var path = databasePath ?? SystemsLibraryStore.DefaultPath;
        if (File.Exists(path))
        {
            using var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            db.Open(); using var tx = db.BeginTransaction(deferred: true);
            bool Has(string table) { using var c = db.CreateCommand(); c.Transaction = tx; c.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='table' AND name=$t"; c.Parameters.AddWithValue("$t", table); return Convert.ToInt32(c.ExecuteScalar()) > 0; }
            List<Dictionary<string, object?>> Rows(string sql)
            {
                using var c = db.CreateCommand(); c.Transaction = tx; c.CommandText = sql; c.Parameters.AddWithValue("$p", project.WorldId);
                using var r = c.ExecuteReader(); var rows = new List<Dictionary<string, object?>>();
                while (r.Read()) { var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase); for (int i = 0; i < r.FieldCount; i++) row[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i); rows.Add(row); } return rows;
            }
            static string Value(Dictionary<string, object?> row, string key) => row.GetValueOrDefault(key)?.ToString() ?? "";
            void Block(Dictionary<string, object?> row, string id, string type, string parent = "")
            {
                var properties = row.Where(v => !v.Key.EndsWith("Json", StringComparison.OrdinalIgnoreCase) && v.Key is not ("ProjectId" or "JsonPath"))
                    .ToDictionary(v => v.Key, v => v.Value);
                // DataJson holds a single component's saved fields. Export its scalar values, not nested objects from other scopes.
                if (row.GetValueOrDefault("DataJson") is string json && json.Length > 0)
                {
                    using var data = JsonDocument.Parse(json);
                    if (data.RootElement.ValueKind == JsonValueKind.Object)
                        foreach (var p in data.RootElement.EnumerateObject())
                            if (p.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)
                                properties.TryAdd(p.Name, p.Value.Clone());
                }
                var name = Value(row, "Name"); if (name.Length == 0) name = Value(row, "DisplayName");
                if (name.Length == 0) name = properties.GetValueOrDefault("Name")?.ToString() ?? type;
                var version = Value(row, "Version"); if (version.Length == 0) version = properties.GetValueOrDefault("Version")?.ToString() ?? "";
                var parameters = new List<VisualizationParameter>();
                void Parameters(JsonElement array)
                {
                    if (array.ValueKind == JsonValueKind.Object && array.TryGetProperty("$values", out var wrapped)) array = wrapped;
                    if (array.ValueKind != JsonValueKind.Array) return;
                    foreach (var parameter in array.EnumerateArray())
                    {
                        if (parameter.ValueKind != JsonValueKind.Object || !parameter.TryGetProperty("Name", out var parameterName) || !parameter.TryGetProperty("Value", out var value)) continue;
                        object? savedValue = value.Clone();
                        if (value.ValueKind == JsonValueKind.Object)
                            savedValue = value.TryGetProperty("Value", out var scalar) && scalar.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array)
                                ? scalar.Clone() : value.EnumerateObject().Where(p => p.Value.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array)).ToDictionary(p => p.Name, p => p.Value.Clone());
                        var unit = parameter.TryGetProperty("MyUnits", out var units) && units.ValueKind == JsonValueKind.Object && units.TryGetProperty("SymbolName", out var symbol) ? symbol.ToString() : "unspecified";
                        parameters.Add(new(parameterName.ToString(), savedValue, unit));
                    }
                }
                if (row.GetValueOrDefault("ParametersJson") is string parameterJson && parameterJson.Length > 0)
                { using var document = JsonDocument.Parse(parameterJson); Parameters(document.RootElement); }
                if (row.GetValueOrDefault("DataJson") is string objectJson && objectJson.Length > 0)
                { using var document = JsonDocument.Parse(objectJson); if (document.RootElement.TryGetProperty("Parameters", out var array)) Parameters(array); }
                blocks.Add(new(id, name.Length == 0 ? type : name, type, version.Length == 0 ? "unspecified" : version, properties) { Parameters = parameters });
                links.Add(new(parent.Length == 0 ? root : parent, id, "contains"));
                Asset(id, Value(row, "FilePath"), "Source model");
                if (Value(row, "FilePath").Length == 0 && properties.GetValueOrDefault("FilePath")?.ToString() is { Length: > 0 } modelPath) Asset(id, modelPath, "Source model");
            }
            if (Has("SE_System") && Has("ProjectSystem"))
                foreach (var row in Rows("SELECT s.* FROM SE_System s JOIN ProjectSystem p ON p.SystemId=s.ID WHERE p.ProjectId=$p ORDER BY s.ID")) Block(row, "system:" + Value(row, "ID"), "System");
            if (Has("SE_Component") && Has("ProjectComponent"))
                foreach (var row in Rows("SELECT c.* FROM SE_Component c JOIN ProjectComponent p ON p.ComponentId=c.ID WHERE p.ProjectId=$p ORDER BY c.ID"))
                    Block(row, "component:" + Value(row, "ID"), Value(row, "ObjectTable"), Value(row, "OwnerSystemId").Length == 0 ? root : "system:" + Value(row, "OwnerSystemId"));
            if (Has("Designs")) foreach (var row in Rows("SELECT * FROM Designs WHERE ProjectId=$p ORDER BY Id")) Block(row, "design:" + Value(row, "Id"), "Design");
            foreach (var table in new[] { "CAD_Part", "CAD_Assembly", "CAD_Drawing", "CAD_Model", "CAD_Library" })
                if (Has(table)) foreach (var row in Rows($"SELECT * FROM [{table}] WHERE ProjectId=$p ORDER BY RecordId")) Block(row, table + ":" + Value(row, "RecordId"), table);
            if (Has("SystemSubsystem"))
                foreach (var row in Rows("SELECT s.* FROM SystemSubsystem s JOIN ProjectSystem p ON p.SystemId=s.ParentSystemId WHERE p.ProjectId=$p"))
                    links.Add(new("system:" + Value(row, "ParentSystemId"), "system:" + Value(row, "ChildSystemId"), "subsystem"));
            if (Has("SystemDesign"))
                foreach (var row in Rows("SELECT * FROM SystemDesign WHERE ProjectId=$p")) links.Add(new("system:" + Value(row, "SystemId"), "design:" + Value(row, "DesignId"), "design"));
            foreach (var table in new[] { "Analyses", "CeaModels" })
                if (Has(table)) foreach (var row in Rows($"SELECT * FROM [{table}] WHERE ProjectId=$p ORDER BY Id"))
                {
                    analyses.Add(new(table + ":" + Value(row, "Id"), Value(row, "Name"), table == "CeaModels" ? "CEA" : Value(row, "ModelType"), Value(row, "Version")));
                    Asset(root, Value(row, "InputFilePath"), Value(row, "Name") + " input deck");
                    if (table == "Analyses" && row.GetValueOrDefault("SettingsJson") is string json)
                    {
                        using var settings = JsonDocument.Parse(json);
                        if (settings.RootElement.TryGetProperty(Value(row, "ModelType"), out var selected) && selected.ValueKind == JsonValueKind.Object)
                            foreach (var key in new[] { "ModelPath", "InputDeckPath" })
                                if (selected.TryGetProperty(key, out var input)) Asset(root, input.GetString() ?? "", Value(row, "Name") + " source model");
                    }
                }
            if (Has("Simulations")) foreach (var row in Rows("SELECT * FROM Simulations WHERE ProjectId=$p ORDER BY Id")) Asset(root, Value(row, "UnrealProjectPath"), "Unreal project");
        }
        var ids = blocks.Select(b => b.Id).ToHashSet();
        // A component can be available in a project before it has an owning system in that project.
        links = links.Select(l => l.Kind == "contains" && !ids.Contains(l.Source) ? l with { Source = root } : l).Where(l => ids.Contains(l.Source) && ids.Contains(l.Target)).Distinct().ToList();
        return new(new(project.WorldId, project.Name, project.Description, project.Version, application), blocks, links, assets.Distinct().ToList(), analyses);
    }
}
