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
