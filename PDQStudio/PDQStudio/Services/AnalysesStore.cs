using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PDQStudio.Services;

public enum AnalysisModelType { Simulink, Mystran, FEMAP, Datcom }
public sealed record AnalysisModel(string Id, string ProjectId, string Name,
    string Description, AnalysisModelType ModelType)
{
    public AnalysisSettings Settings { get; init; } = new();
}

public sealed record SimulinkAnalysisSettings
{
    public string ModelPath { get; init; } = "";
    public string? MatlabRelease { get; init; }
    public double StartTime { get; init; }
    public double StopTime { get; init; } = 10;
    public string Solver { get; init; } = "ode45";
    public double RelativeTolerance { get; init; } = 0.001;
}

public sealed record MystranAnalysisSettings
{
    public string InputDeckPath { get; init; } = "";
    public string OutputDirectory { get; init; } = "";
    public int TimeoutSeconds { get; init; } = 600;
}

public sealed record FemapAnalysisSettings
{
    public string ModelPath { get; init; } = "";
    public int AnalysisSetId { get; init; } = 1;
    public string OutputDirectory { get; init; } = "";
}

/// <summary>Settings saved with an analysis; editing them does not run or modify external model files.</summary>
public sealed record AnalysisSettings
{
    public DWM.Shared.Reporting.AnalysisReportSettings Reports { get; init; } = new();
    public SimulinkAnalysisSettings Simulink { get; init; } = new();
    public MystranAnalysisSettings Mystran { get; init; } = new();
    public FemapAnalysisSettings FEMAP { get; init; } = new();

    public void Validate(AnalysisModelType type)
    {
        (Reports ?? throw new ArgumentException("Report settings are incomplete.")).Validate();
        if (Simulink is null || Mystran is null || FEMAP is null)
            throw new ArgumentException("Analysis settings are incomplete.");
        switch (type)
        {
            case AnalysisModelType.Simulink:
                if (!double.IsFinite(Simulink.StartTime) || !double.IsFinite(Simulink.StopTime) ||
                    Simulink.StartTime < 0 || Simulink.StopTime <= Simulink.StartTime)
                    throw new ArgumentException("Stop time must be greater than start time, and start time must be nonnegative.");
                if (string.IsNullOrWhiteSpace(Simulink.Solver)) throw new ArgumentException("Enter a Simulink solver name.");
                if (!double.IsFinite(Simulink.RelativeTolerance) || Simulink.RelativeTolerance <= 0 || Simulink.RelativeTolerance >= 1)
                    throw new ArgumentException("Relative tolerance must be greater than zero and less than one.");
                break;
            case AnalysisModelType.Mystran:
                if (Mystran.TimeoutSeconds <= 0) throw new ArgumentException("Timeout must be a positive number of seconds.");
                break;
            case AnalysisModelType.FEMAP:
                if (FEMAP.AnalysisSetId <= 0) throw new ArgumentException("Analysis set ID must be a positive integer.");
                break;
            default: throw new ArgumentException("Choose a valid analysis model type.");
        }
    }
}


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
            // Existing projects predate typed analysis settings. Add a default without replacing rows.
            bool hasSettings;
            using (var columns = connection.CreateCommand())
            {
                columns.CommandText = "PRAGMA table_info(Analyses)";
                using var reader = columns.ExecuteReader();
                hasSettings = false;
                while (reader.Read())
                    if (reader.GetString(1).Equals("SettingsJson", StringComparison.OrdinalIgnoreCase)) hasSettings = true;
            }
            if (!hasSettings)
            {
                using var migrate = connection.CreateCommand();
                migrate.CommandText = "ALTER TABLE Analyses ADD COLUMN SettingsJson TEXT NOT NULL DEFAULT '{}'";
                migrate.ExecuteNonQuery();
            }
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    public AnalysisModel Create(string projectId, string name, string? description, AnalysisModelType type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Enum.IsDefined(type)) throw new ArgumentException("Choose a valid analysis model type.", nameof(type));
        if (type == AnalysisModelType.Datcom) throw new ArgumentException("DATCOM models are managed by DatcomAnalysisCatalog.", nameof(type));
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

    public AnalysisModel Update(AnalysisModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.ProjectId);
        ArgumentException.ThrowIfNullOrWhiteSpace(model.Name);
        if (!Enum.IsDefined(model.ModelType)) throw new ArgumentException("Choose a valid analysis model type.");
        ArgumentNullException.ThrowIfNull(model.Settings);
        model.Settings.Validate(model.ModelType);
        var saved = model with { Name = model.Name.Trim(), Description = model.Description ?? "" };
        var json = JsonSerializer.Serialize(saved.Settings);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Analyses SET Name=$name, Description=$description, ModelType=$type, SettingsJson=$settings
            WHERE ProjectId=$project AND Id=$id;
            """;
        command.Parameters.AddWithValue("$id", saved.Id);
        command.Parameters.AddWithValue("$project", saved.ProjectId);
        command.Parameters.AddWithValue("$name", saved.Name);
        command.Parameters.AddWithValue("$description", saved.Description);
        command.Parameters.AddWithValue("$type", saved.ModelType.ToString());
        command.Parameters.AddWithValue("$settings", json);
        if (command.ExecuteNonQuery() != 1)
            throw new InvalidOperationException("The selected analysis is no longer in this project.");
        return saved;
    }


    // Existing databases can retain RocketSim-only rows from earlier versions.
    // Keep their raw settings intact while exposing only PD Quick's supported analyses.
    public IReadOnlyList<AnalysisModel> Load(string projectId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id,ProjectId,Name,Description,ModelType,SettingsJson FROM Analyses
            WHERE ProjectId=$project AND ModelType IN ('Simulink','Mystran','FEMAP')
            ORDER BY Name COLLATE NOCASE,Id;
            """;
        command.Parameters.AddWithValue("$project", projectId);
        using var reader = command.ExecuteReader();
        var models = new List<AnalysisModel>();
        while (reader.Read())
            models.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), Enum.Parse<AnalysisModelType>(reader.GetString(4)))
                { Settings = JsonSerializer.Deserialize<AnalysisSettings>(reader.GetString(5))
                    ?? throw new InvalidDataException("Saved analysis settings are empty.") });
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
