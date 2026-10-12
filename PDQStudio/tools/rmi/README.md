# `pdq` RMI link type: Simulink ↔ PD Quick requirements

This folder lets Simulink and Stateflow objects link to **PD Quick requirements**. PD Quick owns the requirements. Simulink stores only the PD Quick `RequirementID`, and PD Quick reads the links back to build its traceability view.

There are two routes, and you can use either or both on the same object:

| Route | Link type | Document | Location | Following the link |
|---|---|---|---|---|
| **pdq** | `rmipdqlinktype` (custom) | `*.pdqreq` catalog | `@<RequirementID>` | Opens PD Quick on the requirement, or shows a dialog |
| **Excel** | `linktype_rmi_excel` (built in) | `.xlsx` from PD Quick's Requirements Documents → Excel | `?<RequirementID>` (search text) | Opens the workbook at that row; needs Excel installed |

The Excel route gives reviewers an ordinary spreadsheet, and `rmi report` handles it with no custom code. R2025b's Requirements Toolbox can also import the same workbook (`slreq.import`). PD Quick traces both routes back to the same requirement.

It targets **R2011a** with Simulink Verification and Validation 3.1, and it also runs in **R2025b**, where Requirements Toolbox still supports `rmi register` and `ReqMgr.LinkType`.

## Files

| File | Side | Purpose |
|---|---|---|
| `rmipdqlinktype.m` | MATLAB | The custom link type. Register it once with `rmi register rmipdqlinktype`. |
| `pdq_catalog_read.m` | MATLAB | Reads a `*.pdqreq` catalog that PD Quick exports. |
| `pdq_link.m` | MATLAB | `pdq_link(obj, catalog, id)` adds a pdq link. `pdq_link(obj, catalog, id, 'excel', workbook)` adds an Excel link. Both refuse duplicates and IDs not in the catalog. |
| `pdq_collect_links.m` | MATLAB | Writes every RMI link in a model to a TSV file that PD Quick reads. |
| `pdq_rmi_selftest.m` | MATLAB | End-to-end check. Run it once in each release. |
| `PDQStudio/Services/RmiTraceability.cs` | C# | `RmiRequirementCatalog.Write` / `.DocumentRows`, `RmiLinkReport.Read` / `.Orphans`, `RmiLink.Route` / `.RequirementId`, `PdqUri` |

## How a link is stored

| RMI field | pdq route | Excel route |
|---|---|---|
| `reqsys` | `rmipdqlinktype` | `linktype_rmi_excel` |
| `doc` | The `.pdqreq` catalog | The `.xlsx` workbook |
| `id` | `@<RequirementID>` | `?<RequirementID>` |
| `description` | Requirement title when linked (display only) | Same |

Keep `doc` **relative to the model folder**, for example `requirements\hover.pdqreq`. `RequirementID` is the `Requirements.RequirementID` key in PD Quick's SQLite store, not the editable requirement number.

The Excel route finds its row by searching the workbook for the ID, so the workbook and the catalog must use the same IDs. Both exports now build their rows with `RmiRequirementCatalog.DocumentRows`. Before this change, the Excel export wrote a system requirement's editable `RequirementNumber`, which can differ from its stored key once someone edits it.

The Excel route uses a search-text location, not a cell address like `$A5`. A cell address breaks as soon as PD Quick regenerates the workbook with rows in a different order. Search text still finds the row.

The link carries the ID, not the title, so retitling a requirement in PD Quick does not break any links. The ID is plain text inside the model, so links survive the R2011a → R2025b upgrade unchanged.

## File contracts

Both files are UTF-8, tab-separated, one record per line. Inside fields, `\\`, `\t`, `\r` and `\n` are escaped. A line starting with `#` is metadata. R2011a parses them with `fopen(...,'UTF-8')`, `fgetl` and `regexp(...,'split')`, so nothing newer than R2011a is needed.

**Catalog** (`*.pdqreq`), written by PD Quick:

```
#pdq-requirements	1
#project	<ProjectId>	<project name>
#mission	<MissionID>	<mission name>
RequirementID	Kind	Title
<id>	MissionRequirement	<title>
<id>	SystemRequirement	<title>
```

**Links report**, written by `pdq_collect_links`:

```
#pdq-rmi-links	1
#model	<name>	<file>
#release	2011a
SID	ObjectPath	ObjectType	LinkType	Document	Location	Description
```

`SID` (from `Simulink.ID.getSID`) survives block renames and moves, so PD Quick keys traces on it. The report includes Word, Excel and DOORS links too. `RmiLink.RequirementId` is null for those, which lets PD Quick show which objects are still traced to documents outside PD Quick.

## Setup (once per MATLAB installation)

