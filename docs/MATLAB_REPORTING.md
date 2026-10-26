# Calculation notebooks, reports, and Evernote

Implemented in both F: drive development projects, October 26, 2026.

## Use the workflow

1. Select a saved analysis on the **Analysis** tab, click **Edit**, then **Calculation Notebook / Reports…**. Opening this window saves the current analysis draft first.
2. Browse to an existing `.mlx` calculation notebook and choose a report output folder. Click **Save associations**. These settings are persisted in the analysis's existing `SettingsJson` property, without replacing its other solver settings.
3. **Open in Live Editor** opens that notebook using the project's MATLAB R2025b executable as an ordinary desktop process. Save the notebook in MATLAB before exporting it. The app never saves over a dirty editor document.
4. **Export live script to PDF** exports the notebook's saved output by default. Check **Run live script during export** only when you intend to execute its code. MATLAB errors produce an Error run, not a successful report. Generating or importing a PDF does not verify a requirement or pass a test.
5. Select a Complete run in **Report history** and click **Preview PDF**. Review its contents before **Publish to Evernote…**.
6. In the publication popup, select a connected Evernote account, **Load notebooks**, select a notebook, and review the note title and summary. **Publish / verify existing publication** creates the note and uploads the selected immutable PDF. The note also contains the engineering IDs, report run ID, MATLAB release and PDF checksum.

Connect Evernote through **Integrations…** first. Credentials remain in Windows Credential Manager. No live Evernote notes or attachments were created while implementing this feature.

## MATLAB compatibility and this machine's Editor limitation

The new automatic reporting workflow requires the project's **R2025b** selection. Existing R2011a analyses are unchanged. Ordinary live-script export uses MATLAB's documented `export` API and does not require MATLAB Report Generator. Formal reports require MATLAB Report Generator; model reports additionally require Simulink and Simulink Report Generator. Missing or unlicensed capabilities produce a visible error.

During live testing on this machine, R2025b's `export` failed with **Unable to open or load the Editor**. This occurred in a batch process, through the app's C# COM transport, and in a separately launched ordinary desktop process. The failure comes from MATLAB's Editor initialization and remains unresolved; the app does not claim that export succeeded or replay the script automatically.

**Import exported PDF…** provides an alternative when you can export manually through MATLAB or already have the report. Select the PDF, then preview and publish it through the same workflow. Imported reports preserve the selected bytes and are explicitly marked **External export (unverified)**; neither calculation execution nor the MATLAB release is inferred. Their association with a notebook is a reference, not proof that the PDF was generated from its current contents.

## Formal report templates

Choose **EngineeringSummary** or **DesignReview**, then supply assumptions/method, results summary, and conclusions or review disposition/open actions. Optional inputs are:

- A CSV results table, at most 2 MiB, 1,000 rows and 20 columns.
- A PNG figure.
- A custom MATLAB Report API PDF style template (`.pdftx`). Leave it blank to use MathWorks' default style. A template made for a different report format is not accepted.

Click **Generate formal report**. Both layouts include a title page, contents, scope/provenance, assumptions, results, and conclusions. Design Review uses a disposition/open-actions conclusion section. The associated notebook's path and checksum are recorded when supplied, but its code and outputs are not embedded or executed by the formal report. Export it separately to preserve the full calculation narrative. The CSV/figure and written sections are the formal report's results content; numerical pass/fail is not invented from prose.

To create a custom style template in R2025b, use the documented API, then customize its PDF styles:

```matlab
mlreportgen.report.Report.createTemplate('C:\MyProject\Templates\review','pdf');
```

## Simulink model reports

For a Simulink analysis, save its model path in Edit Analysis, then choose **Generate Simulink model report** in the report window. The PDF adds:

- The saved model's top-level diagram.
- Solver, start time and stop time settings.
- An inventory covering two hierarchy levels, limited to 250 blocks, with the scope/limit stated in the report.

