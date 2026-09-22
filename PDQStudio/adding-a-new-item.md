# DWM — Adding a New Item (Quick Checklist)

A concise per-item checklist. Each step maps to a full description in [`workflow.md`](workflow.md).
Run `DWM_Setup` and open your project database before starting.

---

## Session Setup

```matlab
run('F:\DreamWorldMaker\Repos\SRSES\DWM_Setup.m');

lm    = LibraryManager();
lm    = lm.setupDWM();

pm    = DWM_ProjectManager();
pm    = pm.initialize();
pm    = pm.openProject('F:\DreamWorldMaker\Projects\<community>\<project>.db');

uml   = SRSES_UModelLibrary();
uml   = uml.initialize();

sysml = SRSES_SysML_Library();
sysml = sysml.initialize();

lm.SimulationLib = lm.SimulationLib.load();   % needed for Stage 5
```

---

## Stage 1 — Mission & Requirements

- [ ] **1.1** Create item record and open UModel project
  ```matlab
  item = DWM_NewItem(pm, uml, 'ItemName', 'One-line description');
  ```

- [ ] **1.2** Capture actors and use cases
  ```matlab
  uc_data = DWM_CreateUseCases(pm, uml, sysml, item);
  ```

- [ ] **1.3** Derive shall-level requirements
  ```matlab
  req_data = DWM_CreateRequirements(pm, uml, sysml, item, uc_data);
  ```

- [ ] **1.4** Define logical and physical architecture
  ```matlab
  arch_data = DWM_CreateArchitecture(pm, uml, sysml, item, req_data);
  ```

✓ **Handoff:** Requirements in SQLite + UModel `.ump` with BDD/IBD diagrams.

---

## Stage 2 — Design (CAD)

- [ ] **2.1** Design the item in Fusion 360 *(manual step)*

- [ ] **2.2** Register the Fusion 360 file in SRSES
  ```matlab
  cad_data = DWM_NewCADModel(pm, item, arch_data, 'path\to\item.f3d');
  ```

- [ ] **2.3** Enter rigid bodies and kinematic joints
  ```matlab
  cad_data = DWM_RegisterCADComponents(pm, cad_data);
  ```

- [ ] **2.4** Export STEP from Fusion 360, then register the path
  ```matlab
  cad_data = DWM_ExportCAD(pm, cad_data, 'path\to\item.step');
  ```

✓ **Handoff:** STEP file + `CADComponents` + `CADJoints` in SQLite.

---

## Stage 3 — Simscape Model

- [ ] **3.1** Select simulation domain and register model record
  ```matlab
  sim_data = DWM_NewSimscapeModel(pm, item, cad_data);
  ```

- [ ] **3.2** Generate and run the Simulink build script
  ```matlab
  sim_data = DWM_BuildSimscapeModel(pm, item, sim_data);
  ```

✓ **Handoff:** Auto-built Simulink `.slx` + `SimscapeModels` record.

---

## Stage 4 — Analysis & Verification

- [ ] **4.1** Define the analysis method and linked requirements
  ```matlab
  ana_data = DWM_NewAnalysis(pm, item, sim_data);
  ```

- [ ] **4.2** Run the analysis
  ```matlab
  ana_data = DWM_RunAnalysis(pm, item, ana_data);
  ```

- [ ] **4.3** Record pass/fail per requirement
  ```matlab
  ana_data = DWM_RecordVerification(pm, item, ana_data);
  ```

- [ ] **4.4** Print verification matrix — confirm all requirements pass
  ```matlab
  DWM_VerificationMatrix(pm, item);
  ```

✓ **Handoff:** All requirements verified (Pass) + `AnalysisId` in `ana_data`.

---

## Stage 5 — Co-Simulation

- [ ] **5a** Register session and actors in the database
  ```matlab
  session_data = DWM_NewSession(pm, item, ana_data, sim_data);
  ```

- [ ] **5b** Generate Sim3D blocks and UE5 scene JSON
  ```matlab
  cosim_data = DWM_ConfigureCoSim(pm, item, session_data, sim_data);
  ```

- [ ] **5c** Set session status to Running (optionally launch UE5)
  ```matlab
  session_data = DWM_StartSession(pm, session_data);
  ```

- [ ] **5d** Run the co-simulation
  ```matlab
  run_data = DWM_RunCoSim(pm, item, session_data, cosim_data);
  ```

- [ ] **5e** Extract signals and write results JSON
  ```matlab
  results_data = DWM_SaveSimulationResults(pm, session_data, run_data, ...
      {'signal1', 'signal2', ...}, 'F:\DWM\Results');
  ```

- [ ] **5f** Mark session complete and update community narrative
  ```matlab
  DWM_CompleteSession(pm, session_data, run_data);
  ```

✓ **Handoff:** Results JSON written, `SimulationSessions.Status = 'Complete'`.

---

## Post-Simulation Analysis

- [ ] Load results into MATLAB
  ```matlab
  results = DWM_LoadSimulationResults(results_data.JsonPath);
  ```

- [ ] Plot all signals
  ```matlab
  fig = DWM_PlotSimulationResults(results, ...
      'Title',    'ItemName — Run 1', ...
      'SavePath', 'F:\DWM\Results\item_run1.png');
  ```

---

## At Any Point — Pipeline Status

```matlab
DWM_ProjectStatus(pm, item);
```

Shows a 5-stage dashboard with what is complete and the recommended next action.
