using System.IO;
using CAD;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public sealed record ProjectDesign(string Id, CAD_Model Model);

/// <summary>Persists the CAD_Model metadata created by the project Designs tab.</summary>
public sealed class DesignsStore
{
    private static readonly string[] Mapped = { "Name", "Description", "Version", "FilePath", "ModelType", "CAD_AppName", "FileType" };
    public string DatabasePath { get; }
    public DesignsStore(string? databasePath = null) =>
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
                CREATE TABLE IF NOT EXISTS Designs (
                    Id TEXT NOT NULL PRIMARY KEY,
                    ProjectId TEXT NOT NULL,
                    Name TEXT NOT NULL,
                    Description TEXT,
                    Version TEXT,
                    FilePath TEXT,
                    ModelType INTEGER NOT NULL,
                    CADApp INTEGER NOT NULL,
                    FileType INTEGER NOT NULL
                );
                CREATE INDEX IF NOT EXISTS IX_Designs_ProjectId ON Designs(ProjectId);
                """;
            command.ExecuteNonQuery();
            ObjectPropertyColumns.Ensure(connection, "Designs", typeof(CAD_Model), Mapped);
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    public ProjectDesign Create(string projectId, CAD_Model model)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentNullException.ThrowIfNull(model);
        if (string.IsNullOrWhiteSpace(model.Name)) throw new ArgumentException("Enter a design name.");
        if (!Enum.IsDefined(model.ModelType) || !Enum.IsDefined(model.CAD_AppName) || !Enum.IsDefined(model.FileType))
            throw new ArgumentException("Choose a valid CAD model type.");
        var id = Guid.NewGuid().ToString();
        using var connection = Open();
        using var command = connection.CreateCommand();
        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Designs(Id,ProjectId,Name,Description,Version,FilePath,ModelType,CADApp,FileType)
            VALUES($id,$project,$name,$description,$version,$path,$type,$app,$format);
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$name", model.Name.Trim());
        command.Parameters.AddWithValue("$description", (object?)model.Description ?? DBNull.Value);
        command.Parameters.AddWithValue("$version", (object?)model.Version ?? DBNull.Value);
        command.Parameters.AddWithValue("$path", (object?)model.FilePath ?? DBNull.Value);
        command.Parameters.AddWithValue("$type", (int)model.ModelType);
        command.Parameters.AddWithValue("$app", (int)model.CAD_AppName);
        command.Parameters.AddWithValue("$format", (int)model.FileType);
        command.ExecuteNonQuery();
        ObjectPropertyColumns.Save(connection, transaction, "Designs", "Id", id, model, Mapped);
        transaction.Commit();
        model.Name = model.Name.Trim();
        return new(id, model);
    }

    public IReadOnlyList<ProjectDesign> Load(string projectId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id,Name,Description,Version,FilePath,ModelType,CADApp,FileType
            FROM Designs WHERE ProjectId=$project ORDER BY Name COLLATE NOCASE,Id;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();
        var rows = new List<ProjectDesign>();
        while (reader.Read())
        {
            var model = new CAD_Model
            {
                Name = reader.GetString(1),
                Description = reader.IsDBNull(2) ? null : reader.GetString(2),
                Version = reader.IsDBNull(3) ? null : reader.GetString(3),
                FilePath = reader.IsDBNull(4) ? null : reader.GetString(4),
                ModelType = (CAD_Model.CAD_ModelTypeEnum)reader.GetInt32(5),
                CAD_AppName = (CAD_Model.CAD_AppEnum)reader.GetInt32(6),
                FileType = (CAD_Model.CAD_FileTypeEnum)reader.GetInt32(7)
            };
            if (!Enum.IsDefined(model.ModelType)) throw new InvalidDataException("A saved design has an unsupported model type.");
            rows.Add(new(reader.GetString(0), model));
        }
        reader.Close();
        foreach (var row in rows) ObjectPropertyColumns.Restore(connection, "Designs", "Id", row.Id, row.Model, Mapped);
        return rows;
    }
}
