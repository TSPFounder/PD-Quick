using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public sealed record ProjectAssemblySummary(string Id, string DesignId, string Name,
    string? ParentId, string? ParentName, IReadOnlyList<string> ComponentNames);

/// <summary>Reads only display metadata for project designs, without hydrating CAD object graphs.</summary>
public sealed class ProjectAssemblySummaryStore
{
    private readonly string _database;
    public ProjectAssemblySummaryStore(string database) => _database = database;

    public IReadOnlyList<ProjectAssemblySummary> Load(string projectId)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = _database, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        db.Open();
        using var exists = db.CreateCommand();
        exists.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='CAD_Assembly'";
        if (Convert.ToInt64(exists.ExecuteScalar()) == 0) return [];
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            SELECT a.RecordId, a.DesignId, a.DisplayName,
              CASE WHEN json_valid(a.DataJson) THEN json_extract(a.DataJson,'$.MyParentAssembly.AssemblyId') END,
              CASE WHEN json_valid(a.DataJson) THEN json_extract(a.DataJson,'$.MyParentAssembly.Name') END,
              CASE WHEN json_valid(a.DataJson) THEN (
                SELECT json_group_array(json_extract(v.value,'$.Name'))
                FROM json_each(CASE
                  WHEN json_type(a.DataJson,'$.MyComponents.$values')='array' THEN json_extract(a.DataJson,'$.MyComponents.$values')
                  WHEN json_type(a.DataJson,'$.MyComponents')='array' THEN json_extract(a.DataJson,'$.MyComponents')
                  ELSE '[]' END) v WHERE v.type='object') ELSE '[]' END
            FROM CAD_Assembly a
            WHERE a.ProjectId=$p AND a.DesignId IN (SELECT Id FROM Designs WHERE ProjectId=$p)
            ORDER BY a.DisplayName COLLATE NOCASE, a.RecordId;
            """;
        cmd.Parameters.AddWithValue("$p", projectId);
        var rows = new List<ProjectAssemblySummary>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var names = JsonSerializer.Deserialize<string?[]>(reader.IsDBNull(5) ? "[]" : reader.GetString(5)) ?? [];
            rows.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4),
                names.Select(n => string.IsNullOrWhiteSpace(n) ? "Unnamed component" : n).ToArray()));
        }
        return rows;
    }
}
