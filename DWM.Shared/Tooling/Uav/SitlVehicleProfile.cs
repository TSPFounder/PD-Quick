using SE_Library;

namespace DWM.Shared.Tooling.Uav;

/// <summary>ArduPilot's built-in SITL frames. No arbitrary hosts or process arguments.</summary>
public sealed record SitlVehicleProfile(string Name, string Model, int ArmMode, int AutoMode, bool IsQuadPlane)
{
    public static SitlVehicleProfile For(FlightVehicleProfile profile) => profile switch
    {
        FlightVehicleProfile.ArduCopter => new("ArduCopter", "+", 4, 3, false),
        FlightVehicleProfile.ArduPlaneQuadPlane => new("ArduPlane / QuadPlane", "quadplane", 19, 10, true),
        FlightVehicleProfile.ArduPlaneTailsitter => new("ArduPlane / Tailsitter", "quadplane-copter_tailsitter", 19, 10, true),
        _ => throw new ArgumentException("Unknown vehicle profile.")
    };
}
