using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.Tests;

public sealed class SystemWbsLevelTests
{
    [Fact]
    public void NumbersRemainAvailableWithNoAssignedSystems()
    {
        var options = SystemWbsLevel.Options(new[] { new SE_System() });
        Assert.Equal("All", options[0]); Assert.Equal("None", options[1]);
        Assert.Contains("1", options); Assert.Contains("3", options); Assert.Contains("10", options);
        Assert.Contains("12", SystemWbsLevel.Options([], "12"));
    }

    [Theory]
    [InlineData("MIL-STD-881C Appendix H, WBS 1.1.1.4; printed page 155.", 4)]
    [InlineData("WBS 1.0", 1)]
    [InlineData("WBS L.3.1; Appendix L", 2)]
    [InlineData("A vehicle with 3 subsystems", 0)]
    [InlineData("No assigned WBS", 0)]
    public void RecognizesExplicitLegacyCatalogCodesOnly(string description, int expected)
    {
        Assert.Equal(expected, SystemWbsLevel.GetLevel(new SE_System { Description = description }));
    }

    [Fact]
    public void SavedLevelTakesPriorityOverLegacyDescription()
    {
        Assert.Equal(3, SystemWbsLevel.GetLevel(new SE_System { WBS_Level = 3, Description = "WBS 1.1.1.4;" }));
    }
}