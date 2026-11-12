using System.IO.Compression;
using System.Security.Cryptography;
using DWM.Shared.Integrations;

namespace DWM.Shared.Reporting;

public static class AnalysisEvidencePackage
{
    public static void Export(AnalysisReportRun run, string destination)
    {
        if (run.State != "Complete" || string.IsNullOrWhiteSpace(run.PdfSha256))
            throw new InvalidOperationException("Select a completed report run.");

        ReportFiles.ValidatePdf(run.PdfPath, run.PdfSha256);
        var outputs = new List<(string Name, string Path, string Sha256)>
        {
            ("report.pdf", run.PdfPath, run.PdfSha256)
        };
        if (!string.IsNullOrEmpty(run.WordPath))
        {
            if (string.IsNullOrEmpty(run.WordSha256))
                throw new InvalidDataException("The Word report has no recorded hash.");
            ReportFiles.ValidateWord(run.WordPath, run.WordSha256);
            outputs.Add(("report.docx", run.WordPath, run.WordSha256));
        }

        if (!string.IsNullOrEmpty(run.ModelSnapshotSha256))
        {
            if (!File.Exists(run.ModelSnapshotPath) || ReportFiles.Hash(run.ModelSnapshotPath) != run.ModelSnapshotSha256)
                throw new IOException("The saved model snapshot is missing or changed.");
            outputs.Add(("model-snapshot.json", run.ModelSnapshotPath, run.ModelSnapshotSha256));
        }

        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var archive = ZipFile.Open(temporary, ZipArchiveMode.Create))
            {
                foreach (var output in outputs)
                    archive.CreateEntryFromFile(output.Path, output.Name);
                using var writer = new StreamWriter(archive.CreateEntry("manifest.json").Open());
                writer.Write(IntegrationJson.Serialize(new
                {
                    RunId = run.Id,
                    run.StartedUtc,
                    run.MatlabRelease,
                    run.Kind,
                    ProjectId = run.Object.ProjectId,
                    AnalysisId = run.Object.ObjectId,
                    Outputs = outputs.Select(output => new { output.Name, output.Sha256 }),
                    Sources = run.Sources.Select(source => new { Name = Path.GetFileName(source.Path), source.Sha256 }),
                    ArtifactLinks = run.Request.Artifacts?.Select(link => new
                    {
                        link.Kind, Name = Path.GetFileName(link.SourcePath), link.Target, link.SectionAnchor,
                        link.RequirementId, link.Revision, link.LinkedHash, link.DiagramId, link.DiagramElement
                    })
                }));
            }
            using (var archive = ZipFile.OpenRead(temporary))
            {
                foreach (var output in outputs)
                {
                    using var stream = archive.GetEntry(output.Name)!.Open();
                    if (Convert.ToHexString(SHA256.HashData(stream)) != output.Sha256)
                        throw new IOException($"The contents of {output.Name} changed during export.");
                }
            }
            File.Move(temporary, destination);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
