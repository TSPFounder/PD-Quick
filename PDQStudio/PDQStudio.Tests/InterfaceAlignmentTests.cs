using PDQStudio.Services;

public class InterfaceAlignmentTests
{
    private static InterfaceFrame Frame(double x=0) => new(new(x,0,0),new(1,0,0),new(0,1,0),new(0,0,1));

    [Fact]
    public void ReportsOriginAndAttachmentPointGaps()
    {
        var result=InterfaceAlignment.Compare(Frame(),Frame(.2),[new("Bolt 1",new(0,0,0),new(0,.5,0))],.25,1);
        Assert.True(result.OriginsPass);
        Assert.False(result.AttachmentPoints[0].Passes);
        Assert.False(result.Passes);
        Assert.Equal(.5,result.AttachmentPoints[0].GapMillimetres,8);
    }

    [Fact]
    public void MeasuresRotationAndRejectsInvalidFrames()
    {
        var rotated=new InterfaceFrame(new(0,0,0),new(0,1,0),new(-1,0,0),new(0,0,1));
        var result=InterfaceAlignment.Compare(Frame(),rotated,[],1,5);
        Assert.Equal(90,result.RotationDegrees,8);
        Assert.False(result.RotationPass);
        Assert.Throws<ArgumentException>(()=>InterfaceAlignment.Compare(Frame(),Frame() with { Z=new(0,0,-1) },[],1,5));
    }

    [Fact]
    public void CadInterfaceRoundTripsAndProvidesVerificationInputs()
    {
        Mathematics.CoordinateSystem Frame() => new() {
            OriginLocation=new Mathematics.Point(0,0,0),
            Vectors=[Mathematics.Vector.FromCartesian(1,0,0),Mathematics.Vector.FromCartesian(0,1,0),Mathematics.Vector.FromCartesian(0,0,1)] };
        var item=new CAD.CAD_Interface { Name="Example",BaseDesignId="fuselage",MatingDesignId="tail",BaseStationId="aft",MatingStationId="forward",
            BaseInterfaceFrame=Frame(),MatingInterfaceFrame=Frame(),PositionToleranceMillimetres=.2,AngleToleranceDegrees=1,
            AttachmentPairs=[new CAD.CAD_InterfaceAttachment { Name="Bolt 1",BasePoint=new Mathematics.Point(1,2,3),MatingPoint=new Mathematics.Point(1,2,3) }] };
        var restored=CAD.CAD_Interface.FromJson(item.ToJson())!;
        Assert.Equal("tail",restored.MatingDesignId);
        Assert.Equal("forward",restored.MatingStationId);
        Assert.True(InterfaceAlignment.Compare(restored).Passes);
        restored.AttachmentPairs.Clear();
        Assert.False(InterfaceAlignment.Compare(restored).Passes);
    }
}
