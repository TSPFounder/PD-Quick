# PD Quick

For a step-by-step development workflow, read the [illustrated OOSEM system development guide](docs/OOSEM_SYSTEM_DEVELOPMENT_GUIDE.md). It covers UModel, MATLAB/Simulink/Simscape, Fusion, FEMAP/MYSTRAN, PDE Toolbox, and Unreal Engine.

Independent source copy of DWMStudio, created September 22, 2026.

Open `PD Quick.sln` in Visual Studio with the .NET 10 SDK and .NET desktop development workload. Set **PD Quick** as the startup project and use Debug / Any CPU.

Build: `dotnet build "PD Quick.sln"`
Run: `dotnet run --project "PDQStudio\PDQStudio\PD Quick.csproj"`
Executable: `PDQStudio\PDQStudio\bin\Debug\net10.0-windows\PD Quick.exe`

The WPF application, shared library, CAD library, Fusion library, command-line projects, and tests are copied locally. The copied studio folders, namespaces, test project, and CLI projects are named PDQStudio. Three prebuilt dependency DLLs remain in CAD_Library/CAD_Library/lib, as in the original project.

The main window and executable are named PD Quick. Saved world-library data uses `%APPDATA%\PD Quick\worlds.json`, separate from DWMStudio. Existing external model paths, DWM/DWM_Dev launch targets, and export destinations are retained; export actions can still write to those original model locations. External applications and licenses are not copied.

The original DWMStudio, DWM, and DWM_Dev projects were not modified. This copy retains existing functionality; the proposed multi-agent orchestration has not been implemented.

The solution builds with inherited compiler/analyzer warnings and NU1903 for SQLitePCLRaw.lib.e_sqlite3 2.1.11. Runtime interaction with external applications has not been verified for this copy.

## MATLAB R2011a and R2025b

Open a project's MATLAB / Simulink workspace. Choose **R2011a** or **R2025b**, adjust the executable path if needed, and click **Save MATLAB choice**. **Check connection / toolboxes** verifies the selected COM server and reports installed Simulink/Simscape products and license-test results. A license test is not a guarantee that a seat can be checked out.

Existing projects default to R2011a. Choices are stored per world ID under `%APPDATA%\PD Quick\Matlab`; no license credentials are stored. Run, MATLAB file editing, and the application turbine-stage runner use the selected release. Standalone CLI commands retain their existing behavior.

R2025b was verified with a temporary Constant -> Integrator Simulink model (input 2, final time 1, expected output 2). MATLAB, Simulink, and Simscape availability were detected; this does not validate all older turbine models or a Simscape model. Use a copy before saving legacy models from R2025b. The executable path controls desktop launching; automation uses that release's Windows COM registration and rejects a mismatched release.

The connection check can take a cold MATLAB startup to complete. An existing MATLAB session remains open; a temporary automation session created for the check is closed afterward.

## SysML diagrams in UModel

Open a world, click **Open workspace** on its UModel card, and use the nine **Create SysML diagram** buttons: Requirements, Block Definition, Internal Block, Parametric, Package, Use Case, Activity, Sequence, and State Machine. Enter an optional diagram name; repeated names receive numeric suffixes. Each button creates a blank native SysML diagram and opens it in UModel for editing.

Each world has a separate `Documents\PD Quick\Worlds\<world ID>\SysML\SystemModel.ump` project, shown in the workspace and in the Contents tree. The first creation includes UModel's installed SysML profile; each creation saves the project. UModel remains open for editing. If you switch that UModel window to another project, reopen the world's SystemModel.ump before using its creation buttons again. Save your UModel edits before closing the editor. Removing a world from the PD Quick library leaves these files intact.

Verified against installed UModel 2026: all nine exact diagram kinds persisted to disk, duplicate names were preserved with suffixes, and a saved project could be reopened and extended. Integration check: `dotnet run --project PDQStudio/tools/UModelSmoke/UModelSmoke.csproj` (requires UModel; creates a separate temporary project).

## Fusion projects

