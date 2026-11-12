using System.IO.Compression;
using System.Xml.Linq;
using DWM.Shared.Matlab;
using PDQStudio.Services;
using SE_Library;
namespace PDQStudio.Tests;
public sealed class RmiIntegrationTests : IDisposable
{
    private readonly string folder=Path.Combine(Path.GetTempPath(),"RmiInt-"+Guid.NewGuid().ToString("N"));
    private string Db=>Path.Combine(folder,"app.db");
    public RmiIntegrationTests()=>Directory.CreateDirectory(folder);
    public void Dispose() { if(Directory.Exists(folder)) Directory.Delete(folder,true); }

    private (RequirementsStore Store,Mission Mission,string MissionReq,string SystemReq) Seed(string projectId="p") {
        var mission=new Mission{MissionName="Hover"};new MissionsStore(Db).Create(projectId,mission);
        var store=new RequirementsStore(Db);
        return (store,mission,store.Save(projectId,mission.MissionID,RequirementKind.MissionRequirement,"Hover for 10 min"),
            store.Save(projectId,mission.MissionID,RequirementKind.SystemRequirement,"T/W >= 1.5"));
    }

    private static string LinksFile(string folder,params string[] rows) {
        var path=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tsv");
        File.WriteAllText(path,"#pdq-rmi-links\t1\n#model\tquad\tC:\\\\m\\\\quad.slx\n#release\t2011a\n"+
            "SID\tObjectPath\tObjectType\tLinkType\tDocument\tLocation\tDescription\n"+string.Concat(rows.Select(r=>r+"\n")));
        return path;
    }

    // ---- Locate (pdq: links open the requirement) ----
    [Fact]
    public void LocateFindsProjectMissionAndKindAcrossProjects() {
        var (store,mission,missionReq,systemReq)=Seed("p");
        Seed("other");
        Assert.Equal(new RequirementLocation("p",mission.MissionID,RequirementKind.SystemRequirement,"T/W >= 1.5"),store.Locate(systemReq));
        Assert.Equal(RequirementKind.MissionRequirement,store.Locate(missionReq)!.Kind);
        Assert.Null(store.Locate("no-such-id"));
        Assert.Throws<ArgumentException>(()=>store.Locate(" "));
    }

    // ---- URI registration and forwarding ----
    [Fact]
    public void RegistrationCommandQuotesTheExeAndSkipsDotnetHost() {
        Assert.Equal("\"C:\\Program Files\\PD Quick\\PD Quick.exe\" \"%1\"",PdqUriRegistration.CommandFor(@"C:\Program Files\PD Quick\PD Quick.exe"));
        Assert.Null(PdqUriRegistration.CurrentExecutable(@"C:\Program Files\dotnet\dotnet.exe"));
        Assert.Null(PdqUriRegistration.CurrentExecutable(null));
        Assert.Equal(@"C:\PDQuick\PD Quick.exe",PdqUriRegistration.CurrentExecutable(@"C:\PDQuick\PD Quick.exe"));
    }

    [Fact]
    public void PipeNameIsPerUserAndStable() {
        Assert.Equal(PdqUriForwarder.PipeName("DOMAIN\\henry"),PdqUriForwarder.PipeName("domain\\HENRY"));
        Assert.NotEqual(PdqUriForwarder.PipeName("DOMAIN\\henry"),PdqUriForwarder.PipeName("DOMAIN\\kai"));
    }

    [Fact]
    public void ForwarderDeliversRequirementIdsToTheRunningInstance() {
        var pipe="pdqtest"+Guid.NewGuid().ToString("N")[..12];
        var received=new System.Collections.Concurrent.BlockingCollection<string>();
        using var listener=PdqUriForwarder.TryListen(received.Add,pipe);
        Assert.NotNull(listener);
        Assert.Null(PdqUriForwarder.TryListen(_=>{},pipe));   // a second PD Quick does not take over
        Assert.True(PdqUriForwarder.TrySend(PdqUri.ForRequirement("Hover 10 min/ä"),TimeSpan.FromSeconds(5),pipe));
        Assert.True(received.TryTake(out var first,TimeSpan.FromSeconds(5)));Assert.Equal("Hover 10 min/ä",first);
        Assert.False(PdqUriForwarder.TrySend("pdq://mission/x",TimeSpan.FromSeconds(5),pipe));  // refused, not opened
        Assert.True(PdqUriForwarder.TrySend(PdqUri.ForRequirement("SR-7"),TimeSpan.FromSeconds(5),pipe)); // still listening
        Assert.True(received.TryTake(out var second,TimeSpan.FromSeconds(5)));Assert.Equal("SR-7",second);
        Assert.Empty(received);
    }

