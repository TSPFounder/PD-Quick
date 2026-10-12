using PDQStudio.Services;
using SE_Library;
namespace PDQStudio.Tests;
public sealed class RmiTraceabilityTests : IDisposable
{
    private readonly string folder=Path.Combine(Path.GetTempPath(),"Rmi-"+Guid.NewGuid().ToString("N"));
    private string Db=>Path.Combine(folder,"app.db");
    public RmiTraceabilityTests()=>Directory.CreateDirectory(folder);
    public void Dispose() { if(Directory.Exists(folder)) Directory.Delete(folder,true); }

    [Fact]
    public void CatalogUsesStoredRequirementIdsAndEscapesTitles() {
        var mission=new Mission{MissionName="Hover\ttest"};new MissionsStore(Db).Create("p",mission);
        var store=new RequirementsStore(Db);
        var missionId=store.Save("p",mission.MissionID,RequirementKind.MissionRequirement,"Hover for 10 min");
        var systemId=store.Save("p",mission.MissionID,RequirementKind.SystemRequirement,"T/W >= 1.5\nat MTOW, C:\\ok");
        var path=Path.Combine(folder,"m.pdqreq");
        Assert.Equal(2,RmiRequirementCatalog.Write(path,"p","Project Ω",mission.MissionID,mission.MissionName,store.Load("p",mission.MissionID)));
        var lines=File.ReadAllLines(path);
        Assert.Equal("#pdq-requirements\t1",lines[0]);
        Assert.Equal("#mission\t"+mission.MissionID+"\tHover\\ttest",lines[2]);
        Assert.Equal("RequirementID\tKind\tTitle",lines[3]);
        Assert.Contains(missionId+"\tMissionRequirement\tHover for 10 min",lines);
        Assert.Contains(systemId+"\tSystemRequirement\tT/W >= 1.5\\nat MTOW, C:\\\\ok",lines);
        Assert.Equal(6,lines.Length);
        Assert.False(File.ReadAllBytes(path).Take(3).SequenceEqual(new byte[]{0xEF,0xBB,0xBF}));
    }

    [Fact]
    public void ExcelRowsCarryTheCatalogIdsEvenAfterTheNumberIsEdited() {
        var mission=new Mission{MissionName="Hover"};new MissionsStore(Db).Create("p",mission);
        var store=new RequirementsStore(Db);
        var systemId=store.Save("p",mission.MissionID,RequirementKind.SystemRequirement,"T/W >= 1.5");
        var model=store.Load("p",mission.MissionID).SystemRequirements.Single();
        model.RequirementNumber="SR-12";
        store.Save("p",mission.MissionID,RequirementKind.SystemRequirement,"T/W >= 1.5",systemId,model);
        var loaded=store.Load("p",mission.MissionID);
        Assert.Equal("SR-12",loaded.SystemRequirements.Single().RequirementNumber);
        var row=Assert.Single(RmiRequirementCatalog.DocumentRows(loaded));
        Assert.Equal(("System Requirements",systemId),(row.Kind,row.Id));
        var path=Path.Combine(folder,"m.pdqreq");
        RmiRequirementCatalog.Write(path,"p","P",mission.MissionID,"Hover",loaded);
        Assert.StartsWith(systemId+"\t",File.ReadAllLines(path)[4]);
    }

    [Fact]
    public void CatalogRequiresPdqreqExtension() =>
        Assert.Throws<ArgumentException>(()=>RmiRequirementCatalog.Write(Path.Combine(folder,"m.txt"),"p","P","m","M",
            new ProjectRequirements(Array.Empty<MissionRequirement>(),Array.Empty<SystemRequirement>())));

    [Theory]
    [InlineData("plain")]
    [InlineData("tab\tnew\nline\rcr back\\slash \\t literal")]
    public void EscapeRoundTrips(string value)=>Assert.Equal(value,RmiRequirementCatalog.Unescape(RmiRequirementCatalog.Escape(value)));

