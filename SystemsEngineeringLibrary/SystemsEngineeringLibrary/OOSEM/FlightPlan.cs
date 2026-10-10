namespace SE_Library;

/// <summary>One ordered multirotor route per mission. Altitudes are metres above home, except home elevation.</summary>
public sealed class FlightPlan
{
    public string MissionID { get; set; } = "";
    public double HomeLat { get; set; }
    public double HomeLon { get; set; }
    public double HomeElevationM { get; set; }
    public double CruiseAltM { get; set; } = 30;
    public double SpeedMps { get; set; } = 5;
    public bool TerrainCheckEnabled { get; set; } = true;
    public string DemPath { get; set; } = "";
    public double MinClearanceM { get; set; } = 20;
    public double MaxCrossTrackErrorM { get; set; } = 5;
    public double MaxAltitudeErrorM { get; set; } = 5;
    public List<FlightPlanItem> Items { get; set; } = new();

    public void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(MissionID);
        ValidateCoordinate(HomeLat, HomeLon);
        foreach (var n in new[] { HomeElevationM, CruiseAltM, SpeedMps, MinClearanceM, MaxCrossTrackErrorM, MaxAltitudeErrorM })
            if (!double.IsFinite(n)) throw new ArgumentException("Flight plan values must be finite.");
        if (CruiseAltM <= 0 || SpeedMps <= 0 || MinClearanceM < 0 || MaxCrossTrackErrorM < 0 || MaxAltitudeErrorM < 0)
            throw new ArgumentException("Cruise altitude and speed must be positive; thresholds must be nonnegative.");
        if (Items.Count < 2 || Items[0].Command != 22 || Items[^1].Command is not (21 or 20))
            throw new ArgumentException("A route must start with Takeoff (22) and end with Land (21) or Return (20).");
        if (Math.Abs(Items[0].Lat - HomeLat) > 1e-7 || Math.Abs(Items[0].Lon - HomeLon) > 1e-7)
            throw new ArgumentException("Takeoff coordinates must match home (vertical takeoff).");
        if (Items[^1].Command == 20 && (Math.Abs(Items[^1].Lat - HomeLat) > 1e-7 || Math.Abs(Items[^1].Lon - HomeLon) > 1e-7 || Items[^1].AltM != 0))
            throw new ArgumentException("Return-home must use home coordinates and altitude zero; the simulator determines its return height.");
        for (var i = 0; i < Items.Count; i++)
        {
            var item = Items[i];
            if (item.Seq != i + 1) throw new ArgumentException("Waypoint sequence must be contiguous, starting at 1 (home is 0).");
            if (item.Command is not (16 or 20 or 21 or 22)) throw new ArgumentException("Supported commands: 16 waypoint, 20 return, 21 land, 22 takeoff.");
            if (i > 0 && item.Command == 22 || i < Items.Count - 1 && item.Command is 20 or 21)
                throw new ArgumentException("Takeoff and landing/return are only allowed at the route ends.");
            ValidateCoordinate(item.Lat, item.Lon);
            if (!double.IsFinite(item.AltM) || item.AltM < 0 || item.AltM == 0 && item.Command is not (20 or 21) ||
                !double.IsFinite(item.AcceptanceRadiusM) || item.AcceptanceRadiusM < 0)
                throw new ArgumentException("Flight altitudes must be positive (landing/return may use zero); radius must be nonnegative.");
        }
    }
    public static void ValidateCoordinate(double lat, double lon)
    {
        if (!double.IsFinite(lat) || !double.IsFinite(lon) || lat < -90 || lat > 90 || lon < -180 || lon > 180)
            throw new ArgumentException("Latitude must be -90..90; longitude must be -180..180.");
    }
}

public sealed class FlightPlanItem
{
    public int Seq { get; set; }
    public int Command { get; set; } = 16;
    public double Lat { get; set; }
    public double Lon { get; set; }
    public double AltM { get; set; } = 30;
    public double AcceptanceRadiusM { get; set; } = 3;
}