```matlab
addpath('C:\PDQuick\PDQStudio\tools\rmi'); savepath
rmi register rmipdqlinktype
pdq_rmi_selftest        % expect: PDQ_RMI_SELFTEST_PASS release=2011a
```

Repeat these steps in R2025b. The `rmi register` setting is stored per release.

## Daily use

1. **In PD Quick:** export the mission's catalog next to the model with `RmiRequirementCatalog.Write(path, projectId, projectName, missionId, missionName, store.Load(projectId, missionId))`. For the Excel route, also export the workbook (Requirements Documents → Excel) into the same folder. Re-export both whenever requirements change. IDs stay the same, so existing links keep working.
2. **In Simulink:**
   - **pdq route:** right-click a block → *Requirements* → *Edit/Add Links* → *New*. Set *Document type* to **PD Quick requirement** and browse to the `.pdqreq` file. The *Document index* tab lists every requirement (this is `ContentsFcn`).
   - **Excel route:** link from code so the location is always `?<RequirementID>`:
     ```matlab
     pdq_link(gcb, 'requirements\hover.pdqreq', id, 'excel', 'requirements\hover.xlsx')
     ```
     The link editor's Excel type works too, but you must type the location as search text yourself.
   - **Both:** call `pdq_link` twice, once without and once with `'excel'`.
3. **Follow a link:** right-click → *Requirements* → the link.
   - A pdq link opens PD Quick on the requirement if the `pdq:` URI scheme is registered. Otherwise it shows a dialog with the title, kind and ID.
   - An Excel link opens the workbook and selects the cell that holds the ID.
4. **Trace back:** PD Quick drives MATLAB over COM (`Matlab.Application.7.12` for R2011a, `Matlab.Application.25.2` for R2025b). It runs:
   ```
   cd('<this folder>'); pdq_collect_links('<model>', '<out.tsv>')
   ```
   It then reads the result with `RmiLinkReport.Read`. It does not parse `Execute`'s returned text, because COM `Execute` returns MATLAB errors as ordinary strings. Instead, it checks that `out.tsv` exists and that the text contains `PDQ_RMI_LINKS=`.
5. **Consistency checks:** `RmiLink.Route` is `Pdq`, `Excel` or null. Null covers Word, DOORS, and Excel links by cell or named range. `report.Orphans(catalogIds)` lists links, by either route, to deleted requirements. Requirements with no matching `RmiLink.RequirementId` are untraced. Inside MATLAB, `rmi check <model>` validates documents and IDs through `IsValidDocFcn` and `IsValidIdFcn`.

## Migrating R2011a → R2025b

- R2011a stores links **inside the model** by default. R2025b opens these models with the links intact. To move links into an external `.slmx` file, use *Requirements* → *Save links externally* or `rmidata.export`.
- After the upgrade, run `pdq_collect_links` in both releases and compare the two reports. The `SID`, `LinkType`, `Document` and `Location` columns should match exactly. Run this alongside the back-to-back simulation comparison.

## Not done yet

- **`pdq:` URI handler in PD Quick.** The app needs two pieces:
  - A registry entry: `HKCU\Software\Classes\pdq` with `URL Protocol` and `shell\open\command` = `"...\PDQStudio.exe" "%1"`.
  - Startup handling that passes the argument to `PdqUri.TryParseRequirement` and forwards it to an already-running instance.

  Until both exist, following a link shows a dialog instead.
- **UI wiring.** There is no "Export for Simulink (.pdqreq)" option in the requirements window yet, and no traceability view built on `RmiLinkReport`.
- **Excel route, unverified against R2011a:**
  - The built-in type name `linktype_rmi_excel` and the `?` search-text delimiter come from the documented RMI link types. The C# reader also accepts reqsys `other` with an `.xls`/`.xlsx` document, which is how older releases stored file links.
  - R2011a's Excel link type may accept only `.xls`. If so, open the export in Excel and *Save As* `.xls`; the IDs, and therefore the links, are unchanged.
  - Search text matches substrings. Database IDs are GUIDs, so this is safe. A short hand-typed ID such as `SR-1` could also match inside `SR-10`.
  - Following an Excel link (not just creating it) needs Excel. `pdq_rmi_selftest` writes a real workbook when Excel is available, so you can follow the link by hand.
- **Unverified against R2011a.** `ReqMgr.LinkType` property names are written from the documented custom-link-type API. The optional callbacks (`IsValidDocFcn`, `IsValidIdFcn`, `DetailsFcn`) are set inside `try`, so a name R2011a lacks is skipped rather than breaking registration. `pdq_rmi_selftest` is the check, and it needs to be run in real R2011a and R2025b. If anything disagrees, `slvnv_ug.pdf` (R2011a) is the authority.
