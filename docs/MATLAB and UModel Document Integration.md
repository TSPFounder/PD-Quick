# MATLAB, Simulink, and UModel links in project documents

**Proposal for PD Quick and RocketSim**

Add a **Linked Artifacts** panel to the Documents tab and a **Generate Evidence** action to the Calculation Notebook / Reports window. Use the Documents tab to associate editable Word documents with engineering sources. Use the reporting window to generate reproducible Word or PDF evidence from those sources. Both applications can share the integration through `DWM.Shared/Reporting` and their existing MATLAB report entry point.

## Link documents to engineering sources

Give each document link a project ID, document ID, section anchor, artifact type, source locator, and optional requirement ID. Give each published evidence item a source revision or hash and a report or simulation run ID. A document link should open the current engineering source when it resolves. A published report should identify the revision and run that produced its contents. Show missing sources and newer revisions in the Documents tab so users can decide when to refresh.

| Source | Target to store | Evidence to include in Word or PDF |
| --- | --- | --- |
| Simulink | Project-relative model file, model identity, block SID and block path | Model or subsystem diagram, ports, and selected configuration settings |
| Simscape | Model and block target, optional custom `.ssc` file and component name, saved run ID | Physical network diagram, selected component parameters with units, and plots or summaries from saved logs |
| MATLAB | Project-relative `.m` or `.mlx` file, function or section, and revision. Include a line range when useful. | Function reference, selected code excerpt, Live Script output, or a link to the saved notebook and figures |
| UModel | PD Quick or RocketSim diagram record, native project, and diagram identifier where exposed | Captioned diagram snapshot with a link back to its source record |

Use named Word bookmarks for stable section links in the pilot templates. For document navigation, use report hyperlinks to project or repository locations the intended reader can access. Resolve local models and code through the app when the user explicitly opens a link. Use the existing app-specific requirement links for requirement IDs. Where a formal trace is needed, keep the requirement in the project's requirement store and collect the tool-side trace via RMI or Requirements Toolbox. A clickable reference in Word can support navigation without being counted as formal trace evidence. [MathWorks report links](https://www.mathworks.com/help/rptgen/ug/create-links.html) · [Requirements Toolbox link API](https://www.mathworks.com/help/slrequirements/ref/slreq.createlink.html)

For example, an SSDD bookmark can reference a subsystem by its model identity and SID, link to the subsystem's UModel interface diagram, and point to a requirement and its verification result. The published SSDD records the model revision, diagram revision, and verification run used for that issue.

## Extend the existing report pipeline

