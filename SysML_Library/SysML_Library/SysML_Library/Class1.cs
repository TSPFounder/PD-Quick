using System;

namespace SysML
{
    public static class SysML_LibraryInfo
    {
        public static string Version { get; } = "1.0.0";

        public static DateTimeOffset BuiltOn { get; } = DateTimeOffset.UtcNow;

        public static string Describe() => $"SysML Library v{Version} built on {BuiltOn:O}";
    }
}
