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
| `PDQStudio/Services/RmiTraceability.cs` | C# | `RmiRequirementCatalog.Write` / `.DocumentRows` / `.ExportForSimulink`, `RmiLinkReport.Read` / `.Orphans`, `RmiLink.Route` / `.RequirementId`, `PdqUri` |
| `PDQStudio/Services/RmiTraceabilityMatrix.cs` | C# | `RmiTraceabilityMatrix.Build` / `.SaveCsv` (requirements against links), `RmiLinkCollector` (runs `pdq_collect_links` in a MATLAB session) |
| `PDQStudio/Services/PdqUriHandler.cs` | C# | `PdqUriRegistration` (HKCU registry entry), `PdqUriForwarder` (hands a link to the running PD Quick) |
| `PDQStudio/Views/TraceabilityWindow.cs` | C# | The *Simulink Traceability* window |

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

PD Quick also ships a copy of these files next to its exe, in `tools\rmi`. The traceability window uses that copy, so it works even if you haven't run `addpath` yourself.

PD Quick registers the `pdq:` URI scheme for your Windows user every time it starts. No setup is needed, and following a pdq link then opens PD Quick instead of a dialog.

## Daily use

1. **In PD Quick:** on the Requirements tab, choose the mission, then *Create Documents*. Pick one of two formats:
   - **Simulink link catalog (.pdqreq)** for the pdq route.
   - **Simulink catalog and Excel workbook (.pdqreq + .xlsx)** for both routes. This writes `<name>.pdqreq` and `<name>.xlsx` side by side from a single read of the database, so their IDs always match.

   Save next to the model, and re-export whenever requirements change. IDs stay the same, so existing links keep working.
2. **In Simulink:**
   - **pdq route:** right-click a block → *Requirements* → *Edit/Add Links* → *New*. Set *Document type* to **PD Quick requirement** and browse to the `.pdqreq` file. The *Document index* tab lists every requirement (this is `ContentsFcn`).
   - **Excel route:** link from code so the location is always `?<RequirementID>`:
     ```matlab
     pdq_link(gcb, 'requirements\hover.pdqreq', id, 'excel', 'requirements\hover.xlsx')
     ```
     The link editor's Excel type works too, but you must type the location as search text yourself.
   - **Both:** call `pdq_link` twice, once without and once with `'excel'`.
3. **Follow a link:** right-click → *Requirements* → the link.
   - A pdq link brings PD Quick to the front, switches to the requirement's project, and selects it on the Requirements tab.
     - If PD Quick isn't running, the link starts it.
     - If PD Quick is already running, the new process passes the link to the running one over a per-user named pipe and exits, so you never get a second copy.
     - If the requirement has since been deleted, PD Quick says so.
     - If PD Quick has never been started on this computer, the scheme isn't registered yet, and the link shows MATLAB's dialog with the title, kind and ID instead.
   - An Excel link opens the workbook and selects the cell that holds the ID.
4. **Trace back:** on the Requirements tab, choose *Simulink Traceability*. Browse to the `.slx` or `.mdl` file and choose *Collect from MATLAB*.
   - PD Quick uses the project's selected release (Apps → MATLAB) over COM: `Matlab.Application.7.12` for R2011a, `Matlab.Application.25.2` for R2025b.
   - It runs `pdq_collect_links('<model>', '<temp>.tsv')` inside MATLAB's error guard.
   - Success is judged by the error sentinel and a freshly written file, never by `Execute`'s text, because COM `Execute` returns MATLAB errors as ordinary strings. A stale file from an earlier run is deleted first, so it can't pass for this run's output.
   - If the model wasn't already open, `pdq_collect_links` closes it again afterwards.

   The window lists each requirement with its pdq link count, its Excel link count and the objects linked to it. Untraced requirements are shown in orange. A second table lists links to requirements not in this mission, and links of other kinds (Word, DOORS, Excel by cell).

   - *Open links file...* reads a report collected elsewhere, for example by running `pdq_collect_links` yourself on the machine that has the model.
   - *Save as CSV...* writes the matrix for a review record. Cells are quoted, and text starting with `=`, `+`, `-` or `@` gets a leading `'` so Excel shows it as text instead of running it as a formula.
   - Double-click a requirement to select it in the main window. The traceability window stays open so you can keep working through it.
5. **Consistency checks:** `RmiLink.Route` is `Pdq`, `Excel` or null. Null covers Word, DOORS, and Excel links by cell or named range. `report.Orphans(catalogIds)` lists links, by either route, to deleted requirements. Requirements with no matching `RmiLink.RequirementId` are untraced. Inside MATLAB, `rmi check <model>` validates documents and IDs through `IsValidDocFcn` and `IsValidIdFcn`.

## Migrating R2011a → R2025b

- R2011a stores links **inside the model** by default. R2025b opens these models with the links intact. To move links into an external `.slmx` file, use *Requirements* → *Save links externally* or `rmidata.export`.
- After the upgrade, run `pdq_collect_links` in both releases and compare the two reports. The `SID`, `LinkType`, `Document` and `Location` columns should match exactly. Run this alongside the back-to-back simulation comparison.

## How the `pdq:` handler works

- **Registration.** `PdqUriRegistration.EnsureRegistered` writes `HKCU\Software\Classes\pdq`, with `URL Protocol` and `shell\open\command` = `"<PD Quick.exe>" "%1"`.
  - It rewrites the key only when it's missing or points at a different exe, so the PD Quick build you started most recently wins.
  - Under `dotnet "PD Quick.dll"` it skips registration, because pointing the scheme at `dotnet.exe` would open a console window.
- **Forwarding.** `PdqUriForwarder` uses a `CurrentUserOnly` named pipe whose name includes a hash of the Windows user, so another user's session on the same machine can't send to it or take it over.
  - The running instance answers `OK` and opens the requirement, or answers `BAD` for anything that isn't a single `pdq://requirement/<id>`.
  - The listener reads at most 4 KB per message.
- **Lookup.** `RequirementsStore.Locate` finds the requirement's project, mission and kind by its `RequirementID`, across all projects.

## Not verified yet

- **Windows-only behaviour.** The WPF windows, the registry write and the Windows pipe behaviour can't run on Linux. The app compiles there and the logic underneath is unit-tested, but none of it has been tried on Windows.
- **Traceability against real MATLAB.** The window has not been run against R2011a or R2025b. `pdq_rmi_selftest` exercises the MATLAB half; the C# half is tested against a fake MATLAB session.
- **Excel route, unverified against R2011a:**
  - The built-in type name `linktype_rmi_excel` and the `?` search-text delimiter come from the documented RMI link types. The C# reader also accepts reqsys `other` with an `.xls`/`.xlsx` document, which is how older releases stored file links.
  - R2011a's Excel link type may accept only `.xls`. If so, open the export in Excel and *Save As* `.xls`; the IDs, and therefore the links, are unchanged.
  - Search text matches substrings. Database IDs are GUIDs, so this is safe. A short hand-typed ID such as `SR-1` could also match inside `SR-10`.
  - Following an Excel link (not just creating it) needs Excel. `pdq_rmi_selftest` writes a real workbook when Excel is available, so you can follow the link by hand.
- **Unverified against R2011a.** `ReqMgr.LinkType` property names are written from the documented custom-link-type API. The optional callbacks (`IsValidDocFcn`, `IsValidIdFcn`, `DetailsFcn`) are set inside `try`, so a name R2011a lacks is skipped rather than breaking registration. `pdq_rmi_selftest` is the check, and it needs to be run in real R2011a and R2025b. If anything disagrees, `slvnv_ug.pdf` (R2011a) is the authority.
