# Dream World Maker — System Architecture

## Two-Layer Model

The DWM architecture separates concerns into two layers that stay in sync through the pipeline:

**Management Layer** — the C# library stack plus SRSES. Tracks all project artifacts in a SQLite database, drives engineering tools programmatically via COM and scripting interfaces, and orchestrates the pipeline from a single front end.

**Execution Layer** — the engineering tools themselves: Altova UModel, Autodesk Fusion 360, MATLAB/Simulink/Simscape, Unreal Engine 5.7. These are where the actual engineering work happens.

```
┌──────────────────────────────────────────────────────────────────────────┐
│                        MANAGEMENT LAYER                                   │
│                                                                            │
│  ┌──────────────────────────────────────────────────────────────────┐    │
│  │  SRSES (MATLAB — pipeline orchestration via DWM_* functions)      │    │
│  │  LibraryManager · DWM_ProjectManager · DWM_BuildLibraries         │    │
│  └────────────────────────┬─────────────────────────────────────────┘    │
│                            │                                               │
│  ┌──────────┐  ┌─────────┐ │ ┌──────────┐  ┌───────────────────────┐    │
│  │SysML_Lib │  │UModelLib│ │ │CAD_Lib   │  │  SimulationLibrary     │    │
│  │SELibrary │  │(COM)    │ │ │          │  │  Sim3DSceneConfig      │    │
│  └────┬─────┘  └────┬────┘ │ └────┬─────┘  │  Sim3DActorConfig      │    │
│       │             │      │      │         │  DWMSceneConfigExporter│    │
│       │             │      │      │         │  SimulationResultStore │    │
│  ┌────▼─────────────▼──────▼──────▼─────────▼───────────────────────┴──┐ │
│  │            DatabaseLibrary — SQLite Artifact Store                    │ │
│  │   Communities → Items → Requirements → CAD → Simscape →              │ │
│  │   Analysis → SimulationSessions → SimulationActors → Narrative        │ │
│  └───────────────────────────────────────────────────────────────────────┘ │
└──────────────────────────────────────────────────────────────────────────┘
                              │ (COM / script / file / Sim3D server)
┌──────────────────────────────────────────────────────────────────────────┐
│                        EXECUTION LAYER                                    │
│                                                                            │
│  [Altova UModel]  [Fusion 360]  [MATLAB/Simulink/Simscape]  [UE 5.7]    │
└──────────────────────────────────────────────────────────────────────────┘
```

---

## Library Dependency Graph

Build libraries in the following order. Each library may only depend on libraries above it.

```
Level 0 (no dependencies):
  DatabaseLibrary

Level 1:
  SystemsEngineeringLibrary  → DatabaseLibrary
  SysML_Library              → DatabaseLibrary

Level 2:
  UModelLibrary              → DatabaseLibrary, SysML_Library
  CAD_Library                → DatabaseLibrary

Level 3:
  SimulationLibrary          → DatabaseLibrary
```

Build command (from MATLAB):
```matlab
DWM_BuildLibraries('F:\DreamWorldMaker\Repos', 'Debug');
```

---

## Five-Stage Pipeline

```
Stage 1 — Mission & Requirements
──────────────────────────────────────────────────────────────────
Tools:   Altova UModel (SysML / OOSEM via UModelLibrary COM)
Libs:    SystemsEngineeringLibrary, SysML_Library, UModelLibrary, DatabaseLibrary
SRSES:   DWM_NewItem → DWM_CreateUseCases → DWM_CreateRequirements
         → DWM_CreateArchitecture
Output:  OOSEM model in UModel (.ump); requirements + architecture in SQLite
                    │
                    ▼
Stage 2 — Design (CAD)
──────────────────────────────────────────────────────────────────
Tools:   Autodesk Fusion 360 (manual design + STEP export)
Libs:    CAD_Library, DatabaseLibrary
SRSES:   DWM_NewCADModel → DWM_RegisterCADComponents → DWM_ExportCAD
Output:  STEP geometry file; CADModels + CADComponents + CADJoints in SQLite
                    │
                    ▼
Stage 3 — Simscape Model
──────────────────────────────────────────────────────────────────
Tools:   MATLAB / Simscape Multibody / Simulink
Libs:    DatabaseLibrary
SRSES:   DWM_NewSimscapeModel → DWM_BuildSimscapeModel
Output:  Simulink .slx model (auto-built by generated script); SimscapeModels in SQLite
                    │
                    ▼
Stage 4 — Analysis & Verification
──────────────────────────────────────────────────────────────────
Tools:   MATLAB / Simulink
Libs:    DatabaseLibrary
SRSES:   DWM_NewAnalysis → DWM_RunAnalysis → DWM_RecordVerification
         → DWM_VerificationMatrix
Output:  Analysis results; AnalysisRequirementVerifications; verification matrix
                    │
                    ▼
Stage 5 — Co-Simulation (UE 5.7 + Simulink 3D Animation)
──────────────────────────────────────────────────────────────────
Tools:   Simulink 3D Animation + Unreal Engine 5.7
Libs:    SimulationLibrary, DatabaseLibrary
SRSES:   DWM_NewSession → DWM_ConfigureCoSim → DWM_StartSession
         → DWM_RunCoSim → DWM_SaveSimulationResults → DWM_CompleteSession
Post:    DWM_LoadSimulationResults → DWM_PlotSimulationResults
Output:  Sim3D-enabled .slx; UE5 scene JSON; SimulationSessions in SQLite;
         results JSON with time-series signals; MATLAB figures
```

