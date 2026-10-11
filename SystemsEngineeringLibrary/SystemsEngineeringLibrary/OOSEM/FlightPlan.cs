namespace SE_Library;

/// <summary>One ordered vehicle route per mission. Altitudes are metres above home, except home elevation.</summary>
public enum FlightVehicleProfile { ArduCopter = 0, ArduPlaneQuadPlane = 1, ArduPlaneTailsitter = 2 }

public sealed class FlightPlan
{
    public FlightVehicleProfile VehicleProfile { get; set; } = FlightVehicleProfile.ArduCopter;
    public bool IsQuadPlane => VehicleProfile != FlightVehicleProfile.ArduCopter;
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
    public double ObserverHeightM { get; set; } = 2;
    public bool RequireLineOfSight { get; set; }
    public double HomeElevationToleranceM { get; set; } = 5;
    public List<FlightPlanItem> Items { get; set; } = new();

    public void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(MissionID);
        ValidateCoordinate(HomeLat, HomeLon);
        foreach (var n in new[] { HomeElevationM, CruiseAltM, SpeedMps, MinClearanceM, MaxCrossTrackErrorM, MaxAltitudeErrorM, ObserverHeightM, HomeElevationToleranceM })
            if (!double.IsFinite(n)) throw new ArgumentException("Flight plan values must be finite.");
        if (ObserverHeightM < 0 || HomeElevationToleranceM < 0 || CruiseAltM <= 0 || SpeedMps <= 0 || MinClearanceM < 0 || MaxCrossTrackErrorM < 0 || MaxAltitudeErrorM < 0)
            throw new ArgumentException("Cruise altitude and speed must be positive; thresholds must be nonnegative.");
        if (!Enum.IsDefined(VehicleProfile)) throw new ArgumentException("Unknown vehicle profile.");
        if (Items.Count < 2 || Items[0].Command != (IsQuadPlane ? 84 : 22) ||
            (IsQuadPlane ? Items[^1].Command != 85 : Items[^1].Command is not (21 or 20)))
            throw new ArgumentException(IsQuadPlane
                ? "QuadPlane routes must start with VTOL Takeoff (84) and end with VTOL Land (85). Use an explicit landing waypoint for automatic landing/disarm evidence."
                : "A route must start with Takeoff (22) and end with Land (21) or Return (20).");
        if (Math.Abs(Items[0].Lat - HomeLat) > 1e-7 || Math.Abs(Items[0].Lon - HomeLon) > 1e-7)
            throw new ArgumentException("Takeoff coordinates must match home (vertical takeoff).");
        if (Items[^1].Command == 20 && (Math.Abs(Items[^1].Lat - HomeLat) > 1e-7 || Math.Abs(Items[^1].Lon - HomeLon) > 1e-7 || Items[^1].AltM != 0))
            throw new ArgumentException("Return-home must use home coordinates and altitude zero; the simulator determines its return height.");
        for (var i = 0; i < Items.Count; i++)
        {
            var item = Items[i];
            if (item.Seq != i + 1) throw new ArgumentException("Waypoint sequence must be contiguous, starting at 1 (home is 0).");
            if (IsQuadPlane ? item.Command is not (16 or 84 or 85 or 3000) : item.Command is not (16 or 20 or 21 or 22))
                throw new ArgumentException("Command is not supported by the selected vehicle profile.");
            if (item.Command == 3000)
            {
                if (i == 0 || i == Items.Count - 1 || item.TransitionState is not (3 or 4) ||
                    item.Lat != 0 || item.Lon != 0 || item.AltM != 0 || item.AcceptanceRadiusM != 0)
                    throw new ArgumentException("Transition (3000) requires state 3 (multirotor) or 4 (fixed wing), with zero coordinates, altitude and radius, between navigation items.");
                continue;
            }
            if (item.TransitionState != 0) throw new ArgumentException("Transition state is only valid on command 3000.");
            if (item.Command is 84 or 85 && item.AcceptanceRadiusM != 0)
                throw new ArgumentException("VTOL takeoff/landing use zero acceptance radius; set the radius on navigation waypoints.");
            if (i > 0 && item.Command is 22 or 84 || i < Items.Count - 1 && item.Command is 20 or 21 or 85)
                throw new ArgumentException("Takeoff and landing/return are only allowed at the route ends.");
            ValidateCoordinate(item.Lat, item.Lon);
            if (!double.IsFinite(item.AltM) || item.AltM < 0 || item.AltM == 0 && item.Command is not (20 or 21 or 85) ||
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
    public int TransitionState { get; set; }
    public int Seq { get; set; }
    public int Command { get; set; } = 16;
    public double Lat { get; set; }
    public double Lon { get; set; }
    public double AltM { get; set; } = 30;
    public double AcceptanceRadiusM { get; set; } = 3;
}
