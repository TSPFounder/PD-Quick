using PDQStudio.Services;
namespace PDQStudio.Tests;
public sealed class ComponentImageCatalogTests
{
    [Theory]
    [InlineData("StructuralElement","LeadingEdge1",null,"LeadingEdge")]
    [InlineData("StructuralElement","Left Horizontal Stabilizer / TrailingEdge3",null,"TrailingEdge")]
    [InlineData("StructuralElement","Right Horizontal Stabilizer / Tip2",null,"Tip")]
    [InlineData("StructuralElement",null,"LeadingEdge2","LeadingEdge")]
    [InlineData("SE_Component","leading edge 1",null,"LeadingEdge")]
    [InlineData("Skin","Tip2",null,"Skin")]
    [InlineData("StructuralElement","Wing tip fitting",null,"StructuralElement")]
    [InlineData("StructuralElement","Tipper",null,"StructuralElement")]
    [InlineData("StructuralElement","Unrelated",null,"StructuralElement")]
    public void ResolvesTemplatesWithoutMisclassifyingOtherComponents(string type,string? name,string? cadName,string expected)
        => Assert.Equal(expected,ComponentImageCatalog.Resolve(type,name,cadName));
}
