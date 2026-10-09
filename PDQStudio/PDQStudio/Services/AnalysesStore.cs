using System.IO;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public enum AnalysisModelType { Simulink, Mystran, FEMAP }
public sealed record AnalysisModel(string Id, string ProjectId, string Name,
    string Description, AnalysisModelType ModelType);

/// <summary>Project-owned analysis model records in the application's database.</summary>
public sealed class AnalysesStore
{
    public string DatabasePath { get; }
    public AnalysesStore(string? databasePath = null) =>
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
                CREATE TABLE IF NOT EXISTS Analyses (
                    Id TEXT NOT NULL PRIMARY KEY,
                    ProjectId TEXT NOT NULL,
                    Name TEXT NOT NULL CHECK(length(trim(Name)) > 0),
                    Description TEXT NOT NULL DEFAULT '',
                    ModelType TEXT NOT NULL CHECK(ModelType IN ('Simulink','Mystran','FEMAP'))
                );
                CREATE INDEX IF NOT EXISTS IX_Analyses_ProjectId ON Analyses(ProjectId);
                """;
            command.ExecuteNonQuery();
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    public AnalysisModel Create(string projectId, string name, string? description, AnalysisModelType type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Enum.IsDefined(type)) throw new ArgumentException("Choose a valid analysis model type.", nameof(type));
        var model = new AnalysisModel(Guid.NewGuid().ToString(), projectId, name.Trim(), description ?? "", type);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Analyses(Id,ProjectId,Name,Description,ModelType)
            VALUES($id,$project,$name,$description,$type);
            """;
        command.Parameters.AddWithValue("$id", model.Id);
        command.Parameters.AddWithValue("$project", model.ProjectId);
        command.Parameters.AddWithValue("$name", model.Name);
        command.Parameters.AddWithValue("$description", model.Description);
        command.Parameters.AddWithValue("$type", model.ModelType.ToString());
        command.ExecuteNonQuery();
        return model;
    }

    public IReadOnlyList<AnalysisModel> Load(string projectId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id,ProjectId,Name,Description,ModelType FROM Analyses
            WHERE ProjectId=$project ORDER BY Name COLLATE NOCASE,Id;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();
        var models = new List<AnalysisModel>();
        while (reader.Read())
            models.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), Enum.Parse<AnalysisModelType>(reader.GetString(4))));
        return models;
    }

    public bool Remove(string projectId, string analysisId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(analysisId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Analyses WHERE ProjectId=$project AND Id=$id";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$id", analysisId);
        return command.ExecuteNonQuery() == 1;
    }
}
