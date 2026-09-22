# Dream World Maker — Development Plan

## What Claude Can and Cannot Do

### Fully autonomous (Claude writes, tests, delivers)
- All documentation (architecture, workflow guides, narrative, API docs, contributing guides)
- C# library code — implement method bodies, add classes, write unit tests, build via `dotnet` CLI
- MATLAB `.m` wrapper and script files for SRSES
- Python code for `Fusion360_Library`
- Unreal Engine C++ class definitions and game logic code
- SQLite database schema and data access layer
- Pipeline automation scripts (Python / shell)

### Claude writes — you run and verify
- **MATLAB/SRSES:** Code is correct but requires MATLAB to execute and App Designer to render the UI
- **UModelLibrary COM calls:** C# code is correct but must be tested against a live Altova UModel installation
- **UE C++ actors:** Code is correct but must be compiled inside the UE Editor with the full engine build
- **Fusion360_Library:** Python is correct but must be tested inside a live Fusion 360 session

### Requires your tools — Claude cannot contribute
- UE level design, terrain placement, lighting (UE Editor GUI)
- 3D asset creation — skeletons, materials, textures, animations (UE Editor / DCC tools)
- Simulink block diagram assembly (`.slx` files — requires MATLAB GUI)
- Altova UModel diagram creation by hand (`.ump` project files)
- Asset migration from UE 5.3 → UE 5.7 (UE Editor Migrate Content tool)

---

## Development Phases

---

### Phase 0 — Assessment & Architecture Foundation
**Goal:** Establish what builds today, design the shared data model, write the architecture docs that every subsequent phase depends on.

**Claude does:**
- Attempt to build each C# library via `dotnet build` and document which succeed, which have missing references, and which reference COM DLLs or platform-specific binaries that need to be resolved by you
- Design the SQLite database schema for artifact traceability (requirements → CAD models → Simscape models → simulation configs)
- Define the OOSEM class hierarchy for SystemsEngineeringLibrary, SysML_Library, and UModelLibrary
- Write `docs/architecture.md` — the definitive map of how all libraries connect
- Write `docs/workflow.md` — the step-by-step pipeline from SRSES through each stage

**You do:**
- Confirm which COM DLLs (UModel, Fusion 360) and platform DLLs are available and where
- Confirm MATLAB version and which toolboxes are licensed
- Confirm UE 5.3 build environment is working

**Deliverables:** Build report, SQLite schema design, OOSEM class hierarchy, architecture doc, workflow doc

---

### Phase 1 — Foundation Libraries
**Goal:** Make the foundational C# libraries solid and fully implemented so every Stage 1–5 library can build against them cleanly.

**Libraries:** `SystemsEngineeringLibrary`, `MathematicsLibrary`, `CommonObjectsLibrary`, `DatabaseLibrary`, `ApplicationLibrary`

**Claude does:**
- Implement OOSEM primitives in SystemsEngineeringLibrary:
  - `UseCase`, `UseCaseActor`, `UseCaseRelationship`
  - `BlackBoxBehavior`, `WhiteBoxBehavior`
  - `LogicalComponent`, `PhysicalComponent`, `ComponentInterface`
  - `LogicalToPhysicalMapping`
  - Flesh out `MissionStage`, `MissionScene`, `MissionScenario`, `ScenarioDesigner` with real properties and methods
  - Implement `SE_Analysis` methods (create, link to CAD models, link to documents)
  - Implement `SystemModelBuilder` — the class that assembles a full OOSEM system model
- Implement `DatabaseLibrary` SQLite schema:
  - Tables: Items, Requirements, UseCases, CADModels, SimscapeModels, SimulationConfigs, Analyses, Documents
  - Full CRUD data access layer
  - Traceability link tables (Requirement→UseCase, Requirement→CADModel, CADModel→SimscapeModel, etc.)
- Implement `MathematicsLibrary` utilities: vector/matrix math, unit conversions, statistics helpers
- Implement `CommonObjectsLibrary` shared types
- Write unit tests for all of the above (xUnit or NUnit)
- Build and verify all libraries compile cleanly

**You do:**
- Run unit tests and report failures
- Validate the SQLite schema against your intended workflow

**Deliverables:** Fully implemented foundation libraries, passing unit tests, clean builds

---