This documents the saved model; it does not run a simulation, compile the model, collect new simulation results, or automatically collect requirements traceability. Supply verified result tables and figures explicitly for inclusion. A loaded model with unsaved changes or a different file at the same model name is rejected. Model loading can run its callbacks. Only a model opened by the helper is closed afterward; an already loaded user model remains open.

## Report provenance and recovery

Every generation uses a new `Report_<id>` folder containing `request.json`, `result.json`, and, on success, `report.pdf`. The database's additive `AnalysisReportRun` table stores the settings snapshot, source paths/checksums, MATLAB release, timestamp, status, message and PDF checksum. Source changes during generation, stale/missing outputs, invalid PDF signatures and outputs above 20 MiB are rejected. Existing report folders are never reused or overwritten.

Generation occurs away from the WPF UI thread. **Cancel operation** requests cancellation, but a synchronous MATLAB COM call must return before it can stop; the app does not kill a user's MATLAB session. A run left Running after an application crash is not publishable. Generate a new run after investigating it.

Evernote publication uses a durable note-create outbox and an additive `ReportPublication` table (integration schema version 3). The note result is committed with the local link before attachment upload. Repeating a publication for the same run resumes it; switching its account/notebook is rejected to prevent an accidental duplicate.

- If the note-create response is lost, use the existing **Linked Work** search and **Reconcile with search result** controls to identify the actual note. Return here and publish again to finish its PDF.
- If attachment upload/finalization is interrupted, the run's publication needs review. The app checks for an existing attachment with a matching checksum before claiming completion. It never automatically repeats an uncertain upload.
- If absent, attach the exact PDF manually to the recorded note and verify again. Recovery requires Evernote to expose the attachment's digest; if the server does not supply one, automatic verification remains unavailable. Inspect the note manually and retain the local publication record rather than creating another note blindly.

The Evernote beta's live tool schemas are discovered at runtime. The adapter supports explicit note/file identity fields, signed HTTPS PUT uploads and attachment finalization. Missing tools, unknown required fields, unsupported upload methods/responses or an unrecognized upload host fail visibly. Credentials are not forwarded to the file-upload host. A cloud provider schema outside this supported contract needs an adapter update, not a fabricated success.

## Verification and builds

There are 38 new reporting tests in each application. The final PD Quick non-live suite passed all 857 tests with xUnit test collections serialized; earlier parallel runs exposed timing-sensitive UAV/economy failures in unchanged code. RocketSim passed a broader 841-test run and the final 107 focused reporting/integration tests. Both WPF applications build with zero errors. Automated tests exercise association persistence, old settings, report manifests, source/output checks, cancellation, application isolation, PDF upload capability checks, note/attachment duplicate prevention, lost responses, reconciliation and restart recovery. Formal and Simulink PDFs were also generated with real R2025b using synthetic data/models and visually inspected. Automated live-script export encountered the Editor issue described above. Live Evernote authentication, signed upload and server schemas still require acceptance testing with your account and a test notebook.

Updated builds are in:

- `F:\PDQuick\artifacts\reporting-build\PD Quick.exe`
- `F:\RocketSim\artifacts\reporting-build\RocketSim.exe`

Save work and close the old app instance before launching its updated build. Back up the application database and report output folders together.

## References

- [R2025b live-script export](https://www.mathworks.com/help/releases/R2025b/matlab/ref/export.html)
- [MATLAB report container](https://www.mathworks.com/help/rptgen/ug/mlreportgen.report.report-class.html)
- [PDF style templates](https://www.mathworks.com/help/rptgen/ug/mlreportgen.report.report.createtemplate.html)
- [Simulink report container](https://www.mathworks.com/help/rptgenext/ug/slreportgen.report.report-class.html)
- [Simulink diagram reporter](https://www.mathworks.com/help/rptgenext/ug/slreportgen.report.diagram-class.html)
- [Evernote MCP tools](https://dev.evernote.com/mcp/tools)
