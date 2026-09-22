# Related Work — Supporting Software Applications

One of the project goals is the development of supporting software applications that glue the Dream World Maker workflow together (requirements ↔ design ↔ analysis ↔ simulation).

## Location

All in-progress supporting apps live at:

**`F:\DreamWorldMaker\Repos\`**

## Inventory

*Last inventoried: 2026-05-13*

Most libraries are C# / .NET (target frameworks net8.0 and net10.0, solution files in the newer `.slnx` format). SRSES is MATLAB; Fusion360_Library is a Python Fusion 360 add-in. UE_Library5_3 is a C++ Unreal Engine 5.3 project.

### Foundational / cross-cutting (referenced by most other libraries)
| Folder | Stack | Role |
|---|---|---|
| `SystemsEngineeringLibrary` | C# .NET | Core SE primitives (compiled as `SE_Library.dll`, referenced by most other libraries) |
| `CommonObjectsLibrary` | C# .NET | Shared object models |
| `DatabaseLibrary` | C# .NET | Data persistence (SQLite) |
| `ApplicationLibrary` | C# .NET | Application-level scaffolding |
| `SoftwareLibrary` | C# .NET | Software-domain library |

### Stage 1 — Mission & Requirements
*Handles mission and requirements development and management using the **Object-Oriented Systems Engineering Method (OOSEM)**. Requirements are organized around use cases; systems are decomposed through black-box → white-box analysis; logical architectures are mapped to physical implementations — all captured as SysML models in Altova UModel.*
| Folder | Stack | Role |
|---|---|---|
| `SystemsEngineeringLibrary` | C# .NET | Core SE primitives; mission, scenario, and systems analysis models. To be updated to support OOSEM decomposition (use-case-driven requirements, logical→physical architecture mapping). |
| `SysML_Library` | C# .NET | SysML modeling primitives. To be updated to reflect the full OOSEM diagram set: Use Case, Requirements, BDD, IBD, Activity, Sequence, State Machine, Parametric. |
| `UModelLibrary` | C# .NET | Altova UModel COM integration. Programmatic creation of SysML diagrams (Requirements, UseCase, Sequence, StateMachine, Activity, Parametric, IBD, Package). Diagram creation methods currently stubs — need implementation for all OOSEM diagram types. |

### Stage 2 — Design (solid model & drawing)
*Handles solid model and drawing development.*
| Folder | Stack | Role |
|---|---|---|
| `CAD_Library` | C# .NET | Generic CAD abstraction (uses SQLite) |
| `Fusion360_Library` | Python | Fusion 360 add-in / script (`.manifest` + `.py`) |
| `SolidworksLibrary` | C# .NET | SolidWorks integration |

### Stage 3 — Simscape model creation (feeds Simulink)
*ElectricalLibrary, FluidicsLibrary, PowerTransmissionLibrary, and SimscapeLibrary together handle creation of Simscape models that feed into Simulink.*
| Folder | Stack | Role |
|---|---|---|
| `ElectricalLibrary` | C# .NET | Electrical engineering domain models for Simscape |
| `FluidicsLibrary` | C# .NET | Fluidics / hydraulics domain models for Simscape |
| `PowerTransmissionLibrary` | C# .NET | Power transmission / mechanical drivetrain models for Simscape |
| `SimscapeLibrary` | C# .NET + STEP files | Simscape/Simulink bridge; exports multibody assemblies to MathWorks Simscape Multibody Import XML; includes `example_fourbar` reference geometry |

### Stage 4 — Mathematics & Analysis
*Handles mathematics and analysis.*
| Folder | Stack | Role |
|---|---|---|
| `MathematicsLibrary` | C# .NET | Math utilities |
| `MatlabLibrary` | C# .NET | MATLAB integration |
| `MatlabAeroLibrary` | C# .NET | Contains broad `Simulation*.cs` world-modeling classes (Person, Terrain, Vegetation, Vehicle, Scene, Food, Machine, Road, Model, Scenario, Tool, Weapon) |
| `DatcomLibrary` | C# .NET | Datcom aircraft aerodynamics prediction |
| `StructuresLibrary` | C# .NET | Structural analysis |
| `AircraftLibrary` | C# .NET | Aircraft domain models |

### Stage 5 — Simulation
*Handles in-world and co-simulation.*
| Folder | Stack | Role |
|---|---|---|
| `SimulationLibrary` | C# .NET | Simulation core; configures Simulation 3D scenes |
| `UE_Library5_3` | C++ / Unreal Engine 5.3 | **Development co-sim environment.** Connected to Simulink via Simulink 3D Animation (Simulation 3D Scene Configuration + Actor blocks). Where object skeletons, materials, and blueprints are created and validated. Built on the UE5 First Person template; ModelingToolsEditorMode plugin enabled. |
| `UE_Library5_7` *(to be created)* | C++ / Unreal Engine 5.7 | **Standalone production simulation environment.** No live Simulink connection. Imports validated objects (skeletons, materials, blueprints) migrated from UE 5.3. End-user-facing world simulation for any designed item. |

### MATLAB GUI & front-end
| Folder | Stack | Role |
|---|---|---|
| `SRSES` | MATLAB (`.mlapp`, `.m`) — under git | **Primary GUI and front end for the entire DWM workflow.** Calls all C# supporting libraries and COM interfaces (including Altova UModel) to orchestrate each pipeline stage. Current wrappers: `SRSES_SystemsEngineeringLibrary.m`, `SRSES_CADLibrary.m`, `SRSES_ApplicationLibrary.m`, `LibraryManager.m`. Needs wrappers for SimscapeLibrary, MatlabLibrary, SysML_Library, UModelLibrary, and domain libraries. |

### Out of scope (ignored)
Per Hank, the following are not part of the Dream World Maker effort:
- `MissileLibrary`
- `MissileDatcomLibrary2`
- `RocketMotorLibrary`
- `SolidPropulsionToolkit`

## Observations

- Layered architecture: `SystemsEngineeringLibrary` (`SE_Library.dll`) is the base referenced by most other libraries.
- Full five-stage pipeline now represented in code: **Stage 1 — Mission & Requirements** (SystemsEngineeringLibrary, SysML_Library, UModelLibrary) → **Stage 2 — Design** (CAD_Library, Fusion360_Library, SolidworksLibrary) → **Stage 3 — Simscape model creation** (ElectricalLibrary, FluidicsLibrary, PowerTransmissionLibrary, SimscapeLibrary) → **Stage 4 — Mathematics & Analysis** (MathematicsLibrary, MatlabLibrary, MatlabAeroLibrary, DatcomLibrary, StructuresLibrary) → **Stage 5 — Simulation** (SimulationLibrary, UE_Library5_3).
- `MatlabAeroLibrary` name suggests aerospace, but the `Simulation*.cs` classes inside (Person, Vegetation, Food, Road, Vehicle, etc.) are broad world-modeling primitives that align well with DWM's scope.
- Mix of `.sln` (legacy) and `.slnx` (modern XML format) — worth standardizing on `.slnx` eventually. Only SolidPropulsionToolkit (out of scope) still uses `.sln`, so this is essentially already done.
- `SystemsEngineeringLibrary` appears in both the foundational layer and Stage 1 — it serves double duty as the base SE primitive library and as the home of mission/requirements models.
- **SRSES is the GUI and front end** for the entire workflow — it calls all C# libraries and COM interfaces and is the user-facing orchestration layer for every pipeline stage.
- **OOSEM governs Stage 1**: SystemsEngineeringLibrary, SysML_Library, and UModelLibrary are to be updated to implement the Object-Oriented Systems Engineering Method — use-case-driven requirements, black-box → white-box decomposition, logical → physical architecture mapping.
- **Two UE environments with distinct roles**: UE 5.3 is the development co-sim environment (connected to Simulink; where object assets are created). UE 5.7 is the standalone production environment (no Simulink; imports validated assets from 5.3). Object skeletons, materials, and blueprints created in UE 5.3 carry over to UE 5.7.
- **Co-simulation protocol (Stage 4 → 5a):** The Simulink ↔ UE 5.3 bridge uses **Simulink 3D Animation** (MathWorks toolbox — `https://www.mathworks.com/help/sl3d/`). A **Simulation 3D Scene Configuration** block in the Simulink model points to `UE_Library5_3`; **Simulation 3D Actor** blocks drive actor positions/orientations each time step. Lock-step co-simulation — deterministic, MathWorks-native. The `MatlabAeroLibrary` `Simulation*` classes (SimulationScene, SimulationVehicle, SimulationTerrain, etc.) are the C# data model that SRSES uses to configure scenes, directly matching the Simulation 3D vocabulary.

## TODO when revisited

- [ ] Confirm purpose / status of each library (descriptions are inferred from names — Hank to verify)
- [ ] Note which are buildable today and which are stubs
- [ ] Map each library to the DWM workflow stage(s) it primarily supports
- [ ] Decide naming convention (some have `_Library`, some `Library` suffix)

## Layout note

`Repos/` sits inside the project tree alongside `requirements/`, `design/`, etc. Each supporting app is its own subfolder. Most are independent C# solutions today; whether to consolidate into a single solution / monorepo is an open question.
