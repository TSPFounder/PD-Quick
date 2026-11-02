using DATCOM;
using PDQStudio.Services;

public class DatcomAnalysisCatalogTests
{
    [Fact]
    public void BothEntryPointsShareModelsAndProjectsAreIsolated()
    {
        var path=Path.Combine(Path.GetTempPath(),"pdq-datcom-analysis-"+Guid.NewGuid()+".db");
        try
        {
            var store=new DatcomModelsStore(path);var catalog=new DatcomAnalysisCatalog(store);
            var original=new DATCOM_Model {ID=Guid.NewGuid().ToString(),Name="Existing",Description="From Apps"};store.Save("a",original);
            var existing=Assert.Single(catalog.Load("a"));Assert.Equal(original.ID,existing.Id);Assert.Equal("a",existing.ProjectId);Assert.Equal(AnalysisModelType.Datcom,existing.ModelType);
            var created=catalog.Create("a","New analysis","Description");Assert.Contains(store.Load("a"),m=>m.ID==created.ID);
            created.Name="Renamed";created.Namelists.Add(new DATCOM_FLTCON());catalog.Save("a",created);
            Assert.Contains(catalog.Load("a"),m=>m.Name=="Renamed");Assert.Single(catalog.Find("a",created.ID)!.Namelists);
            Assert.Empty(catalog.Load("b"));Assert.Null(catalog.Find("b",created.ID));
            Assert.Throws<InvalidOperationException>(()=>catalog.Remove("b",created.ID));
            catalog.Remove("a",created.ID);Assert.DoesNotContain(store.Load("a"),m=>m.ID==created.ID);
        }
        finally {if(File.Exists(path))File.Delete(path);}
    }
}