### Phase 2 — Stage 1: Mission & Requirements (OOSEM)
**Goal:** A working OOSEM requirements pipeline — SRSES can create and manage requirements, use cases, and architecture models in Altova UModel via the C# COM bridge.

**Libraries:** `SysML_Library`, `UModelLibrary`, SRSES Stage 1 wrappers

**Claude does:**
- Implement `SysML_Library` OOSEM diagram model classes:
  - `SysML_UseCase`, `SysML_Actor`, `SysML_UseCaseRelationship`
  - `SysML_Requirement`, `SysML_RequirementRelationship`, `SysML_DeriveReqt`, `SysML_Satisfy`, `SysML_Verify`
  - `SysML_Block`, `SysML_Port`, `SysML_FlowPort`, `SysML_ValueProperty`
  - `SysML_IBD_Connection`, `SysML_ItemFlow`
  - `SysML_ConstraintBlock`, `SysML_ConstraintParameter` (for Parametric diagrams)
  - `SysML_ActivityNode`, `SysML_ControlFlow`, `SysML_ObjectFlow`
  - `SysML_StateMachine`, `SysML_State`, `SysML_Transition`
- Implement `UModelLibrary` diagram creation methods (all currently stubs):
  - `CreateRequirementsDiagram()` — requirement blocks, derive/satisfy/verify links
  - `CreateUseCaseDiagram()` — actors, use cases, associations, includes, extends
  - `CreateBDD()` — blocks, value properties, ports, associations
  - `CreateIBD()` — part properties, connectors, item flows
  - `CreateActivityDiagram()` — actions, control/object flows, swimlanes
  - `CreateSequenceDiagram()` — lifelines, messages, combined fragments
  - `CreateStateMachineDiagram()` — states, transitions, guards, effects
  - `CreateParametricDiagram()` — constraint blocks, parameters, bindings
- Write SRSES Stage 1 wrapper: `SRSES_SysML_Library.m`, `SRSES_UModelLibrary.m`
- Write SRSES Stage 1 workflow functions:
  - `DWM_NewItem(name, description)` — creates item in database and opens OOSEM model
  - `DWM_CreateUseCases(itemId)` — prompts for use cases, creates UModel use case diagram
  - `DWM_CreateRequirements(itemId)` — derives requirements from use cases
  - `DWM_CreateArchitecture(itemId)` — creates logical and physical block diagrams
- Write unit tests for SysML_Library

**You do:**
- Register the UModel COM DLL so C# can reference it
- Run SRSES Stage 1 functions and verify diagrams appear correctly in UModel
- Validate OOSEM model output against your expectations

**Deliverables:** Complete SysML_Library, implemented UModelLibrary, SRSES Stage 1 workflow

---

### Phase 3 — Stage 2: Design Bridge
**Goal:** SRSES can trigger a Fusion 360 geometry export and the result lands in the database linked to the item's requirements.

**Libraries:** `CAD_Library`, `Fusion360_Library`, SRSES Stage 2 wrappers

**Claude does:**
- Implement `CAD_Library` data access layer against the Phase 1 database schema:
  - `CAD_Model` create/read/update/delete
  - Link CAD models to requirements (traceability)
  - Store STEP file paths, Fusion 360 file references
  - Query: "what requirements does this CAD model satisfy?"
- Improve `Fusion360_Library` Python add-in:
  - Robust multibody extraction (rigid bodies, joints, mass properties, STEP geometry paths)
  - Write extracted data to an intermediate JSON format that SimscapeLibrary and CAD_Library can read
  - Error handling and user feedback within Fusion 360
  - Document the add-in installation and usage process
- Write SRSES Stage 2 wrapper: `SRSES_CAD_Library.m` (expand existing)
- Write SRSES Stage 2 workflow function: `DWM_ExportFromFusion(itemId, fusionFilePath)`

**You do:**
- Install and run the Fusion360_Library add-in in Fusion 360
- Test the export on the bike geometry
- Confirm JSON output format is correct

**Deliverables:** Complete CAD_Library implementation, improved Fusion360_Library, SRSES Stage 2 workflow

---

### Phase 4 — Stage 3: Simscape Domain Libraries
**Goal:** The domain libraries generate Simscape model element descriptions that feed into a Simulink model. SRSES orchestrates the assembly.

