# UavOosemSeed: load an OOSEM baseline into a PD Quick project

Command-line tool that writes a baseline file (`uav_baseline.json`) into a PD Quick project through the application's own stores (`MissionsStore`, `RequirementsStore`, `StakeholderPropertyStore`, `SystemsLibraryStore`, `WbsStore`, `WbsElementStore`, `AnalysesStore`, `DatcomAnalysisCatalog`, `SimulationsStore`). Property columns and JSON exports are therefore written exactly as the UI writes them.

The baseline for the UAV monitoring project lives in the DWMStudio repository under `UAV_Monitoring/baseline/`. A copy is kept in `PDQStudio.Tests/Fixtures/uav_baseline.json` for the tests.

## Commands

```powershell
$tool = "PDQStudio\tools\UavOosemSeed\UavOosemSeed.csproj"
dotnet run --project $tool -- projects
dotnet run --project $tool -- seed   --baseline uav_baseline.json --project <project id>
dotnet run --project $tool -- export --baseline uav_baseline.json --project <project id> --out <model folder>\requirements
dotnet run --project $tool -- umodel --baseline uav_baseline.json --ump <SystemModel.ump> --dry-run
dotnet run --project $tool -- umodel --baseline uav_baseline.json --ump <SystemModel.ump>
```

| Command | What it does |
|---|---|
| `projects` | Lists project IDs and names from `%APPDATA%\PD Quick\worlds.json`. Create the project on the Dashboard first. |
| `seed` | Adds missions, stakeholders with their needs statements, use cases, mission and system requirements, the system hierarchy, the WBS mapped to its system of interest, analysis records and a simulation record. Copies the database to `PDQuick.db.before-uav-seed-<time>` first. |
| `export` | Writes `uav_<mission>.pdqreq` and `uav_<mission>.xlsx` with PD Quick's own exporter, and `requirement_ids.tsv` mapping each requirement number to its `RequirementID`. |
| `umodel` | Creates native UModel diagrams with `SysmlDiagramCreator`: one requirement diagram per mission requirement (deriveReqt, satisfy, verify), a block definition diagram of the system hierarchy and a use case diagram per mission. `--dry-run` lists them without starting UModel. |
| `register` | Registers every `.mdl` and `.slx` in the given folders (separate several with `;`) with the project, the same as **Add to DB** in the MATLAB workspace. Repeating it updates rather than duplicates. |

`--database <path>` overrides the default `%APPDATA%\PD Quick\PDQuick.db` for `seed`, `export` and `register`.

## Behaviour to know

- **Close PD Quick before `seed`.** The tool and the application would otherwise write the same database.
- **Records are matched by name** (requirements by their number). A second run adds only what is missing. It never edits or deletes an existing record, so a changed baseline does not overwrite reviewed records: change those in PD Quick.
- **Requirement titles start with the number** (`SR-T01-01 Report confirmed boundary crossing`), because the list and the exported catalog show the title.
- **System requirements belong to one mission** in PD Quick. A requirement derived from mission requirements in two missions is stored under its own mission and associated only with the mission requirement there; the baseline's trace manifest keeps the full derivation.
- **Allocation** is stored on each system requirement as `AllocatedToPhysical` entries named after the systems.
- **UModel requirement ids** get the creator's `TEMPLATE-` prefix, and every diagram gets its own package, so a system that satisfies requirements in two diagrams appears as two blocks. Consolidate in UModel.
- Designs are not created. Fusion documents are made by the Fusion script and registered through the Designs tab.

## Verification

`dotnet test PDQStudio/PDQStudio.Tests --filter FullyQualifiedName~UavOosemSeeder` runs six tests against a temporary database: record counts and content, second run adds nothing and keeps IDs, another project is untouched, the exported catalog, workbook and ID map agree, and every UModel diagram plan resolves its links.

Not run: the tool on Windows against a live `PDQuick.db`, and the `umodel` command against UModel. The `umodel` command uses the same `SysmlDiagramCreator.Create` call that `OosemTemplateSmoke` exercises.
