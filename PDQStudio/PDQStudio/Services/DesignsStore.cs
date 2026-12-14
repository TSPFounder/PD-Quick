using System.IO;
using CAD;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public sealed record ProjectDesign(string Id, CAD_Model Model);
public sealed record SystemDesignLink(string ProjectId,string SystemId,string DesignId,string DesignType,string CadObjectId);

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
                CREATE TABLE IF NOT EXISTS SystemDesign (
                    ProjectId TEXT NOT NULL,
                    SystemId TEXT NOT NULL,
                    DesignId TEXT NOT NULL,
                    DesignType TEXT NOT NULL CHECK(DesignType IN ('CAD_Part','CAD_Assembly','CAD_Drawing','CAD_Library')),
                    CadObjectId TEXT NOT NULL,
                    PRIMARY KEY(ProjectId,DesignId),
                    FOREIGN KEY(SystemId) REFERENCES SE_System(ID),
                    FOREIGN KEY(DesignId) REFERENCES Designs(Id)
                );
                CREATE INDEX IF NOT EXISTS IX_SystemDesign_SystemId ON SystemDesign(ProjectId,SystemId,DesignType);
                """;
            command.ExecuteNonQuery();
            ObjectPropertyColumns.Ensure(connection, "Designs", typeof(CAD_Model), Mapped);
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    internal void Initialize() { using var db=Open(); }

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

    public void Update(string projectId,string id,CAD_Model model)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(model);
        if(string.IsNullOrWhiteSpace(model.Name)) throw new ArgumentException("Enter a design name.");
        using var connection=Open(); using var transaction=connection.BeginTransaction(); using var command=connection.CreateCommand();
        command.Transaction=transaction;
        command.CommandText="""
            UPDATE Designs SET Name=$name,Description=$description,Version=$version,FilePath=$path,
                ModelType=$type,CADApp=$app,FileType=$format WHERE Id=$id AND ProjectId=$project;
            """;
        command.Parameters.AddWithValue("$id",id);command.Parameters.AddWithValue("$project",projectId);
        command.Parameters.AddWithValue("$name",model.Name.Trim());command.Parameters.AddWithValue("$description",(object?)model.Description??DBNull.Value);
        command.Parameters.AddWithValue("$version",(object?)model.Version??DBNull.Value);command.Parameters.AddWithValue("$path",(object?)model.FilePath??DBNull.Value);
        command.Parameters.AddWithValue("$type",(int)model.ModelType);command.Parameters.AddWithValue("$app",(int)model.CAD_AppName);command.Parameters.AddWithValue("$format",(int)model.FileType);
        if(command.ExecuteNonQuery()!=1)throw new InvalidOperationException("The selected design no longer belongs to this project.");
        ObjectPropertyColumns.Save(connection,transaction,"Designs","Id",id,model,Mapped);transaction.Commit();model.Name=model.Name.Trim();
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

    public void SetOnshapeModel(string projectId, string designId, CAD.Onshape.OnshapeModelReference? model)
    {
        if (model is not null)
            _ = model.BrowserUri();

        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Designs SET OnshapeModelJson=$model WHERE Id=$id AND ProjectId=$project;";
        command.Parameters.AddWithValue("$model", model is null ? DBNull.Value : ObjectPropertyColumns.SerializeObject(model));
        command.Parameters.AddWithValue("$id", designId);
        command.Parameters.AddWithValue("$project", projectId);
        if (command.ExecuteNonQuery() != 1)
            throw new InvalidOperationException("The selected design no longer belongs to this project.");
    }

    public void LinkToSystem(string projectId,string systemId,string designId,string designType,string cadObjectId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);ArgumentException.ThrowIfNullOrWhiteSpace(systemId);
        ArgumentException.ThrowIfNullOrWhiteSpace(designId);ArgumentException.ThrowIfNullOrWhiteSpace(cadObjectId);
        if(designType is not ("CAD_Part" or "CAD_Assembly" or "CAD_Drawing" or "CAD_Library"))
            throw new ArgumentException("Choose a supported CAD design type.",nameof(designType));
        using var connection=Open();using var command=connection.CreateCommand();
        command.CommandText="""
            INSERT INTO SystemDesign(ProjectId,SystemId,DesignId,DesignType,CadObjectId)
            SELECT $project,$system,$design,$type,$object
            WHERE EXISTS(SELECT 1 FROM Designs WHERE ProjectId=$project AND Id=$design)
              AND EXISTS(SELECT 1 FROM ProjectSystem WHERE ProjectId=$project AND SystemId=$system)
            ON CONFLICT(ProjectId,DesignId) DO UPDATE SET
                SystemId=excluded.SystemId,DesignType=excluded.DesignType,CadObjectId=excluded.CadObjectId;
            """;
        command.Parameters.AddWithValue("$project",projectId);command.Parameters.AddWithValue("$system",systemId);
        command.Parameters.AddWithValue("$design",designId);command.Parameters.AddWithValue("$type",designType);command.Parameters.AddWithValue("$object",cadObjectId);
        if(command.ExecuteNonQuery()!=1)throw new InvalidOperationException("The selected design or system is no longer part of this project.");
    }

    public IReadOnlyList<SystemDesignLink> LoadSystemDesigns(string projectId,string systemId)
    {
        using var connection=Open();using var command=connection.CreateCommand();
        command.CommandText="SELECT ProjectId,SystemId,DesignId,DesignType,CadObjectId FROM SystemDesign WHERE ProjectId=$project AND SystemId=$system ORDER BY DesignType,DesignId";
        command.Parameters.AddWithValue("$project",projectId);command.Parameters.AddWithValue("$system",systemId);
        using var reader=command.ExecuteReader();var rows=new List<SystemDesignLink>();
        while(reader.Read())rows.Add(new(reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),reader.GetString(4)));
        return rows;
    }

    public bool Remove(string projectId, string designId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(designId);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();

        static bool TableExists(SqliteConnection connection, SqliteTransaction transaction, string table)
        {
            using var check = connection.CreateCommand();
            check.Transaction = transaction;
            check.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=$table";
            check.Parameters.AddWithValue("$table", table);
            return Convert.ToInt32(check.ExecuteScalar()) == 1;
        }

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        foreach (var table in FusionCadObjectStore.ObjectTypes.Values.Select(type => type.Name).Distinct())
        {
            if (!TableExists(connection, transaction, table)) continue;
            command.CommandText = $"UPDATE [{table.Replace("]", "]]", StringComparison.Ordinal)}] SET DesignId=NULL WHERE ProjectId=$project AND DesignId=$design";
            command.Parameters.AddWithValue("$project", projectId);
            command.Parameters.AddWithValue("$design", designId);
            command.ExecuteNonQuery();
            command.Parameters.Clear();
        }
        if (TableExists(connection, transaction, "DesignFusionProject"))
        {
            command.CommandText = "DELETE FROM DesignFusionProject WHERE ProjectId=$project AND DesignId=$design";
            command.Parameters.AddWithValue("$project", projectId);
            command.Parameters.AddWithValue("$design", designId);
            command.ExecuteNonQuery();
            command.Parameters.Clear();
        }
        if (TableExists(connection, transaction, "SE_System"))
        {
            command.CommandText = "DELETE FROM SystemDesign WHERE ProjectId=$project AND DesignId=$design";
            command.Parameters.AddWithValue("$project", projectId);
            command.Parameters.AddWithValue("$design", designId);
            command.ExecuteNonQuery();
            command.Parameters.Clear();
        }
        command.CommandText = "DELETE FROM Designs WHERE ProjectId=$project AND Id=$design";
        command.Parameters.AddWithValue("$project", projectId);
        command.Parameters.AddWithValue("$design", designId);
        var removed = command.ExecuteNonQuery() == 1;
        transaction.Commit();
        return removed;
    }
}
