# DWM engineering reference databases

> ## Ported copy
>
> **This is a copy, not the original.** The catalog was authored in **DWMStudio** and
> ported here on 2026-09-23 from DWMStudio commit `261e91a`, because PD Quick is an
> independent source copy of that workbench and this is workbench reference data.
>
> `dwm_subsystems_r2025b.sql` and `dwm_subsystems_r2025b.sqlite` are **byte-identical** to
> the DWMStudio originals and were deliberately not modified, so the two copies can be
> compared by hash:
>
> ```sh
> sha256sum Databases/dwm_subsystems_r2025b.sqlite   # 7af5c6415cd2adf8...
> sha256sum Databases/dwm_subsystems_r2025b.sql      # 3ff832421d1ab444...
> ```
>
> **Two consequences of that choice.** The `metadata` table still carries
> `repository_selection` naming DWMStudio as the owner, and `source_repository_commit`
> pointing at a DWMStudio commit. Those are accurate as *provenance* and were left alone
> rather than edited, since editing them would fork the data invisibly. Read them as "where
> this came from", not as a claim about where it lives now.
>
> **There is no sync mechanism.** If the DWMStudio catalog changes, this copy does not
> follow. Re-port it the same way and re-check the hashes.
>
> The rest of this file is the DWMStudio README as written, minus one paragraph about
> repository ownership that only made sense there.

## R2025b subsystem catalog

`dwm_subsystems_r2025b.sqlite` records the proposed 25 reusable community
subsystem families and their MathWorks block mappings, including the subsequent
R2025b corrections. It contains 137 distinct block entries (including shared
support blocks), 209 subsystem/block associations, 9 products, 34 source links,
and 10 correction records.

The catalog is not the economy ledger, a UE world package, or an application
migration. No application code automatically loads it yet.

## Scope and confidence

- Target release: MATLAB R2025b. This is not an R2011a catalog.
- Derived from the user's subsystem-list conversation, block mapping, and release
  corrections. It is not an exhaustive inventory of installed MathWorks blocks.
- No MATLAB models were executed. Every block has `runtime_tested = 0`.
- `availability_status` distinguishes documented introduction by R2025b,
  documentation reviewed without an individual release check, and candidate
  entries awaiting verification. Even documented introduction does not validate
  every parameter or behavior of a release-specific model.
- Source URLs are the documentation examined in the conversation; unversioned
  MathWorks pages can later change. Missing source relationships mean no
  individually cited page was supplied for that block, not proof of availability.
- Product assignments identify the library owner or alternatives, not a purchase
  list. Candidate assignments should be checked in the R2025b Library Browser.
- Multiple blocks per subsystem are alternatives and building components, not a
  prescription to instantiate them all together. Avoid duplicate masses,
  friction, and kinematic constraints.
- Composite/custom models remain necessary for machining, welding, extrusion,
  filter clogging, and other detailed process physics.
- The average-value three-phase converter exists in R2025b; its R2026a ENA port
  and rectifier conduction-loss feature are explicitly excluded.

## Schema

| Table/view | Purpose |
| --- | --- |
| `subsystems` | Priority, components, applications, modeling notes |
| `blocks` | Block names, target release, evidence status, limitations |
| `products`, `block_products` | Product catalog and block ownership alternatives |
| `subsystem_blocks` | Many-to-many subsystem/block associations |
| `sources`, `block_sources` | Documentation links and block provenance |
| `corrections` | Changes applied after the R2025b clarification |
| `support_blocks` | Solver, reference, interface, and reuse infrastructure |
| `fluid_domains` | IL, TL, G, MA, 2P definitions |
| `catalog_requirements` | Design-library requirements and modeling cautions |
| `metadata` | Scope, provenance, schema version, repository selection |
| `subsystem_catalog` | Joined view for convenient browsing |

Open the SQLite file in DB Browser for SQLite or another SQLite client. Examples:

```sql
-- Entire catalog in priority order.
SELECT priority, subsystem, block, products, availability_status
FROM subsystem_catalog ORDER BY priority, block;

-- Screw-drive candidates and limitations.
SELECT block, products, modeling_notes, block_notes
FROM subsystem_catalog WHERE priority = 9;

-- Work still needed to validate the release inventory.
SELECT name, availability_status, notes FROM blocks
WHERE availability_status <> 'introduced_by_R2025b_documented';

-- Evidence for a selected block.
SELECT b.name, s.title, s.url FROM blocks b
JOIN block_sources bs ON bs.block_id = b.id
JOIN sources s ON s.id = bs.source_id
WHERE b.name = 'Battery Equivalent Circuit';
```

## Rebuild and validate

The companion `dwm_subsystems_r2025b.sql` contains the complete schema, data,
and view for reviewable changes and recreation. Rebuild into a **new** file:

```sh
sqlite3 rebuilt.sqlite ".read dwm_subsystems_r2025b.sql"
sqlite3 rebuilt.sqlite "PRAGMA integrity_check; PRAGMA foreign_key_check;"
```

Expected: `integrity_check` returns `ok`; `foreign_key_check` returns no rows.
The dump temporarily disables foreign-key enforcement because SQLite dumps
tables alphabetically; it restores enforcement after loading. Clients that edit
the database must enable `PRAGMA foreign_keys=ON` on their own connections.

The database uses DELETE journal mode and schema `user_version = 2`. It is closed
before publication and needs no WAL/SHM companion files. Both the committed
database and an SQL round-trip passed integrity and foreign-key checks; all 25
subsystems have mappings and the recreated logical dump is identical.

When editing the catalog, update the database and SQL export together and repeat
those checks. MATLAB runtime validation is a separate future task.


## Assembly / component classification (schema 2)

Every `blocks` row now has `entry_type` (`assembly` or `component`),
`classification_basis`, and `classification_rationale`. These fields are also
available through `subsystem_catalog`.

- **Assembly:** an interacting mechanism, circuit, combined controller, complete
  system, or model-composition container. Examples: motors, pumps, gear sets,
  H-Bridge, PID Controller, and the refrigeration cycle.
- **Component:** an individual modeled element or atomic function at this catalog
  boundary. Examples: resistors, springs, joints, ideal sensors, and logic blocks.
  Solver/reference/configuration entries are infrastructure components, not
  manufactured parts.

This is a DWM functional classification, not an inspection of MathWorks block
internals or a manufacturing bill of materials. A single Simscape block can
represent an assembly. Conversely, a rigid-body or lumped-source abstraction
is treated as one component even if the real device has multiple parts.

Boundary-dependent cases have explicit rationales: Battery and Battery
(Table-Based) are lumped source components; Battery Equivalent Circuit is a
model assembly of circuit/thermal elements. Neither label implies a particular
cell count. File Solid, MATLAB Function, Chart, and model containers should be
reassessed when their concrete contents and intended boundary are known.
Leadscrew is a screw/nut assembly; Lead Screw Joint is a kinematic component.

All 137 entries are classified. Existing mappings, sources, release status and
runtime-verification flags are preserved. This addition does not certify MATLAB
compatibility or claim a supplier-defined classification.

```sql
SELECT entry_type, COUNT(*) FROM blocks GROUP BY entry_type;

SELECT name, entry_type, classification_rationale
FROM blocks ORDER BY entry_type, name;

SELECT priority, subsystem, block, entry_type, classification_rationale
FROM subsystem_catalog WHERE entry_type = 'assembly'
ORDER BY priority, block;
```
