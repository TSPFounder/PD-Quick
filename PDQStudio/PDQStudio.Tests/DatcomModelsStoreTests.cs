using DATCOM;
using PDQStudio.Services;

public class DatcomModelsStoreTests
{
    [Fact]
    public void CreateEditAndRemoveAreScopedToProject()
    {
        var path=Path.Combine(Path.GetTempPath(),"pdq-datcom-"+Guid.NewGuid()+".db");
        try
        {
            var store=new DatcomModelsStore(path);
            var model=new DATCOM_Model {ID=Guid.NewGuid().ToString(),Name="Wing",Description="First",HasWing=true,Units=DATCOM_Model.UnitOptionsEnum.MeterNewtonSec};
            store.Save("project-a",model);
            Assert.Empty(store.Load("project-b"));
            var loaded=Assert.Single(store.Load("project-a"));
            Assert.True(loaded.HasWing);Assert.Equal(DATCOM_Model.UnitOptionsEnum.MeterNewtonSec,loaded.Units);
            loaded.Description="Updated";store.Save("project-a",loaded);
            Assert.Equal("Updated",Assert.Single(store.Load("project-a")).Description);
            Assert.Throws<InvalidOperationException>(()=>store.Save("project-b",loaded));
            Assert.Throws<InvalidOperationException>(()=>store.Remove("project-b",loaded.ID));
            store.Remove("project-a",loaded.ID);Assert.Empty(store.Load("project-a"));
        }
        finally { if(File.Exists(path))File.Delete(path); }
    }
}