    [Fact]
    public void ReadsCollectedLinksAndFindsOrphans() {
        var path=Path.Combine(folder,"links.tsv");
        File.WriteAllText(path,
            "#pdq-rmi-links\t1\n#model\tquad\tC:\\\\models\\\\quad.mdl\n#release\t2011a\n"+
            "SID\tObjectPath\tObjectType\tLinkType\tDocument\tLocation\tDescription\n"+
            "quad:12\tquad/Thrust\tConstant\trmipdqlinktype\treq\\\\m.pdqreq\t@SR-7\tT/W\\t1.5\n"+
            "quad:13\tquad/Mixer\tSubSystem\trmipdqlinktype\treq\\\\m.pdqreq\t@GONE\tOld\n"+
            "quad:14\tquad/Battery\tSubSystem\tword\tspec.doc\t@bm1\tWord link\r\n"+
            "quad:12\tquad/Thrust\tConstant\tlinktype_rmi_excel\treq\\\\hover.xlsx\t?SR-7\tT/W\n"+
            "quad:15\tquad/ESC\tSubSystem\tother\treq\\\\hover.XLSX\t?GONE2\tOld\n"+
            "quad:16\tquad/Prop\tSubSystem\tlinktype_rmi_excel\treq\\\\hover.xlsx\t$A5\tBy cell\n");
        var report=RmiLinkReport.Read(path);
        Assert.Equal("quad",report.Model);Assert.Equal("C:\\models\\quad.mdl",report.ModelFile);Assert.Equal("2011a",report.Release);
        Assert.Equal(6,report.Links.Count);
        Assert.Equal("SR-7",report.Links[0].RequirementId);Assert.Equal("T/W\t1.5",report.Links[0].Description);
        Assert.Equal("req\\m.pdqreq",report.Links[0].Document);
        Assert.Equal(RmiRoute.Pdq,report.Links[0].Route);
        Assert.Null(report.Links[2].RequirementId);Assert.Null(report.Links[2].Route);
        Assert.Equal(RmiRoute.Excel,report.Links[3].Route);Assert.Equal("SR-7",report.Links[3].RequirementId);
        Assert.Equal(RmiRoute.Excel,report.Links[4].Route);
        Assert.Null(report.Links[5].RequirementId);
        Assert.Equal(new[]{"quad:13","quad:15"},report.Orphans(new[]{"SR-7"}).Select(l=>l.Sid));
        // Both routes on one block trace to the same requirement.
        Assert.Equal(new[]{RmiRoute.Pdq,RmiRoute.Excel},report.Links.Where(l=>l.Sid=="quad:12").Select(l=>l.Route!.Value));
    }

    [Fact]
    public void RejectsWrongHeaderOrFormat() {
        var path=Path.Combine(folder,"bad.tsv");
        File.WriteAllText(path,"#pdq-rmi-links\t1\nSID\tPath\n");
        Assert.Throws<InvalidDataException>(()=>RmiLinkReport.Read(path));
        File.WriteAllText(path,"SID\tObjectPath\tObjectType\tLinkType\tDocument\tLocation\tDescription\n");
        Assert.Throws<InvalidDataException>(()=>RmiLinkReport.Read(path));
    }

    [Theory]
    [InlineData("SR-7")]
    [InlineData("Hover 10 min/ä")]
    [InlineData("3f2504e0-4f89-11d3-9a0c-0305e82c3301")]
    public void UriRoundTrips(string id) {
        Assert.True(PdqUri.TryParseRequirement(PdqUri.ForRequirement(id),out var parsed));Assert.Equal(id,parsed);
    }

    [Theory]
    [InlineData(null)][InlineData("")][InlineData("pdq://requirement/")][InlineData("pdq://mission/x")][InlineData("pdq://requirement/a/b")]
    public void UriRejectsOtherShapes(string? uri)=>Assert.False(PdqUri.TryParseRequirement(uri,out _));

    [Fact]
    public void UriEncodingMatchesMatlabEscaper() =>
        // rmipdqlinktype.m percent-encodes UTF-8 bytes outside A-Z a-z 0-9 - . _ ~
        Assert.Equal("pdq://requirement/Hover%2010%20min%2F%C3%A4",PdqUri.ForRequirement("Hover 10 min/ä"));
}