Both projects already generate formal and Simulink model PDFs through `pdqGenerateReport.m` and store report provenance in `AnalysisReportRun`. Extend the request to accept linked artifacts and an output format. Keep the current PDF workflow and add a DOCX evidence package using MATLAB Report Generator for Word layout and Simulink Report Generator for diagrams and model content. Extend report history to show the DOCX, PDF, and supporting figures together. [MATLAB Report Generator templates](https://www.mathworks.com/help/rptgen/report-templates.html) · [Simulink Report Generator reporters](https://www.mathworks.com/help/rptgenext/ug/report-generation-for-simulink-and-stateflow-elements.html)

Start with an evidence appendix attached to each existing Word document. For templates that benefit from automatic insertion, create a report-ready derivative with named sections for model overview, interfaces, traceability, and evidence. Test the derivative against the existing Word layout. Preview a refresh and replace only the generated content, preserving edited text and section anchors. Issue a new document revision when refreshing a released baseline. [MATLAB Report Generator DOM document and template formats](https://www.mathworks.com/help/rptgen/ug/mlreportgen.dom.document-class.html)

Use the Simulink `Diagram` reporter for the model or selected subsystem. For Simscape, select signals from a saved simulation log and label results with recorded units and the run ID. For MATLAB, reference the source revision and use saved Live Script output or previously exported figures. Keep simulation and code execution as explicit actions. Static report generation should load only approved models because load callbacks can execute. Report templates should display an evidence gap if a source or required toolbox is unavailable. [Simulink Diagram reporter](https://www.mathworks.com/help/rptgenext/ug/slreportgen.report.diagram-class.html) · [Simscape logged simulation data](https://www.mathworks.com/help/simscape/ug/saving-and-retrieving-logged-simulation-data.html) · [MATLAB Live Script export](https://www.mathworks.com/help/matlab/ref/export.html)

Use R2025b for report generation and retain the existing R2011a Verification and Validation workflow for legacy `.mdl` models. Collect legacy RMI links through the current TSV exchange. Attach legacy diagrams and results as saved evidence where needed. If the project also has an upgraded `.slx` copy, verify the correspondence of legacy and upgraded block targets before using modern diagrams as evidence for the legacy requirement links. Test Word bookmark resolution with the installed MATLAB and Word versions. [Requirements Toolbox link API and version history](https://www.mathworks.com/help/slrequirements/ref/slreq.createlink.html)

## Incorporate UModel diagrams

Reuse the existing OOSEM diagram records and native UModel projects. Start with UModel's **Save Diagram as Image** workflow and let users attach the export to the source diagram record. Embed the image with a numbered caption, alt text, and a stable figure ID. Store the source project revision or hash and the export date. Prefer SVG where both the report pipeline and Word render it correctly, with a high-resolution PNG fallback. Use a separate landscape figure page for dense diagrams. [Altova UModel File menu](https://www.altova.com/manual/UModel/UModelenterprise/umfile.html)

After the manual workflow is proven, test whether the installed UModel edition exposes the required image export through COM or whether batch documentation output can supply images that can be mapped reliably to diagram records. Keep manual attachment available for diagrams that the automated path cannot resolve. [Altova UModel command-line interface](https://www.altova.com/manual/UModel/UModelenterprise/umodcommandlineinterface.html) · [Altova UModel COM API](https://www.altova.com/manual/en/api/umodelapi/umodel_api.html)

| Document type | UModel and engineering evidence to include |
| --- | --- |
| Stakeholder Analysis, Mission Needs, and ConOps | System context, use case, activity, or sequence diagrams tied to scenario IDs |
| Mission and System Requirements Specifications | Requirement diagrams and a traceability table with requirement IDs |
| System & Subsystem Design Description | Block definition and internal block diagrams alongside Simulink subsystem diagrams and Simscape networks |
| Software Design Description | Class, sequence, and state machine diagrams linked to MATLAB functions or Stateflow elements |
| Interface Design Description or Specification | Internal block diagrams showing interfaces, with links to the corresponding Simulink ports, buses, or data dictionary |
| Analysis Plan and Analysis Report | Analysis context or parametric diagrams where relevant, linked to assumptions, model revisions, and saved results |
| Integration, Test, and V&V Plans and Reports | Test activities or sequences with requirement IDs. Reports also link to the executed case and archived result. |
| Design Review and Change Impact documents | Baseline or revised diagrams alongside affected requirements, interfaces, and evidence |

## Pair UModel diagrams with executable models

Add an **Implementation Links** view to each OOSEM diagram record in PD Quick and RocketSim. Let users pair individual diagram elements with model elements and open either side. Store the diagram and element IDs where available, the model identity and target locator, the revisions last reviewed, and an optional requirement or test ID. Start with explicit mappings in R2025b. Use System Composer for architecture, class, and sequence views where licensed. For R2011a models, retain the existing model and RMI references and attach snapshots or test results to the same records.

### State machine diagrams and Stateflow

Use the UModel state machine to review intended operating modes and implement the behavior in a Stateflow chart inside the relevant Simulink subsystem. Map states, initial transitions, events, guards, and entry, during, and exit actions. Review transition priority, timing, and parallel state behavior explicitly when the intended execution semantics matter. For a pilot, use a monitoring workflow that enters an alert state after a confirmed event and returns to monitoring after acknowledgement. Exercise the nominal path and a timeout or reset path. In the SSDD, include both views and their mapping. In the V&V report, include expected and observed state transitions and coverage where available. [Stateflow states](https://www.mathworks.com/help/stateflow/ug/states.html) · [Stateflow transitions](https://www.mathworks.com/help/stateflow/ug/create-transitions-between-states.html) · [Stateflow coverage](https://www.mathworks.com/help/slcoverage/ug/types-of-coverage-stateflow.html)

### Internal block diagrams and Simulink

Pair each UModel SysML internal block diagram (IBD) with the corresponding System Composer architecture or Simulink subsystem. Map part properties to component instances or referenced subsystems, ports to model ports, and connectors to the corresponding signal, bus, or physical connections. For Simscape ports, record the physical domain and connection endpoints alongside any applicable interface quantities. Compare endpoints, directions, data types, units, and bus members where available. For an existing Simulink model, consider extracting a System Composer architecture as a starting point, then review it against the UModel IBD. Include the IBD, implementation view, and interface discrepancies in the SSDD or interface specification. [System Composer architecture authoring](https://www.mathworks.com/help/systemcomposer/composition-basics.html) · [Extract architecture from Simulink](https://www.mathworks.com/help/systemcomposer/ug/extract-architecture-from-simulink-model.html) · [System Composer ports](https://www.mathworks.com/help/systemcomposer/ref/port.html)

### Class diagrams and System Composer class views

Use the **System Composer Class Diagram View** of a software architecture as the Simulink-side companion to the UModel UML class diagram. Map software component types and service interfaces to architecture elements and map applicable operations to functions or service methods. Record which UML attributes correspond to interface data or architecture properties. Link implementation classes to the MATLAB `classdef` files when applicable. Track UML inheritance, multiplicity, or other relationships that have no direct implementation mapping as design information in the Software Design Description. Report a paired view and an operation-to-implementation table. [System Composer Class Diagram View](https://www.mathworks.com/help/systemcomposer/ug/class-diagram-view-of-software-architectures.html) · [R2025b System Composer release notes](https://www.mathworks.com/help/releases/r2025b/pdf_doc/systemcomposer/rn.pdf)

### Sequence diagrams and System Composer sequence views

Create a **System Composer sequence diagram** for each selected UModel scenario. Map lifelines to architecture components, external interactions to gates where appropriate, and messages to the corresponding signals, messages, or service calls. Review alternate paths, loops, and timing constraints before representing them in the executable scenario. Run one nominal and one exception case and compare observed message order and timing with the expected sequence. Include the intended interaction in the ConOps or SSDD and link the executed scenario and recorded results from the V&V report. The R2025b pilot can start with manual authoring and use the System Composer interaction API for repeatable cases after the mappings are reviewed. [System Composer sequence diagrams](https://www.mathworks.com/help/systemcomposer/ug/define-sequence-diagrams.html) · [Programmatic sequence authoring](https://www.mathworks.com/help/systemcomposer/ug/create-sequence-diagrams-programmatically.html)

Use a single alert-and-acknowledgement scenario to pilot all four pairings. The IBD defines the subsystem interfaces, the class view shows software responsibilities, the state machine specifies the mode changes, and the sequence diagram specifies the exchanges across components. Publish the paired views, requirement links, and run results with their source revisions. Flag a pairing for review when either source changes and preview any proposed updates before applying them.

## New capabilities for both projects

The existing report generator, RMI exchange, and OOSEM diagram records provide inputs for these features. A targeted code search in both checkouts found no implementation of the workflows below. Confirm the gaps against the installed builds before scheduling them.

| Proposed feature | What the user could do | First release |
| --- | --- | --- |
| **Change impact preview** | Select a changed Simulink block, MATLAB function, Simscape component, or UModel diagram and see which Word sections, requirements, and verification records may need review. | Compare two recorded revisions and follow explicit project links. Show the link path behind each result and flag unresolved references for manual review. |
| **Engineering evidence comparison** | Compare two report runs and see which model settings, subsystem interfaces, logged metrics, or diagrams changed before reissuing a document. | Capture a structured snapshot of selected ports, parameters, and metrics. Compare by stable identifier and units. Show UModel snapshots side by side with their revisions. |
| **Evidence coverage dashboard** | Find requirements with missing, stale, failed, or unresolved evidence and open the associated model, diagram, or Word section directly. | Start with a project table sourced from existing requirement IDs and approved run records. Show distinct statuses for missing links, results from an older revision, and failed tests. |
| **Portable evidence package** | Give reviewers a single archive containing the issued DOCX or PDF, referenced figures, selected results, and a manifest they can inspect offline. | Include model and code revision identifiers, toolbox versions, run IDs, and hashes. Include engineering source files only when selected for sharing. Verify the archive after export. |
| **Model-to-diagram interface check** | See where an interface described in a UModel diagram disagrees with the interface in a Simulink or Simscape model. | Let users map a small set of ports explicitly. Compare names, compatible directions, and units where both sides expose them. Flag unknowns for review and leave corrections to the author. |
| **Saved evidence views** | Reuse a curated set of model diagrams, plots, and UModel figures across an SSDD, analysis report, and review package. | Save a project-level selection with an owner and version. Preview the rendered result per template and let issued reports keep the exact view version they used. |

Start with the coverage dashboard and change impact preview after the pilot establishes stable links. Both can use the same dependency records. Add evidence comparison and portable packages after the pipeline can retain structured snapshots. Pilot the interface check with one subsystem whose UModel and Simulink interfaces already have an agreed mapping.

## Publish documents as HTML

Add **HTML Preview** to the Documents tab and Word report history in both apps. Convert the saved DOCX into a standalone HTML reading copy. Preserve the main headings, paragraphs, tables, bookmarks, and embedded raster figures. Use accessible markup and inline image data so the file can travel without a companion folder. Keep the editable Word document and the issued PDF as project records. Treat the HTML as a snapshot, with a source hash and its own hash. Word-specific pagination, fields, and embedded objects can remain in the original.

Show the reading copy in the app and offer **Save HTML** and **Open in Browser**. Keep the generated page static and load images from the document package. Render external images as unavailable and preserve only approved link schemes. Use the same converter for Word evidence produced by MATLAB and Simulink Report Generator. Native single-file MATLAB HTML is another option when a report needs the generator's own web layout. [MATLAB Report Generator output types](https://www.mathworks.com/help/rptgen/ug/output-types-and-report-generator-packages.html)

Add **Publish to SharePoint** in the preview. Reuse the app's connected Microsoft 365 account and selected-site grant. Let the user choose a document library on that site, then publish the exact preview as a revision-specific file and retain its SharePoint link, publication time, and hashes in the project. The site grant and the user's library permissions must allow writes. If a desktop connection is unavailable, use Save HTML and upload the same file from the SharePoint library in the browser. SharePoint can display a library file or offer it as a download according to tenant policy. For a project landing page, a site editor can surface the library with a Document Library web part or add the saved link to a page. [Microsoft Graph document libraries](https://learn.microsoft.com/en-us/graph/api/drive-list?view=graph-rest-1.0) · [Microsoft Graph file upload](https://learn.microsoft.com/graph/api/driveitem-put-content) · [SharePoint web parts](https://support.microsoft.com/en-us/sharepoint/sites-pages/connect-web-parts-in-sharepoint)

## Pilot in both applications

1. **Link and navigate.** Pilot the System & Subsystem Design Description, Analysis Report, and V&V Report. Add links from their Documents tab entries to one subsystem, one MATLAB source, one saved Simscape run, and one UModel figure. Verify that links resolve after moving a project and that an unresolved target is visible.
2. **Publish and refresh.** Generate a Word evidence appendix and a PDF from the same approved snapshot in both applications. Check diagram readability, captions, units, requirement links, and preservation of manual edits. Confirm that the archived report still opens after a source changes.
3. **Check legacy and automation paths.** Import R2011a trace data and confirm the original model hash is unchanged. Test behavior with a missing toolbox or image. Add UModel export automation only after it can associate each exported image with the correct source diagram.

## Fusion and Unreal document links

Use **Documents → Linked Artifacts** to link a document to a Fusion project, design or drawing, or an Unreal project, asset or level. Both editors read the links from the app's SQLite project database. A document can link to several targets, and each target can have several documents.

1. In Fusion, install the add-in from **tools/Fusion/DWMDocumentLinks** in **Scripts and Add-Ins**. Run it and use **Export Project Document Target** or **Export Design Document Target** in the Design workspace. Save the design or drawing before exporting it.
2. In Unreal, enable the supplied **PDQuickFacility** editor bridge. In the **Tools** menu, choose **Export Project Document Target** or select a single asset or level in the Content Browser and choose **Export Selected Asset Document Target**. The Output Log shows the exported file location.
3. In RocketSim or PD Quick, select a document and open **Linked Artifacts**. Choose the matching target type and select the exported file with **Add Link**. The exported file transfers the target identity. SQLite stores the relationship, optional Word bookmark or section, and requirement ID.
4. In either editor, use **Project Linked Documents** or the design or selected-asset **Linked Documents** command. The browser lists the documents from both default app databases, including their current local paths. File links follow the browser's settings. To use a custom database, start the editor with **DWM_DOCUMENT_DATABASES** set to the semicolon-separated absolute database paths.

### Identity and revision handling

- Fusion uses the hub and project IDs plus the DataFile lineage ID for designs and drawings. Leave **Source Revision** blank for a live link. Enter a value when adding a pinned Fusion design link to use the exact version from the export. The editor shows pinned links in the corresponding version context. The desktop Open Source action uses the exported Autodesk web link when one is available. Open the version from Fusion's version history if the web link opens the current design.
- Unreal uses a project UUID saved in **Config/DWMDocumentProjectId.txt** and a UUID in the asset metadata. Commit the identity file and saved assets so checkouts resolve the same links. Give independent forks a new project UUID. Clear inherited **DWM.DocumentTargetId** metadata on a duplicate before registering it separately. An asset retains its link when moved. Re-import the target to refresh its last known locator. An Unreal revision records provenance for a later source-control lookup.
- A document receives a stable ID when it first gets a native link. The existing rename transaction updates its database path. Re-importing a target refreshes its live locator without adding a duplicate relationship. Removing the link in either desktop app removes it from that app's editor results.
- The Documents tab provides HTML preview and SharePoint publication. A later team deployment could serve the catalog over an authenticated API, add a Fusion palette and Unreal docked tab, and resolve the authorized SharePoint publication directly.

For acceptance testing, link a System & Subsystem Design Description to a Fusion design and an Unreal level, then rename the Word document. Check that both editor lists show the renamed file. Move the Unreal level and save a new Fusion version. The Unreal link should resolve from its UUID, and the Fusion view should show live links plus pinned links for the selected version.

- [Fusion file and version IDs](https://help.autodesk.com/cloudhelp/ENU/Fusion-360-API/files/core_DataFile.htm)
- [Fusion project IDs](https://help.autodesk.com/cloudhelp/ENU/Fusion-360-API/files/core_DataProject_id.htm)
- [Unreal asset metadata](https://dev.epicgames.com/documentation/en-us/unreal-engine/asset-metadata-in-unreal-engine)

## Insert Fusion drawing views in Word, PDF, and HTML

Use a saved Fusion drawing as the source for the assembly views, sections, and details in project documents. Pilot the workflow with an assembly overview and one dimensioned section in the System & Subsystem Design Description.

1. Open and save the drawing in Fusion. Select the sheet and run **Export Drawing Sheet for Documents** from the drawing add-in. Keep the PDF, drawing link JSON, and sheet manifest together. The PDF retains the full sheet and its line weights. [Fusion PDF export](https://help.autodesk.com/cloudhelp/ENU/Fusion-360-API/files/ExportPDFSample_Sample.htm)
2. In RocketSim or PD Quick, open **Documents → Linked Artifacts** and add the exported drawing target if it is new. Use **Fusion Design or Drawing** and select the target JSON. Select that link and open **Drawing Views**. Load the sheet manifest, drag a crop or choose the full sheet, and preview the result. Check the callouts, units, and tolerances before inserting.
3. Specify a Word bookmark at the top level of the document or leave the bookmark blank to append the figure. Enter the caption and alt text. For a clickable **Open Full Drawing** link in every format, supply the HTTPS URL of the archived, revision-specific full-sheet PDF in SharePoint or another authorized document library.
4. Open **HTML Preview** to review the embedded drawing. Use **Enlarge drawing** to see the full-resolution crop in modern browsers, including on the iPad. The HTML snapshot can be saved or published through the existing SharePoint workflow.
5. Use **Export Document PDF** for the PDF reading copy. This requires desktop Microsoft Word. To include the original sheets as full-size appendix pages, install qpdf on PATH or set DWM_QPDF_PATH to its executable. The optional published full-sheet URL remains the caption link. [qpdf page selection](https://qpdf.readthedocs.io/en/stable/cli.html#page-selection)

### Refresh a drawing view

Select an inserted figure in **Drawing Views**, load the replacement sheet, and compare the inserted and replacement version labels. The saved crop is applied to the replacement sheet as a starting point. Preview and adjust it if the layout moved, then use **Insert / Refresh**. A link pinned to a Fusion revision accepts that revision only. Use a live source link for a working document that needs to advance to newer Fusion revisions.

SQLite stores the drawing link, version, sheet name, crop, caption, alt text, Word anchor, optional publication URL, and file hashes. Full-sheet PDFs and PNGs are stored by content hash under **DocumentEvidence/Fusion** beside the database. Project backups should include that folder. Refresh replaces the tagged figure block in the editable DOCX and records a new capture. Save released DOCX, PDF, and HTML copies under versioned names before refreshing the working document. The saved copies carry their embedded figures and the associated full-sheet URL.
