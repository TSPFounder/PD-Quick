# SysML library object tables

Both applications initialize these tables at startup through SysMlObjectSchema.
The migration is additive and transactional; it does not create sample objects.

| Table | Coverage | Columns |
|---|---|---:|
| SysML_Blocks | SysML_Block and its 10 concrete subclasses | 44 |
| SysML_Diagrams | SysML_Diagram and its 9 concrete subclasses | 35 |

Both use PRIMARY KEY(ProjectId, Id), an ObjectType class discriminator, and
optional SysMlProjectId and OOSEMCreatedDiagramId links. A block uses its
SysML_NamedElement.Id; a diagram requires a caller-assigned stable ID because
SysML_Diagram has no common ID property. These tables are schema infrastructure;
this change does not add an object editor or automatically convert UModel files
or OOSEM creation records into library objects. Optional links are application
references, not enforced foreign keys, because those stores initialize separately.

A concrete object belongs to one row in its family table. Do not insert extra
rows for its base classes. Scalar properties are individual columns; collections,
dictionaries, and nested objects use Json-suffixed TEXT columns. Nullable numeric
properties use REAL/INTEGER; timestamps and URIs use TEXT. ReadOnlyMetadata is
omitted because it is a computed duplicate of Metadata. Subclass-specific fields
remain NULL for other classes. Schema initialization discovers all concrete
subclasses in the SysML_Library assembly and checks for conflicting column types.

Block coverage: SysML_Block, SysML_CommentBlock, SysML_ConstraintBlock,
SysML_DatastoreBlock, SysML_HardwareBlock, SysML_PackageBlock,
SysML_RequirementsBlock, SysML_SoftwareBlock, SysML_TestCaseBlock,
SysML_ViewBlock and SysML_ViewPointBlock. Generic block kinds without their own
class use SysML_Block and its BlockType enum.

Diagram coverage: SysML_Diagram, SysML_BDD_Diagram, SysML_IBD_Diagram,
SysML_RequirementsDiagram, SysML_SequenceDiagram, SysML_UseCaseDiagram,
SysML_PackageDiagram, SysML_ActivityDiagram, SysML_StateMachineDiagram and
SysML_ParametricDiagram. All nine DiagramType values now have a specialized
class; SysML_Diagram remains available for generic use.

The four additional classes provide default/name/name-plus-ItemId constructors:
- Package: Packages and PackageRelationships (containment, imports, dependencies).
- Activity: ActivityNodes, ControlFlows and ObjectFlows. Node kind is stored in
  ExtendedProperties; guards and item types are stored on flow metadata.
- State Machine: States and Transitions. State kind, triggers, guards and effects
  are retained in node/line metadata. This models one flat state-machine graph.
- Parametric: ConstraintProperties, ParameterValues and ParameterBindings.
  Bindings identify a defined constraint parameter and value property by ID.

Helpers register their block/line objects in the inherited collections so
existing generic renderers can traverse them. Cross-diagram flow/transition
endpoints, package containment cycles, and undefined constraint parameters are
rejected. The classes describe models; they do not execute activities, run
state machines, solve equations, or automatically create UModel content.

Existing SysMl rows represent UModel project files. OOSEMTemplates/OOSEMDiagrams
represent template definitions, and OOSEMCreatedDiagrams tracks external outputs.
Those are not library object property tables and remain unchanged. The existing
Requirements table continues to own MissionRequirement/SystemRequirement domain
records; SysML_RequirementsBlock is a separate modeling object with acceptance
criteria and requirement strings. Actors, ports, connectors, parts, requirements,
value properties and lines remain nested properties of these object records;
no redundant independent tables were introduced for them or for service classes.

Tests verify property coverage, project-scoped identity, duplicate rejection,
repeat initialization and preservation of existing application data.