In a project's Apps tab, click **Open workspace** on the Fusion 360 card. Enter a project name and description there, then click **New Project**. The project is created in Fusion's currently selected hub; the description is passed to Autodesk's project purpose field. Open Fusion, sign in, select the intended hub in its Data Panel, and enable the DWM Fusion add-in first. The button reports the created project's name and hub. Blank names are disabled, and existing names in that hub are rejected.

This creates a cloud project, not a design document. Connection errors and timeouts are not automatically retried; check Fusion's Data Panel before retrying an uncertain result.

API: https://help.autodesk.com/cloudhelp/ENU/Fusion-360-API/files/DataProjects_add.htm

## Systems Library

Systems Library lists saved `SE_Library.SE_System` objects from the referenced SystemsEngineeringLibrary. **New System** opens a separate popup window with Name, Description, and the SystemType enum choices; **Save** persists the object before adding it to the list. A name is required. Cancel leaves the database unchanged, and failed saves keep the form available for retry.

The application database is `%APPDATA%\PD Quick\PDQuick.db`. Its `SE_System` table stores ID, Name, Description, and SystemType. The database and table are created automatically without replacing other tables. These records are global to PD Quick; the existing project library and model file locations are unchanged. Refresh reloads saved systems.

Fusion workspace Contents lists all Fusion projects saved in the PD Quick database. Successful creations are saved to the FusionProject table in %APPDATA%\PD Quick\PDQuick.db, alongside the systems table, with the Fusion ID, name, description, hub, creation time, and parent PD Quick project ID. Reopening the workspace or selecting Refresh reloads this list and retains the selected project when available. Select a saved row and click Edit to open that exact Fusion project in the Data Panel through the DWM Fusion add-in. Fusion must be running with the add-in enabled; unavailable projects and connection failures are shown in the workspace. Projects created before this feature are not automatically imported. If Fusion succeeds but the local save fails, Retry Save retries only the database write; keep the workspace open until the save succeeds.

## FEMAP_Library (typed FEMAP models and results)

`DWM.Shared` references FEMAP_Library, the typed FEMAP model (nodes, elements, properties, materials, constraint and load sets, analysis sets, output sets) and its COM session, `FEMAP_Connection`. The project under `FEMAP_Library\` compiles the source from the FEMAP_Library repo beside DreamWorldMaker (`C:\DreamWorldMaker\Repos\FEMAP_Library`) against PD Quick's own copies of CAD_Library, MathematicsLibrary and SystemsEngineeringLibrary, so both repos must be checked out.

`DWM.Shared.Tooling.Fea.FemapModelExchange` adds three operations alongside the existing FEMAP buttons, which are unchanged:

- **LoadSolvedDeck** reads a solved deck and its `.op2` into FEMAP, then returns the model and every result vector FEMAP read as a `FEMAP_Model`. Mode frequencies are the output-set values.
- **ImportOpenModel** returns whatever model is open in FEMAP.
- **WriteDeck** writes a `FEMAP_Model` into an empty FEMAP model and has FEMAP write it as a Nastran deck for MYSTRAN. It refuses to write over a non-empty FEMAP model unless asked to start a new one.

This is the hand-off for solvers PD Quick drives itself (MYSTRAN cannot solve nonlinear problems, and NX Nastran is not licensed): FEMAP meshes, the solver reads a `FEMAP_Model`, and its answers go back to FEMAP as output sets.

Verified against FEMAP 10.2 and MYSTRAN 19.0.0 on the turbine tower deck: MYSTRAN solve, FEMAP import of model and results (6 output sets, 48 vectors), FEMAP-written deck re-solved by MYSTRAN to the same frequencies. Integration check: `dotnet run --project PDQStudio/tools/FemapLibrarySmoke/FemapLibrarySmoke.csproj` (requires FEMAP and MYSTRAN, and no FEMAP already running; works on a temporary copy of the deck).

FEMAP 10.2 COM defects the library works around: COM activation crashes FEMAP at startup (it is started from its install folder instead); whole-array load values (`vload`) are stored as garbage (values are written one component at a time); bulk result reads are refused after the first vector of a solver's results (values are read per node or element); a load's X-direction flag and its face number share storage, so setting one clears the other (only the one that applies is set, otherwise a force along X is left out of the written deck).
