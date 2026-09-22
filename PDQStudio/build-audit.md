# C# Library Build Audit — Phase 0

*Audited: 2026-05-13. Method: static analysis of .csproj files (dotnet not available in sandbox — run `dotnet build` on your machine to verify).*

## Environment Requirements

All 20 in-scope libraries target **net10.0** (.NET 10). You must have the **.NET 10 SDK** installed to build any of them. Verify with `dotnet --version`.

---

## Issues to Fix Before Building

### 1. Broken HintPaths — wrong drive letter (D:\ → F:\)
`SimscapeLibrary.csproj` references ElectricalLibrary and FluidicsLibrary via old `D:\DreamWorldMaker\...` paths. These will fail to resolve on the current machine where the repo lives on `F:\`.

**Fix required in:** `SimscapeLibrary\SimscapeLibrary\SimscapeLibrary\SimscapeLibrary.csproj`
```xml
<!-- Change these two HintPaths: -->
<HintPath>D:\DreamWorldMaker\Projects\DotNet\ElectricalLibrary\...\ElectricalLibrary.dll</HintPath>
<HintPath>D:\DreamWorldMaker\Projects\DotNet\FluidicsLibrary\...\FluidicsLibrary.dll</HintPath>
<!-- To: -->
<HintPath>..\..\..\ElectricalLibrary\ElectricalLibrary\ElectricalLibrary\bin\Debug\net10.0\ElectricalLibrary.dll</HintPath>
<HintPath>..\..\..\FluidicsLibrary\FluidicsLibrary\FluidicsLibrary\bin\Debug\net10.0\FluidicsLibrary.dll</HintPath>
```

### 2. Broken HintPath — MathematicsLibrary in ElectricalLibrary
`ElectricalLibrary.csproj` routes its MathematicsLibrary reference through the CAD_Library directory — clearly a copy-paste error.

**Fix required in:** `ElectricalLibrary\ElectricalLibrary\ElectricalLibrary\ElectricalLibrary.csproj`
```xml
<!-- Change: -->
<HintPath>..\..\..\CAD_Library\CAD_Library\CAD_Library\bin\Debug\net10.0\MathematicsLibrary.dll</HintPath>
<!-- To: -->
<HintPath>..\..\..\MathematicsLibrary\MathematicsLibrary\MathematicsLibrary\bin\Debug\net10.0\MathematicsLibrary.dll</HintPath>
```

### 3. COM dependencies — require software installations
Two libraries reference COM type libraries that must be registered on the build machine:

| Library | COM Reference | Requirement |
|---|---|---|
| `SystemsEngineeringLibrary` | `Microsoft.Office.Interop.Word` (via COMReference) | Microsoft Word installed |
| `ApplicationLibrary` | `Microsoft.Office.Interop.Word` (via NuGet package) | NuGet only — no installation needed ✅ |
| `UModelLibrary` | `UModelLib` (GUID: 79b93c80-...) | Altova UModel installed and COM-registered |

**Action:** On the build machine, confirm Word and UModel are installed. If Word is not installed, `SystemsEngineeringLibrary` will not build — the COM reference will need to be replaced with the NuGet `Microsoft.Office.Interop.Word` package (same as ApplicationLibrary uses).

### 4. MatlabAeroLibrary — ALL Simulation*.cs files excluded
Every core DWM world-modeling class is currently excluded from compilation:
`SimulationAnimal`, `SimulationBodyOfWater`, `SimulationBuilding`, `SimulationElectricalDevice`, `SimulationFood`, `SimulationFurniture`, `SimulationMachine`, `SimulationModel`, `SimulationModelElement`, `SimulationPerson`, `SimulationRoad`, `SimulationScenario`, `SimulationScene`, `SimulationTerrain`, `SimulationTool`, `SimulationVegetation`, `SimulationVehicle`, `SimulationWeapon`

These were likely excluded because they had compilation errors (missing types from other libraries). Phase 1 work will fix those errors and re-enable them by removing the `<Compile Remove="..."/>` entries.

### 5. SimulationLibrary — building/structural files excluded
`Beam`, `Ceiling`, `Door`, `Duct`, `Floor`, `Pipe`, `Roof`, `Room`, `Stair`, `StairCase`, `Truss`, `Wall` are excluded. These are structural building elements relevant to DWM's house/building design capability. Same resolution as above — fix and re-enable in Phase 1.

### 6. Circular dependency pattern — resolved via pre-built DLLs
`ApplicationLibrary` → `SystemsEngineeringLibrary` → `ApplicationLibrary` is a circular project dependency. This is resolved by the fact that all references use `HintPath` to pre-built `.dll` files rather than project references — meaning you build each project independently in the correct order, using the existing DLL from the previous build.

**The required build order is documented below.** Do not attempt a parallel or clean build without following this order.

---

## Build Order

Build in this sequence. Each tier must be fully built before the next.

### Tier 1 — No library dependencies
| Library | NuGet packages | COM | Expected result |
|---|---|---|---|
| `MathematicsLibrary` | None | None | ✅ Clean build |
| `CAD_Library` | Newtonsoft.Json, System.Data.SQLite.Core | None | ✅ Clean build after NuGet restore |

### Tier 2 — Depends on Tier 1 only
| Library | Notes |
|---|---|
| `CommonObjectsLibrary` | Depends on CAD_Library, MathematicsLibrary |
| `StructuresLibrary` | Depends on CAD_Library, MathematicsLibrary |
| `DatabaseLibrary` | Depends on CAD_Library, MathematicsLibrary, SystemsEngineeringLibrary ⚠️ — needs SE built first |

### Tier 3 — Core SE layer
| Library | Notes |
|---|---|
| `SystemsEngineeringLibrary` | Depends on ApplicationLibrary (build stub first), CAD_Library, MathematicsLibrary; COM: Word |
| `ApplicationLibrary` | Depends on SystemsEngineeringLibrary; NuGet: Word interop |

*Note: build SystemsEngineeringLibrary first with a minimal ApplicationLibrary stub, then build ApplicationLibrary, then rebuild SystemsEngineeringLibrary fully.*

### Tier 4 — Domain and integration libraries
| Library | Notes |
|---|---|
| `SoftwareLibrary` | |
| `ElectricalLibrary` | Fix MathematicsLibrary HintPath first |
| `FluidicsLibrary` | |
| `PowerTransmissionLibrary` | |
| `AircraftLibrary` | |
| `DatcomLibrary` | |
| `MatlabLibrary` | |
| `SysML_Library` | |

### Tier 5 — Composite libraries
| Library | Notes |
|---|---|
| `SolidworksLibrary` | NuGet packages required |
| `SimscapeLibrary` | Fix D:\ HintPaths first |
| `MatlabAeroLibrary` | Re-enable Simulation*.cs files (Phase 1) |
| `SimulationLibrary` | Re-enable excluded files (Phase 1) |
| `UModelLibrary` | COM: UModelLib (needs Altova UModel installed) |

---

## Summary of Pre-Build Actions Required from You

1. Install **.NET 10 SDK** if not already installed
2. Confirm **Microsoft Word** is installed (for SystemsEngineeringLibrary COM reference), or switch to NuGet Word interop
3. Confirm **Altova UModel** is installed and its COM library is registered (for UModelLibrary)
4. Apply the two HintPath fixes in SimscapeLibrary.csproj and ElectricalLibrary.csproj (Claude will do this)
5. Run `dotnet restore` before first build of CAD_Library, DatabaseLibrary, ElectricalLibrary, SolidworksLibrary

---

## UE 5.7 Note
`UE_Library5_7` already exists in Repos — discovered during audit. The C++ UE projects build via UE's own build system (UnrealBuildTool), not dotnet.