---

## Data Flow Between Stages

```
Stage 1 → 2:
  Requirements in SQLite (RequirementId foreign keys)
  UModel .ump file with OOSEM / SysML diagrams

Stage 2 → 3:
  CADComponents + CADJoints from SQLite
  STEP geometry file(s) at CADModels.StepFilePath
  DWM_BuildSimscapeModel reads component mass, joint types → Simscape blocks

Stage 3 → 4:
  Simulink .slx model at SimscapeModels.SimulinkModelPath
  DWM_NewAnalysis and DWM_RunAnalysis call sim() or run analysis scripts

Stage 4 → 5:
  All requirements verified (AnalysisRequirementVerifications all Pass)
  DWM_NewSession receives ana_data.AnalysisId + sim_data.SlxPath

Stage 5 — internal co-sim data flow:
  DWM_NewSession
    → registers SimulationSessions + SimulationActors in SQLite
  DWM_ConfigureCoSim
    → reads actors via Stage5.GetActors(sessionId)
    → creates Sim3DSceneConfig + Sim3DActorConfig (SimulationLibrary)
    → generates <model>_CoSimConfig.m script (adds Sim3D blocks to .slx)
    → exports <model>_SceneConfig.json (UE5 DWMSceneDirector reads on startup)
  DWM_StartSession
    → Stage5.StartSession(sessionId) → Status = Running
    → optionally launches UE5 via file association
  DWM_RunCoSim
    → load_system(slx), optionally runs config script
    → sim(modelName) drives UE5 actor via Sim3D server (lock-step)
    → returns sim_out (Simulink.SimulationOutput)
  DWM_SaveSimulationResults
    → extracts signals from sim_out.yout / logsout Dataset
    → SimulationResultStore.AddSignal + .Save(db)
    → writes <model>_Results_<timestamp>.json
    → Stage5.CompleteSession(sessionId, jsonPath) → ResultsPath in DB
  DWM_CompleteSession
    → records outcome, updates Narrative.CommunityProjects
    → optionally deducts project cost from fund
  DWM_LoadSimulationResults
    → jsondecode JSON → results struct with timeseries per signal
  DWM_PlotSimulationResults
    → tiled subplot figure; optional exportgraphics PNG
```

---

## Unreal Engine 5.7 Architecture

DWM uses a single UE 5.7 project (`UE_Library5_7`) for both co-simulation and the standalone narrative game:

- **Co-simulation mode**: Simulink 3D Animation connects to the UE5 Sim3D server at runtime; the `DWMSceneDirector` spawns actors from the JSON scene config and updates their poses each tick.
- **Standalone mode**: No live Simulink connection. The narrative game runs as a self-contained UE5 application using the C++ classes below.

```
UE_Library5_7/Source/UE_Library5_7/

Module:
  UE_Library5_7.Build.cs       — ModuleRules (Core/Engine/UMG/Slate/AIModule/Json)
  UE_Library5_7.h / .cpp       — IMPLEMENT_PRIMARY_GAME_MODULE

Data:
  FDWMCommunityProfile.h       — USTRUCT: CommunityId, TerrainType, EnvironmentType,
                                  FundBalance, CompletedItemIds/Names

Gameplay:
  ADWMWorldGameMode            — narrative state machine (OfficeIntro / WorldExploration /
                                  ItemReview / ItemCommissioned / Complete);
                                  LoadCommunityProfileFromJson reads Stage 5 scene config
  ADWMPlayerController         — line-trace focus + interaction; SetFundHUDVisible

Subsystem:
  UDWMNarrativeManager         — UGameInstanceSubsystem; fund balance, commissioned items,
                                  SaveProgress / LoadProgress (USaveGame stub for Blueprint)

World:
  ADWMCommunityWorld           — AActor; BeginPlay applies profile from NarrativeManager;
                                  spawns terrain + environment actors via TSoftClassPtr

Office Scene (onboarding):
  ADWMOfficeSceneActor         — 3-beat sequence: SelectTerrain → SelectEnvironment
                                  → ConfirmDeposit; fires OnOfficeComplete with profile

NPC & Items:
  ADWMRepresentativeNPC        — ACharacter; DialogueLines, AdvanceDialogue,
                                  OnDialogueLineReady / OnDialogueComplete delegates
  ADWMItemActor                — Abstract AActor; BlueprintNativeEvent OnInteract +
                                  GetInfoPanelData; SetHighlighted drives OnHighlightChanged

UMG Widget Bases (Blueprint subclasses add visual layout):
  UDWMTerrainSelectorWidget    — GetTerrainOptions(), ConfirmSelection(TerrainType)
  UDWMEnvironmentSelectorWidget — GetEnvironmentOptions(), GetSelectedTerrain(),
                                   ConfirmSelection(EnvironmentType)
  UDWMDepositWidget            — GetMinimumDeposit(), GetDraftProfileSummary(),
                                  IsAmountValid(Amount), ConfirmDeposit(Amount)
```