**Libraries:** `ElectricalLibrary`, `FluidicsLibrary`, `PowerTransmissionLibrary`, `SimscapeLibrary` (expand), SRSES Stage 3 wrappers

**Claude does:**
- Define a common `SimscapeBlock` base class and `SimscapeBlockParameter` in SimscapeLibrary — a C# representation of a Simscape block that can be serialised to a MATLAB script that programmatically builds the Simulink model
- Implement `PowerTransmissionLibrary` Simscape block generators:
  - `GearBlock` — spur, helical, bevel; gear ratio, efficiency
  - `ChainSprocketBlock` — chain drive; sprocket teeth, pitch
  - `ShaftBlock` — rotational shaft; inertia, damping
  - `BearingBlock` — bearing friction model
  - `ClutchBlock`, `BrakeBlock`
  - `DrivetrainAssembly` — composes the above into a complete drivetrain
- Implement `ElectricalLibrary` Simscape block generators:
  - `BatteryBlock`, `MotorBlock`, `GeneratorBlock`, `InverterBlock`
  - `ElectricalLoad`, `PowerBus`, `CircuitBreaker`
- Implement `FluidicsLibrary` Simscape block generators:
  - `PumpBlock`, `ValveBlock`, `ActuatorBlock`, `ReservoirBlock`, `PipeBlock`
- Expand `SimscapeLibrary`:
  - `SimscapeModelAssembler` — takes multibody export + domain blocks and generates a MATLAB script that builds the complete Simulink model
  - `SimscapeModelValidator` — checks block connections for consistency
- Write SRSES Stage 3 wrapper: `SRSES_SimscapeLibrary.m`, `SRSES_PowerTransmissionLibrary.m`
- Write SRSES Stage 3 workflow function: `DWM_BuildSimscapeModel(itemId)` — imports multibody XML, appends domain blocks, generates Simulink build script

**You do:**
- Run the generated MATLAB script in Simulink and verify the model assembles correctly
- Validate block connections and parameter values for the bike example

**Deliverables:** Implemented domain libraries with Simscape block generators, SimscapeModelAssembler, SRSES Stage 3 workflow

---

### Phase 5 — Stage 4: Mathematics & Analysis
**Goal:** SRSES can run MATLAB analysis against the Simulink model and store results in the database linked to the item.

**Libraries:** `MatlabLibrary`, `MathematicsLibrary` (expand), `MatlabAeroLibrary`, SRSES Stage 4 wrappers

**Claude does:**
- Implement `MatlabLibrary` SRSES integration:
  - `MatlabSession` — manages a MATLAB Engine connection (using MATLAB Engine API for .NET if available, or via generated script files)
  - `MatlabScript` — represents a parameterised analysis script
  - `MatlabResult` — captures outputs, plots, and workspace variables
  - `MatlabLiveScript` (EngineeringNotebook) — links a Live Script to an item in the database
- Expand `MathematicsLibrary`:
  - Statistical analysis helpers (mean, standard deviation, FFT wrappers)
  - Dynamics helpers (natural frequency, damping ratio calculations)
  - Unit conversion library (SI ↔ imperial, angular units, etc.)
- Implement `MatlabAeroLibrary` `Simulation*` class methods:
  - `SimulationTerrain.SetPosition()` — already started; add `SetElevation()`, `SetSurfaceType()`
  - `SimulationVehicle` — add position, velocity, orientation, physics state properties
  - `SimulationPerson` — add position, animation state, behaviour properties
  - `SimulationScene.AddElement()`, `RemoveElement()`, `GetElementByName()`
  - `SimulationScenario.Run()`, `Stop()`, `Reset()`
- Write SRSES Stage 4 wrappers: `SRSES_MatlabLibrary.m`, `SRSES_MathematicsLibrary.m`
- Write SRSES Stage 4 workflow: `DWM_RunAnalysis(itemId, analysisType)` — runs the Simulink model, captures results, stores in database

**You do:**
- Run analysis functions in MATLAB and verify results
- Validate dynamics outputs for the bike example

**Deliverables:** Implemented MatlabLibrary and MatlabAeroLibrary methods, SRSES Stage 4 workflow

---

