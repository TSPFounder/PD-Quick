# DWM — First-Time Build Guide

This guide covers the three steps required before the DWM pipeline can run end-to-end:

1. Build all C# libraries with `dotnet build`
2. Compile the UE5.7 C++ module in the Unreal Editor
3. Implement `USaveGame` persistence in a Blueprint subclass of `UDWMNarrativeManager`

---

## Step 1 — Build All C# Libraries

### Prerequisites

- .NET 10 SDK installed and on PATH (`dotnet --version` should print `10.x.x`)
- All `.csproj` files present under `F:\DreamWorldMaker\Repos\`

### Run the build

Open MATLAB and run:

```matlab
DWM_BuildLibraries('F:\DreamWorldMaker\Repos', 'Debug');
```

Or from a terminal in `F:\DreamWorldMaker\Repos`:

```bat
dotnet build DatabaseLibrary\DatabaseLibrary\DatabaseLibrary.csproj --configuration Debug --nologo
dotnet build SystemsEngineeringLibrary\SystemsEngineeringLibrary\SystemsEngineeringLibrary.csproj --configuration Debug --nologo
dotnet build SysML_Library\SysML_Library\SysML_Library\SysML_Library.csproj --configuration Debug --nologo
dotnet build UModelLibrary\UModelLibrary\UModelLibrary\UModelLibrary.csproj --configuration Debug --nologo
dotnet build CAD_Library\CAD_Library\CAD_Library.csproj --configuration Debug --nologo
dotnet build SimulationLibrary\SimulationLibrary\SimulationLibrary.csproj --configuration Debug --nologo
```

### Expected output

Each project should print `Build succeeded.` with 0 errors. DLLs land at:

| Library | DLL location |
|---|---|
| DatabaseLibrary | `Repos\DatabaseLibrary\DatabaseLibrary\bin\Debug\net10.0\DatabaseLibrary.dll` |
| SystemsEngineeringLibrary | `Repos\SystemsEngineeringLibrary\SystemsEngineeringLibrary\bin\Debug\net10.0\SystemsEngineeringLibrary.dll` |
| SysML_Library | `Repos\SysML_Library\SysML_Library\SysML_Library\bin\Debug\net10.0\SysML_Library.dll` |
| UModelLibrary | `Repos\UModelLibrary\UModelLibrary\UModelLibrary\bin\Debug\net10.0\UModelLibrary.dll` |
| CAD_Library | `Repos\CAD_Library\CAD_Library\bin\Debug\net10.0\CAD_Library.dll` |
| SimulationLibrary | `Repos\SimulationLibrary\SimulationLibrary\bin\Debug\net10.0\SimulationLibrary.dll` |

### Verify

```matlab
run('F:\DreamWorldMaker\Repos\SRSES\DWM_Setup.m');
```

All six libraries should show `✓  (built)`. If any show `✗  NOT FOUND`, re-run the build for that project and check for compiler errors.

### Common build errors

**"The SDK 'Microsoft.NET.Sdk' specified could not be found"** — .NET 10 SDK is not installed or not on PATH. Install from https://dotnet.microsoft.com/download/dotnet/10.0.

**"Could not load file or assembly 'System.Data.SQLite'"** — NuGet packages have not been restored. Run `dotnet restore` before `dotnet build`, or add `--no-restore` to suppress the error if packages are already present.

**"Metadata file '...DatabaseLibrary.dll' could not be found"** — A downstream library was built before its dependency. Always build in the order shown above (DatabaseLibrary first).

---

## Step 2 — Compile the UE5.7 C++ Module

### Prerequisites

- Unreal Engine 5.7 installed via the Epic Games Launcher
- Visual Studio 2022 (or later) with the **Game development with C++** workload

### Open the project

1. Navigate to `F:\DreamWorldMaker\Repos\UE_Library5_7\`
2. Double-click `UE_Library5_7.uproject`
3. When prompted to rebuild modules, click **Yes**

Unreal will call UnrealBuildTool automatically. This compiles all C++ source files in `Source\UE_Library5_7\` including the DWM classes.

### Expected output

The editor opens without errors. The Output Log shows:
```
LogInit: Build: ++UE5+Release-5.7-CL-...
...
LogLoad: Took X.Xs to LoadMap
```

The **Content Browser** should show no red error badges on any Blueprint asset.

### Verify the DWM module loaded

Open the **Output Log** (`Window → Output Log`) and search for `DWM`. You should see:
```
LogTemp: DWMNarrativeManager subsystem initialized
```
(This is printed from `UDWMNarrativeManager::Initialize`.)

### Common compile errors

**"'UDWMNarrativeManager' is not a class or namespace name"** — A `#include` is missing. Check that any Blueprint or C++ file that references this class has `#include "DWMNarrativeManager.h"`.

