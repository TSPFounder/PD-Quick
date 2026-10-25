using System.IO;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public sealed record SimulationRecord(string Id, string ProjectId, string Name,
    string Description, string UnrealProjectPath)
{
    public string McpEndpoint { get; init; } = UnrealSimulationSetup.DefaultEndpoint;
    public IReadOnlyList<string> AssetPackPaths { get; init; } = Array.Empty<string>();
}

/// <summary>Stores project-owned Unreal project records without creating or changing Unreal files.</summary>
public sealed class SimulationsStore
{
    public string DatabasePath { get; }
    public SimulationsStore(string? databasePath = null) =>
        DatabasePath = Path.GetFullPath(databasePath ?? SystemsLibraryStore.DefaultPath);

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = DatabasePath, Pooling = false }.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS Simulations (
                    Id TEXT NOT NULL PRIMARY KEY,
                    ProjectId TEXT NOT NULL,
                    Name TEXT NOT NULL CHECK(length(trim(Name)) > 0),
                    Description TEXT NOT NULL DEFAULT '',
                    UnrealProjectPath TEXT NOT NULL DEFAULT ''
                );
                CREATE INDEX IF NOT EXISTS IX_Simulations_ProjectId ON Simulations(ProjectId);
                """;
            command.ExecuteNonQuery();
            command.CommandText="PRAGMA table_info(Simulations)";
            var columns=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using(var reader=command.ExecuteReader())while(reader.Read())columns.Add(reader.GetString(1));
            foreach(var column in new[]{("McpEndpoint", "TEXT NOT NULL DEFAULT 'http://127.0.0.1:8000/mcp'"), ("AssetPacksJson", "TEXT NOT NULL DEFAULT '[]'")})
                if(!columns.Contains(column.Item1)){command.CommandText=$"ALTER TABLE Simulations ADD COLUMN {column.Item1} {column.Item2}";command.ExecuteNonQuery();}
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    public SimulationRecord Create(string projectId, string name, string? description, string? unrealProjectPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var path = unrealProjectPath?.Trim() ?? "";
        if (path.Length > 0)
        {
            if (!Path.IsPathFullyQualified(path) ||
                !Path.GetExtension(path).Equals(".uproject", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Choose an absolute path to a .uproject file.", nameof(unrealProjectPath));
            path = Path.GetFullPath(path);
        }
        var model = new SimulationRecord(Guid.NewGuid().ToString(), projectId, name.Trim(), description ?? "", path);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Simulations(Id,ProjectId,Name,Description,UnrealProjectPath)
            VALUES($id,$project,$name,$description,$path);
            """;
        command.Parameters.AddWithValue("$id", model.Id);
        command.Parameters.AddWithValue("$project", model.ProjectId);
        command.Parameters.AddWithValue("$name", model.Name);
        command.Parameters.AddWithValue("$description", model.Description);
        command.Parameters.AddWithValue("$path", model.UnrealProjectPath);
        command.ExecuteNonQuery();
        return model;
    }

    public IReadOnlyList<SimulationRecord> Load(string projectId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id,ProjectId,Name,Description,UnrealProjectPath,McpEndpoint,AssetPacksJson FROM Simulations
            WHERE ProjectId=$project ORDER BY Name COLLATE NOCASE,Id;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();
        var records = new List<SimulationRecord>();
        while (reader.Read())
            records.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.GetString(4)) { McpEndpoint=reader.GetString(5), AssetPackPaths=ReadPacks(reader.GetString(6)) });
        return records;
    }

    private static IReadOnlyList<string> ReadPacks(string json)
    {
        var paths=System.Text.Json.JsonSerializer.Deserialize<string[]>(json);
        return paths is { Length: > 0 } ? paths : Array.Empty<string>();
    }
    public SimulationRecord Update(SimulationRecord record)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(record.ProjectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(record.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(record.Name);
        if (!Uri.TryCreate(record.McpEndpoint,UriKind.Absolute,out var uri)||!uri.IsLoopback||uri.Scheme!="http")
            throw new ArgumentException("Use a local HTTP MCP endpoint.");
        var path=record.UnrealProjectPath.Trim();
        if(path.Length>0&&(!Path.IsPathFullyQualified(path)||!Path.GetExtension(path).Equals(".uproject",StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Choose an absolute path to a .uproject file.");
        var saved=record with{Name=record.Name.Trim(),Description=record.Description??"",UnrealProjectPath=path.Length==0?"":Path.GetFullPath(path)};
        using var db=Open();using var command=db.CreateCommand();
        command.CommandText="UPDATE Simulations SET Name=$name,Description=$description,UnrealProjectPath=$path,McpEndpoint=$endpoint,AssetPacksJson=$packs WHERE Id=$id AND ProjectId=$project";
        command.Parameters.AddWithValue("$name",saved.Name);command.Parameters.AddWithValue("$description",saved.Description);
        command.Parameters.AddWithValue("$path",saved.UnrealProjectPath);command.Parameters.AddWithValue("$endpoint",saved.McpEndpoint);
        command.Parameters.AddWithValue("$packs",System.Text.Json.JsonSerializer.Serialize(saved.AssetPackPaths));
        command.Parameters.AddWithValue("$id",saved.Id);command.Parameters.AddWithValue("$project",saved.ProjectId);
        if(command.ExecuteNonQuery()!=1)throw new InvalidOperationException("The simulation is no longer in this project.");
        return saved;
    }

    public bool Remove(string projectId, string simulationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(simulationId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Simulations WHERE ProjectId=$project AND Id=$id";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$id", simulationId);
        return command.ExecuteNonQuery() == 1;
    }
}
