# Developing a system with PD Quick and OOSEM

**User guide · 11 October 2026**

Use PD Quick to keep a system's missions, stakeholders, requirements, architecture, designs, analyses, and verification evidence together. Use UModel to describe the system, MATLAB and its companion products to evaluate behavior and physics, Fusion to develop geometry, FEMAP and MYSTRAN to evaluate structure, and Unreal Engine to review the system in its operating or manufacturing environment.

This guide follows the OOSEM categories imported from **OOSEM Steps.xlsx** and the current PD Quick controls. It uses a **UAV** as a worked example; the same sequence applies to a machine, vehicle, factory, or other engineered system. Example thresholds are teaching values, not approved requirements for an aircraft.

OOSEM is iterative: analysis can send you back to a requirement, an interface, or an architecture choice. The [INCOSE OOSEM working group](https://www.incose.org/group/object-oriented-se-method-working-group/) maintains the method. This guide is a practical application workflow, not a reproduction of a book or a claim of compliance with a particular OOSEM edition.

## Contents

1. [Understand the toolchain](#1-understand-the-toolchain)
2. [Set up the project and model](#2-set-up-the-project-and-model)
3. [Analyze stakeholder needs](#3-analyze-stakeholder-needs)
4. [Analyze system requirements](#4-analyze-system-requirements)
5. [Create and complete OOSEM diagrams in UModel](#5-create-and-complete-oosem-diagrams-in-umodel)
6. [Define the logical architecture](#6-define-the-logical-architecture)
7. [Synthesize candidate physical architectures](#7-synthesize-candidate-physical-architectures)
8. [Analyze behavior with MATLAB and Simulink](#8-analyze-behavior-with-matlab-and-simulink)
9. [Model physical systems with Simscape](#9-model-physical-systems-with-simscape)
10. [Develop designs in Fusion](#10-develop-designs-in-fusion)
11. [Analyze structure with FEMAP and MYSTRAN](#11-analyze-structure-with-femap-and-mystran)
12. [Use the MATLAB PDE Toolbox cross-section workflow](#12-use-the-matlab-pde-toolbox-cross-section-workflow)
13. [Review environments and manufacturing in Unreal Engine](#13-review-environments-and-manufacturing-in-unreal-engine)
14. [Verify, compare candidates, and establish a baseline](#14-verify-compare-candidates-and-establish-a-baseline)
15. [Run a first UAV development iteration](#15-run-a-first-uav-development-iteration)
16. [Troubleshooting and file management](#16-troubleshooting-and-file-management)
17. [OOSEM spreadsheet catalog](#17-oosem-spreadsheet-catalog)

## 1. Understand the toolchain

![PD Quick engineering toolchain](images/oosem-guide/toolchain.png)

*Figure 1. PD Quick coordinates records and selected tool actions. Native engineering models remain in their authoring tools. Arrows show the intended workflow, not a promise of automatic synchronization.*

| Work | PD Quick location | Tool and main artifact |
|---|---|---|
| Stakeholders, needs, use cases, scenarios | Missions | Mission and mission-element records; associated JSON |
| Mission and system requirements | Requirements | Requirement records and generated documents |
| System hierarchy and engineering properties | Systems; Systems Library | `SE_System` and its property objects |
| Architecture and behavior descriptions | SysML → Create OOSEM Diagram | UModel `.ump`; Excel workbook for Tables/Fishbone |
| CAD definitions and system associations | Designs | Typed CAD records, JSON, and Fusion documents |
| Analysis bookkeeping | Analysis | Simulink, Mystran, or FEMAP analysis record |
| Interactive analysis and solver work | Apps → relevant tool workspace | MATLAB/Simulink files; FEMAP model; Nastran deck and results |
| Unreal project registration | Simulations | Unreal `.uproject` path and simulation record |
| Equipment layout | Make → Manufacturing Facility… | Unreal level, equipment placements, layout database and JSON |
| Product/work decomposition | WBS | WBS records, elements, and JSON |

**Three different saves matter.** Save PD Quick forms to persist records; save the native model in UModel, Fusion, MATLAB, FEMAP, or Unreal; retain the outputs of an analysis or test. A successful tool launch is not a successful analysis, and a rendered scene is not verification evidence by itself.

**Know the automation boundary.** OOSEM creation populates starter diagrams and records the template in the database/JSON. Later edits in UModel do not automatically rewrite PD Quick system objects. Similarly, a PD Quick parent-assembly association does not by itself insert a Fusion document into another Fusion document. Maintain matching identifiers and review both representations.

## 2. Set up the project and model

### Prepare the applications

Install and activate the tools you intend to use. PD Quick does not supply their licenses. This guide targets the integrated UModel 2026, MATLAB **R2011a or R2025b**, Fusion, FEMAP/MYSTRAN, and Unreal **5.8** workflows. Use the correct installed executable paths rather than assuming another user's paths apply.

1. Open PD Quick. On **Dashboard**, choose **+ New Project**, give the project a clear name and description, then open its card.
2. Use the card's **Rename** action if necessary. Avoid renaming project-owned files manually to achieve the same result.
3. Open **Apps** and each needed tool's workspace. Check the availability/status message and artifact path.
4. On the MATLAB workspace, choose the project's release and executable path, click **Save MATLAB choice**, then **Check connection / toolboxes**. The built-in check reports Simulink, Simscape, UAV Toolbox, and Mapping Toolbox installation/license tests. It does not prove that every optional product is available or that a license seat can be checked out.
5. Start Fusion, sign in to the intended hub, and enable the **DWM Fusion add-in** used by PD Quick's integration.
6. Keep the intended UModel project open when using diagram creation. Save native edits before switching models.

### Establish conventions before drawing

Write a short convention table: system boundary, units, coordinate frame, naming, requirement IDs, model ownership, file versions, and who approves changes. For the UAV example, use metres/seconds/kg in analysis, document CAD units explicitly, and define whether altitude is home-relative or terrain-relative. Use consistent names such as `UAV`, `FlightControl`, and `Airframe` across tools.

On **SysML**, enter a model name/description and click **Create** to create a UModel project; select it and use **Open** to edit it. For a pre-existing `.ump`, use **Add existing UModel project…** in the OOSEM popup. Create these catalog entries first:

- **Set-up Model → Set-up Model**: activity for the modeling process.
- **Set-up Model → Establish Modeling Conventions and Standards**: Excel convention table.
- **Set-up Model → Organize the Model / Model Organization**: package diagram.

In UModel, organize authoritative elements into packages such as Needs, Requirements, Logical Architecture, Physical Architecture, Analysis, and Verification. Generated diagrams initially get separate packages; consolidate and reuse model elements deliberately as the model develops.

**Completion check:** the project opens, tool availability is understood, the UModel project saves/reopens, and conventions define units and ownership.

## 3. Analyze stakeholder needs

### Capture people, needs, and missions

1. On **Missions**, click **Create** and save a mission such as `Survey a defined area`.
2. Select it and click **Add Mission Element**. On **New Element**, choose **Stakeholder**, enter the name and description, and save. Use **Existing Element** to link an existing project stakeholder rather than making a duplicate.
3. Select the stakeholder in **Existing Element**, then click **Edit**. Fill the `SE_Stakeholder` properties. In **Role Properties** and **NeedsStatement Property**, use **New** to enter and save a property record, **Edit** to change the selected record, or **Remove** to unlink it after confirmation.
4. Add relevant **Users**, use cases, mission scenarios, scenes, and stages using the supported element types. In **Edit Use Case**, choose the **Primary Actor** from the project's stakeholders/users and complete the other displayed use-case properties.
5. Record operational conditions, stakeholders' concerns, and what counts as mission success. A need such as “cover the survey area without losing useful data” is broader than an engineering requirement.

### Create the stakeholder analysis views

Use **Analyze Stakeholder Needs** in the OOSEM popup to create the As-Is domain, stakeholder viewpoints/views, enterprise use cases, To-Be domain, mission requirements, and measures-of-effectiveness parametric view. Use **Perform Causal Analysis** for a Fishbone workbook when exploring causes of a problem.

In UModel, replace example actors and blocks with actual operators, maintainers, external systems, and environmental entities. Show the **system boundary**: what the UAV includes and what is external, such as an operator station or communications service. Do not put every external dependency inside the system of interest.

Define **measures of effectiveness (MoEs)** in terms of mission outcomes, for example useful survey coverage or successful mission completion. Record the operating assumptions alongside the metric. Complete the Fishbone and Tables entries in Excel; these are not UModel diagram types in this workflow.

**Completion check:** every important stakeholder has a recorded need, the mission and boundary are clear, and the MoEs can be evaluated.

## 4. Analyze system requirements

1. Select the mission on **Missions**, then open **Requirements**.
2. Use **Create** under **Mission Requirements** for mission-level obligations. Use **Create** under **System Requirements** for measurable system behavior or constraints. Use **Edit** to complete the available properties and associations.
3. Give each requirement a stable identifier, a clear statement, units, operating conditions, a source, and a verification approach. Use **Create Documents** when you need the application's requirements-document workflow.
4. Create the **Analyze System Requirements** OOSEM entries: mission scenario activities, input/output definitions, system context IBD, critical-property sequence/parametric views, black-box specification, operational states, variation table, and design constraints.
5. Review consistency between the requirement records and UModel requirement elements. Copy the same IDs and approved wording into both where no automatic association exists.

| Example requirement | Metric | Verification idea |
|---|---|---|
| Track the planned route under defined test conditions | Maximum horizontal error ≤ 5 m | Simulator run, followed later by flown-log evaluation |
| Maintain cruise terrain clearance | Minimum sampled clearance ≥ 20 m | DEM-based route analysis with stated sampling/coverage limits |
| Meet the allocated mission energy budget | Consumed energy ≤ allocated usable energy | Simscape/electrical model and measured validation |
| Keep a structural mode above the allocated excitation range | Frequency separation criterion in Hz | FEMAP/MYSTRAN modal analysis and physical test |

These are illustrative values; choose limits from the real mission, operating envelope, and design allocation. Distinguish **MoE** (mission usefulness) from **measure of performance (MoP)** (system performance supporting that usefulness).

![Traceability from need through verification](images/oosem-guide/traceability.png)

*Figure 2. A requirement needs a source, a design that satisfies it, and a test with retained evidence. Keep the same IDs across the database and native models.*

**Completion check:** requirements are measurable, externally visible behavior is described, abnormal states are included, and each requirement has a proposed verification method.

## 5. Create and complete OOSEM diagrams in UModel

### Create a populated diagram

1. Open **SysML**, select the intended UModel project, and click **Create OOSEM Diagram**.
2. Choose **OOSEM category**. Select the entry in **Diagrams**; review its Step, Name, and notes.
3. Confirm the **UModel project**. The native **UModel diagram type** is selected from the catalog for a known type.
4. Fill each displayed angle-bracket placeholder. For `<SoI>`, choose/type `UAV`; for `<Node Logical Architecture SubSystem>`, use a real logical subsystem such as `FlightControl`; for `<Component>`, use a component such as `Flight Controller`. Placeholder choices are values, not automatic creation of those system objects.
5. Review **Diagram title** after entering values, then click **Create**.
6. UModel opens the native diagram with starter elements and relationships, and saves the `.ump`. PD Quick records the creation and template representation in its database and JSON.
7. In UModel, edit names, properties, requirement text/IDs, ports, relationships, equations, guards, and documentation. Remove example content that is not applicable. Save in UModel.

Repeated titles receive numeric suffixes; creating again makes a new diagram rather than updating the old one. If creation reports an error/`NeedsReview`, inspect UModel before retrying. Do not treat a partially created diagram as an approved model.

### What each diagram should communicate

| Diagram | Complete it with | Useful native SysML/UML constructs |
|---|---|---|
| Requirements | Approved text/IDs, derivation, design responsibility, tests | `«requirement»`, `«deriveReqt»`, `«satisfy»`, `«verify»`, `«testCase»` |
| Block Definition (BDD) | Types, hierarchy, value properties, interfaces | `«block»`, composition, associations; multiplicities |
| Internal Block (IBD) | Instances/parts, ports, connections, exchanged items | Typed part properties, ports, connectors; reviewed item flows |
| Parametric | A quantitative constraint and bound values with units | `«constraintBlock»`, constraint properties/parameters, binding connectors |
| Use Case | Actors outside the boundary and their goals/interactions | Actors, use cases, associations; justified include/extend relationships |
| Activity | Actions, ordering, decisions, exchanged information | Actions, control/object flows; reviewed guards and partitions |
| Sequence | Participating lifelines, messages, and timing/order | Lifelines, messages, interaction fragments as needed |
| State Machine | Modes, events, guards, failure/recovery transitions | States, transitions, initial/final vertices |
| Package | Ownership, viewpoints, organization, dependencies | Packages and dependencies |

UModel supports the nine SysML diagram kinds used here; [Altova's SysML documentation](https://www.altova.com/manual/UModel/umodelenterprise/umsysml.html) describes them. The templates use native standard constructs where supported, but they are **illustrative starters**. The parametric equation is an example, not an executable analysis connected to MATLAB. The templates do not add an unverified book-specific OOSEM profile. Define and approve a custom profile in UModel if your process requires additional stereotypes.

UModel-safe template identifiers have a `T_` prefix and underscores; original labels are retained in documentation and the saved representation. Review/rename them in accordance with your conventions.

The catalog currently has **53 source rows**: **47 UModel-backed entries** and **6 Excel entries**. Repeated Step + Name keys are grouped while linked source diagram rows remain preserved. See [the full catalog](#17-oosem-spreadsheet-catalog) and [template behavior](OOSEM_DIAGRAM_TEMPLATES.md).

## 6. Define the logical architecture

Describe what the system must do before selecting specific hardware.

1. On **Systems**, click **New System** and create `UAV` with type **SoI**. If modeling the UAV plus operator station and external supporting systems, create a separate **SoS** with an explicit boundary.
2. Select a system and click **Edit Selected System**. Use **Add New Subsystem** to create a SoI, Subsystem, or Configuration Item; use **Add Existing Subsystem** to link a saved one. Save the child and the system form.
3. Add logical responsibilities such as guidance, navigation, control, energy management, and payload operation. Keep functions distinct from their eventual hardware implementation.
4. Create **Define Logical Architecture** diagrams: logical BDDs, functional activities, logical IBDs, and controller state machine. Complete the logical-component table in Excel.
5. Define interface direction, data type, units, rate, validity, and error behavior. Record timing and abnormal cases in activities, sequences, and states.
6. In the Edit System property boxes, use **Add New** for Parameters, Dimensions, Tests, SensorGroups, Controllers, Plants, and Interfaces. Complete the class-specific popup and save. Use **Add Existing Item** to choose a stored object from the corresponding table. The object and system lists/table/JSON are updated through these workflows.

Model the **Plant** as the system being acted on, and the **Controller** as the logic commanding it. For a UAV, a plant can represent airframe/propulsion dynamics and a controller can represent flight-control logic. A property record describes the engineering object; it does not automatically create a Simulink subsystem or an executable model.

**Completion check:** each required behavior is assigned, interfaces are defined, and logical elements are connected without prematurely fixing the physical solution.

## 7. Synthesize candidate physical architectures

1. In **Synthesize Candidate Physical Architectures**, start with **Define Partitioning Criteria** (Excel). Include performance, mass, cost, energy, maintainability, interfaces, manufacturability, and verification effort.
2. Create logical node architecture, node physical decomposition, software/hardware/data package and BDD views, operational procedures, and component specifications as needed.
3. Complete the **Logical to Physical** table: each logical responsibility needs an implementing component and a rationale. Document alternatives, not just the selected design.
4. On **WBS**, click **Create**, enter the decomposition, and use **Map to System** to choose a **SoI or SoS**. The association is committed with **Save**. Open existing WBS records with **Open**.
5. In **Add New Subsystem**, use **Get from WBS** to choose an item. The level filter defaults to **3**; change it when the needed item is at another level. Review the resulting subsystem name/description/type before saving.
6. Add the physical parts to the appropriate system lists and create CAD designs for the elements requiring geometry.

For a UAV candidate, specify airframe, propulsion, flight controller, GPS/compass, communications, battery, and payload. Record mass, inertia, power, mounting, thermal limits, and interfaces. Compare alternative candidates using the same mission and test conditions.

**Completion check:** the selected physical candidate implements the logical responsibilities and has explicit interfaces, component requirements, and a WBS association.

## 8. Analyze behavior with MATLAB and Simulink

### Choose the release and model file

1. Open **Apps → MATLAB / Simulink → Open workspace**. Save the project release/path and check toolboxes.
2. For a legacy model use **R2011a**. For the integrated UAV mission/Mapping workflow use **R2025b**. Work on a copy before converting a legacy model to a newer file format.
3. In the workspace's **Contents**, use **Add to DB**, browse to a supported model file, and save its record. Select the model and click **Open Selected in MATLAB**. This opens the model in the selected interactive release; perform model editing and simulation in MATLAB/Simulink.
4. On **Analysis**, create a named **Simulink** analysis record describing its purpose. This is bookkeeping; creating the record does not build or run an arbitrary analysis model.
5. In MATLAB, check `ver` for all additional products required by your model. Use that release's local help/examples to confirm block names and availability.

### Select toolboxes and blocksets for the question

The products below are choices to evaluate, not a statement that they are all installed, licensed, available in R2011a, or automatically invoked by PD Quick. The [MathWorks product catalog](https://www.mathworks.com/products/alphabetical.html) lists the products; the [aerospace overview](https://www.mathworks.com/help/overview/aerospace-and-defense.html) describes relevant aerospace workflows.

| Product or library | Typical use in system development |
|---|---|
| MATLAB | Parameter calculations, data reduction, plots, scripts, candidate comparison |
| Simulink core blocks | Continuous/discrete dynamics, transfers, integration, logic, buses, signal routing |
| Stateflow | Mode logic, supervisory control, fault-handling state charts |
| Control System Toolbox | Linear model analysis and controller design |
| Simulink Control Design | Model linearization and control tuning |
| Simulink Design Optimization / Optimization Toolbox | Parameter fitting and candidate optimization when available |
| Aerospace Toolbox / Aerospace Blockset | Aerospace calculations and flight-dynamics/environment models |
| UAV Toolbox | Mission/trajectory and flight-log workflows in the integrated R2025b path |
| Mapping Toolbox | DEM/geographic analysis for optional terrain checking |
| Signal Processing Toolbox / DSP System Toolbox | Filtering and signal-processing studies |
| Simulink Test / Requirements Toolbox | Optional native test/requirement workflows; separate from PD Quick's records |
| Simulink Coder / Embedded Coder | Optional generated-code workflows; not automatic firmware deployment from PD Quick |

### Build and evaluate a model

1. Start with the simplest model answering the requirement: command → controller → actuator/plant → sensor → feedback.
2. Set parameters from the system/design baseline; document units, frame conventions, sample periods, initial conditions, and model assumptions.
3. Add disturbances, limits, delays, sensor errors, and failure cases. Give Stateflow modes the same meaning as the reviewed UModel state machine.
4. Run nominal and boundary-condition cases. Log the signals used by the acceptance criteria and compute metrics numerically.
5. Save the model, inputs, solver settings, plots, and metric results under an identifiable run folder. Associate the analysis with its requirement/system using the available property forms and a consistent ID/path convention.

### UAV mission-specific actions

On **Missions**, select a mission and click **Flight plan**. Set the vehicle profile, home location/elevation, speed, cruise altitude, ordered route, clearances, and simulator paths. Use **Export .waypoints**, **Check terrain**, **Preview trajectory**, and **Fly in simulator** as appropriate. Configure ArduPlane/QuadPlane for a corresponding VTOL aircraft rather than assuming the Copter profile is representative.

Terrain checking is enabled by default but may be explicitly skipped for a disabled check, missing DEM, or unavailable Mapping Toolbox; review the saved warning. A completed failed check stops automatic flight. The simulator workflow is local and simulator-only. **Open Mission Planner** is the manual real-aircraft handoff; **Import flight log** records flown evidence. Review Pass/Fail/**Inconclusive**, route completion, error limits, parameter checks, and warnings. Read [UAV waypoint missions](UAV_WAYPOINT_MISSIONS.md) for setup, limitations, and run-history details.

## 9. Model physical systems with Simscape

Use Simscape when interactions between physical domains matter, such as a motor, battery, mechanical load, thermal path, and controller.

![Controller and physical plant model](images/oosem-guide/control-loop.png)

*Figure 3. A conceptual control loop. Signal conversion and units must be explicit at the Simulink/Simscape boundary.*

| Library/product | Example physical subsystem |
|---|---|
| Simscape Foundation | Basic electrical, mechanical, thermal, and fluid components |
| Simscape Electrical | Power supply, motor drive, electrical conversion |
| Simscape Multibody | Rigid-body mechanisms, joints, motion |
| Simscape Driveline | Rotating drivetrain and transmission |
| Simscape Fluids | Hydraulic/pneumatic and fluid systems supported by the chosen release |
| Simscape Battery | Battery pack modeling where available in the installed release |

Modern names and library contents differ from R2011a products. Inspect the actual release's Library Browser and documentation rather than searching for a new product name in an old installation. [MathWorks physical modeling documentation](https://www.mathworks.com/help/overview/physical-modeling.html) explains the domain libraries.

1. Create a Simulink model and add the relevant physical components from the installed libraries.
2. Connect conserving ports correctly and supply the appropriate reference blocks. Each topologically distinct physical network requires a [Solver Configuration block](https://www.mathworks.com/help/simscape/ref/solverconfiguration.html).
3. Feed physical-signal inputs with **Simulink-PS Converter** and return measurements through **PS-Simulink Converter** where needed. Specify conversion units and review filtering/derivatives against the solver needs. See [Simulink-PS Converter](https://www.mathworks.com/help/simscape/ref/simulinkpsconverter.html).
4. Set component values from reviewed system Parameters/Dimensions/material data. Do not assume database values propagate into a block automatically; enter or script that transfer explicitly.
5. Choose solver tolerances and initial conditions. Check conservation, signs, units, and a simple limiting case before adding the full controller.
6. Compare the results against requirements: current limits, available torque, energy, temperature, settling time, or other allocated metrics. Retain quantitative results, not just scope screenshots.

**Completion check:** physical references and solver settings are valid, the nominal model behaves plausibly, and sensitivity/failure cases are recorded.

## 10. Develop designs in Fusion

### Keep project, document, and component distinct

- A **PD Quick project** groups the engineering records.
- A **Fusion project** is a cloud container in a hub.
- A **Fusion design document** contains the saved Part/Assembly design.
- A **component occurrence** is an instance inside an assembly.

Creating a Fusion project alone will not produce a document named `UAV - Assembly` or insert `UAV Airframe` into it.

### Create and associate a design

1. On **Designs**, enter a name/description, choose the model type, and click **Create**.
2. Select the design and click **Edit** to open **Edit Design**. Confirm **Design Type** (`CAD_Part`, `CAD_Assembly`, `CAD_Drawing`, or `CAD_Library`) and complete its displayed scalar properties and bounded object/list properties.
3. Expand **MySystem**, click **Add Existing**, choose the project's appropriate system, and save. The typed design association is persisted with the selected system. Use **Create SE_System** only when a new system is appropriate.
4. For an assembly relationship, expand **MyParentAssembly** and use **Add Existing Assembly** to select the parent. Save the record. This stores the PD Quick relationship; still confirm the actual hierarchy in Fusion.
5. If a Fusion container is needed, use **New Fusion Project** for the selected design or the Fusion App workspace. A new project is created in Fusion's current hub. Reuse the intended existing/current project rather than creating an unnecessary project for every component.
6. In **Edit Design**, **Add to CAD** starts a corresponding Part/Assembly/ Drawing workflow in the linked Fusion project. Complete the Fusion workflow, model the geometry, and **save the document with the intended name**. A drawing needs an existing saved source model. A CAD library is not handled as a Part/Assembly by this action.
7. In Fusion, assign materials, units, constraints/joints, and mass properties. Record approved values back in the PD Quick design/system properties and save.

### Make Airframe a subassembly of UAV - Assembly

1. In Fusion's Data Panel, confirm both **UAV - Assembly** and **UAV Airframe** are saved documents in the intended project.
2. Open **UAV - Assembly** by opening its saved document; selecting a cloud project in the Data Panel is not enough. Confirm the active document title and browser root.
3. With that assembly document active, right-click **UAV Airframe** in the Data Panel and choose **Insert into Current Design**.
4. Position it, confirm insertion, and create the required joints/constraints. Save the parent assembly.
5. Check that the Browser shows Airframe under the parent. Keep PD Quick's parent association consistent.

Autodesk documents [external component insertion/reuse](https://help.autodesk.com/cloudhelp/ENU/Fusion-Assemble/files/GUID-9EDE876B-6A97-47E9-AB87-F27ADFFDCEE9.htm) and [creating assembly components](https://help.autodesk.com/cloudhelp/ENU/Fusion-Assemble/files/GUID-5966BF6B-4135-49B3-B5BF-29A6577C9E72.htm). An empty `Untitled`/`Unsaved` window is not the saved parent document.

Export reviewed geometry for the next tool: STEP for a supported CAD import, STL for the supplied PDE section helpers, and a supported mesh format for Unreal. Keep scale and coordinate assumptions with the export.

## 11. Analyze structure with FEMAP and MYSTRAN

Use FEMAP for preprocessing/postprocessing and MYSTRAN for a supported finite-element solve. MYSTRAN provides linear static, normal-mode, and buckling capabilities; verify supported formulations against the [MYSTRAN project documentation](https://www.mystran.com/). PD Quick's existing MYSTRAN workspace runner reports modal results; it is not a general GUI for every solver sequence.

1. On **Analysis**, create a **FEMAP** or **Mystran** record with the analysis purpose. These records do not generate an FE mesh.
2. Open the **FEMAP** App workspace. Use **Create** to configure a current model record/file, **Edit** for an existing file, and **Import Geometry** for geometry accepted by the installed importer/FEMAP.
3. In FEMAP, simplify the geometry, select element formulations, define material properties, thickness/section properties, and mesh controls. Ensure loads and constraints represent the actual installation.
4. Check units, connectivity, free edges, element quality, mass, rigid-body modes, and boundary conditions. Compare a simple case with a hand calculation.
5. Export a Nastran-compatible deck (`.bdf`/`.dat` as configured). Select supported solution options and output requests in the deck; do not expect the application to infer the load cases from a CAD drawing.
6. In the **MYSTRAN** workspace, confirm the **Artifact** path is that deck and the solver is available. Use its run action. If the workspace still targets a bundled example, change the applicable project/configuration path before running; an Analysis-tab record alone does not retarget it.
7. Read the run status, solver text output, warnings, and requested result files. For modal results, PD Quick reports modes/first frequency when parsed. Review missing/stale outputs before accepting a result.
8. Use the **FEMAP** result-opening workflow for the solved deck/results where supported. Inspect deformations, reactions, stresses or mode shapes as applicable. Record the criterion, metric, margin, deck version, mesh, and output paths.

The typed FEMAP exchange also has programmatic `ImportOpenModel`, `WriteDeck`, and `LoadSolvedDeck` operations. Those library operations are not all separate user-facing buttons. See the [FEMAP integration notes](../README.md#femap_library-typed-femap-models-and-results).

For UAV sizing, optional scripts under `PDQStudio/tools/structures` include `BoomSizing.py` and `FrameDeck.py`; read their [instructions](../PDQStudio/tools/structures/README.md), assumptions, configuration, and verifier results before using their outputs.

**Completion check:** a supported solution completed with fresh outputs, mesh/constraints were reviewed, and a quantitative criterion was evaluated. A plausible stress-color plot alone is insufficient.

## 12. Use the MATLAB PDE Toolbox cross-section workflow

This is a useful **R2011a 2-D section** workflow. The shipped helpers do not import STEP directly and do not generate a 3-D volume mesh.

![CAD to cross-section analysis](images/oosem-guide/pde-workflow.png)

*Figure 4. Export STL from CAD, check the surface, cut a plane, then mesh and solve the resulting 2-D geometry.*

1. Export the relevant geometry from Fusion to STL. Record its coordinate units; STL carries no unit declaration. Convert STEP to STL in CAD first for this helper workflow.
2. Open **Apps → MATLAB / Simulink**, select **R2011a**, and click **Open STL/PDE example**.
3. In MATLAB, edit the example's `stlFile`, `planePoint`, and `planeNormal`. The bundled `part.stl` is a demonstration cube for learning the workflow.
4. Check watertightness/orientation with `stlCheckClosed`. Inspect open-edge locations and correct CAD/mesh defects before relying on a section.
5. Run the section helper and inspect outlines before meshing:

```matlab
addpath('C:\PDQuick\PDQStudio\tools\pde'); % adapt to your installation
report = stlCheckClosed('airframe.stl');
disp(report.message);
[dl, loops, frame, report] = stlSectionToPde( ...
    'airframe.stl', [0 0 10], [0 0 1]);
figure; pdegplot(dl); axis equal;
[p, e, t] = initmesh(dl, 'Hmax', 2);
figure; pdemesh(p, e, t); axis equal;
```

6. Choose a section point and `Hmax` in the STL's units. Check holes/disjoint regions. Offset a tangential/coplanar cutting plane if needed. Refine the mesh and check convergence.
7. Run `exampleStlSection.m` to learn the supplied scalar Poisson solve. Its zero-Dirichlet boundary function is `pdeboundZero.m`. Replace the equation coefficients, boundary conditions, and interpretation with a validated engineering problem before reporting engineering results.
8. Save geometry, mesh, inputs, outputs, and assumptions with the corresponding analysis/test. Read [the PDE helper guide](../PDQStudio/tools/pde/README.md) for tolerances, limitations, and helper tests.

Modern PDE Toolbox also has [STL/STEP `importGeometry`](https://www.mathworks.com/help/pde/ug/pde.pdemodel.importgeometry.html), but that is a different, release-dependent API—not the R2011a helper above. Do not copy modern examples into R2011a unchanged.

## 13. Review environments and manufacturing in Unreal Engine

Use Unreal for operational context, human-scale review, access/visibility, assembly-space review, and manufacturing layout. A scene does not replace a structural, control, or terrain calculation.

### Register and author a scene

1. On **Simulations**, enter the simulation name/description, browse to the intended Unreal `.uproject`, and **Create** its record. The Simulations tab stores Unreal project references, not the UAV SITL runs.
2. Use the **UE 5.8** App card/workspace to open the applicable editor workflow. Author/save the level in Unreal.
3. Import visual geometry in Unreal using a supported mesh pipeline and review materials, collision, origins, scale, and hierarchy. Follow [Epic's static-mesh import guidance](https://dev.epicgames.com/documentation/unreal-engine/importing-static-meshes-in-unreal-engine?lang=en-US): the usual Unreal length unit is centimetres.
4. Place the system in its domain and review operator access, clearances, maintenance, terrain/context, and abnormal-use scenarios. Document findings as changes to needs, requirements, or architecture.

CAD import and numerical trajectory replay are not automatic consequences of registering a `.uproject`. Import assets and configure replay explicitly in the target tools; the current facility bridge is for equipment/scene operations, not a general flight-log player.

### Arrange manufacturing equipment from PD Quick

1. Open **Make → Manufacturing Facility…**. Browse to the intended UE project and click **Install Unreal bridge** if not already installed. Restart Unreal after installing/enabling the plugin.
2. Open the saved level. Enter its package path, e.g. `/Game/DWM/Maps/DWM_Hillside`, and the local MCP endpoint, normally `http://127.0.0.1:8000/mcp`.
3. In Unreal, start MCP with `ModelContextProtocol.StartServer` or enable its auto-start setting. Click **Connect / Inspect** in PD Quick. The bridge validates project/level identity and rejects Play in Editor.
4. Create or select a project manufacturing tool, then **Add equipment instance**. Supply an existing StaticMesh/Actor Blueprint reference path.
5. Set X/Y/Z in **metres**, rotations in **degrees**, visibility, and optional material override. The bridge converts metres to Unreal centimetres. Blank material override preserves existing materials.
6. Select rows and click **Place / Update selected in Unreal**. Inspect the resulting scene. Use **Read positions from Unreal** to import linked actor changes.
7. Use **Arrange selected in rows** only for an initial layout: it starts at `(0,0)`, spacing is centre-to-centre, and it does not check aisle clearance.
8. Save **layout to DB + JSON**, then **Save Unreal level**. These are separate saves; saving the level includes other unsaved edits in that level. Removing a local placement does not delete its Unreal actor.

If equipment looks green/translucent, inspect its assigned materials and Blueprint preview/highlight behavior in Unreal before changing the asset. A material override must point to an actual material; blank does not restore a previous override. See [the facility guide](Unreal-Facility.md) for exact storage and update behavior.

**Completion check:** the correct project/level is open, scale/materials are reviewed, the saved scene corresponds to the saved layout, and review findings have a record.

## 14. Verify, compare candidates, and establish a baseline

The imported spreadsheet concentrates on setup, needs, requirements, logical architecture, and physical synthesis. Add explicit analysis and verification work to finish the development cycle; the catalog does not itself enforce these review gates.

1. Maintain a requirement-to-evidence matrix. For each requirement record the method, acceptance criterion, responsible system/component, analysis/test ID, input baseline, result path, outcome, and reviewer.
2. In **Edit System → Tests**, create or associate an `SE_Test` through **Add New**/**Add Existing Item**. Fill its displayed test properties and keep the requirement/evidence references consistent. Use available verification properties/records where appropriate.
3. In UModel, connect design elements to requirements with **satisfy** and test cases with **verify**. A link states intent; assess the actual result separately.
4. Compare candidates under the same inputs and criteria. Use the OOSEM Excel tables or a project trade-study workbook for weights, assumptions, metrics, and rationale.
5. Distinguish a **failed criterion** from an **inconclusive calculation**. Missing data, a MATLAB error, or an unrepresentative model is not a measured compliance failure. The UAV workflow explicitly records these outcomes; for other analyses document the distinction yourself.
6. Revise requirements, allocation, model parameters, or physical design when justified. Rerun affected analyses and retain the earlier run for traceability.
7. Baseline the selected design with a dated manifest listing the database/JSON snapshot, `.ump`, Fusion document versions, MATLAB model/script versions, FE decks/results, Unreal project/level, requirement IDs, and accepted evidence.

Do not assume a test-list entry automatically executes all test procedures or updates every requirement status. Automatic comparison/evidence exists in the UAV mission workflow; other tool results need deliberate recording and review.

**Baseline checklist**

- [ ] Needs and mission outcomes are agreed.
- [ ] Every allocated requirement has a stable ID and measurable criterion.
- [ ] Logical/physical architecture, interfaces, and system lists agree.
- [ ] Fusion hierarchy and PD Quick parent/system associations agree.
- [ ] Models use documented units, frames, initial conditions, and versions.
- [ ] Analyses have fresh outputs and reviewed assumptions.
- [ ] Failed/inconclusive results are resolved or dispositioned explicitly.
- [ ] Native models, PD Quick records, JSON, and evidence are saved and backed up.

## 15. Run a first UAV development iteration

| Session | Actions | Retained result |
|---|---|---|
| 1: Mission and need | Create the UAV project/mission, operator stakeholder, role, needs, use case; draw As-Is/To-Be domain | Mission/needs records and domain model |
| 2: Requirements | Write route, energy, structural, interface, and failure-mode requirements; create context/state/requirement views | Identified requirements and initial verification matrix |
| 3: Architecture | Create UAV SoI, FlightControl/Propulsion/Airframe elements, plant/controller/sensors/interfaces; map WBS | Logical/physical allocation and system hierarchy |
| 4: Design and analysis | Create UAV - Assembly and UAV Airframe designs/documents; insert Airframe; build simple controller/plant model; solve a supported structural case | CAD hierarchy, metrics, and model files |
| 5: Mission and environment | Configure a representative UAV flight profile; preview/check/fly in simulator; review the Unreal context/factory | Simulated evidence with warnings and saved scene |
| 6: Review | Compare every metric to its approved criterion, revise, rerun, baseline | Reviewed requirement-to-evidence matrix |

Start with a small demonstrator and a few requirements. Add model detail only when it improves a design decision or verifies a requirement.

## 16. Troubleshooting and file management

| Symptom | Check and next action |
|---|---|
| Button is disabled | Select the appropriate list item, finish a busy operation, and read status/availability text |
| OOSEM popup has no UModel target | Create a SysML project or register an existing `.ump` in the popup |
| Diagram has generic elements | This is the starter template; replace examples and reuse authoritative model elements in UModel |
| Creation failed after some UModel changes | Inspect the native project and `NeedsReview` record before creating again |
| MATLAB opens the wrong release | Save the release choice; check executable path, COM registration, and reported release |
| Toolbox unavailable | Check installed products and license availability in that release; keep skip warnings with the evidence |
| Add to CAD is unavailable | Confirm an actual linked Fusion project, supported design type, and saved source model for a drawing |
| Fusion project is empty | Finish/save the new design document; a project container has no geometry by itself |
| Airframe is absent from parent | Open the saved parent document and explicitly insert the saved Airframe document |
| MYSTRAN output is unexpected | Check the workspace deck path, solution sequence, model units, warnings, and output timestamps |
| PDE section fails | Check STL closure/orientation, coordinate units, tolerance, cutting plane, and degenerate/tangent geometry |
| Unreal connection fails | Match project/level, restart after plugin installation, start local MCP, and leave Play in Editor |

PD Quick's main application database is normally `%APPDATA%\PD Quick\PDQuick.db`; the project library is `%APPDATA%\PD Quick\worlds.json`. Individual stores write JSON to their configured export paths. OOSEM creations include files under `OOSEM/Created`, and facility layout JSON is under `FacilityLayouts` beside the database. Native UModel paths appear in SysML/workspaces; Fusion documents live in the chosen hub/project.

Record the actual paths shown by your installation. Before taking a complete backup, save external models and close PD Quick so the database is consistent. Back up the database/library, relevant JSON, native models, and result folders together. A JSON export is not a backup of every external model.

Removal behavior differs by tab and linked/shared records. Read the confirmation: removing a PD Quick entry may retain native Fusion/UModel/Unreal files, retained JSON, or shared objects. Do not use Remove as an archive strategy.

## 17. OOSEM spreadsheet catalog

The following table is generated from the bundled catalog derived from **OOSEM Steps.xlsx**. Blank source fields remain shown as “—”; unnamed rows are preserved rather than invented. A “Parametric” type is normalized for readability. Create the entries needed for your system and review, rather than creating all diagrams without a purpose.

| Source row | OOSEM category | Step | Type | Name / diagram title pattern |
|---|---|---|---|---|
| 2 | Set-up Model | Set-up Model | Activity | Set-up Model |
| 3 | Set-up Model | Establish Modeling Conventions and Standards | Tables | — |
| 4 | Set-up Model | Organize the Model | Package | Model Organization |
| 5 | Analyze Stakeholder Needs | — | Activity | Analyze Stakeholder Needs |
| 6 | Analyze Stakeholder Needs | Characterize As-Is System | Block Definition | Structure / Operational Domain As-Is |
| 7 | Analyze Stakeholder Needs | Collect Stakeholder Needs | Package | Viewpoints / &lt;SoI&gt; Stakeholder Viewpoints |
| 8 | Analyze Stakeholder Needs | Collect Stakeholder Needs | Package | Views |
| 9 | Analyze Stakeholder Needs | Perform Causal Analysis | Fishbone | Causal Analysis |
| 10 | Analyze Stakeholder Needs | Specify Mission Requirements | Requirements | Requirements / Mission Requirements |
| 11 | Analyze Stakeholder Needs | Define Enterprise Use Cases | Use Case | Use Cases / &lt;SoI&gt; Use Cases |
| 12 | Analyze Stakeholder Needs | Define To-Be Domain | Block Definition | Structure / Operational Domain To-Be |
| 13 | Analyze Stakeholder Needs | Capture Measures of Effectiveness | Parametric | Analysis Context / &lt;MoE Name&gt; Parametric Diagram |
| 14 | Analyze System Requirements | — | Activity | — |
| 15 | Analyze System Requirements | Define Mission Scenarios | Activity | &lt;Enterprise Use Case&gt; |
| 16 | Analyze System Requirements | Define Mission Scenarios | Block Definition | — / Input and Output Definitions - &lt;Enterprise Use Case&gt; |
| 17 | Analyze System Requirements | Define System Context | Internal Block | Operational Domain / System Context |
| 18 | Analyze System Requirements | Capture Critical System Properties & Constraints | Sequence | &lt;Mission Requirement&gt; |
| 19 | Analyze System Requirements | Capture Critical System Properties & Constraints | Parametric | Measures of Performance |
| 20 | Analyze System Requirements | Specify Black-Box System Requirements | Block Definition | Structure / &lt;SoI&gt; Black Box Specification |
| 21 | Analyze System Requirements | Define System State Machine | State Machine | &lt;SoI&gt; / &lt;SoI&gt; Operational States |
| 22 | Analyze System Requirements | Analyze System Requirements Variation | Tables | — |
| 23 | Analyze System Requirements | Identify System Design Constraints | Requirements | System Design Constraints |
| 25 | Define Logical Architecture | Define Logical Decomposition | Block Definition | &lt;SoI&gt; / &lt;SoI&gt; BDD |
| 26 | Define Logical Architecture | Define Logical Decomposition | Block Definition | Logical Architecture / &lt;SoI&gt; Logical Decomposition |
| 27 | Define Logical Architecture | Define Interaction between Logical Components | Activity | &lt;Functional Requirement&gt; |
| 28 | Define Logical Architecture | Define Interaction between Logical Components | Block Definition | &lt;Functional Requirement&gt; Subsystem / &lt;Functional Requirement&gt; Subsystem BDD |
| 29 | Define Logical Architecture | Define System Logical Internal Block Diagram | Internal Block | Logical Subsystem Composite / &lt;Functional Requirement&gt; Subsystem IBD |
| 30 | Define Logical Architecture | Define System Logical Internal Block Diagram | Internal Block | &lt;SoI&gt; Logical / &lt;SoI&gt; Logical IBD |
| 31 | Define Logical Architecture | Specify Logical Components | Tables | Logical Components |
| 32 | Define Logical Architecture | Define System Controller States | State Machine | System Controller / System Controller State Machine |
| 33 | Synthesize Candidate Physical Architectures | — | Activity | Synthesize Candidate Physical Architectures |
| 34 | Synthesize Candidate Physical Architectures | Define Partitioning Criteria | Tables | Define Partitioning Criteria |
| 35 | Synthesize Candidate Physical Architectures | Define Logical Node Architecture | Block Definition | Node Logical Architecture / &lt;SoI&gt; Logical Nodes |
| 36 | Synthesize Candidate Physical Architectures | Define Logical Node Architecture SubSystem | Block Definition | &lt;Node Logical Architecture SubSystem&gt; / Node Logical Decomposition &lt;Node Logical Architecture SubSystem&gt; |
| 37 | Synthesize Candidate Physical Architectures | Define Logical Node Functional Requirement Activities | Activity | — / &lt;Functional Requirement&gt; - &lt;Node Logical Architecture SubSystem&gt;  to &lt;Node Logical Architecture SubSystem&gt; |
| 38 | Synthesize Candidate Physical Architectures | Define Logical Node Subsystem | Internal Block | — / &lt;SoI&gt; Node Logical - &lt;Node Logical Architecture SubSystem&gt; |
| 39 | Synthesize Candidate Physical Architectures | Define Logical Node Subsystem | Sequence | — / &lt;SoI&gt; Node Logical - &lt;Node Logical Architecture SubSystem&gt; |
| 40 | Synthesize Candidate Physical Architectures | Define Node Physical Architecture | Tables | &lt;Node Logical Architecture SubSystem&gt; / Logical to Physical |
| 41 | Synthesize Candidate Physical Architectures | Define Node Physical Architecture | Block Definition | &lt;Node Logical Architecture SubSystem&gt; / &lt;SoI&gt; Physical Nodes |
| 42 | Synthesize Candidate Physical Architectures | Define Node Physical Architecture | Block Definition | &lt;Node Logical Architecture SubSystem&gt; / &lt;SoI&gt; Node Physical Decomposition - &lt;Node Logical Architecture SubSystem&gt; |
| 43 | Synthesize Candidate Physical Architectures | Define Node Physical Architecture | Activity | &lt;Functional Requirement&gt; &lt;SoI&gt; Node Physical |
| 44 | Synthesize Candidate Physical Architectures | Define Node Physical Architecture | Internal Block | &lt;SoI&gt; Node Physical / &lt;SoI&gt; Node Physical - &lt;Node Logical Architecture SubSystem&gt; |
| 45 | Synthesize Candidate Physical Architectures | Define Software Architecture | Block Definition | &lt;Node Logical Architecture SubSystem&gt; / &lt;SoI&gt; Software |
| 46 | Synthesize Candidate Physical Architectures | Define Software Architecture | Package | — / Layered Software Architecture - &lt;Node Logical Architecture SubSystem&gt; |
| 47 | Synthesize Candidate Physical Architectures | Define Data Architecture | Block Definition | &lt;Node Logical Architecture SubSystem&gt; / &lt;SoI&gt; Persistent Data |
| 48 | Synthesize Candidate Physical Architectures | Define Data Architecture | Package | — / Persistent Data Architecture - &lt;Node Logical Architecture SubSystem&gt; |
| 49 | Synthesize Candidate Physical Architectures | Define Hardware Architecture | Block Definition | &lt;Node Logical Architecture SubSystem&gt; / &lt;SoI&gt; Hardware |
| 50 | Synthesize Candidate Physical Architectures | Define Hardware Architecture | Package | — / Hardware Architecture - &lt;Node Logical Architecture SubSystem&gt; |
| 51 | Synthesize Candidate Physical Architectures | Define Operational Procedures | Block Definition | &lt;Node Logical Architecture SubSystem&gt; / &lt;Node Logical Architecture SubSystem&gt; Procedures |
| 52 | Synthesize Candidate Physical Architectures | Specify Component Requirements | Block Definition | &lt;Node Logical Architecture SubSystem&gt; / &lt;Component&gt; Specifications |
| 53 | Synthesize Candidate Physical Architectures | — | Block Definition | — |
| 54 | — | — | Block Definition | — |
| 55 | — | — | Block Definition | — |

## Related guides

- [Populated OOSEM template behavior](OOSEM_DIAGRAM_TEMPLATES.md)
- [UAV waypoint mission workflow](UAV_WAYPOINT_MISSIONS.md)
- [Unreal manufacturing facility workflow](Unreal-Facility.md)
- [PDE/STL cross-section helpers](../PDQStudio/tools/pde/README.md)
- [Structural sizing scripts](../PDQStudio/tools/structures/README.md)
- [OOSEM catalog provenance and database keys](../tools/OOSEM/README.md)

The illustrations in this guide are original workflow diagrams, not screenshots of the app or solver results. Button names and behavior were checked against the PD Quick source; installed vendor products, license availability, and model-specific capability still need to be checked on the user's machine.