### Phase 6 — Stage 5: Simulation (UE 5.3 Co-sim)
**Goal:** SRSES configures a Simulation 3D scene. UE 5.3 is the co-sim environment. C++ DWM Actor classes are ready for you to compile and use.

**Libraries:** `SimulationLibrary`, `UE_Library5_3` (C++ expansion), SRSES Stage 5 wrappers

**Claude does:**
- Implement `SimulationLibrary` scene configuration:
  - `Sim3DSceneConfig` — wraps the parameters of a Simulation 3D Scene Configuration block; generates the MATLAB script fragment to add it to a Simulink model
  - `Sim3DActorConfig` — wraps Simulation 3D Actor block parameters (asset path, initial pose, signal routing)
  - `SimulationSession` — manages starting, stepping, stopping a co-sim session
  - `SimulationResultStore` — stores co-sim output time histories in the database
- Write SRSES Stage 5 wrapper: `SRSES_SimulationLibrary.m`
- Write SRSES Stage 5 workflow: `DWM_ConfigureCoSim(itemId)` — generates the Simulation 3D scene config from the item's MatlabAeroLibrary `SimulationScene`, appends to the Simulink model
- Write UE 5.3 C++ DWM Actor classes:
  - `ADWMTerrainActor` — receives terrain type and dimensions from Simulink; manages terrain mesh component
  - `ADWMVehicleActor` — receives position/orientation from Simulation 3D Actor block each tick; drives skeletal mesh
  - `ADWMPersonActor` — receives position and animation state; drives character mesh
  - `ADWMSceneDirector` — UE subsystem that initialises the scene from a config file generated by SRSES, registers all actors with the Simulation 3D plugin
  - `UDWMCommunityFundComponent` — Actor component that tracks community fund state for the narrative layer
- Write UE 5.3 C++ narrative stub:
  - `ADWMOfficeLevel` — level script class for the office scene
  - `ADWMRepresentativeNPC` — base NPC class with dialogue interface
  - `UDWMCommunitySelectionWidget` — UMG widget C++ base for terrain/environment selection UI

**You do:**
- Compile the UE C++ classes in UE Editor
- Wire Simulation 3D Actor blocks in Simulink to the UE actors
- Run the co-sim loop and verify the bike moves correctly in UE 5.3

**Deliverables:** Complete SimulationLibrary, DWM UE Actor C++ classes, SRSES Stage 5 workflow

---

### Phase 7 — SRSES GUI Completion
**Goal:** SRSES is a coherent, usable application with a panel-per-stage layout that a non-programmer can use.

**Claude does:**
- Design and write the SRSES `.mlapp` structure (MATLAB App Designer XML):
  - **Home panel:** project selector, current item status dashboard, community fund balance
  - **Stage 1 panel:** create/open item, run OOSEM requirements workflow, view UModel diagrams
  - **Stage 2 panel:** link Fusion 360 file, trigger export, view CAD model record
  - **Stage 3 panel:** configure domain library blocks, assemble Simscape model, validate
  - **Stage 4 panel:** run analysis, view results plots, link Live Scripts
  - **Stage 5a panel:** configure Simulation 3D scene, launch co-sim, view results
  - **Stage 5b panel:** trigger UE 5.7 asset package export (status/log only)
  - **Narrative panel:** community profile, terrain/environment type, fund balance, project history
- Write `LibraryManager.m` expansion — discovers and loads all wrappers dynamically
- Write `DWM_ProjectManager.m` — creates/opens DWM project database files

**You do:**
- Open the `.mlapp` in App Designer and refine the visual layout
- Test each panel against live tool connections

**Deliverables:** Complete SRSES application code, LibraryManager, ProjectManager

---

### Phase 8 — UE 5.7 Standalone Setup
**Goal:** Define the UE 5.7 project structure, asset organisation, and the office scene C++ scaffolding. Asset creation is your work; the code scaffolding is mine.

**Claude does:**
- Write UE 5.7 C++ project scaffolding:
  - `ADWMWorldGameMode` — master game mode with narrative state machine
  - `ADWMPlayerController` — handles world navigation, interaction, UI
  - `ADWMNarrativeManager` — tracks story progress, community state, fund balance
  - `ADWMCommunityWorld` — level script base class; loads terrain + environment assets based on community profile
  - `ADWMOfficeSceneActor` — manages office scene flow: representative introduction → terrain selection → environment selection → deposit confirmation
  - `UDWMTerrainSelectorWidget`, `UDWMEnvironmentSelectorWidget`, `UDWMDepositWidget` — UMG widget C++ bases for the three office UI moments
  - `FDWMCommunityProfile` struct — terrain type, environment type, fund balance, completed projects list
  - `ADWMItemActor` — base class for all items placed in the community world after pipeline completion
