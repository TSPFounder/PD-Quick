using System.Globalization;
using System.Text;
using SE_Library;

namespace DWM.Shared.Tooling.Uav;

/// <summary>Strict QGC WPL 110 subset: home in frame 0, route in GLOBAL_RELATIVE_ALT (3).</summary>
public static class WaypointsFile
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    public static void Write(FlightPlan plan, string path)
    {
        plan.Validate();
        var text = new StringBuilder("QGC WPL 110\n");
        text.AppendLine(FormattableString.Invariant($"0\t1\t0\t16\t0\t0\t0\t0\t{plan.HomeLat:F7}\t{plan.HomeLon:F7}\t{plan.HomeElevationM:F3}\t1"));
        foreach (var item in plan.Items)
            text.AppendLine(FormattableString.Invariant($"{item.Seq}\t0\t3\t{item.Command}\t0\t{item.AcceptanceRadiusM:F3}\t0\t0\t{item.Lat:F7}\t{item.Lon:F7}\t{item.AltM:F3}\t1"));
        File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
    }
    public static FlightPlan Read(string path, string? missionId = null)
    {
        var lines = File.ReadAllLines(path);
        if (lines.Length < 4 || lines[0].Trim() != "QGC WPL 110") throw new InvalidDataException("Expected QGC WPL 110 with home and a route.");
        var plan = new FlightPlan { MissionID = missionId ?? Guid.NewGuid().ToString() };
        for (var row = 1; row < lines.Length; row++)
        {
            if (string.IsNullOrWhiteSpace(lines[row])) continue;
            var c = lines[row].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (c.Length != 12) throw new InvalidDataException($"Row {row}: expected 12 fields.");
            double N(int i) => double.Parse(c[i], Culture);
            int I(int i) => int.Parse(c[i], Culture);
            if (I(0) != row - 1 || I(11) != 1) throw new InvalidDataException("Only contiguous auto-continue missions are supported.");
            if (row == 1)
            {
                if (I(2) != 0 || I(3) != 16) throw new InvalidDataException("Home must use frame 0, command 16.");
                plan.HomeLat = N(8); plan.HomeLon = N(9); plan.HomeElevationM = N(10);
            }
            else
            {
                if (I(2) != 3 || N(4) != 0 || N(6) != 0 || N(7) != 0)
                    throw new InvalidDataException("Only relative-home altitude with zero hold/pass/yaw parameters is supported.");
                plan.Items.Add(new() { Seq = I(0), Command = I(3), Lat = N(8), Lon = N(9), AltM = N(10), AcceptanceRadiusM = N(5) });
            }
        }
        plan.CruiseAltM = plan.Items.FirstOrDefault()?.AltM ?? 30;
        plan.Validate(); return plan;
    }
}
