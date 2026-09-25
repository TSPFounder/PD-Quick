using Microsoft.Data.Sqlite;
using System.IO;
using DWM.Shared.Matlab;

namespace PDQStudio.Services;

public sealed record SimulinkModelEntry(string ProjectId, string Name, string FilePath, string Kind)
{
    public bool Exists => File.Exists(FilePath);
    public string Detail => Exists ? FilePath : "Missing file: " + FilePath;
    public string OpenCommand()
    {
        if (!Exists) throw new FileNotFoundException("The selected MATLAB/Simulink file was not found.", FilePath);
        var literal = MatlabStageService.MatlabLiteral(FilePath);
        if (Kind == "MATLAB GUI")
            return $"assert(strcmpi(which('wtGui'),{literal}),'A different wtGui is on the MATLAB path'); wtGui";
        return $"open_system({literal});";
    }
}

public sealed class SimulinkModelStore
{
    public string DatabasePath { get; }
    public SimulinkModelStore(string? databasePath = null) => DatabasePath = Path.GetFullPath(databasePath ?? SystemsLibraryStore.DefaultPath);
    private SqliteConnection Open()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DatabasePath, Pooling = false }.ToString());
        try
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS SimulinkModel (
                    ProjectId TEXT NOT NULL, Name TEXT NOT NULL,
                    FilePath TEXT NOT NULL COLLATE NOCASE,
                    Kind TEXT NOT NULL CHECK(Kind IN ('Simulink Model','MATLAB GUI')),
                    PRIMARY KEY(ProjectId, FilePath)
                );
                """;
            cmd.ExecuteNonQuery();
            return c;
        }
        catch { c.Dispose(); throw; }
    }
    public void Register(string projectId, string path)
    {
        if (string.IsNullOrWhiteSpace(projectId)) throw new ArgumentException("A project is required.");
        path = Path.GetFullPath(path);
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var gui = Path.GetFileName(path).Equals("wtGui.m", StringComparison.OrdinalIgnoreCase);
        if (!gui && ext is not (".mdl" or ".slx")) throw new ArgumentException("Choose a .mdl or .slx model.");
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            INSERT INTO SimulinkModel(ProjectId,Name,FilePath,Kind) VALUES($project,$name,$path,$kind)
            ON CONFLICT(ProjectId,FilePath) DO UPDATE SET Name=excluded.Name,Kind=excluded.Kind;
            """;
        cmd.Parameters.AddWithValue("$project", projectId);
        cmd.Parameters.AddWithValue("$name", Path.GetFileNameWithoutExtension(path));
        cmd.Parameters.AddWithValue("$path", path);
        cmd.Parameters.AddWithValue("$kind", gui ? "MATLAB GUI" : "Simulink Model");
        cmd.ExecuteNonQuery();
    }
    public IReadOnlyList<SimulinkModelEntry> Load(string projectId)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT ProjectId,Name,FilePath,Kind FROM SimulinkModel WHERE ProjectId=$project ORDER BY Name COLLATE NOCASE;";
        cmd.Parameters.AddWithValue("$project", projectId);
        using var reader = cmd.ExecuteReader();
        var rows = new List<SimulinkModelEntry>();
        while (reader.Read()) rows.Add(new(reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetString(3)));
        return rows;
    }
}
