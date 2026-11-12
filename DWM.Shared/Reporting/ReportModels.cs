using System.IO.Compression;
using System.Security.Cryptography;
using DWM.Shared.Integrations;

namespace DWM.Shared.Reporting;

public enum AnalysisReportKind { LiveScriptPdf, FormalReport, SimulinkReport }
public enum AnalysisReportTemplate { EngineeringSummary, DesignReview }
public sealed record AnalysisReportSettings
{
    public string LiveScriptPath {get;init;}="";
    public string OutputDirectory {get;init;}="";
    public bool RunLiveScript {get;init;}
    public AnalysisReportTemplate Template {get;init;}
    public string PdfTemplatePath {get;init;}="";
    public string ResultsCsvPath {get;init;}="";
    public string FigurePath {get;init;}="";
    public string Assumptions {get;init;}="";
    public string ResultsSummary {get;init;}="";
    public string Conclusions {get;init;}="";
    public void Validate()
    {
        if(!Enum.IsDefined(Template))throw new ArgumentException("Select a report template.");
        foreach(var text in new[]{Assumptions,ResultsSummary,Conclusions})if(text.Length>16000)throw new ArgumentException("Report sections must be at most 16,000 characters.");
        foreach(var path in new[]{LiveScriptPath,OutputDirectory,PdfTemplatePath,ResultsCsvPath,FigurePath})
            if(path.Length>0&&(!Path.IsPathFullyQualified(path)||path.IndexOfAny(['\r','\n','\0'])>=0))throw new ArgumentException("Choose absolute file and folder paths with Browse.");
        CheckExtension(LiveScriptPath,".mlx");CheckExtension(PdfTemplatePath,".pdftx");CheckExtension(ResultsCsvPath,".csv");CheckExtension(FigurePath,".png");
    }
    private static void CheckExtension(string path,string extension)
    {if(path.Length>0&&!Path.GetExtension(path).Equals(extension,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Choose a "+extension+" file: "+path);}
}
public sealed record AnalysisReportRequest(ObjectReference Object,string Description,AnalysisReportKind Kind,AnalysisReportSettings Settings,string SimulinkModelPath="", bool IncludeWord=false, IReadOnlyList<ReportArtifact>? Artifacts=null);
public sealed record ReportArtifact(string Kind, string SourcePath, string Target, string SectionAnchor,
    string RequirementId, string Revision, string LinkedHash, string DiagramId = "", string DiagramElement = "", string LinkId = "");
public sealed record ReportSource(string Path,string Sha256);
public sealed record AnalysisReportRun(string Id,ObjectReference Object,AnalysisReportKind Kind,string State,string Directory,string PdfPath,string PdfSha256,
    DateTimeOffset StartedUtc,string MatlabRelease,string Message,AnalysisReportRequest Request,IReadOnlyList<ReportSource> Sources, string WordPath="", string WordSha256="", string ModelSnapshotPath="", string ModelSnapshotSha256="");

public static class ReportFiles
{
    public const long MaximumPdfBytes=20*1024*1024;
    public static string Hash(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
    public static void ValidateWord(string path, string? expectedHash = null)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length > 50 * 1024 * 1024)
            throw new IOException("A Word report must exist and be at most 50 MiB.");
        using var archive = ZipFile.OpenRead(path);
        if (archive.GetEntry("[Content_Types].xml") is null || archive.GetEntry("word/document.xml") is null)
            throw new InvalidDataException("The output is not a Word document.");
        if (expectedHash is not null && Hash(path) != expectedHash)
            throw new IOException("The Word report changed after generation.");
    }

    public static void ValidatePdf(string path,string? expectedHash=null)
    {
        var info=new FileInfo(path);if(!info.Exists||info.Length<8||info.Length>MaximumPdfBytes)throw new IOException("A PDF must exist and be at most 20 MiB.");
        using var stream=File.OpenRead(path);Span<byte> header=stackalloc byte[5];stream.ReadExactly(header);
        if(!header.SequenceEqual("%PDF-"u8))throw new InvalidDataException("The output is not a PDF file.");
        if(expectedHash!=null&&Hash(path)!=expectedHash)throw new IOException("The report PDF changed after generation. Generate a new report before publishing.");
    }
}
