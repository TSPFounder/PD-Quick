# Horizontal stabilizer subassembly templates

The AircraftLibrary HorizontalStabilizer class contains Spars, Ribs, Skins,
Stringers, LeadingEdges, TrailingEdges, Tips, AttachmentFittings, Fasteners,
BondedJoints, TrimMechanisms, BalanceWeights and MyElevators lists.
CreateSubassemblyTemplate makes three named placeholders per list. Structural
objects use StructuresLibrary classes; their template name is MyCAD_Model.Name.
Elevators use AircraftLibrary.Elevator. No dimensions or material are assumed.

Run without arguments to check the template and JSON round trip:

    dotnet run --project PDQStudio/tools/StabilizerTemplates/StabilizerTemplates.csproj

Pass an existing PD Quick or RocketSim database path after -- to add templates
to its existing Left Horizontal Stabilizer and Right Horizontal Stabilizer systems:

    dotnet run --project PDQStudio/tools/StabilizerTemplates/StabilizerTemplates.csproj -- "path/to/application.db"

The tool creates a SQLite backup, typed component tables, HorizontalStabilizer,
StabilizerTemplateItem membership, CAD_Assembly, Designs and SystemDesign rows.
It updates SE_System.MyAssembly, Subassemblies and CAD_Models and the relevant
JSON exports. JSON writes roll back with failed record writes. Already-created
templates are preserved on a repeat run. A database without those two existing
systems is left unchanged. Templates do not create geometry in Fusion.

## Elevator, trim and balance subsystems

After the initial templates exist, run:

    dotnet run --project PDQStudio/tools/StabilizerTemplates/StabilizerTemplates.csproj -- --subsystems "path/to/application.db"

Each stabilizer keeps its existing Elevator1–3, TrimMechanism1–3 and
BalanceWeight1–3 templates. These become nine linked SE_System subsystems.
Each component category contains three ConfigurationItem placeholders:

| Subsystem | Component categories |
| --- | --- |
| Elevator | Spar, Rib, Skin, Hinge, ControlHorn, Fastener |
| Trim mechanism | TrimTab, Actuator, Linkage, Hinge |
| Balance weight | Weight, BalanceArm, Mount, Fastener |

The component objects use Structures types (Spar, Rib, Skin, Fastener and
StructuralElement for the other categories). Each has a CAD model and a
configuration-item assembly. No dimensions, material or working mechanism
are assumed. The objects are templates, not a verified aircraft design.

HorizontalStabilizer also stores ElevatorSubsystems, TrimSubsystems and
BalanceWeightSubsystems as typed lists. SystemSubsystem and ProjectSystem
links make the hierarchy available through the application's Systems tab.
StabilizerSubsystemTemplate and StabilizerSubsystemComponent retain the
association between systems, typed objects and CAD records. System, typed
object, CAD assembly, stabilizer and design tables and JSON are updated.

The migration backs up SQLite before writing, restores replaced JSON on
transaction failure, rejects partial migrations, and preserves edits on
repeat runs. Test on a database copy before applying to an existing library.
Refresh the Systems tab and open either stabilizer's Subsystems group;
open a child subsystem to inspect its component configuration items.

## Engineering component inheritance

`Structures.StructuralElement` now inherits `SE_Library.SE_Component`. The base
class provides ID, Name, Version, Description, an owning MySystem reference,
MyCAD_Model, and Requirements, Interfaces, Parameters and Tests lists. It does
not inherit from SE_System or CAD classes. StructuralElement retains material,
weight, holes and loads. Fastener uses the inherited Name and Version instead
of declaring separate properties. Existing MyCAD_Model JSON keeps its name.
Existing files need no bulk rewrite; the additional properties are available
when objects are next edited and saved. This change does not convert existing
configuration-item system rows into component rows or add a component picker.

Run the inheritance and legacy JSON checks:

    dotnet run --project PDQStudio/tools/StabilizerTemplates/StabilizerTemplates.csproj -- --components

### Updating existing component records

Back up and migrate an existing PD Quick or RocketSim database with:

    dotnet run --project PDQStudio/tools/StabilizerTemplates/StabilizerTemplates.csproj -- --migrate-components "path/to/application.db"

This creates SE_Component and adds inherited property columns to the existing
Structures-derived tables. Existing template keys become component IDs. Names
and descriptions fall back to the CAD model only when unset. Ownership uses
existing system relationships: a configuration item's owning subsystem is its
component owner. OwnerSystemId is a foreign key; MySystem JSON stores an identity
reference rather than expanding the entire system hierarchy. Existing system,
CAD and configuration-item records are retained.

Typed exports and nested structural objects in stabilizer, system and CAD JSON
snapshots receive the inherited fields. Unknown JSON fields and reference IDs
are retained. SQLite backups precede the migration, and replaced JSON is restored
if record publication fails. Completed migrations preserve edits on repeat runs.
A database with no structural records receives the base schema but no invented
objects or JSON files.

Check reloading after migration:

    dotnet run --project PDQStudio/tools/StabilizerTemplates/StabilizerTemplates.csproj -- --verify-components "path/to/application.db"
    python PDQStudio/tools/StabilizerTemplates/verify-components.py "path/to/application.db"

### Shared StructuresLibrary dependency

PD Quick references the external shared StructuresLibrary checkout rather than
vendoring it. The corresponding StructuralElement/Fastener inheritance changes
are included here as `StructuresLibrary-SE_Component.patch`.

For another checkout, add this commit's OOSEM/SE_Component.cs to the shared
SystemsEngineeringLibrary OOSEM folder and rebuild that library first, then apply
this patch from the StructuresLibrary repository root (check before applying):

    git apply --check "path/to/PD-Quick/PDQStudio/tools/StabilizerTemplates/StructuresLibrary-SE_Component.patch"
    git apply "path/to/PD-Quick/PDQStudio/tools/StabilizerTemplates/StructuresLibrary-SE_Component.patch"

Rebuild StructuresLibrary and PD Quick afterward. Already-updated checkouts do
not need the patch again. This does not replace the existing DLL references used
to break the CAD/engineering library dependency cycle. Application databases,
backups and personal JSON exports stay in application data; run the migration
command above to update another installation.

## Editing system components

In Edit System, Components appears directly below Subsystems. The list is loaded
from SE_Component.OwnerSystemId. Add Item opens an editor with a component type
selector (SE_Component or a Structures-derived type). Edit Item opens the selected
object's properties; its type, ID and owning system are managed by the store.
Save updates the component, its structural subtype table when applicable, the
owning system list and both JSON exports in one transaction.

Remove Item asks for confirmation and detaches the object, retaining its record
in the project's catalog. Add Existing lists unattached components in that project.
An object must be detached from its current owner before it can be assigned to
another system. ProjectComponent preserves project scope after detachment.
System.Components snapshots contain engineering identity references; the complete
subtype properties remain in the canonical component record.

To initialize identity lists for already-migrated data on another installation:

    dotnet run --project PDQStudio/tools/StabilizerTemplates/StabilizerTemplates.csproj -- --initialize-component-lists "path/to/application.db"

This creates a SQLite backup and fills missing system component-list snapshots
without changing component IDs or expanding the CAD graph.
