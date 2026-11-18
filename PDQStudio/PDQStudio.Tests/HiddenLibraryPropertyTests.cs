using Microsoft.Data.Sqlite;
using PDQStudio.Services;

public sealed class HiddenLibraryPropertyTests
{
    public class Feature { public string Name { get; set; } = "base feature"; }
    public class NozzleFeature : Feature { public double Radius { get; set; } }
    public class BaseObject { public Feature CurrentFeature { get; set; } = new(); public int Counter { get; set; } }
    public class SpecializedObject : BaseObject
    {
        public new NozzleFeature CurrentFeature { get; set; } = new();
        public List<NozzleFeature> MyFeatures { get; set; } = new();
    }
    public class FurtherSpecializedObject : SpecializedObject { public string Description { get; set; } = ""; }

    [Fact]
    public void HiddenCurrentFeatureUsesTheMostDerivedPropertyAndRoundTripsItsNameAndReferences()
    {
        using var db = new SqliteConnection("Data Source=:memory:"); db.Open();
        using (var command = db.CreateCommand()) { command.CommandText = "CREATE TABLE Objects(Id TEXT PRIMARY KEY); INSERT INTO Objects VALUES('test')"; command.ExecuteNonQuery(); }
        var original = new FurtherSpecializedObject { CurrentFeature = new() { Name = "Nozzle wall contour", Radius = 2.5 }, Counter = 12, Description = "Nozzle" };
        original.MyFeatures.Add(original.CurrentFeature);
        var properties = ObjectPropertyColumns.Properties(original.GetType(), ["Id"]);
        Assert.Equal(typeof(SpecializedObject), Assert.Single(properties, p => p.Name == "CurrentFeature").DeclaringType);
        ObjectPropertyColumns.Ensure(db, "Objects", original.GetType(), "Id");
        using (var transaction = db.BeginTransaction()) { ObjectPropertyColumns.Save(db, transaction, "Objects", "Id", "test", original, "Id"); transaction.Commit(); }
        var restored = new FurtherSpecializedObject();
        ObjectPropertyColumns.Restore(db, "Objects", "Id", "test", restored, "Id");
        Assert.Equal("Nozzle wall contour", restored.CurrentFeature.Name);
        Assert.Equal(2.5, restored.CurrentFeature.Radius); Assert.Equal(12, restored.Counter);
        Assert.Same(restored.CurrentFeature, Assert.Single(restored.MyFeatures));
        Assert.Equal("base feature", ((BaseObject)restored).CurrentFeature.Name);
    }
}
