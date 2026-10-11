# Populated OOSEM diagram templates

On the SysML tab, choose **Create OOSEM Diagram**, an OOSEM category and
catalog entry. Fill in the angle-bracket placeholders, select a UModel
project, review the title, and click **Create**. The catalog selects its
native SysML diagram type. UModel opens the populated diagram and saves it.

The app creates starter elements and native relationships rather than an
empty diagram. Each diagram has its own package and the appropriate owning
block, activity, interaction or state machine. Typed parts, requirement
IDs/text, constraint parameters/equations, composition and standard SysML
requirement/binding stereotypes are saved as model data. OOSEM Step/Name
and guidance are shown in a note. UModel requires identifier-safe names;
template identifiers use a `T_` prefix and underscores, while the original
labels are retained in documentation and the JSON representation.

Templates vary by step: domain/context, decomposition, inputs/outputs,
black-box/component specifications, software/hardware/data organization,
stakeholder/setup activities, mission behavior, and controller states.
The current catalog contains 47 UModel-backed entries across nine native
diagram types. Tables and Fishbone retain the Excel workflow (six entries).

These are illustrative starter models. Requirement thresholds, equation
definitions, messages, guards and operating conditions need project-specific
review. They do not claim exact reproduction of a particular book edition
or define unverified OOSEM-specific stereotypes. Existing diagrams are not
rewritten. Existing project systems are not mutated by starter elements.

The database's `OOSEMCreatedDiagrams.SnapshotJson` and the corresponding
`OOSEM/Created/<id>.json` include the template representation (source step,
nodes, links and guidance). Pending intent is recorded before UModel is
called; population/save failures remain `NeedsReview`, never a successful
empty template. Inspect UModel before retrying a failed creation.

Validation:
- OOSEM tests cover every catalog row, distinct step-specific content,
  relationship endpoints, and database/JSON persistence.
- `PDQStudio/tools/OosemTemplateSmoke` creates all 47 native catalog diagrams
  in a fresh temporary UModel project, checks saved content, and reopens it.
  UModel must be installed/activated. Run `dotnet run --project
  PDQStudio/tools/OosemTemplateSmoke/OosemTemplateSmoke.csproj`.
