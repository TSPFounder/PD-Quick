# MIL-STD-881C WBS reference library

Extracted from the user-provided MIL-STD-881C PDF. Its original path and SHA-256
are recorded in the catalog. Appendices A–K preserve all table codes/names;
Appendix L preserves its common-element definitions and section identifiers
(L.3–L.6), including four grouping headings. Whitespace is normalized.

Counts A–L: 78, 47, 116, 109, 46, 406, 60, 90, 97, 83, 59, 82.
Total: 12 WBS reference structures and 1,273 element/group rows.
Every code was independently checked with pypdf and pdfplumber, parent
references validated, and sample pages visually reviewed.

The importer adds rows to WBS and WBS_Element with deterministic IDs, parent
links, source page/order metadata, and JSON exports. It takes a SQLite backup
before importing and rolls back new rows/files on failure. Existing rows/files
are not overwritten. Re-running is safe; --verify checks without writing.

Run with Python 3:
```
python import_mil881c.py "<existing app database path>"
python import_mil881c.py "<existing app database path>" --verify
```

Standard records use the reserved ProjectId `standard:MIL-STD-881C`; they are
shown read-only in every project's WBS tab. Existing project structures stay
project-owned. These references do not prescribe a control account level.
`ElementType=Other` avoids assigning an unsupported mission classification.
The root JSON contains a WbsElements snapshot (separate from the domain
WorkBreakdownStructure.Elements collection, which stores MissionElement).
