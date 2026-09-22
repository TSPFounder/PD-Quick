# PD Quick

Independent source copy of DWMStudio, created September 22, 2026.

Open `PD Quick.sln` in Visual Studio with the .NET 10 SDK and .NET desktop development workload. Set **PD Quick** as the startup project and use Debug / Any CPU.

Build: `dotnet build "PD Quick.sln"`
Run: `dotnet run --project "PDQStudio\PDQStudio\PD Quick.csproj"`
Executable: `PDQStudio\PDQStudio\bin\Debug\net10.0-windows\PD Quick.exe`

The WPF application, shared library, CAD library, Fusion library, command-line projects, and tests are copied locally. The copied studio folders, namespaces, test project, and CLI projects are named PDQStudio. Three prebuilt dependency DLLs remain in CAD_Library/CAD_Library/lib, as in the original project.

The main window and executable are named PD Quick. Saved world-library data uses `%APPDATA%\PD Quick\worlds.json`, separate from DWMStudio. Existing external model paths, DWM/DWM_Dev launch targets, and export destinations are retained; export actions can still write to those original model locations. External applications and licenses are not copied.

The original DWMStudio, DWM, and DWM_Dev projects were not modified. This copy retains existing functionality; the proposed multi-agent orchestration has not been implemented.

The solution builds with inherited compiler/analyzer warnings and NU1903 for SQLitePCLRaw.lib.e_sqlite3 2.1.11. Runtime interaction with external applications has not been verified for this copy.
