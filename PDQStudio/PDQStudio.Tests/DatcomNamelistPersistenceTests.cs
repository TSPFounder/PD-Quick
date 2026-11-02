using CAD;
using DATCOM;
using PDQStudio.Services;

public class DatcomNamelistPersistenceTests
{
    [Fact]
    public void ConcreteNamelistsAndValuesSurviveCloneAndDatabaseReopen()
    {
        var path=Path.Combine(Path.GetTempPath(),"pdq-namelist-"+Guid.NewGuid()+".db");
        try
        {
            var model=new DATCOM_Model {ID=Guid.NewGuid().ToString(),Name="Test"};
            var flight=new DATCOM_FLTCON();flight.NumMachNumber.Value!.Set(2);flight.MachNumbers.Add(CAD_Parameter.CreateDoubleParameter("MACH",0.7));flight.MachNumbers.Add(CAD_Parameter.CreateDoubleParameter("MACH",1.25));
            var body=new DATCOM_BODY();body.NumberStations.Value!.Set(4);body.ConicalNose.Value!.Set(true);body.NoseLength.Value!.Set(12.5);
            model.Namelists.Add(flight);model.Namelists.Add(body);
            var store=new DatcomModelsStore(path);store.Save("a",model);
            var reloaded=Assert.Single(new DatcomModelsStore(path).Load("a"));
            Assert.Equal(2,reloaded.Namelists.Count);
            var f=Assert.IsType<DATCOM_FLTCON>(reloaded.Namelists[0]);var b=Assert.IsType<DATCOM_BODY>(reloaded.Namelists[1]);
            Assert.Equal(2,f.NumMachNumber.Value!.AsInt32());Assert.Equal(new[]{0.7,1.25},f.MachNumbers.Select(x=>x.Value!.AsDouble()!.Value));
            Assert.Equal(4,b.NumberStations.Value!.AsInt32());Assert.True(b.ConicalNose.Value!.AsBoolean());Assert.Equal(12.5,b.NoseLength.Value!.AsDouble()); Assert.Same(b.NoseLength,b.NoseLength.Value.Parameter);
            var copy=DatcomModelSerialization.Clone(reloaded);((DATCOM_BODY)copy.Namelists[1]).NoseLength.Value!.Set(8.0);
            Assert.Equal(12.5,((DATCOM_BODY)reloaded.Namelists[1]).NoseLength.Value!.AsDouble());
        }
        finally {if(File.Exists(path))File.Delete(path);}
    }
    [Fact]
    public void ReadsModelsWrittenByThePreviousStore()
    {
        var old=new DATCOM_Model {ID="legacy",Name="Old model",HasWing=true};
        var json=ObjectPropertyColumns.SerializeObject(old);
        var loaded=DatcomModelSerialization.Deserialize(json);
        Assert.Equal("legacy",loaded.ID);Assert.True(loaded.HasWing);Assert.Empty(loaded.Namelists);
    }
    [Fact]
    public void RestoresCurrentNamelistAsTheSameCollectionItem()
    {
        var model=new DATCOM_Model {ID="x",Name="x"};model.AssignNamelists();
        var copy=DatcomModelSerialization.Clone(model);
        Assert.Same(Assert.Single(copy.Namelists),copy.CurrentNamelist);
    }
    [Fact]
    public void EveryAvailableNamelistTypeRoundTrips()
    {
        foreach(var type in DatcomModelSerialization.NamelistTypes)
        {
            var model=new DATCOM_Model {ID="x",Name="test"};
            model.Namelists.Add((DATCOM_Namelist)Activator.CreateInstance(type)!);
            var result=DatcomModelSerialization.Clone(model);
            Assert.Equal(type,Assert.Single(result.Namelists).GetType());
        }
    }
    [Fact]
    public void RejectsUnknownNamelistType()
    {
        var model=new DATCOM_Model {ID="x",Name="x"};
        var document=Newtonsoft.Json.Linq.JObject.Parse(DatcomModelSerialization.Serialize(model)); document["Namelists"] = new Newtonsoft.Json.Linq.JArray(new Newtonsoft.Json.Linq.JObject { ["Type"]="UnsafeType", ["Data"]="{}" }); var json=document.ToString();
        Assert.Throws<InvalidDataException>(()=>DatcomModelSerialization.Deserialize(json));
    }
}