**"unresolved external symbol"** — The module's `Build.cs` is missing a dependency. Open `UE_Library5_7.Build.cs` and confirm `"UMG"`, `"AIModule"`, and `"Json"` are in `PublicDependencyModuleNames`.

**"Cannot open include file: 'DWMCommunityProfile.h'"** — The DWM source files may not be in the module's source directory. Confirm all `DWM*.h` and `DWM*.cpp` files are under `Source\UE_Library5_7\` (or a subfolder included in the build).

---

## Step 3 — Implement USaveGame Persistence (Blueprint)

The C++ class `UDWMNarrativeManager` provides `SaveProgress()` and `LoadProgress()` as stubbed methods — they are declared and called from C++ but the actual `USaveGame` read/write logic is left for a Blueprint subclass. This is intentional: save slot names, serialisation format, and versioning are project-specific.

### Create the save game asset

1. In the **Content Browser**, right-click → **Blueprint Class**
2. Search for `SaveGame` and select it as the parent class
3. Name it `BP_DWMSaveGame`
4. Open `BP_DWMSaveGame` and add the following variables:

| Variable name | Type | Tooltip |
|---|---|---|
| `FundBalance` | `Float` | Community fund balance in dollars |
| `CommissionedItemIds` | `Array of String` | GUIDs of items the community has commissioned |
| `CommissionedItemNames` | `Array of String` | Display names matching the IDs |

### Create the NarrativeManager subclass

1. In the **Content Browser**, right-click → **Blueprint Class**
2. Search for `DWMNarrativeManager` and select it as the parent class
3. Name it `BP_DWMNarrativeManager`
4. Open the Blueprint and override the following functions:

#### Override: `SaveProgress`

```
Event SaveProgress
│
├─ Create Save Game Object (Save Game Class: BP_DWMSaveGame) → SaveObject
├─ Set SaveObject.FundBalance    ← Get FundBalance (self)
├─ Set SaveObject.CommissionedItemIds   ← Get CommissionedItemIds (self)
├─ Set SaveObject.CommissionedItemNames ← Get CommissionedItemNames (self)
└─ Save Game to Slot (SaveGameObject: SaveObject, SlotName: "DWMProgress", UserIndex: 0)
```

#### Override: `LoadProgress`

```
Event LoadProgress
│
├─ Does Save Game Exist? (SlotName: "DWMProgress", UserIndex: 0) → Branch
│   True:
│   ├─ Load Game from Slot (SlotName: "DWMProgress", UserIndex: 0) → LoadObject
│   ├─ Cast to BP_DWMSaveGame → CastResult
│   ├─ Set FundBalance    ← CastResult.FundBalance
│   ├─ Set CommissionedItemIds   ← CastResult.CommissionedItemIds
│   └─ Set CommissionedItemNames ← CastResult.CommissionedItemNames
│   False:
│   └─ (no-op — first run, defaults remain)
```

### Register the Blueprint subsystem

By default, UE uses the C++ `UDWMNarrativeManager` as the subsystem. To use the Blueprint subclass instead:

1. Open **Project Settings → Maps & Modes** (or the relevant Game Instance class)
2. If you have a custom `GameInstance` Blueprint, override `Init` and manually call `GetSubsystem<UDWMNarrativeManager>()` — subsystems auto-register, so no manual registration is needed.

Alternatively, leave the C++ class as-is for co-simulation sessions (where persistence is not required), and only activate the Blueprint subclass in the standalone narrative game build by setting the default GameInstance to one that triggers `LoadProgress` on startup.

### Test persistence

1. Run the game in the editor (PIE)
2. In the **Content Browser**, find `BP_DWMNarrativeManager` and call `SaveProgress` from a test Blueprint or the console: `ke * SaveProgress`
3. Stop and restart PIE — the fund balance and commissioned items should be restored from the save slot

---

## What's Next

With all three steps complete, the full DWM pipeline is operational:

- Run `DWM_Setup` and `DWM_BuildLibraries` check passes → **MATLAB pipeline ready**
- UE5.7 editor compiles without errors → **Co-simulation target ready**
- `BP_DWMSaveGame` and `BP_DWMNarrativeManager` implemented → **Standalone narrative game ready**

See [`adding-a-new-item.md`](adding-a-new-item.md) to walk the first item through the pipeline.
