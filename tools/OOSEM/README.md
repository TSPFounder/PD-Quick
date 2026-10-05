# OOSEM diagram reference catalog

Imported from the user-provided OOSEM Steps.xlsx. The catalog records the
workbook SHA-256, worksheet and original row number. All six source columns
are preserved, including original whitespace and null cells. The separate
Column1 list in column N is a diagram-type legend, not diagram records.

## Tables

- `OOSEMTemplates`: primary key `(Step, Name)`. Key strings have outer
  whitespace removed; missing keys use empty strings. Original values remain
  in the linked diagram's `SourceStep` and `SourceName` fields.
- `OOSEMDiagrams`: 53 diagram rows linked to 47 templates. Primary key is
  `(Step, Name, SourceSheet, SourceRow)` to retain repeated and unnamed rows.
  Includes category, diagram type/name, notes, source workbook/hash and row.
- `OOSEMPlaceholderValues`: one row per template, keyed by `(Step, Name)`.
  Fields are `SoI`, `Enterprise Use Case`, `Functional Requirement`,
  `Mission Requirement`, `MoE Name`, `Node Logical Architecture SubSystem`,
  and `Component`. Values are initially NULL; no values are invented.

Angle-bracket tokens remain literal in diagram definitions. This is a shared
reference catalog in each application's database, not generated UModel files
or per-project diagrams. No token substitution or new UI is added.

Rows 14, 53, 54 and 55 have blank Step and Name and share the blank-key
template but remain four separate linked diagrams. Rows 54/55 have only a
diagram type. Row 24 is a category heading without a diagram type and is not
imported as a diagram. Placeholder values can be populated later. A rerun
preserves those values and refreshes their JSON exports.

## Import and verify

Use Python 3 (standard library only):

```powershell
python tools/OOSEM/import_oosem.py --database "$env:APPDATA/PD Quick/PDQuick.db"
python tools/OOSEM/import_oosem.py --database "$env:APPDATA/PD Quick/PDQuick.db" --verify
# For RocketSim use $env:APPDATA/RocketSim/RocketSim.db.
```

The database must already exist. A SQLite backup is taken before import.
Database writes are transactional and JSON changes are restored on a caught
failure; this does not guarantee a cross-filesystem transaction on power loss.
Existing diagram definitions that differ cause an error, not an overwrite.
Repeated imports do not duplicate rows. Verification is read-only.

JSON lives next to the database under `OOSEM/Templates` (47 files),
`OOSEM/Diagrams` (53 files), and `OOSEM/PlaceholderValues` (47 files).
Filenames use a deterministic SHA-256 of the Step/Name pair to safely handle
angle brackets and other characters invalid in Windows filenames. Each JSON
file includes the human-readable Step and Name. Template files also include
their linked diagrams and placeholder values.

Tests: `python -m unittest discover -s tools/OOSEM -p test_import_oosem.py`.
The importer is explicitly run; application startup does not reimport the catalog.

## Create diagrams from the SysML tab

Choose **Create OOSEM Diagram**, select a project-owned UModel project, an
OOSEM category, then a diagram. Blank-category source rows appear under
Uncategorized. Each diagram is identified by its source row so repeated
Step/Name pairs remain distinguishable.

Placeholder fields are editable dropdowns: choose a saved value or type a new
one. SoI defaults to the current project name; system-related fields also
suggest systems associated with that project. New text is stored as reusable
project-scoped placeholder data, not as a newly created domain/system object.
All required tokens must have values. The resolved diagram title is editable.

Tables and Fishbone route to Microsoft Excel automatically and do not require
or modify a UModel project. Tables creates an editable Excel table with ID,
Name, Description, Value and Notes columns. Fishbone uses the bundled copy of
Spreadsheets/Fishbone Diagram.xlsx, preserving its diagram objects. Both add
an OOSEM Details sheet with the resolved title and placeholder values. The
original template is opened read-only and never overwritten. Created workbooks
are stored in OOSEM/Workbooks/<Id>.xlsx beside the application's database.
The workbook is saved and tracked before Excel opens it visibly. An open
failure reports the saved path; it does not create another workbook.
OOSEMCreatedDiagrams now includes TargetApplication and ArtifactPath; existing
UModel records are migrated without changing their previous project links.

Create uses UModel's COM interface on the UI STA thread, creates and opens a
native diagram, and saves its .ump project. Templates supply diagram metadata
and naming, not diagram nodes or connections. Complete diagram contents in
UModel. Existing duplicate titles receive UModel's unique-title suffix.

OOSEMProjectValues stores reusable values by ProjectId/Field/Value.
OOSEMCreatedDiagrams stores each creation's project and UModel association,
source template/row, chosen type, resulting title, status and JSON snapshot.
Individual JSON exports are beside the database in OOSEM/Created/<Id>.json.
A Pending record is saved before calling UModel, then becomes Created or
NeedsReview. If communication or final persistence fails, inspect UModel
before retrying; native UModel and SQLite cannot share one transaction.

Both applications bundle the catalog, and the popup initializes its tables
and inserts missing reference rows without overwriting existing definitions.
No new UI is required to run the original standalone importer.
