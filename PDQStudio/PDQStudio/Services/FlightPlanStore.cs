using Microsoft.Data.Sqlite;
using System.IO;
using SE_Library;
using System.Text.Json;

namespace PDQStudio.Services;

public sealed class FlightPlanStore
{
    public string DatabasePath { get; }
    public FlightPlanStore(string? databasePath = null) => DatabasePath = Path.GetFullPath(databasePath ?? SystemsLibraryStore.DefaultPath);
    private SqliteConnection Open()
    {
        new MissionsStore(DatabasePath).EnsureSchema();
        new RequirementsStore(DatabasePath).EnsureSchema();
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DatabasePath, ForeignKeys = true, Pooling = false }.ToString());
        c.Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS FlightPlan (
              MissionID TEXT PRIMARY KEY REFERENCES Missions(MissionID) ON DELETE CASCADE,
              HomeLat REAL NOT NULL, HomeLon REAL NOT NULL, HomeElevationM REAL NOT NULL,
              CruiseAltM REAL NOT NULL, SpeedMps REAL NOT NULL, TerrainCheckEnabled INTEGER NOT NULL DEFAULT 1,
              DemPath TEXT NOT NULL DEFAULT '', MinClearanceM REAL NOT NULL DEFAULT 20,
              MaxCrossTrackErrorM REAL NOT NULL DEFAULT 5, MaxAltitudeErrorM REAL NOT NULL DEFAULT 5);
            CREATE TABLE IF NOT EXISTS FlightPlanItem (
              MissionID TEXT NOT NULL REFERENCES FlightPlan(MissionID) ON DELETE CASCADE,
              Seq INTEGER NOT NULL, Command INTEGER NOT NULL, Lat REAL NOT NULL, Lon REAL NOT NULL,
              AltM REAL NOT NULL, AcceptanceRadiusM REAL NOT NULL DEFAULT 3, PRIMARY KEY(MissionID,Seq));
            CREATE TABLE IF NOT EXISTS FlightMissionRun (
              RunID TEXT PRIMARY KEY, MissionID TEXT NOT NULL REFERENCES Missions(MissionID) ON DELETE CASCADE,
              EvidenceKind TEXT NOT NULL, CreatedUtc TEXT NOT NULL, RunJson TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS FlightVerification (
              VerificationID TEXT PRIMARY KEY, MissionID TEXT NOT NULL REFERENCES Missions(MissionID) ON DELETE CASCADE,
              EvidenceKind TEXT NOT NULL, PassedNumericChecks INTEGER NOT NULL, CreatedUtc TEXT NOT NULL, EvidenceJson TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS FlightVerificationRequirement (
              VerificationID TEXT NOT NULL REFERENCES FlightVerification(VerificationID) ON DELETE CASCADE,
              RequirementID TEXT NOT NULL REFERENCES Requirements(RequirementID) ON DELETE CASCADE,
              PRIMARY KEY(VerificationID,RequirementID));
            """;
        cmd.ExecuteNonQuery(); return c;
    }
    public FlightPlan? Load(string missionId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT * FROM FlightPlan WHERE MissionID=$id"; cmd.Parameters.AddWithValue("$id", missionId);
        FlightPlan p;
        using (var r = cmd.ExecuteReader())
        {
            if (!r.Read()) return null;
            p = new() { MissionID = r.GetString(0), HomeLat = r.GetDouble(1), HomeLon = r.GetDouble(2), HomeElevationM = r.GetDouble(3),
                CruiseAltM = r.GetDouble(4), SpeedMps = r.GetDouble(5), TerrainCheckEnabled = r.GetInt32(6) != 0,
                DemPath = r.GetString(7), MinClearanceM = r.GetDouble(8), MaxCrossTrackErrorM = r.GetDouble(9), MaxAltitudeErrorM = r.GetDouble(10) };
        }
        cmd.CommandText = "SELECT Seq,Command,Lat,Lon,AltM,AcceptanceRadiusM FROM FlightPlanItem WHERE MissionID=$id ORDER BY Seq";
        using var items = cmd.ExecuteReader();
        while (items.Read()) p.Items.Add(new() { Seq = items.GetInt32(0), Command = items.GetInt32(1), Lat = items.GetDouble(2), Lon = items.GetDouble(3), AltM = items.GetDouble(4), AcceptanceRadiusM = items.GetDouble(5) });
        return p;
    }
    public void Save(FlightPlan p)
    {
        p.Validate(); using var c = Open(); using var tx = c.BeginTransaction(); using var cmd = c.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO FlightPlan VALUES($id,$lat,$lon,$elev,$alt,$speed,$check,$dem,$clear,$cross,$error)
            ON CONFLICT(MissionID) DO UPDATE SET HomeLat=$lat,HomeLon=$lon,HomeElevationM=$elev,CruiseAltM=$alt,
              SpeedMps=$speed,TerrainCheckEnabled=$check,DemPath=$dem,MinClearanceM=$clear,MaxCrossTrackErrorM=$cross,MaxAltitudeErrorM=$error;
            DELETE FROM FlightPlanItem WHERE MissionID=$id;
            """;
        foreach (var pair in new Dictionary<string, object> { ["id"] = p.MissionID, ["lat"] = p.HomeLat, ["lon"] = p.HomeLon, ["elev"] = p.HomeElevationM,
            ["alt"] = p.CruiseAltM, ["speed"] = p.SpeedMps, ["check"] = p.TerrainCheckEnabled, ["dem"] = p.DemPath, ["clear"] = p.MinClearanceM,
            ["cross"] = p.MaxCrossTrackErrorM, ["error"] = p.MaxAltitudeErrorM }) cmd.Parameters.AddWithValue("$" + pair.Key, pair.Value);
        cmd.ExecuteNonQuery();
        foreach (var i in p.Items)
        {
            cmd.Parameters.Clear(); cmd.CommandText = "INSERT INTO FlightPlanItem VALUES($id,$seq,$cmd,$lat,$lon,$alt,$radius)";
            foreach (var pair in new Dictionary<string, object> { ["id"] = p.MissionID, ["seq"] = i.Seq, ["cmd"] = i.Command, ["lat"] = i.Lat, ["lon"] = i.Lon, ["alt"] = i.AltM, ["radius"] = i.AcceptanceRadiusM })
                cmd.Parameters.AddWithValue("$" + pair.Key, pair.Value);
            cmd.ExecuteNonQuery();
        }
        // Dedicated tables are authoritative; MissionsStore excludes the nested plan from its property snapshot.
        tx.Commit();
        WriteJson(Path.Combine(MissionDirectory(p.MissionID), "flight-plan.json"), JsonSerializer.Serialize(p, new JsonSerializerOptions { WriteIndented = true }));
    }
    public void RecordRun(string missionId, string kind, object evidence)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO FlightMissionRun VALUES($run,$id,$kind,$utc,$json)";
        cmd.Parameters.AddWithValue("$run", Guid.NewGuid().ToString()); cmd.Parameters.AddWithValue("$id", missionId);
        cmd.Parameters.AddWithValue("$kind", kind); cmd.Parameters.AddWithValue("$utc", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(evidence)); cmd.ExecuteNonQuery();
    }
    public string MissionDirectory(string missionId) => Path.Combine(Path.GetDirectoryName(DatabasePath)!, "UavMissions",
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(missionId))));
    private static void WriteJson(string path, string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(tmp, json); File.Move(tmp, path, true);
    }
    public void SaveEvidence(FlightVerification evidence, IEnumerable<string> requirementIds)
    {
        using var c = Open(); using var tx = c.BeginTransaction(); using var cmd = c.CreateCommand(); cmd.Transaction = tx;
        var json = Newtonsoft.Json.JsonConvert.SerializeObject(evidence, Newtonsoft.Json.Formatting.Indented,
            new Newtonsoft.Json.JsonSerializerSettings { ReferenceLoopHandling = Newtonsoft.Json.ReferenceLoopHandling.Ignore });
        cmd.CommandText = "INSERT INTO FlightVerification VALUES($id,$mission,$kind,$pass,$utc,$json)";
        cmd.Parameters.AddWithValue("$id", evidence.VerificationID); cmd.Parameters.AddWithValue("$mission", evidence.MissionID);
        cmd.Parameters.AddWithValue("$kind", evidence.EvidenceKind); cmd.Parameters.AddWithValue("$pass", evidence.PassedNumericChecks);
        cmd.Parameters.AddWithValue("$utc", evidence.CreatedUtc.ToString("O")); cmd.Parameters.AddWithValue("$json", json); cmd.ExecuteNonQuery();
        foreach (var id in requirementIds.Distinct())
        {
            cmd.Parameters.Clear();
            cmd.CommandText = "INSERT INTO FlightVerificationRequirement SELECT $verification,RequirementID FROM Requirements WHERE RequirementID=$id AND MissionID=$mission";
            cmd.Parameters.AddWithValue("$verification", evidence.VerificationID); cmd.Parameters.AddWithValue("$id", id);
            cmd.Parameters.AddWithValue("$mission", evidence.MissionID);
            if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException("Evidence requirement does not belong to this mission.");
        }
        tx.Commit(); WriteJson(Path.Combine(MissionDirectory(evidence.MissionID), "Evidence", evidence.VerificationID + ".json"), json);
    }
    public IReadOnlyList<string> RunHistory(string missionId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT CreatedUtc,EvidenceKind,RunJson FROM FlightMissionRun WHERE MissionID=$id ORDER BY CreatedUtc DESC";
        cmd.Parameters.AddWithValue("$id", missionId); using var r = cmd.ExecuteReader(); var rows = new List<string>();
        while (r.Read()) rows.Add(r.GetString(0) + " | " + r.GetString(1) + Environment.NewLine + r.GetString(2));
        return rows;
    }
}
