# Dream World Maker — Pipeline Workflow

This document describes the step-by-step workflow for taking a new item from concept to co-simulation. Every step is initiated through **SRSES** (the MATLAB pipeline orchestration layer) unless noted otherwise. Function signatures match the implemented `DWM_*` functions exactly.

---

## Before You Begin — One-Time Setup

### Software Prerequisites

1. Install **.NET 10 SDK** — required to build all C# libraries
2. Install **Altova UModel** — confirm its COM library is registered
3. Install **Autodesk Fusion 360** — used for manual CAD design (STEP export)
4. Install **MATLAB R2024b or later** with the following toolboxes:
   - Simulink
   - Simscape + Simscape Multibody
   - Simulink 3D Animation
5. Install **Unreal Engine 5.7** and open `UE_Library5_7`; confirm it compiles

### Build C# Libraries

From MATLAB, build all DWM libraries in dependency order:

```matlab
DWM_BuildLibraries('F:\DreamWorldMaker\Repos', 'Debug');
```

This calls `dotnet build` on each `.csproj` in the correct order:
`DatabaseLibrary` → `SystemsEngineeringLibrary` → `SysML_Library` → `UModelLibrary` → `CAD_Library` → `SimulationLibrary`

### Start a MATLAB Session

```matlab
% Add SRSES to path and load all DWM .NET assemblies
run('F:\DreamWorldMaker\Repos\SRSES\DWM_Setup.m');

% Initialize all library wrappers
lm = LibraryManager();
lm = lm.setupDWM();

% Open or create a project database
pm = DWM_ProjectManager();
pm = pm.initialize();
pm = pm.openProject('F:\DreamWorldMaker\Projects\SmallTown\smalltown.db');

% Initialize UModel and SysML connections (Stage 1)
uml = SRSES_UModelLibrary();
uml = uml.initialize();

sysml = SRSES_SysML_Library();
sysml = sysml.initialize();
```

---

## Stage 1 — Mission & Requirements

**Tool:** Altova UModel (driven via UModelLibrary COM)
**Input:** Community commission — what the community wants and why
**Output:** OOSEM model in UModel (`.ump`), requirements in SQLite

### 1.1 Create a new item

```matlab
item = DWM_NewItem(pm, uml, 'Bike', 'Human-powered transport for the small town community');
```

Creates an `Items` record in SQLite and opens (or creates) a UModel project file alongside the database. Returns `item` struct with `ItemId`, `Name`, `CommunityId`, `UModelFilePath`.

### 1.2 Define actors and use cases

```matlab
use_case_data = DWM_CreateUseCases(pm, uml, sysml, item);
```

Interactive prompt: enter actors (e.g. Rider, Mechanic, Community) and use cases (e.g. "Rider commutes to work", "Mechanic services the bike"). UModelLibrary creates a Use Case diagram in UModel. Records are saved to `UseCases` and `Actors` tables.

### 1.3 Derive requirements from use cases

```matlab
req_data = DWM_CreateRequirements(pm, uml, sysml, item, use_case_data);
```

For each use case, guides derivation of shall-level requirements. UModelLibrary creates a Requirements diagram in UModel. Records are saved to `Requirements` and `RequirementUseCaseLinks`.

### 1.4 Create logical and physical architecture

```matlab
arch_data = DWM_CreateArchitecture(pm, uml, sysml, item, req_data);
```

Decomposes the system into logical components (Frame, Drivetrain, Wheels, Brakes, Rider Interface) and maps them to physical parts. UModelLibrary creates BDD and IBD diagrams. Requirements are allocated to components.

**Handoff to Stage 2:** Requirements in SQLite + UModel `.ump` file with full OOSEM model.

---

## Stage 2 — Design (CAD)

**Tool:** Autodesk Fusion 360 (manual design) + SRSES registration
**Input:** Requirements from Stage 1; design intent
**Output:** STEP geometry files, CAD records in SQLite

### 2.1 Design the item in Fusion 360

Open Fusion 360 and design the item. Joint types (revolute, prismatic, fixed, etc.) should reflect the physical architecture from Stage 1. This step is manual — SRSES does not drive Fusion 360 design.

