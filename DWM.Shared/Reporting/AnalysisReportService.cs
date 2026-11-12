using System.Diagnostics;
using DWM.Shared.Integrations;
using DWM.Shared.Matlab;

namespace DWM.Shared.Reporting;

/// <summary>Modern MATLAB reporting. A unique directory and checked source/output hashes identify each run.</summary>
public sealed class AnalysisReportService
{
    private static readonly SemaphoreSlim Gate=new(1,1);
    private readonly Func<MatlabInstallation,IMatlabSession> sessions;
    public AnalysisReportService(Func<MatlabInstallation,IMatlabSession>? sessions=null)=>this.sessions=sessions??(installation=>
    {
        if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException("MATLAB automation requires Windows.");
        installation.Validate();return new MatlabComSession(allowLaunch:true,progId:installation.ProgId);
    });
    public static void RequireModernMatlab(MatlabInstallation installation)
    {if(installation.Release!="R2025b")throw new ArgumentException("Calculation notebooks and report APIs require the project's R2025b MATLAB selection. Existing R2011a analyses remain available.");}
    public static void OpenNotebook(string path,MatlabInstallation installation)
    {
        RequireModernMatlab(installation);new AnalysisReportSettings{LiveScriptPath=path}.Validate();
        if(!File.Exists(path))throw new FileNotFoundException("Select an existing .mlx calculation notebook.",path);
        installation.Validate();var start=new ProcessStartInfo(installation.ExecutablePath){UseShellExecute=false};
        start.ArgumentList.Add("-desktop");start.ArgumentList.Add("-r");start.ArgumentList.Add("edit("+MatlabStageService.MatlabLiteral(path)+");");Process.Start(start);
    }
    public async Task<AnalysisReportRun> GenerateAsync(AnalysisReportRequest request,MatlabInstallation installation,string toolsDirectory,AnalysisReportStore store,CancellationToken ct=default)
    {
        RequireModernMatlab(installation);request.Settings.Validate();
        if(!Enum.IsDefined(request.Kind)||string.IsNullOrWhiteSpace(request.Object.ObjectId)||string.IsNullOrWhiteSpace(request.Object.ProjectId))throw new ArgumentException("Select a saved analysis.");
        if(request.Settings.OutputDirectory.Length==0)throw new ArgumentException("Choose an output folder.");
        if(request.Kind==AnalysisReportKind.LiveScriptPdf&&request.Settings.LiveScriptPath.Length==0)throw new ArgumentException("Associate an existing .mlx live script first.");
        if(request.Kind==AnalysisReportKind.SimulinkReport&&(request.SimulinkModelPath.Length==0||!Path.IsPathFullyQualified(request.SimulinkModelPath)||Path.GetExtension(request.SimulinkModelPath).ToLowerInvariant() is not (".slx" or ".mdl")))throw new ArgumentException("Choose a saved Simulink model in Edit Analysis first.");
        var paths=new[]{request.Settings.LiveScriptPath,request.Settings.PdfTemplatePath,
            request.Kind!=AnalysisReportKind.LiveScriptPdf?request.Settings.ResultsCsvPath:"",request.Kind!=AnalysisReportKind.LiveScriptPdf?request.Settings.FigurePath:"",request.Kind==AnalysisReportKind.SimulinkReport?request.SimulinkModelPath:""};
        if (request.IncludeWord && request.Kind == AnalysisReportKind.LiveScriptPdf)
            throw new ArgumentException("Word output is available for formal and Simulink reports.");
        var artifacts = request.Artifacts ?? [];
        if (artifacts.Count > 100)
            throw new ArgumentException("A report can include up to 100 linked artifacts.");
        var figures = artifacts
            .Where(x => x.Kind == "UModel figure" && Path.GetExtension(x.SourcePath).Equals(".png", StringComparison.OrdinalIgnoreCase))
            .Where(x => File.Exists(x.SourcePath))
            .Select(x => x.SourcePath);
        var sources=paths.Concat(figures).Where(x=>x.Length>0).Distinct().Select(path=>
        {if(!File.Exists(path))throw new FileNotFoundException("A report input does not exist.",path);if(new FileInfo(path).Length>(Path.GetExtension(path).Equals(".csv",StringComparison.OrdinalIgnoreCase)?2*1024*1024:100*1024*1024))throw new IOException("Report input exceeds the size limit (CSV 2 MiB; other inputs 100 MiB): "+path);return new ReportSource(path,ReportFiles.Hash(path));}).ToArray();
        var helper=Path.Combine(toolsDirectory,"pdqGenerateReport.m");if(!File.Exists(helper))throw new FileNotFoundException("The report MATLAB helper is missing.",helper);
        sources=[..sources,new(helper,ReportFiles.Hash(helper))];
        var id=Guid.NewGuid().ToString("N");var directory=Path.Combine(request.Settings.OutputDirectory,"Report_"+id);Directory.CreateDirectory(directory);
        var run=new AnalysisReportRun(id,request.Object,request.Kind,"Running",directory,Path.Combine(directory,"report.pdf"),"",DateTimeOffset.UtcNow,installation.Release,"",request,sources,
            request.IncludeWord ? Path.Combine(directory,"report.docx") : "", ModelSnapshotPath:
                request.Kind == AnalysisReportKind.SimulinkReport ? Path.Combine(directory, "model-snapshot.json") : "");
        store.Save(run);
        var acquired=false;
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory,"request.json"),IntegrationJson.Serialize(run),ct);
            await Gate.WaitAsync(ct);acquired=true;
            await Task.Run(()=>
            {
                ct.ThrowIfCancellationRequested();using var session=sessions(installation);installation.VerifySession(session);
                var command="addpath("+MatlabStageService.MatlabLiteral(toolsDirectory)+"); pdqGenerateReport("+MatlabStageService.MatlabLiteral(Path.Combine(directory,"request.json"))+");";
                session.Execute(MatlabStageService.BuildGuardedCommand(command));
                var error=session.GetCharArray(MatlabStageService.ErrorSentinel);
                if(!string.IsNullOrWhiteSpace(error))throw new InvalidOperationException("MATLAB reporting failed: "+error+(error.Contains("open or load the Editor",StringComparison.OrdinalIgnoreCase)?" Open the notebook in an ordinary MATLAB R2025b desktop session and retry. If automated export remains unavailable, export PDF in MATLAB and use Import exported PDF here.":""));
            },ct);
            ct.ThrowIfCancellationRequested();ReportFiles.ValidatePdf(run.PdfPath);
            if(File.GetLastWriteTimeUtc(run.PdfPath)<run.StartedUtc.UtcDateTime.AddSeconds(-2))throw new IOException("MATLAB produced a stale PDF.");
            if (request.IncludeWord) ReportFiles.ValidateWord(run.WordPath);
            var snapshotHash = "";
            if (request.Kind == AnalysisReportKind.SimulinkReport)
            {
                var snapshot = new FileInfo(run.ModelSnapshotPath);
                if (!snapshot.Exists || snapshot.Length > 1024 * 1024)
                    throw new IOException("MATLAB did not produce a valid model snapshot.");
                using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(run.ModelSnapshotPath));
                if (json.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object)
                    throw new InvalidDataException("The model snapshot is invalid.");
                snapshotHash = ReportFiles.Hash(run.ModelSnapshotPath);
            }
            if(sources.Any(x=>!File.Exists(x.Path)||ReportFiles.Hash(x.Path)!=x.Sha256))throw new IOException("A report input changed during generation. Save the inputs and generate a new report.");
            run=run with{State="Complete",PdfSha256=ReportFiles.Hash(run.PdfPath),WordSha256=request.IncludeWord?ReportFiles.Hash(run.WordPath):"",ModelSnapshotSha256=snapshotHash,Message=request.Kind==AnalysisReportKind.LiveScriptPdf?(request.Settings.RunLiveScript?"Live script executed during export.":"Exported saved outputs; the live script was not executed."):"Documentation generated; no simulation or engineering verification was performed."};
        }
        catch(Exception e){run=run with{State=e is OperationCanceledException?"Cancelled":"Error",Message=e.Message};store.Save(run);await File.WriteAllTextAsync(Path.Combine(directory,"result.json"),IntegrationJson.Serialize(run),CancellationToken.None);throw;}
        finally{if(acquired)Gate.Release();}
        store.Save(run);await File.WriteAllTextAsync(Path.Combine(directory,"result.json"),IntegrationJson.Serialize(run),CancellationToken.None);return run;
    }
    public static async Task<AnalysisReportRun> ImportPdfAsync(AnalysisReportRequest request,string path,AnalysisReportStore store,CancellationToken ct=default)
    {
        request.Settings.Validate();if(request.Settings.OutputDirectory.Length==0)throw new ArgumentException("Choose an output folder.");
        ReportFiles.ValidatePdf(path);var hash=ReportFiles.Hash(path);var id=Guid.NewGuid().ToString("N");var directory=Path.Combine(request.Settings.OutputDirectory,"Report_"+id);Directory.CreateDirectory(directory);
        var target=Path.Combine(directory,"report.pdf");await using(var input=File.OpenRead(path))await using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write))await input.CopyToAsync(output,ct);
        ReportFiles.ValidatePdf(target,hash);
        var sources=new List<ReportSource>{new(path,hash)};
        if(request.Settings.LiveScriptPath.Length>0&&File.Exists(request.Settings.LiveScriptPath))sources.Add(new(request.Settings.LiveScriptPath,ReportFiles.Hash(request.Settings.LiveScriptPath)));
        var run=new AnalysisReportRun(id,request.Object,request.Kind,"Complete",directory,target,hash,DateTimeOffset.UtcNow,"External export (unverified)","Imported a user-selected PDF. Its calculation execution and MATLAB release were not verified.",request,sources);
        store.Save(run);await File.WriteAllTextAsync(Path.Combine(directory,"result.json"),IntegrationJson.Serialize(run),ct);return run;
    }
}
