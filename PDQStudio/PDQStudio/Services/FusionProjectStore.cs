using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public sealed record SavedFusionProject(
    string ProjectId, string FusionId, string Name, string Description, string Hub, string CreatedUtc);

/// <summary>Fusion projects created through a PD Quick project, in the shared PDQuick.db.</summary>
public sealed class FusionProjectStore
{
    public string DatabasePath { get; }
    public FusionProjectStore(string? databasePath = null) =>
        DatabasePath = Path.GetFullPath(databasePath ?? SystemsLibraryStore.DefaultPath);

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false
        }.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS FusionProject (
                    ProjectId TEXT NOT NULL,
                    FusionId TEXT NOT NULL,
                    Name TEXT NOT NULL,
                    Description TEXT NOT NULL,
                    Hub TEXT NOT NULL,
                    CreatedUtc TEXT NOT NULL,
                    PRIMARY KEY (ProjectId, FusionId)
                );
                """;
            command.ExecuteNonQuery();
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    public void Save(SavedFusionProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (string.IsNullOrWhiteSpace(project.ProjectId) ||
            string.IsNullOrWhiteSpace(project.FusionId) ||
            string.IsNullOrWhiteSpace(project.Name))
            throw new ArgumentException("Project identity and name are required.");
        using var connection = Open();
        using var command = connection.CreateCommand();
        // Saving a confirmed cloud result is safe to retry without making a second cloud project.
        command.CommandText = """
            INSERT INTO FusionProject (ProjectId, FusionId, Name, Description, Hub, CreatedUtc)
            VALUES ($project, $fusion, $name, $description, $hub, $created)
            ON CONFLICT(ProjectId, FusionId) DO UPDATE SET
                Name=excluded.Name, Description=excluded.Description, Hub=excluded.Hub;
            """;
        command.Parameters.AddWithValue("$project", project.ProjectId);
        command.Parameters.AddWithValue("$fusion", project.FusionId);
        command.Parameters.AddWithValue("$name", project.Name);
        command.Parameters.AddWithValue("$description", project.Description);
        command.Parameters.AddWithValue("$hub", project.Hub);
        command.Parameters.AddWithValue("$created", project.CreatedUtc);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<SavedFusionProject> Load(string? projectId = null)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT ProjectId, FusionId, Name, Description, Hub, CreatedUtc
            FROM FusionProject WHERE ($project IS NULL OR ProjectId=$project)
            ORDER BY Name COLLATE NOCASE, FusionId;
            """;
        command.Parameters.AddWithValue("$project", (object?)projectId ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var projects = new List<SavedFusionProject>();
        while (reader.Read())
            projects.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.GetString(4), reader.GetString(5)));
        return projects;
    }
}
