using System.Globalization;
using System.Text;
using SE_Library;
namespace DWM.Shared.Tooling.Uav;
/// <summary>QGC WPL 110 subset with an explicit profile-appropriate cruise-speed command.</summary>
public static class WaypointsFile
{
    public static IReadOnlyList<FlightPlanItem> MissionItems(FlightPlan plan, bool includeSpeed = true)
    {
        plan.Validate(); var result = new List<FlightPlanItem>();
        foreach (var item in plan.Items)
        {
            result.Add(new() { Seq=result.Count+1, Command=item.Command, Lat=item.Lat, Lon=item.Lon, AltM=item.AltM,
                AcceptanceRadiusM=item.AcceptanceRadiusM, TransitionState=item.TransitionState });
            if (result.Count==1 && includeSpeed) result.Add(new() {Seq=2,Command=178,Lat=0,Lon=0,AltM=0,AcceptanceRadiusM=0});
        }
        return result;
    }
    public sealed record ParameterSetting(string Name, double Value, string LegacyName, double LegacyScale = 1);
    public static IReadOnlyList<ParameterSetting> RequiredParameters(FlightPlan plan)
    {
        var radius = Math.Max(.05, plan.Items.Where(i => i.Command == 16).Select(i => i.AcceptanceRadiusM).DefaultIfEmpty(3).Min());
        if (plan.IsQuadPlane) return [new("WP_RADIUS", radius, "WP_RADIUS"), new("Q_ENABLE", 1, "Q_ENABLE"),
            new("Q_TAILSIT_ENABLE", plan.VehicleProfile == FlightVehicleProfile.ArduPlaneTailsitter ? 2 : 0, "Q_TAILSIT_ENABLE"),
            new("AIRSPEED_CRUISE", plan.SpeedMps, "TRIM_ARSPD_CM", 100)];
        var settings = new List<ParameterSetting> { new("WP_RADIUS_M", radius, "WPNAV_RADIUS", 100) };
        if (plan.Items[^1].Command == 20) settings.AddRange([new("RTL_ALT_M", plan.CruiseAltM, "RTL_ALT", 100),
            new("RTL_ALT_FINAL_M", 0, "RTL_ALT_FINAL", 100), new("RTL_CLIMB_MIN_M", 0, "RTL_CLIMB_MIN", 100), new("RTL_ALT_TYPE", 0, "RTL_ALT_TYPE")]);
        return settings;
    }
    public static void Write(FlightPlan plan, string path, bool includeSpeed = true)
    {
        var text=new StringBuilder("QGC WPL 110\n");
        text.AppendLine(FormattableString.Invariant($"0\t1\t0\t16\t0\t0\t0\t0\t{plan.HomeLat:F7}\t{plan.HomeLon:F7}\t{plan.HomeElevationM:F3}\t1"));
        foreach(var i in MissionItems(plan,includeSpeed))
        {
            var action=i.Command is 178 or 3000;
            var p1=i.Command==178 ? plan.IsQuadPlane?0:1 : i.TransitionState;
            var p2=i.Command==178 ? plan.SpeedMps : i.Command==16?i.AcceptanceRadiusM:0;
            var p3=i.Command==178?-1:0;
            text.AppendLine(FormattableString.Invariant($"{i.Seq}\t0\t{(action?2:3)}\t{i.Command}\t{p1}\t{p2:F3}\t{p3}\t0\t{i.Lat:F7}\t{i.Lon:F7}\t{i.AltM:F3}\t1"));
        }
        File.WriteAllText(path,text.ToString(),new UTF8Encoding(false));
        if(includeSpeed) File.WriteAllText(path+".parameters.json",System.Text.Json.JsonSerializer.Serialize(new {
            Parameters=RequiredParameters(plan), VehicleProfile=plan.VehicleProfile.ToString(), CruiseSpeedMps=plan.SpeedMps, SpeedType=plan.IsQuadPlane?"Airspeed":"Groundspeed",
            WaypointRadiusM=Math.Max(.05,plan.Items.Where(i=>i.Command==16).Select(i=>i.AcceptanceRadiusM).DefaultIfEmpty(3).Min()),
            ReturnAltitudeM=plan.Items[^1].Command==20?(double?)plan.CruiseAltM:null,
            Note="Review these settings and the vehicle parameter file in Mission Planner before real flight. This manifest does not configure a real aircraft."
        },new System.Text.Json.JsonSerializerOptions {WriteIndented=true}));
    }
    public static FlightPlan Read(string path,string? missionId=null)
    {
        var lines=File.ReadAllLines(path).Where(l=>!string.IsNullOrWhiteSpace(l)).ToArray();
        if(lines.Length<4 || lines[0].Trim()!="QGC WPL 110") throw new InvalidDataException("Expected QGC WPL 110 with home and a route.");
        var plan=new FlightPlan{MissionID=missionId??Guid.NewGuid().ToString()}; int? speedType=null;
        for(var row=1;row<lines.Length;row++)
        {
            var c=lines[row].Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            if(c.Length!=12)throw new InvalidDataException($"Row {row}: expected 12 fields.");
            double N(int n)=>double.Parse(c[n],CultureInfo.InvariantCulture);
            int I(int n)=>int.Parse(c[n],CultureInfo.InvariantCulture);
            if(I(0)!=row-1 || I(11)!=1)throw new InvalidDataException("Only contiguous auto-continue missions are supported.");
            if(row==1) {if(I(2)!=0 || I(3)!=16)throw new InvalidDataException("Home must use frame 0, command 16.");plan.HomeLat=N(8);plan.HomeLon=N(9);plan.HomeElevationM=N(10);continue;}
            int command=I(3);
            if(command==178)
            {
                if(speedType!=null || plan.Items.Count!=1 || I(2) is not (0 or 2 or 3) || N(4) is not (0 or 1) || !double.IsFinite(N(5)) || N(5)<=0 || N(6)!=-1 || N(7)!=0 || N(8)!=0 || N(9)!=0 || N(10)!=0)
                    throw new InvalidDataException("Only one cruise-speed command immediately after takeoff is supported, with unchanged throttle (-1).");
                speedType=(int)N(4);plan.SpeedMps=N(5);continue;
            }
            if((command is 20 or 3000?I(2) is not (0 or 2 or 3):I(2)!=3) || (command!=3000 && N(4)!=0) || N(6)!=0 || N(7)!=0)
                throw new InvalidDataException("Only relative-home altitude with zero hold/pass/yaw parameters is supported.");
            if(command==3000 && N(4) is not (3 or 4)) throw new InvalidDataException("VTOL transition state must be 3 or 4.");
            double lat=N(8),lon=N(9);
            if(lat==0 && lon==0)
            {
                if(command is 22 or 20 or 84) {lat=plan.HomeLat;lon=plan.HomeLon;}
                else if(command is 21 or 85 && plan.Items.Count>0) {lat=plan.Items.Last(i=>i.Command!=3000).Lat;lon=plan.Items.Last(i=>i.Command!=3000).Lon;}
            }
            if(command==20){lat=plan.HomeLat;lon=plan.HomeLon;}
            plan.Items.Add(new(){Seq=plan.Items.Count+1,Command=command,TransitionState=command==3000?(int)N(4):0,Lat=lat,Lon=lon,AltM=command==20?0:N(10),AcceptanceRadiusM=command==16||command==3000?N(5):0});
        }
        if(plan.Items.Any(i=>i.Command is 84 or 85 or 3000))plan.VehicleProfile=FlightVehicleProfile.ArduPlaneQuadPlane;
        if(speedType is not null && speedType!=(plan.IsQuadPlane?0:1))throw new InvalidDataException("Speed type does not match the vehicle profile.");
        plan.CruiseAltM=plan.Items.FirstOrDefault()?.AltM??30;plan.Validate();return plan;
    }
}
