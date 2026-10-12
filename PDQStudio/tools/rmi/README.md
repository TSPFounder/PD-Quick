# `pdq` RMI link type: Simulink ↔ PD Quick requirements

This folder lets Simulink and Stateflow objects link to **PD Quick requirements**. PD Quick owns the requirements. Simulink stores only the PD Quick `RequirementID`, and PD Quick reads the links back to build its traceability view.

It targets **R2011a** with Simulink Verification and Validation 3.1, and it also runs in **R2025b**, where Requirements Toolbox still supports `rmi register` and `ReqMgr.LinkType`.

## Files

| File | Side | Purpose |
|---|---|---|
| `rmipdqlinktype.m` | MATLAB | The custom link type. Register it once with `rmi register rmipdqlinktype`. |
| `pdq_catalog_read.m` | MATLAB | Reads a `*.pdqreq` catalog that PD Quick exports. |
| `pdq_link.m` | MATLAB | `pdq_link(obj, catalog, id)` adds a pdq link from code. It refuses duplicates and unknown IDs. |
| `pdq_collect_links.m` | MATLAB | Writes every RMI link in a model to a TSV file that PD Quick reads. |
| `pdq_rmi_selftest.m` | MATLAB | End-to-end check. Run it once in each release. |
| `PDQStudio/Services/RmiTraceability.cs` | C# | `RmiRequirementCatalog.Write`, `RmiLinkReport.Read` / `.Orphans`, `PdqUri` |

## How a link is stored

| RMI field | Value |
|---|---|
| `reqsys` | `rmipdqlinktype` |
| `doc` | Path to the `.pdqreq` catalog. Keep it **relative to the model folder**, for example `requirements\hover.pdqreq`. |
| `id` | `@<RequirementID>`. This is the `Requirements.RequirementID` key in PD Quick's SQLite store. |
| `description` | The requirement title at the time of linking. It is for display only. |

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

1. **In PD Quick:** export the mission's catalog next to the model. Call `RmiRequirementCatalog.Write(path, projectId, projectName, missionId, missionName, store.Load(projectId, missionId))`. Re-export it whenever requirements change.
2. **In Simulink:** right-click a block → *Requirements* → *Edit/Add Links* → *New*. Set *Document type* to **PD Quick requirement** and browse to the `.pdqreq` file. The *Document index* tab lists every requirement (this is `ContentsFcn`). Alternatively, link from code with `pdq_link`.
3. **Follow a link:** right-click → *Requirements* → the link. If the `pdq:` URI scheme is registered, PD Quick opens on that requirement. Otherwise a dialog shows the title, kind and ID from the catalog.
4. **Trace back:** PD Quick drives MATLAB over COM (`Matlab.Application.7.12` for R2011a, `Matlab.Application.25.2` for R2025b). It runs:
   ```
   cd('<this folder>'); pdq_collect_links('<model>', '<out.tsv>')
   ```
   It then reads the result with `RmiLinkReport.Read`. It does not parse `Execute`'s returned text, because COM `Execute` returns MATLAB errors as ordinary strings. Instead, it checks that `out.tsv` exists and that the text contains `PDQ_RMI_LINKS=`.
5. **Consistency checks:** `report.Orphans(catalogIds)` lists links to deleted requirements. Requirements with no matching `RmiLink.RequirementId` are untraced. Inside MATLAB, `rmi check <model>` validates documents and IDs through `IsValidDocFcn` and `IsValidIdFcn`.

## Migrating R2011a → R2025b

- R2011a stores links **inside the model** by default. R2025b opens these models with the links intact. To move links into an external `.slmx` file, use *Requirements* → *Save links externally* or `rmidata.export`.
- After the upgrade, run `pdq_collect_links` in both releases and compare the two reports. The `SID`, `LinkType`, `Document` and `Location` columns should match exactly. Run this alongside the back-to-back simulation comparison.

## Not done yet

- **`pdq:` URI handler in PD Quick.** The app needs two pieces:
  - A registry entry: `HKCU\Software\Classes\pdq` with `URL Protocol` and `shell\open\command` = `"...\PDQStudio.exe" "%1"`.
  - Startup handling that passes the argument to `PdqUri.TryParseRequirement` and forwards it to an already-running instance.

  Until both exist, following a link shows a dialog instead.
- **UI wiring.** There is no "Export for Simulink (.pdqreq)" option in the requirements window yet, and no traceability view built on `RmiLinkReport`.
- **Unverified against R2011a.** `ReqMgr.LinkType` property names are written from the documented custom-link-type API. The optional callbacks (`IsValidDocFcn`, `IsValidIdFcn`, `DetailsFcn`) are set inside `try`, so a name R2011a lacks is skipped rather than breaking registration. `pdq_rmi_selftest` is the check, and it needs to be run in real R2011a and R2025b. If anything disagrees, `slvnv_ug.pdf` (R2011a) is the authority.