    [Fact]
    public void ForwarderDeliversBackToBackLinks() {
        // Each send can arrive while the listener is still closing the previous connection.
        var pipe="pdqtest"+Guid.NewGuid().ToString("N")[..12];
        var received=new System.Collections.Concurrent.ConcurrentQueue<string>();
        using (PdqUriForwarder.TryListen(received.Enqueue,pipe))
            for(var i=0;i<25;i++) Assert.True(PdqUriForwarder.TrySend(PdqUri.ForRequirement("R-"+i),TimeSpan.FromSeconds(10),pipe),"send "+i);
        Assert.Equal(Enumerable.Range(0,25).Select(i=>"R-"+i),received.Distinct());
    }

    [Fact]
    public void ForwarderReportsNoRunningInstance() =>
        Assert.False(PdqUriForwarder.TrySend(PdqUri.ForRequirement("SR-7"),TimeSpan.FromMilliseconds(200),"pdqtest"+Guid.NewGuid().ToString("N")[..12]));

    // ---- Export for Simulink ----
    [Fact]
    public void SimulinkExportWritesCatalogAndWorkbookWithTheSameIds() {
        var (store,mission,missionReq,systemReq)=Seed();
        var model=store.Load("p",mission.MissionID).SystemRequirements.Single();model.RequirementNumber="SR-12";
        store.Save("p",mission.MissionID,RequirementKind.SystemRequirement,"T/W >= 1.5",systemReq,model);
        var export=RmiRequirementCatalog.ExportForSimulink(Path.Combine(folder,"Hover Requirements.pdqreq"),true,"p","P",mission.MissionID,"Hover",store.Load("p",mission.MissionID));
        Assert.Equal(2,export.Count);Assert.Equal(Path.Combine(folder,"Hover Requirements.xlsx"),export.WorkbookPath);
        var catalogIds=File.ReadAllLines(export.CatalogPath).Skip(4).Select(l=>l.Split('\t')[0]).OrderBy(x=>x).ToArray();
        using var zip=ZipFile.OpenRead(export.WorkbookPath!);
        XNamespace s="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var workbookIds=zip.Entries.Where(e=>e.FullName.StartsWith("xl/worksheets/")).SelectMany(e=>{using var x=e.Open();
            return XDocument.Load(x).Descendants(s+"c").Where(c=>((string)c.Attribute("r")!).StartsWith("A")).Select(c=>c.Value).ToArray();})
            .Where(v=>v is not ("Project" or "Mission" or "ID")).OrderBy(x=>x).ToArray();
        Assert.Equal(new[]{missionReq,systemReq}.OrderBy(x=>x),catalogIds);
        Assert.Equal(catalogIds,workbookIds);   // not "SR-12": Excel links search for the stored ID
        var catalogOnly=RmiRequirementCatalog.ExportForSimulink(Path.Combine(folder,"only.pdqreq"),false,"p","P",mission.MissionID,"Hover",store.Load("p",mission.MissionID));
        Assert.Null(catalogOnly.WorkbookPath);Assert.False(File.Exists(Path.Combine(folder,"only.xlsx")));
    }

    // ---- Traceability matrix ----
    [Fact]
    public void MatrixSeparatesTracedUntracedOrphanAndForeignLinks() {
        var (store,mission,missionReq,systemReq)=Seed();
        var report=RmiLinkReport.Read(LinksFile(folder,
            $"quad:1\tquad/Thrust\tConstant\trmipdqlinktype\th.pdqreq\t@{systemReq}\tT/W",
            $"quad:1\tquad/Thrust\tConstant\tlinktype_rmi_excel\th.xlsx\t?{systemReq}\tT/W",
            $"quad:2\tquad/Mixer\tSubSystem\tlinktype_rmi_excel\th.xlsx\t?{systemReq}\tT/W",
            $"quad:2\tquad/Mixer\tSubSystem\tlinktype_rmi_word\th.docx\t?{systemReq}\tT/W",
            "quad:3\tquad/Old\tSubSystem\trmipdqlinktype\th.pdqreq\t@deleted-id\tGone",
            "quad:4\tquad/Doc\tSubSystem\tlinktype_rmi_word\tspec.docx\t@bm\tWord"));
        var matrix=RmiTraceabilityMatrix.Build(store.Load("p",mission.MissionID),report);
        var system=matrix.Rows.Single(r=>r.RequirementId==systemReq);
        Assert.True(system.IsTraced);Assert.Single(system.PdqLinks);Assert.Equal(2,system.ExcelLinks.Count);Assert.Equal((1,2),(system.PdqCount,system.ExcelCount));
        Assert.Equal(1, system.WordCount);
        Assert.Equal(new[]{"quad/Thrust","quad/Mixer"},system.Objects);   // Thrust linked both ways, listed once
        var mission1=matrix.Rows.Single(r=>r.RequirementId==missionReq);
        Assert.False(mission1.IsTraced);Assert.Equal("Untraced",mission1.Status);Assert.Equal("Mission",mission1.KindText);
        Assert.Equal("quad:3",Assert.Single(matrix.Orphans).Sid);
        Assert.Equal("quad:4",Assert.Single(matrix.OtherLinks).Sid);
        Assert.Equal(1,matrix.TracedCount);
        Assert.StartsWith("1 of 2 requirements are linked from quad (MATLAB R2011a). 1 untraced, 1 link(s) to requirements not in this mission, 1 other link(s)",matrix.Summary);
    }

    [Fact]
    public void MatrixCsvQuotesAndNeutralisesFormulas() {
        var (store,mission,_,systemReq)=Seed();
        store.Save("p",mission.MissionID,RequirementKind.MissionRequirement,"=HYPERLINK(\"x\"), with comma");
        var report=RmiLinkReport.Read(LinksFile(folder,$"quad:1\tquad/Thrust\tConstant\trmipdqlinktype\th.pdqreq\t@{systemReq}\tT/W","quad:3\tquad/Old\tSubSystem\trmipdqlinktype\th.pdqreq\t@gone\tGone"));
        var path=Path.Combine(folder,"m.csv");
        RmiTraceabilityMatrix.Build(store.Load("p",mission.MissionID),report).SaveCsv(path);
        var lines=File.ReadAllLines(path);
        Assert.Equal("Status,Kind,RequirementID,Title,PdqLinks,ExcelLinks,Objects,WordLinks",lines[0]);
        Assert.Contains(lines,l=>l.StartsWith("Untraced,Mission,")&&l.Contains("\"'=HYPERLINK(\"\"x\"\"), with comma\""));
        Assert.Contains($"Traced,System,\"{systemReq}\",\"T/W >= 1.5\",1,0,\"quad/Thrust\",0",lines);
        Assert.Contains("Orphan link,\"Pdq\",\"gone\",\"Gone\",1,0,\"quad/Old\",0",lines);
    }

    // ---- Collecting links through MATLAB ----
    private sealed class FakeMatlab(Func<string,string?> run) : IMatlabSession
    {
        public string? Error; public string? LastCommand;
        public bool IsAttachedToExistingInstance=>false;
        public void Dispose() { }
        public string Execute(string command) { LastCommand=command; Error=run(command); return Error??""; }
        public string GetCharArray(string name)=>name==MatlabStageService.ErrorSentinel?Error??"":throw new InvalidOperationException(name);
    }

    private string Tools() { var tools=Path.Combine(folder,"tools","rmi");Directory.CreateDirectory(tools);File.WriteAllText(Path.Combine(tools,"pdq_collect_links.m"),"");return tools; }

    [Fact]
    public void CollectorRunsGuardedCommandAndReadsTheFile() {
        var tools=Tools();var model=Path.Combine(folder,"O'Neil model.slx");File.WriteAllText(model,"");
        var output=Path.Combine(folder,"out","links.tsv");
        var source=LinksFile(folder,"quad:1\tquad/Thrust\tConstant\trmipdqlinktype\th.pdqreq\t@SR-7\tT/W");
        var matlab=new FakeMatlab(c=>{File.Copy(source,output);return null;});
        var report=RmiLinkCollector.Collect(matlab,tools,model,output);
        Assert.Equal("SR-7",Assert.Single(report.Links).RequirementId);
        Assert.Contains("pdq_collect_links(",matlab.LastCommand);Assert.Contains("O''Neil model.slx",matlab.LastCommand);
        Assert.StartsWith(MatlabStageService.ErrorSentinel+" = ''; try,",matlab.LastCommand);
    }

    [Fact]
    public void CollectorReportsMatlabErrorsAndMissingOutput() {
        var tools=Tools();var model=Path.Combine(folder,"m.slx");File.WriteAllText(model,"");
        var output=Path.Combine(folder,"links.tsv");
        File.WriteAllText(output,"stale");   // last run's file must not pass for this run's
        var error=Assert.Throws<MatlabStageException>(()=>RmiLinkCollector.Collect(new FakeMatlab(_=>"Undefined function 'rmi'"),tools,model,output));
        Assert.Contains("Requirements Toolbox",error.Message);
        Assert.False(File.Exists(output));
        Assert.Throws<MatlabStageException>(()=>RmiLinkCollector.Collect(new FakeMatlab(_=>null),tools,model,output));
        Assert.Throws<FileNotFoundException>(()=>RmiLinkCollector.Collect(new FakeMatlab(_=>null),tools,Path.Combine(folder,"missing.slx"),output));
        Assert.Throws<FileNotFoundException>(()=>RmiLinkCollector.Collect(new FakeMatlab(_=>null),Path.Combine(folder,"none"),model,output));
    }
}
