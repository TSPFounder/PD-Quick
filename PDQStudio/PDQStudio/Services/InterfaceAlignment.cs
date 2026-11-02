namespace PDQStudio.Services;

/// <summary>A point or direction expressed in a common Cartesian frame, in millimetres for points.</summary>
public readonly record struct InterfaceVector(double X, double Y, double Z)
{
    public static InterfaceVector operator -(InterfaceVector a, InterfaceVector b) => new(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
    public double Length => Math.Sqrt(X*X+Y*Y+Z*Z);
    public double Dot(InterfaceVector other) => X*other.X+Y*other.Y+Z*other.Z;
    public InterfaceVector Cross(InterfaceVector b) => new(Y*b.Z-Z*b.Y,Z*b.X-X*b.Z,X*b.Y-Y*b.X);
    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);
}

public sealed record InterfaceFrame(InterfaceVector Origin,InterfaceVector X,InterfaceVector Y,InterfaceVector Z)
{
    public void Validate()
    {
        if(!Origin.IsFinite || !X.IsFinite || !Y.IsFinite || !Z.IsFinite)
            throw new ArgumentException("Interface coordinates and axes must be finite.");
        const double tolerance=1e-6;
        if(Math.Abs(X.Length-1)>tolerance || Math.Abs(Y.Length-1)>tolerance || Math.Abs(Z.Length-1)>tolerance ||
           Math.Abs(X.Dot(Y))>tolerance || Math.Abs(X.Dot(Z))>tolerance || Math.Abs(Y.Dot(Z))>tolerance ||
           (X.Cross(Y)-Z).Length>tolerance)
            throw new ArgumentException("Interface axes must be unit length, orthogonal and right-handed.");
    }
}

public sealed record InterfacePointPair(string Name,InterfaceVector First,InterfaceVector Second);
public sealed record InterfacePointResult(string Name,double GapMillimetres,bool Passes);
public sealed record InterfaceAlignmentResult(double OriginGapMillimetres,double RotationDegrees,bool OriginsPass,bool RotationPass,
    IReadOnlyList<InterfacePointResult> AttachmentPoints)
{
    public bool Passes => OriginsPass && RotationPass && AttachmentPoints.Count > 0 && AttachmentPoints.All(p=>p.Passes);
}

/// <summary>Checks supplied measured geometry; it does not determine structural adequacy or clearances.</summary>
public static class InterfaceAlignment
{
    /// <summary>Checks the explicitly recorded interface frames and paired attachment points.</summary>
    public static InterfaceAlignmentResult Compare(CAD.CAD_Interface item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if(item.BaseInterfaceFrame is null || item.MatingInterfaceFrame is null)
            throw new ArgumentException("Define both interface frames in a common coordinate system.");
        if(item.PositionToleranceMillimetres is not double position || item.AngleToleranceDegrees is not double angle)
            throw new ArgumentException("Enter the position and angle tolerances for this interface.");
        var points=(item.AttachmentPairs ?? []).Select(pair=>new InterfacePointPair(pair.Name ?? "",Point(pair.BasePoint),Point(pair.MatingPoint))).ToList();
        return Compare(Frame(item.BaseInterfaceFrame),Frame(item.MatingInterfaceFrame),points,position,angle);
    }

    private static InterfaceFrame Frame(Mathematics.CoordinateSystem frame)
    {
        if(frame.MyType!=Mathematics.CoordinateSystem.CoordinateSystemTypeEnum.Cartesian || frame.Vectors is null || frame.Vectors.Count!=3)
            throw new ArgumentException("Each interface frame needs three Cartesian unit axes.");
        InterfaceVector Axis(Mathematics.Vector vector) { var (x,y,z)=vector.ToCartesianComponents(); return new(x,y,z); }
        return new(Point(frame.OriginLocation),Axis(frame.Vectors[0]),Axis(frame.Vectors[1]),Axis(frame.Vectors[2]));
    }

    private static InterfaceVector Point(Mathematics.Point? point)
    {
        if(point is null || point.MyType!=Mathematics.Point.PointTypeEnum.Cartesian)
            throw new ArgumentException("Interface points must be supplied as Cartesian coordinates in millimetres.");
        return new(point.X_Value,point.Y_Value,point.Z_Value_Cartesian);
    }

    public static InterfaceAlignmentResult Compare(InterfaceFrame first,InterfaceFrame second,
        IReadOnlyList<InterfacePointPair> points,double positionToleranceMillimetres,double angleToleranceDegrees)
    {
        ArgumentNullException.ThrowIfNull(first); ArgumentNullException.ThrowIfNull(second); ArgumentNullException.ThrowIfNull(points);
        first.Validate(); second.Validate();
        if(!double.IsFinite(positionToleranceMillimetres) || positionToleranceMillimetres<0 ||
           !double.IsFinite(angleToleranceDegrees) || angleToleranceDegrees<0 || angleToleranceDegrees>180)
            throw new ArgumentException("Enter non-negative position and angle tolerances (angle at most 180 degrees).");
        var gap=(first.Origin-second.Origin).Length;
        var cosine=Math.Clamp((first.X.Dot(second.X)+first.Y.Dot(second.Y)+first.Z.Dot(second.Z)-1)/2,-1,1);
        var angle=Math.Acos(cosine)*180/Math.PI;
        var results=new List<InterfacePointResult>();
        foreach(var point in points)
        {
            if(string.IsNullOrWhiteSpace(point.Name) || !point.First.IsFinite || !point.Second.IsFinite)
                throw new ArgumentException("Every attachment point pair needs a name and finite coordinates.");
            var distance=(point.First-point.Second).Length;
            results.Add(new(point.Name,distance,distance<=positionToleranceMillimetres));
        }
        return new(gap,angle,gap<=positionToleranceMillimetres,angle<=angleToleranceDegrees,results);
    }
}
