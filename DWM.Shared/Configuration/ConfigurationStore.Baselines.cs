using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;
namespace DWM.Shared.Configuration;

public sealed partial class ConfigurationStore
{
    public List<ConfigurationIssue> Validate(ConfigurationDocument d, bool checkRuns = true)
    {
        ValidateDocument(d); var issues = new List<ConfigurationIssue>();
        using var c = Open();
        try { EnsureCurrent(c, d); } catch (Exception ex) { issues.Add(new("Error", "Configuration", ex.Message)); }
        using (var integrity = Command(c, "PRAGMA integrity_check"))
            if (!Equals(integrity.ExecuteScalar(), "ok")) issues.Add(new("Error", "Database", "SQLite integrity check failed."));
        using (var fk = Command(c, "PRAGMA foreign_key_check"))
        using (var r = fk.ExecuteReader()) if (r.Read()) issues.Add(new("Error", "Database", "Broken foreign key in " + r.GetString(0)));
        var discovered = new ConfigurationDocument { ProjectId = d.ProjectId }; Discover(discovered);
        foreach (var m in discovered.Models.Where(m => !d.Models.Any(a => a.SourceKey == m.SourceKey)))
            issues.Add(new("Error", m.Name, "New database model is not registered. Discover models and save."));
        foreach (var m in d.Models)
        {
            if (m.SourceKey != "")
            {
                var source = discovered.Models.FirstOrDefault(x => x.SourceKey == m.SourceKey);
                if (source == null) issues.Add(new("Error", m.Name, "Source database record was removed. Reconcile the configuration."));
                else if (source.Path != "" && !Resolve(d, source).Equals(Resolve(d, m), StringComparison.OrdinalIgnoreCase))
                    issues.Add(new("Error", m.Name, "Registered path differs from the database record. Reconcile it before baselining."));
            }
            try
            {
                var files = Scan(d, m);
                using var latest = Command(c, "SELECT Fingerprint FROM CM_ModelRevisions WHERE ProjectId=$0 AND ModelId=$1 ORDER BY Revision DESC LIMIT 1", d.ProjectId, m.Id);
                if (!Equals(latest.ExecuteScalar(), ModelFingerprint(m, files))) issues.Add(new("Error", m.Name, "Unrecorded or changed model. Review and record a revision."));
            }
            catch (Exception ex) { issues.Add(new("Error", m.Name, ex.Message)); }
            if (!string.IsNullOrWhiteSpace(m.ExternalProjectId) && (string.IsNullOrWhiteSpace(m.ExternalDocumentId) || string.IsNullOrWhiteSpace(m.ExternalVersion)))
                issues.Add(new("Error", m.Name, "External models need a document ID, exact version, and local export."));
            if (string.IsNullOrWhiteSpace(m.ToolVersion)) issues.Add(new("Error", m.Name, "Record the authoring tool and version."));
            foreach (var (key, value) in m.ParameterValues)
            {
                var parameter = d.Parameters.FirstOrDefault(p => p.Name == key);
                if (parameter is null || parameter.CanonicalValue != value) issues.Add(new("Error", m.Name, "Shared parameter mismatch: " + key));
            }
            if (d.Parameters.Count > 0 && m.ParameterValues.Count == 0) issues.Add(new("Warning", m.Name, "No shared parameter observations recorded for this model."));
        }
        if (d.Models.Count == 0) issues.Add(new("Error", "Models", "Register at least one model."));
        if (checkRuns && !issues.Any(i => i.Severity == "Error"))
        {
            var fingerprint = InputFingerprint(d); var runs = Runs(d.ProjectId);
            foreach (var check in d.RequiredChecks)
            {
                var run = runs.FirstOrDefault(r => r.CheckName == check && r.InputFingerprint == fingerprint);
                if (run is null || !run.Passed) issues.Add(new("Error", check, "A passing run for these exact inputs is required."));
                else if (!File.Exists(run.ReportPath) || HashFile(run.ReportPath) != run.ReportHash) issues.Add(new("Error", check, "Validation report is missing or changed."));
            }
        }
        if (d.RequiredChecks.Count == 0) issues.Add(new("Warning", "Validation", "No engineering checks required; this baseline does not certify that models open or simulations pass."));
        return issues;
    }
    public List<BaselineEntry> Baselines(string projectId)
    {
        using var c = Open(); using var cmd = Command(c, "SELECT Id,Label,Directory,ManifestHash,CreatedUtc FROM CM_Baselines WHERE ProjectId=$0 ORDER BY CreatedUtc DESC", projectId);
        using var r = cmd.ExecuteReader(); var list = new List<BaselineEntry>();
        while (r.Read()) list.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4))); return list;
    }
    private static string Git(string folder, params string[] args)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new IOException("Cannot run Git.");
        var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(15000)) { process.Kill(); throw new IOException("Git timed out."); }
        if (process.ExitCode != 0) throw new IOException(error.GetAwaiter().GetResult()); return output.GetAwaiter().GetResult().Trim();
    }
    public BaselineEntry CreateBaseline(ConfigurationDocument d, string label, string outputParent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        var before = InputFingerprint(d);
        var runsBefore = ConfigurationJson.Serialize(Runs(d.ProjectId));
        var issues = Validate(d);
        if (issues.Any(i => i.Severity == "Error")) throw new InvalidOperationException(string.Join(Environment.NewLine, issues.Where(i => i.Severity == "Error").Select(i => i.Model + ": " + i.Message)));
        var commit = "";
        if (!string.IsNullOrWhiteSpace(d.GitRepository))
        {
            commit = Git(d.GitRepository, "rev-parse", "HEAD");
            if (Git(d.GitRepository, "status", "--porcelain") != "") throw new InvalidOperationException("Commit or reconcile Git changes before creating a baseline.");
        }
        else issues.Add(new("Warning", "Git", "No Git repository recorded. Files are preserved by snapshot and SHA-256."));
        var id = Guid.NewGuid().ToString(); var parent = Path.GetFullPath(outputParent);
        foreach (var m in d.Models)
        {
            var source = Resolve(d, m).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (parent.StartsWith(source, StringComparison.OrdinalIgnoreCase) || parent.Equals(source.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)) throw new IOException("Baseline output must be outside registered model folders.");
        }
        var pending = Path.Combine(parent, ".pending-" + id); var final = Path.Combine(parent, id);
        Directory.CreateDirectory(pending);
        // Failed staging folders are retained for recovery. Only complete packages appear in the baseline registry.
        var manifest = new BaselineManifest { Id = id, Label = label.Trim(), CreatedUtc = Now, GitCommit = commit, Configuration = d, Validation = issues };
        var db = Path.Combine(pending, "database.sqlite");
        using (var source = Open()) using (var dest = Connect(db)) source.BackupDatabase(dest);
        using (var snapshot = Connect(db)) using (var current = Open())
        {
            EnsureCurrent(snapshot, d);
            if (ConfigurationJson.Serialize(ProjectRows(snapshot, d.ProjectId)) != ConfigurationJson.Serialize(ProjectRows(current, d.ProjectId))) throw new IOException("Project records changed during backup. Retry.");
        }
        manifest.Files.Add(new("database", "database.sqlite", HashFile(db), new FileInfo(db).Length));
        foreach (var model in d.Models) foreach (var file in Scan(d, model))
        {
            var root = Resolve(d, model); var source = Directory.Exists(root) ? Path.Combine(root, file.RelativePath) : root;
            var relative = "models/" + model.Id + "/" + file.RelativePath;
            var dest = Path.Combine(pending, relative); Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(source, dest, false);
            if (HashFile(dest) != file.Sha256 || HashFile(source) != file.Sha256) throw new IOException("Model changed during capture: " + source);
            manifest.Files.Add(file with { RelativePath = relative });
        }
        foreach (var run in Runs(d.ProjectId).Where(r => r.InputFingerprint == before))
        {
            var relative = "runs/" + run.Id + "/" + Path.GetFileName(run.ReportPath);
            var dest = Path.Combine(pending, relative); Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(run.ReportPath, dest);
            if (HashFile(dest) != run.ReportHash) throw new IOException("Run report changed: " + run.ReportPath);
            manifest.Runs.Add(run with { ReportPath = relative });
            manifest.Files.Add(new(run.Id, relative, run.ReportHash, new FileInfo(dest).Length));
        }
        using (var c = Open()) EnsureCurrent(c, d);
        if (before != InputFingerprint(d)) throw new IOException("Inputs changed while capturing. Retry after edits finish.");
        if (runsBefore != ConfigurationJson.Serialize(Runs(d.ProjectId))) throw new IOException("Run evidence changed while capturing. Retry.");
        if (commit != "" && (Git(d.GitRepository, "rev-parse", "HEAD") != commit || Git(d.GitRepository, "status", "--porcelain") != "")) throw new IOException("Git changed during capture. Retry.");
        var manifestPath = Path.Combine(pending, "manifest.json"); File.WriteAllText(manifestPath, ConfigurationJson.Serialize(manifest));
        var entry = new BaselineEntry(id, manifest.Label, final, HashFile(manifestPath), manifest.CreatedUtc);
        Directory.Move(pending, final);
        using (var c = Open()) Execute(c, "INSERT INTO CM_Baselines VALUES($0,$1,$2,$3,$4,$5)", id, d.ProjectId, label, final, entry.ManifestHash, entry.CreatedUtc);
        return entry;
    }
    public static void VerifyBaseline(BaselineEntry entry)
    {
        var manifestPath = Path.Combine(entry.Directory, "manifest.json");
        if (HashFile(manifestPath) != entry.ManifestHash) throw new InvalidDataException("Manifest has changed.");
        var manifest = JsonSerializer.Deserialize<BaselineManifest>(File.ReadAllText(manifestPath))!;
        if (manifest.SchemaVersion != 1 || manifest.Id != entry.Id) throw new InvalidDataException("Invalid baseline identity or version.");
        foreach (var file in manifest.Files)
        {
            var full = Path.GetFullPath(Path.Combine(entry.Directory, file.RelativePath));
            if (!full.StartsWith(Path.GetFullPath(entry.Directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Unsafe baseline path.");
            if (!File.Exists(full) || new FileInfo(full).Length != file.Length || HashFile(full) != file.Sha256) throw new InvalidDataException("Missing or changed baseline file: " + file.RelativePath);
        }
    }
}