### 2.2 Register the CAD model in SRSES

```matlab
cad_data = DWM_NewCADModel(pm, item, arch_data, 'F:\DWM\CAD\bike.f3d');
```

Creates a `CADModels` record linked to the item's requirements. Returns `cad_data` with `CADModelId`, `FilePath`, `ReqLinks`.

### 2.3 Capture rigid bodies and joints

```matlab
cad_data = DWM_RegisterCADComponents(pm, cad_data);
```

Interactive prompt: enter each rigid body (name + mass in kg) and each joint (name + type: revolute / prismatic / fixed / spherical / universal). Records are saved to `CADComponents` and `CADJoints`.

### 2.4 Record the STEP export

In Fusion 360, export the design as a STEP file. Then register the path in SRSES:

```matlab
cad_data = DWM_ExportCAD(pm, cad_data, 'F:\DWM\CAD\bike.step');
```

Sets `CADModels.StepFilePath` and marks Stage 2 complete on the item record.

**Handoff to Stage 3:** STEP file + `CADComponents` + `CADJoints` in SQLite.

---

## Stage 3 — Simscape Model

**Tool:** MATLAB / Simscape Multibody / Simulink
**Input:** CAD components and joints from Stage 2
**Output:** Auto-generated Simulink `.slx` model, `SimscapeModels` record in SQLite

### 3.1 Register the Simscape model

```matlab
sim_data = DWM_NewSimscapeModel(pm, item, cad_data);
```

Interactive: select the simulation domain library (e.g. Multibody, Driveline, Electrical). Creates a `SimscapeModels` record and determines the output `.slx` path.

### 3.2 Generate and build the Simulink model

```matlab
sim_data = DWM_BuildSimscapeModel(pm, item, sim_data);
```

Maps CAD components (read from the database via `sim_data`) → Simscape Solid blocks and CAD joints → Simscape Joint blocks. Generates a MATLAB build script (`_BuildScript.m`) and runs it to produce the `.slx` file. Updates `SimscapeModels.SimulinkModelPath` in the database.

**Handoff to Stage 4:** Assembled Simulink `.slx` file + `SimscapeModels` record in SQLite.

---

## Stage 4 — Analysis & Verification

**Tool:** MATLAB / Simulink
**Input:** Simulink model from Stage 3
**Output:** Analysis results, requirement verification records, traceability matrix

### 4.1 Define an analysis

```matlab
ana_data = DWM_NewAnalysis(pm, item, sim_data);
```

Interactive: choose the analysis method (`HandCalculation`, `ParametricSweep`, `FEA`, `Test`, `Inspection`), name the analysis, select which requirements it will verify, and optionally generate a MATLAB script scaffold. Creates an `Analyses` record in SQLite.

### 4.2 Run the analysis

```matlab
ana_data = DWM_RunAnalysis(pm, item, ana_data);
```

Executes the analysis: calls `sim()` for simulation-based methods, runs the analysis script, or prompts for manual entry. Stores results in `ana_data.Results`.

### 4.3 Record pass/fail per requirement

```matlab
ana_data = DWM_RecordVerification(pm, item, ana_data);
```

Steps through each requirement linked to this analysis. For each one, prompts for Pass / Fail / Inconclusive based on the results. Saves records to `AnalysisRequirementVerifications`.

### 4.4 Print the verification matrix

```matlab
DWM_VerificationMatrix(pm, item);
```

Prints a traceability table: requirements × analyses, with pass/fail status for each cell. Use this to confirm all requirements have at least one passing verification before proceeding to Stage 5.

**Handoff to Stage 5:** All requirements verified (all Pass) + `AnalysisId` in `ana_data`.

---

## Stage 5 — Co-Simulation (UE 5.7 + Simulink 3D Animation)

**Tools:** Simulink 3D Animation (Sim3D) + Unreal Engine 5.7
**Input:** Verified Simulink model + analysis results from Stage 4
**Output:** Co-simulation session, time-series results JSON, signal figures

### 5.1 Register the session and actors