---

## SRSES Function Reference

### Setup
| Function | Purpose |
|---|---|
| `DWM_Setup` | Add paths, load .NET libs, print readiness summary |
| `DWM_BuildLibraries` | `dotnet build` all .csproj in dependency order |
| `LibraryManager.setupDWM()` | Instantiate all DWM library wrappers |

### Stage 1 — Requirements
| Function | Purpose |
|---|---|
| `DWM_NewItem` | Create item record + open UModel project |
| `DWM_CreateUseCases` | Interactive use case + actor capture |
| `DWM_CreateRequirements` | Derive shall-level requirements from use cases |
| `DWM_CreateArchitecture` | Logical + physical block decomposition (BDD + IBD) |

### Stage 2 — CAD
| Function | Purpose |
|---|---|
| `DWM_NewCADModel` | Register Fusion 360 file + link to requirements |
| `DWM_RegisterCADComponents` | Capture rigid bodies (mass) + kinematic joints |
| `DWM_ExportCAD` | Record STEP export path; mark Stage 2 complete |

### Stage 3 — Simscape
| Function | Purpose |
|---|---|
| `DWM_NewSimscapeModel` | Select library domain; register model record |
| `DWM_BuildSimscapeModel` | Map CAD → Simscape blocks; generate + run build script |

### Stage 4 — Analysis
| Function | Purpose |
|---|---|
| `DWM_NewAnalysis` | Create analysis record; optional script scaffold |
| `DWM_RunAnalysis` | Execute analysis (HandCalc / ParametricSweep / FEA) |
| `DWM_RecordVerification` | Record Pass/Fail per requirement |
| `DWM_VerificationMatrix` | Print requirements × analyses traceability table |

### Stage 5 — Co-Simulation
| Function | Purpose |
|---|---|
| `DWM_NewSession` | Register session + actors in DB |
| `DWM_ConfigureCoSim` | Generate Sim3D block script + UE5 scene JSON |
| `DWM_StartSession` | Set status Running; optionally launch UE5 |
| `DWM_RunCoSim` | Open .slx, run sim(), return sim_out |
| `DWM_SaveSimulationResults` | Extract signals, write JSON, update DB ResultsPath |
| `DWM_CompleteSession` | Record outcome; update Narrative; deduct cost |

### Post-Simulation Analysis
| Function | Purpose |
|---|---|
| `DWM_LoadSimulationResults` | Read results JSON → struct with timeseries |
| `DWM_PlotSimulationResults` | Tiled signal figure; optional PNG save |
| `DWM_ProjectStatus` | 5-stage pipeline dashboard for an item |

---

## Key Architectural Decisions

| Decision | Choice | Rationale |
|---|---|---|
| Co-sim protocol | Simulink 3D Animation (Sim3D Scene Config + Actor blocks) | MathWorks-native, lock-step, deterministic |
| UE version | 5.7 only | Single project for co-sim + standalone; avoids 5.3→5.7 migration step |
| Database | SQLite via System.Data.SQLite | Embedded, no server, appropriate for single-user project scope |
| SE methodology | OOSEM | OO principles + SysML; traceable from use case to physical implementation |
| SRSES role | Pipeline orchestration via DWM_* functions | Single entry point; calls all libraries and COM interfaces |
| Target framework | net10.0 | Consistent across all C# libraries |
| CAD primary tool | Autodesk Fusion 360 | Manual design; STEP export registered via DWM_ExportCAD |
| Results persistence | JSON via SimulationResultStore | Language-agnostic; loadable by DWM_LoadSimulationResults or any JSON parser |
| Schema strategy | CREATE TABLE IF NOT EXISTS in DWMDatabase.CreateSchema() | Idempotent; new databases auto-initialised on first Open() |