- Define the recommended UE 5.7 content folder structure:
  - `/Content/DWM/Terrains/` — one subfolder per terrain type
  - `/Content/DWM/Environments/` — urban, suburban, smalltown, smallisland, rural
  - `/Content/DWM/Vehicles/` — rail and automotive
  - `/Content/DWM/Infrastructure/` — roads, rail
  - `/Content/DWM/Characters/` — representative NPC, community members
  - `/Content/DWM/Items/` — validated pipeline items (bike and future)
  - `/Content/DWM/UI/` — widgets and HUD assets

**You do:**
- Create the UE 5.7 project and compile the C++ scaffolding
- Populate content folders with terrain and vehicle assets
- Build the office level using the C++ base classes
- Create representative NPC character, skeletal mesh, animations
- Build one reference community world level (e.g. Mountainous + Small Town)

**Deliverables:** UE 5.7 C++ scaffolding, content folder specification, community world template

---

### Phase 9 — Reference Example: Bike End-to-End
**Goal:** Complete the bike example through all five stages, validating every pipeline handoff.

**Claude does:**
- Write the bike OOSEM requirements model (as a data file SRSES can load and push to UModel)
- Write the `DWM_Bike_Analysis.m` Simulink model build script (dynamics, drivetrain via PowerTransmissionLibrary)
- Write the `DWM_Bike_CoSim.m` Simulation 3D configuration script
- Write integration tests: verify each stage handoff produces the expected database records
- Write `docs/bike-example-walkthrough.md` — step-by-step guide for a new contributor

**You do:**
- Run each stage of the bike example in sequence
- Validate physics results (speed, gear ratios, stability)
- Place the validated bike asset in a UE 5.7 community world level

**Deliverables:** Complete bike example, integration tests, walkthrough doc

---

### Phase 10 — Documentation & Contribution Guide
**Claude does entirely:**
- `docs/architecture.md` (final version)
- `docs/workflow.md` (step-by-step with screenshots placeholders)
- `docs/oosem-guide.md` — how to apply OOSEM to a new item
- `docs/adding-a-new-item.md` — end-to-end guide for contributors
- `docs/srses-user-guide.md` — SRSES panel-by-panel user manual
- `docs/ue-asset-pipeline.md` — 5.3 → 5.7 asset migration guide
- `CONTRIBUTING.md`
- API documentation comments across all C# libraries (XML doc comments)

---

## Summary

| Phase | Primary work | Who does most of it |
|---|---|---|
| 0 — Assessment & Architecture | Build audit, schema design, architecture docs | Claude |
| 1 — Foundation Libraries | C# library implementations, DB schema, unit tests | Claude |
| 2 — Stage 1: Requirements | SysML/OOSEM classes, UModelLibrary, SRSES wrappers | Claude (you verify in UModel) |
| 3 — Stage 2: Design Bridge | CAD_Library, Fusion360_Library, SRSES wrappers | Claude (you run in Fusion 360) |
| 4 — Stage 3: Simscape | Domain library block generators, model assembler | Claude (you run in Simulink) |
| 5 — Stage 4: Analysis | MatlabLibrary, analysis workflows | Claude (you run in MATLAB) |
| 6 — Stage 5: Co-sim | SimulationLibrary, UE 5.3 C++ actors, SRSES wrappers | Claude writes C++, you compile/run in UE |
| 7 — SRSES GUI | Complete SRSES application | Claude writes, you refine layout in App Designer |
| 8 — UE 5.7 Scaffolding | C++ project structure, content folder spec | Claude writes C++, you build levels/assets |
| 9 — Bike Example | End-to-end reference | Shared |
| 10 — Documentation | All docs | Claude |

The phases are roughly sequential but Phases 1–5 can be worked in parallel once the Phase 0 architecture is settled. Phases 7, 8, and 10 can proceed concurrently with later engineering phases.
