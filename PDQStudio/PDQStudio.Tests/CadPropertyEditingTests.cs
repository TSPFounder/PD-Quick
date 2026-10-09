using CAD;
using PDQStudio.Services;
namespace PDQStudio.Tests;
public sealed class CadPropertyEditingTests
{
    [Theory]
    [InlineData(typeof(SE_Library.Controller), "ProportionalGain")]
    [InlineData(typeof(SE_Library.Plant), "TimeConstantSeconds")]
    public void ControlPopupsOnlyExposeClassSpecificProperties(Type type, string expected)
    {
        var properties = CadPropertyEditing.SystemListItemProperties(type);
        Assert.NotEmpty(properties);
        Assert.All(properties, property => Assert.Equal(type, property.DeclaringType));
        Assert.Contains(properties, property => property.Name == expected);
        Assert.DoesNotContain(properties, property => property.Name == "Name" || property.Name == "Subsystems");
        Assert.Equal(CadPropertyEditing.Properties(type).Count(p => p.DeclaringType == type), properties.Length);
    }

    [Fact]
    public void OtherSystemListItemEditorsKeepInheritedProperties()
    {
        Assert.Equal(CadPropertyEditing.Properties(typeof(SE_Library.SE_Test)),
            CadPropertyEditing.SystemListItemProperties(typeof(SE_Library.SE_Test)));
    }
    [Fact]
    public void NestedEditsSurviveSaveAndDoNotMutateOriginal()
    {
        var original=new CAD_Part { Name="Part" };
        var copy=(CAD_Part)ObjectPropertyColumns.DeserializeObject(ObjectPropertyColumns.SerializeObject(original),typeof(CAD_Part));
        copy.MyMassProperties.Mass=(double)CadPropertyEditing.Parse("12.5",typeof(double))!;
        copy.MyModels.Add((CAD_Model)CadPropertyEditing.Create(typeof(CAD_Model)));
        copy.MyModels[0].Name="Design";
        var reopened=(CAD_Part)ObjectPropertyColumns.DeserializeObject(ObjectPropertyColumns.SerializeObject(copy),typeof(CAD_Part));
        Assert.Equal(0,original.MyMassProperties.Mass); Assert.Empty(original.MyModels);
        Assert.Equal(12.5,reopened.MyMassProperties.Mass); Assert.Equal("Design",Assert.Single(reopened.MyModels).Name);
        Assert.Same(reopened,reopened.MyMassProperties.MyCAD_Part);
    }
    [Fact]
    public void ConvertsValuesAndRejectsInvalidInput()
    {
        Assert.Equal(true,CadPropertyEditing.Parse("True",typeof(bool)));
        Assert.Equal(CAD_Model.CAD_ModelTypeEnum.Drawing,CadPropertyEditing.Parse("Drawing",typeof(CAD_Model.CAD_ModelTypeEnum)));
        Assert.Null(CadPropertyEditing.Parse("",typeof(double?)));
        Assert.Throws<FormatException>(()=>CadPropertyEditing.Parse("oops",typeof(double)));
        Assert.Throws<ArgumentException>(()=>CadPropertyEditing.Parse("9999",typeof(CAD_Model.CAD_ModelTypeEnum)));
        Assert.IsType<CAD_Station>(CadPropertyEditing.Create(typeof(CAD_Station)));
        Assert.IsType<Mathematics.Matrix>(CadPropertyEditing.Create(typeof(Mathematics.Matrix)));
    }
}
