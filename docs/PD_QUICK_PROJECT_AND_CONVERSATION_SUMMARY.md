# PD Quick: project and conversation summary

Prepared from the PD Quick discussion in this conversation and the F: drive repository, reviewed November 1, 2026. This is a working summary, not a complete audit of every feature or a record of every prior message. RocketSim is mentioned only where it provides useful context.

## What PD Quick is

PD Quick is a Windows desktop systems-engineering application for organizing a project from early mission and requirements work through system architecture, design, analysis, simulation, and manufacturing. It follows an object-oriented systems-engineering approach and integrates with specialized engineering applications rather than attempting to replace them.

The application is a C# WPF application targeting .NET 10. Its project workspace includes **Apps, Missions, Requirements, Systems, Designs, Analysis, Simulations, SysML, WBS, and Make**. A navigation tree can show project content by tab, and users can open supported items from the tree. The sidebar width can be adjusted.

The working source is on **`F:\PDQuick`**. The GitHub repository is [TSPFounder/PD-Quick](https://github.com/TSPFounder/PD-Quick). The separate RocketSim application shares many workflows but has its own F: checkout, data, and repository. In particular, the SPP and Missile Datcom applications were requested for RocketSim only; they should not be assumed to be PD Quick analysis options.

## Main engineering workflows

### Missions, requirements, systems, and components

- Missions and requirements capture the purpose and needs of a project. Requirement links can connect PD Quick and Simulink traceability through the `pdq:` link and MATLAB RMI integration.
- The Systems tab manages systems of interest, systems of systems, configuration items, subsystems, and their relationships. System editors support selecting existing project objects, maintaining parent and subsystem relationships, and linking systems with designs and other objects.
- `SE_System` represents the systems-engineering view. `SE_Component` represents a component in that view; structural elements inherit from it. CAD assemblies and parts represent design objects and can be related to systems or components, rather than making the systems-engineering classes inherit directly from CAD classes.
- The System Libraries window can assemble a hierarchy using classes from multiple libraries, including aircraft, structures, electrical, fluidics, and power transmission. Its available-object tabs share one hierarchy. The system list and relevant pickers have WBS-level filters.
- Aircraft horizontal-stabilizer templates, including elevator, trim, balance-weight, and structural component templates, were requested and added. Their dimensions and configuration are templates that require engineering input, not validated aircraft designs.

### Design and manufacturing

- Designs include CAD assemblies and components. An Edit Design window exposes their properties, parent assemblies, subassemblies, and manufacturing tools. Manufacturing tools are project records and can be selected from existing tools.
- Fusion integration uses the DWM Fusion add-in and the active Fusion design. The **Add to Fusion** workflow adds a design object beneath its parent assembly and checks the selected Fusion project. The Fusion project, the saved Fusion design document, and the assembly objects inside the design are distinct.
- For the internal component containers created by this workflow, the active Fusion document needs to support them: use a **Hybrid Design** when the application requests it. Save the Fusion document after changes. If the add-in is not running, start `DWM_FusionAddIn` in Fusion's Utilities / Add-Ins controls.
- The Make tab includes a manufacturing-facility workflow. The conversation also discussed Arduino, LightBurn, a TinyG CNC router, and a Qidi X-Max II printer as possible manufacturing integrations. Treat those discussions as ideas to evaluate against the actual devices and software, not as evidence of completed machine-control integrations.

### Analysis, simulation, and reports

- The Analysis tab provides models and editors for supported tools such as Simulink, MYSTRAN, and FEMAP. MATLAB release selection and MATLAB/Simulink automation are part of the application; the chosen release, installed products, licensing, and model compatibility matter.
- FEMAP and MYSTRAN support structural analysis. MATLAB PDE Toolbox scripts for reading STL files, checking whether a mesh is closed, and generating planar sections were integrated for a legacy MATLAB workflow. These scripts need the relevant MATLAB/PDE installation and should be validated with the user's geometry.
- Simulations include Unreal Engine project workflows. The Make/facility work also connects to Unreal-oriented layout and visualization features. External Unreal installations and content are not bundled merely because a project references them.
- MATLAB reporting features cover associating a Live Editor script with an analysis, generating a PDF, formal report templates, Simulink model reports, and an Evernote publication workflow. Availability and successful publication depend on installed MATLAB products, accounts, and configuration.

### SysML and OOSEM

The SysML workspace connects to Altova UModel. PD Quick supports native SysML diagram creation and OOSEM-oriented diagram templates intended to provide typical starter elements. The generated diagrams are starting points for the engineer to review and complete, not authoritative finished system models.

The illustrated [OOSEM system development guide](OOSEM_SYSTEM_DEVELOPMENT_GUIDE.md) covers an example process across UModel, MATLAB/Simulink/Simscape, Fusion, FEMAP/MYSTRAN, PDE Toolbox, and Unreal Engine. A [PDF edition](PD_Quick_OOSEM_User_Guide.pdf) is also in the repository.

### Work breakdown structures

WBS records and elements can be created, edited, imported from a spreadsheet, mapped to a system, and browsed by level. The Element Type list includes **Component**, in addition to system and other element types. A WBS element can link to project work items such as designs, analyses, systems, missions, requirements, simulations, and manufacturing tools.

The WBS removal fix removes its element records and work-item links transactionally while retaining the linked project objects and WBS JSON exports. Search controls were added to popup lists; search locates an item in the currently displayed list, so existing filters still apply.

The separate Space System WBS workbook was discussed and revised for spreadsheet editing with a popup, hierarchy formatting, and consistent fonts by level. There are multiple workbook variants; check which version is intended before distributing or replacing one.

## UAV waypoint-mission work

The project contains a UAV waypoint-mission workflow for a project such as **UAV**, including a flight-plan model, waypoint-file interchange, MATLAB-based checks and previews, ArduPilot SITL integration, and flight-log comparison and verification work. The conversation specified one plan per mission and an optional terrain check enabled by default. A simulator-only MAVLink connection was an explicit boundary; direct control of a real aircraft was not authorized by that design.

An ArduPlane/QuadPlane profile and follow-up fixes to route verification, altitude handling, speed, import, and related concerns were requested. Review the implementation and [UAV waypoint documentation](UAV_WAYPOINT_MISSIONS.md) before relying on any particular vehicle profile, flight result, or verification claim. A successful software check is not by itself proof that an aircraft is safe to fly.

## Productivity and collaboration integrations

The discussion led to linked-work integrations for **Todoist, Google Calendar, Evernote, and SharePoint**, as well as MATLAB report publication. These integrations connect project objects to external work or documents; they require the appropriate accounts, authorization, configuration, and service availability. See [productivity integrations](PRODUCTIVITY_INTEGRATIONS.md), [verification notes](PRODUCTIVITY_INTEGRATIONS_VERIFICATION.md), [SharePoint backlog](SHAREPOINT_BACKLOG.md), and [MATLAB reporting](MATLAB_REPORTING.md).

The user also asked about engineering agents managed by other agents. The repository's [multi-agent architecture note](../MULTI_AGENT_ARCHITECTURE.md) describes a proposal and explicitly says that orchestration is **not implemented**. Engineering stage services and external tool integrations should not be confused with autonomous engineering agents.

## Data, build, and operational boundaries

- The default project database is `%APPDATA%\PD Quick\PDQuick.db`; project-library data also uses `%APPDATA%\PD Quick\worlds.json`. The application stores additional JSON exports and tool-specific files. Some model and external application paths can be outside the source tree.
- The F: checkout includes the application and its local source dependencies. A portable build was previously verified; see [portable build notes](../PORTABLE-README.md) and [build verification](../BUILD-VERIFIED.md). Those documents describe verification at their recorded dates, not a new test of every present workflow.
- Open `F:\PDQuick\PD Quick.sln` with Visual Studio and the .NET 10 desktop development workload. The repository README also documents `dotnet build "PD Quick.sln"` and the application project. Engineering applications, credentials, licenses, COM registrations, and cloud services remain separate dependencies.
- Avoid assuming that a successful build proves a live connection to Fusion, MATLAB, FEMAP, UModel, Unreal, or SITL. Several features have focused automated tests, while live verification depends on the local environment. The recent popup-list search change was smoke-tested in WPF but not interactively checked in every popup.

## Conversation milestones

1. Expanded System editing, existing-object selection, Plant and Controller models, and relationships between system records and project objects.
2. Added UAV waypoint mission planning and simulation work, then addressed review findings and introduced an ArduPlane/QuadPlane profile.
3. Integrated systems-engineering and structural models, horizontal-stabilizer templates, component editors, and labeled component illustrations. Added confirmation prompts for removal actions and worked on save/performance problems.
4. Moved development to the F: drive, assembled local dependencies for self-contained source builds, and added electrical, fluidics, power-transmission, and Simscape libraries.
5. Added and revised the System Libraries hierarchy editor, WBS-level filtering, design/subassembly editing, manufacturing tools, and analysis/simulation editors.
6. Created OOSEM/UModel diagram templates and the illustrated user guide. Added project navigation, spreadsheet-based WBS import, and Simulink requirement-link work.
7. Added productivity-service, SharePoint, Live Script, and reporting workflows.
8. Improved project loading after the UAV project became unresponsive, made the navigation pane resizable, and added the Fusion parent/child placement workflow. Troubleshooting established that a Fusion cloud project and a saved design document are different, and that the open document must support the intended component hierarchy.
9. Added WBS work-item links, popup search, safer WBS removal, the Component element type, and moved ManufacturingTools to the bottom of the Edit Design properties.
10. The most recent PD Quick GitHub push recorded in this conversation includes commit `0d1f396` (Component WBS element type), following `fa91ed8` (Fusion placement and WBS workflows). Check Git history and repository status for any newer work.

## Useful starting points

- [PD Quick repository README](../README.md)
- [OOSEM system development guide](OOSEM_SYSTEM_DEVELOPMENT_GUIDE.md)
- [System Libraries](System-Libraries.md)
- [UAV waypoint missions](UAV_WAYPOINT_MISSIONS.md)
- [OOSEM diagram templates](OOSEM_DIAGRAM_TEMPLATES.md)
- [Productivity integrations](PRODUCTIVITY_INTEGRATIONS.md)
- [MATLAB reporting](MATLAB_REPORTING.md)
- [Unreal simulations](Unreal-Simulations.md) and [manufacturing facility](Unreal-Facility.md)
