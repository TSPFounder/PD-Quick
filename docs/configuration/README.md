# Project configuration management

Open a project and choose **Configuration…**. This feature is available in PD Quick and RocketSim. Each application continues to use its own database; no existing model, library reference or engineering file is migrated or replaced.

## Working sequence

1. **Discover Models** reads this project's Designs, FEMAP, SimulinkModel, SysMl, Simulations and FusionProject references. The stable registry GUID survives subsequent configuration edits. Existing registry entries are preserved; changed source paths and removed records are reported by validation. Reconcile those edits explicitly.
2. Register additional dependencies with **Add File** or **Add Folder**. Use a folder for multi-file UModel, MATLAB and Unreal projects. A Simulink file alone does not include its scripts, data dictionaries, referenced models or custom blocks. Add those dependencies explicitly. UE discovery registers the descriptor's containing folder, including Content, Config, Source and Plugins.
3. Set the workspace for relative paths, optional Git repository, and each authoring tool/version. A Fusion project must include an exact external document/version and a local export. The app does not fetch cloud versions automatically. Add one registry entry per versioned Fusion document/export where there are multiple designs.
4. Enter shared parameters and required checks. In **Agent Proposals**, model `ParameterValues` can declare actual input observations. For example, a shared `mass` of `2`, unit `kg`, coordinate system `body` is declared as `"mass": "2|kg|body"`. Values are compared exactly, without unit conversion or automatic extraction from binary models. Missing observations are warnings, not proof of consistency.
5. **Save Configuration** applies one metadata revision. **Record Revisions** hashes all registered files and adds a model revision only when its metadata or file set changes. Review changes before recording them. **Export History** includes prior configuration documents, authors, hashes and run metadata.
6. **Validate** checks SQLite integrity/foreign keys, model references, file hashes, external version metadata, tool versions, parameter observations and required run evidence.
7. For an engineering check, **Capture Run Inputs** before running the engineering tool, then record its name, tool/version, outcome and report. Changed inputs invalidate the run. Reports are user/agent attestations; this feature does not itself open engineering models, execute solvers or certify flightworthiness. Configure required checks such as `UModel opens`, `hover simulation`, `FEMAP mesh` and `UE loads` for baseline acceptance.
8. **Create Baseline** chooses an output folder outside all registered model folders. It copies files and current run reports, uses SQLite's online backup API, checks for concurrent input changes, and records a manifest hash in the application database. Errors block publication; warnings are retained in the manifest. A configured Git repository must have a commit and a clean working tree. Without Git, the package is explicitly a hashed file snapshot.
9. **Verify Selected** checks the manifest against its database hash and verifies every packaged file. Verification detects accidental changes; it is not a cryptographic signature against an attacker able to rewrite both the DB and files.

## Baseline contents and recovery

Each baseline has a GUID directory containing `manifest.json`, `database.sqlite`, `models/<stable-id>/...`, and `runs/<run-id>/...`. The manifest includes project metadata, model identities and locations, shared values, tool versions, run input fingerprints, Git commit (when configured), SHA-256 hashes and byte lengths.

The SQLite snapshot contains the **entire application database**, including other projects and shared systems. Keep packages private unless that scope is appropriate to share. The active DB is never copied as raw bytes while open. Engineering files must be saved by their authoring tools before capture; unsaved UI edits are not included. File and database changes observed during capture cause failure. Failed `.pending-<id>` directories remain available for inspection; they are not listed as valid baselines.

Folder capture excludes `.git`, `.vs`, `Binaries`, `DerivedDataCache`, `Intermediate`, `Saved`, `node_modules`, `bin`, and `obj`. Register any needed outputs in those directories individually. Reparse points/symlinks are refused instead of following external trees. Baselines are local artifact packages; move verified copies to your chosen backed-up storage. No automatic cloud upload or retention deletion is performed.

For recovery, verify the baseline, copy it to a separate recovery workspace, and use the manifest's `models/<id>` mappings to locate files. The SQLite backup preserves original source paths, so reconcile those paths before using the recovered DB in another location. Do not overwrite the live application database as a merge strategy. `ProjectJson` contains the project's dashboard metadata; the dashboard library JSON is separate from SQLite. Recovery is intentionally a reviewed manual operation, not a one-click destructive replacement of all projects.

## Database and agents

Additive migration 1 is tracked in `CM_Migrations`. Future unsupported versions are rejected. New tables are `CM_Projects`, `CM_Changes`, `CM_ModelRevisions`, `CM_Runs`, and `CM_Baselines`. Existing engineering tables are preserved and are included in input fingerprints with their current columns, plus linked mission elements and systems. Configuration history is separate from engineering-record history; complete engineering-record snapshots are retained in baselines.

Use one integration agent to apply reviewed proposals. Other agents work in their own Git branches/worktrees and export configuration JSON. **Load Proposal** only stages metadata for review; **Save Configuration** commits it. The expected project revision must match the current revision; stale proposals fail without overwriting the newer one. SQLite transactions serialize these writes across processes. Existing application stores continue using SQLite transactions/locking; agents must not bypass this workflow with arbitrary SQL or share a writable working DB. This is concurrency control, not an access-control/security boundary.

Large binary models can use versioned baseline storage, or Git LFS. The sibling `gitattributes.example` and `gitignore.example` are templates for the engineering workspace. Merge them into its existing files deliberately, install Git LFS there, and verify the remote supports your storage quota before pushing. No existing files are automatically converted to LFS and no repository is committed or pushed by this feature.

## Agent CLI

Run `dotnet run --project PDQStudio/tools/ConfigurationCli -- <command> <database> <project-id> ...` from the solution root. Use quoted absolute paths. Commands:

| Command | Remaining arguments |
|---|---|
| `export` | output JSON path |
| `discover` | proposal output JSON path; does not apply it |
| `apply` | proposal JSON path, author/agent name |
| `revisions` | none |
| `validate` | none; exit 2 for validation errors |
| `begin-run` | input token output JSON path |
| `record-run` | input token JSON, check name, tool/version, `true` or `false`, report path |
| `baseline` | label, output parent folder |
| `verify` | baseline ID |
| `history` | history output JSON path |

Capture tokens before tool runs, store reports in a separate results directory, and never register the results folder as an input model: otherwise producing results changes the input fingerprint. Reports must identify their own solver settings/results; parameter inputs and registered files are pinned by the token. No CLI command executes proposal code or SQL.