```matlab
session_data = DWM_NewSession(pm, item, ana_data, sim_data);
```

Creates a `SimulationSessions` record. Interactive: choose session type (`DesignReview`, `StressTest`, `CommunityPlay`, `FullDemo`), enter actor names, assign UE5 asset paths. All actors are saved to `SimulationActors` in SQLite.

### 5.2 Configure co-simulation blocks

```matlab
cosim_data = DWM_ConfigureCoSim(pm, item, session_data, sim_data);
```

Reads actors from the database via `Stage5.GetActors(sessionId)`. Generates:
- A Sim3D Scene Configuration block (via `Sim3DSceneConfig`)
- One Sim3D Actor block per actor (via `Sim3DActorConfig`)
- A MATLAB config script (`<model>_CoSimConfig.m`) that wires these blocks into the `.slx`
- A UE5 scene JSON (`<model>_SceneConfig.json`) that `DWMSceneDirector` reads on startup

Returns `cosim_data` with `SlxPath`, `SceneScriptPath`, `SceneConfigPath`, `SessionId`.

### 5.3 Start the session

```matlab
session_data = DWM_StartSession(pm, session_data);
```

Sets `SimulationSessions.Status = 'Running'` in SQLite. Optionally launches UE5 via file association with the scene JSON.

### 5.4 Run the co-simulation

```matlab
run_data = DWM_RunCoSim(pm, item, session_data, cosim_data);
```

Loads the `.slx` model (`load_system`), applies the Sim3D config script, confirms UE5 is ready, then calls `sim(modelName)`. UE5 actors update lock-step with Simulink via the Sim3D server. Returns `run_data` with `SimOut`, `SimStatus`, `ElapsedSec`.

### 5.5 Save simulation results

```matlab
results_data = DWM_SaveSimulationResults(pm, session_data, run_data, ...
    {'crankAngle', 'wheelSpeed', 'rearAxleForce'}, ...
    'F:\DWM\Results');
```

Auto-detects signals from `sim_out.yout` or `sim_out.logsout` Dataset. Calls `SimulationResultStore.AddSignal` for each named signal, then `Save(pm.Database)` to write the results JSON and update `SimulationSessions.ResultsPath` in SQLite.

### 5.6 Complete the session

```matlab
DWM_CompleteSession(pm, session_data, run_data);
```

Sets `SimulationSessions.Status = 'Complete'` and records outcome notes. Updates `Narrative.CommunityProjects` to reflect the commissioned item is now complete. Optionally deducts the project cost from the community fund balance.

---

## Post-Simulation Analysis

### Load results

```matlab
results = DWM_LoadSimulationResults(results_data.JsonPath);
% Or with a file dialog:
results = DWM_LoadSimulationResults();
```

Reads the JSON written by `SimulationResultStore`. Returns a struct with `SessionId`, `SavedAt`, `Description`, `SignalNames`, and `Signals` — one entry per signal with `Name`, `Time`, `Values`, and `TS` (MATLAB `timeseries` object).

### Plot results

```matlab
fig = DWM_PlotSimulationResults(results, ...
    'Title',    'Cargo Bicycle — Run 1', ...
    'SavePath', 'F:\DWM\Results\bike_run1.png', ...
    'MaxCols',  2);
```

Produces a tiled subplot figure — one panel per signal — with session metadata in the title. Saves a PNG if `SavePath` is provided.

---

## Pipeline Status Dashboard

At any point, print a full status summary for an item:

```matlab
DWM_ProjectStatus(pm, item);
```

Displays a 5-stage dashboard showing which stages are complete, what records exist in the database, and what the next recommended action is.

---

## Adding a Second Item

Repeat Stages 1–5 for each new item. The pipeline is fully repeatable:

- Call `DWM_NewItem` to create a fresh item record in the same project database
- Each item gets its own requirements, CAD model, Simscape model, analyses, and simulation sessions
- All items share the same community world in UE5 — the world fills out item by item

The same `pm` (project manager) and `uml` (UModel library) instances can be reused across items within a session. Re-open the project with `pm.openProject(dbPath)` at the start of each MATLAB session.
