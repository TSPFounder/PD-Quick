# DWM Artifact Traceability Database Schema

This SQLite database is the shared backbone of the DWM pipeline. Every artifact produced at every stage — requirements, CAD models, Simscape blocks, analyses, simulation configs — is recorded here and linked to the item it belongs to. Requirements trace forward to CAD, CAD traces forward to Simscape, Simscape traces forward to analysis results, and analysis results trace forward to simulation sessions.

The database file is created per DWM project and managed by `DatabaseLibrary`. SRSES opens and manages it via `DWM_ProjectManager.m`.

---

## Core Tables

### Items
The top-level record for every thing being designed and simulated.

```sql
CREATE TABLE Items (
    ItemId          TEXT PRIMARY KEY,       -- GUID
    Name            TEXT NOT NULL,
    Description     TEXT,
    CommunityId     TEXT REFERENCES Communities(CommunityId),
    TerrainType     TEXT,                   -- Mountainous, Plains, Coastal, etc.
    EnvironmentType TEXT,                   -- Urban, Suburban, SmallTown, etc.
    Status          TEXT DEFAULT 'Active',  -- Active, Archived
    CreatedAt       TEXT NOT NULL,
    UpdatedAt       TEXT NOT NULL
);
```

### Communities
The cooperative community the user founded.

```sql
CREATE TABLE Communities (
    CommunityId     TEXT PRIMARY KEY,       -- GUID
    Name            TEXT NOT NULL,
    TerrainType     TEXT NOT NULL,
    EnvironmentType TEXT NOT NULL,
    FundBalance     REAL DEFAULT 0.0,
    FoundedAt       TEXT NOT NULL,
    UpdatedAt       TEXT NOT NULL
);
```

---

## Stage 1 — Requirements Tables

### UseCases
```sql
CREATE TABLE UseCases (
    UseCaseId   TEXT PRIMARY KEY,
    ItemId      TEXT NOT NULL REFERENCES Items(ItemId),
    Name        TEXT NOT NULL,
    Description TEXT,
    Actor       TEXT,                   -- Primary actor
    Precondition    TEXT,
    Postcondition   TEXT,
    UModelDiagramId TEXT,              -- Reference to diagram in UModel file
    CreatedAt   TEXT NOT NULL
);
```

### Requirements
```sql
CREATE TABLE Requirements (
    RequirementId   TEXT PRIMARY KEY,
    ItemId          TEXT NOT NULL REFERENCES Items(ItemId),
    ReqNumber       TEXT NOT NULL,      -- e.g. "SYS-001"
    Title           TEXT NOT NULL,
    Text            TEXT NOT NULL,
    Type            TEXT,               -- Functional, Performance, Interface, Physical, Quality
    Priority        TEXT DEFAULT 'Shall', -- Shall, Should, May
    VerificationMethod TEXT,            -- Analysis, Test, Inspection, Demonstration
    UModelDiagramId TEXT,
    CreatedAt       TEXT NOT NULL,
    UpdatedAt       TEXT NOT NULL
);
```

### RequirementUseCaseLinks
```sql
CREATE TABLE RequirementUseCaseLinks (
    RequirementId   TEXT NOT NULL REFERENCES Requirements(RequirementId),
    UseCaseId       TEXT NOT NULL REFERENCES UseCases(UseCaseId),
    RelationType    TEXT DEFAULT 'DeriveReqt', -- DeriveReqt, Refine, Trace
    PRIMARY KEY (RequirementId, UseCaseId)
);
```

### LogicalComponents
```sql
CREATE TABLE LogicalComponents (
    ComponentId     TEXT PRIMARY KEY,
    ItemId          TEXT NOT NULL REFERENCES Items(ItemId),
    Name            TEXT NOT NULL,
    Description     TEXT,
    ParentComponentId TEXT REFERENCES LogicalComponents(ComponentId),
    UModelDiagramId TEXT
);
```

### PhysicalComponents
```sql
CREATE TABLE PhysicalComponents (
    ComponentId     TEXT PRIMARY KEY,
    ItemId          TEXT NOT NULL REFERENCES Items(ItemId),
    Name            TEXT NOT NULL,
    Description     TEXT,
    LogicalComponentId TEXT REFERENCES LogicalComponents(ComponentId),
    UModelDiagramId TEXT
);
```

### RequirementComponentLinks
```sql
CREATE TABLE RequirementComponentLinks (
    RequirementId   TEXT NOT NULL REFERENCES Requirements(RequirementId),
    ComponentId     TEXT NOT NULL,      -- LogicalComponent or PhysicalComponent
    ComponentType   TEXT NOT NULL,      -- 'Logical' or 'Physical'
    RelationType    TEXT DEFAULT 'Satisfy',
    PRIMARY KEY (RequirementId, ComponentId, ComponentType)
);
```

---

## Stage 2 — Design Tables

### CADModels
```sql
CREATE TABLE CADModels (
    CADModelId      TEXT PRIMARY KEY,
    ItemId          TEXT NOT NULL REFERENCES Items(ItemId),
    Name            TEXT NOT NULL,
    Tool            TEXT NOT NULL,      -- Fusion360, SolidWorks
    FilePath        TEXT,               -- Path to Fusion 360 / SolidWorks file
    StepFilePath    TEXT,               -- Path to exported STEP file
    Version         TEXT,
    ExportedAt      TEXT,
    CreatedAt       TEXT NOT NULL,
    UpdatedAt       TEXT NOT NULL
);
```

### CADRequirementLinks
```sql
CREATE TABLE CADRequirementLinks (
    CADModelId      TEXT NOT NULL REFERENCES CADModels(CADModelId),
    RequirementId   TEXT NOT NULL REFERENCES Requirements(RequirementId),
    RelationType    TEXT DEFAULT 'Satisfy',
    PRIMARY KEY (CADModelId, RequirementId)
);
```

### CADComponents
```sql
CREATE TABLE CADComponents (
    CADComponentId  TEXT PRIMARY KEY,
    CADModelId      TEXT NOT NULL REFERENCES CADModels(CADModelId),
    Name            TEXT NOT NULL,
    Mass            REAL,               -- kg
    InertiaTensor   TEXT,               -- JSON [Ixx,Iyy,Izz,Ixy,Ixz,Iyz]
    GeometryFile    TEXT,               -- STEP file for this component
    IsGrounded      INTEGER DEFAULT 0
);
```

### CADJoints
```sql
CREATE TABLE CADJoints (
    JointId         TEXT PRIMARY KEY,
    CADModelId      TEXT NOT NULL REFERENCES CADModels(CADModelId),
    Name            TEXT NOT NULL,
    JointType       TEXT NOT NULL,      -- Revolute, Prismatic, Spherical, Weld, etc.
    BaseComponent   TEXT NOT NULL,
    FollowerComponent TEXT NOT NULL
);
```

---

## Stage 3 — Simscape Tables

### SimscapeModels
```sql
CREATE TABLE SimscapeModels (
    SimscapeModelId TEXT PRIMARY KEY,
    ItemId          TEXT NOT NULL REFERENCES Items(ItemId),
    CADModelId      TEXT REFERENCES CADModels(CADModelId),
    Name            TEXT NOT NULL,
    LibraryType     TEXT NOT NULL,      -- Multibody, Electrical, Fluidics, PowerTransmission, Composite
    XmlFilePath     TEXT,               -- Multibody XML export path
    MatlabScriptPath TEXT,              -- Generated Simulink build script
    SimulinkModelPath TEXT,             -- Path to assembled .slx file
    CreatedAt       TEXT NOT NULL,
    UpdatedAt       TEXT NOT NULL
);
```

### SimscapeBlocks
```sql
CREATE TABLE SimscapeBlocks (
    BlockId         TEXT PRIMARY KEY,
    SimscapeModelId TEXT NOT NULL REFERENCES SimscapeModels(SimscapeModelId),
    BlockType       TEXT NOT NULL,      -- Gear, Chain, Shaft, Battery, Pump, etc.
    Domain          TEXT NOT NULL,      -- PowerTransmission, Electrical, Fluidics, Multibody
    Parameters      TEXT,               -- JSON key-value pairs
    PortConnections TEXT                -- JSON port wiring
);
```

---

## Stage 4 — Analysis Tables

### Analyses
```sql
CREATE TABLE Analyses (
    AnalysisId      TEXT PRIMARY KEY,
    ItemId          TEXT NOT NULL REFERENCES Items(ItemId),
    SimscapeModelId TEXT REFERENCES SimscapeModels(SimscapeModelId),
    Name            TEXT NOT NULL,
    AnalysisType    TEXT NOT NULL,      -- Dynamics, Structural, Thermal, Performance, etc.
    Tool            TEXT NOT NULL,      -- MATLAB, Simulink, Simscape, etc.
    LiveScriptPath  TEXT,
    ResultsPath     TEXT,               -- Path to stored outputs / MAT file
    Status          TEXT DEFAULT 'Pending', -- Pending, Running, Complete, Failed
    RunAt           TEXT,
    CreatedAt       TEXT NOT NULL
);
```

### AnalysisRequirementVerifications
```sql
CREATE TABLE AnalysisRequirementVerifications (
    AnalysisId      TEXT NOT NULL REFERENCES Analyses(AnalysisId),
    RequirementId   TEXT NOT NULL REFERENCES Requirements(RequirementId),
    Result          TEXT,               -- Pass, Fail, Inconclusive
    Notes           TEXT,
    PRIMARY KEY (AnalysisId, RequirementId)
);
```

---

## Stage 5 — Simulation Tables

### SimulationSessions
```sql
CREATE TABLE SimulationSessions (
    SessionId       TEXT PRIMARY KEY,
    ItemId          TEXT NOT NULL REFERENCES Items(ItemId),
    SimscapeModelId TEXT REFERENCES SimscapeModels(SimscapeModelId),
    AnalysisId      TEXT REFERENCES Analyses(AnalysisId),
    SessionType     TEXT NOT NULL,      -- CoSim_UE53, Standalone_UE57
    UEProjectPath   TEXT,
    SceneConfigPath TEXT,               -- SRSES-generated Sim3D config
    StartedAt       TEXT,
    EndedAt         TEXT,
    Status          TEXT DEFAULT 'Pending',
    ResultsPath     TEXT
);
```

### SimulationActors
```sql
CREATE TABLE SimulationActors (
    ActorId         TEXT PRIMARY KEY,
    SessionId       TEXT NOT NULL REFERENCES SimulationSessions(SessionId),
    ActorType       TEXT NOT NULL,      -- Vehicle, Person, Terrain, Road, etc.
    UEAssetPath     TEXT,
    InitialPosition TEXT,               -- JSON [x,y,z]
    InitialOrientation TEXT,            -- JSON [roll,pitch,yaw]
    SignalMapping   TEXT                -- JSON Simulink port → actor property
);
```

---

## Community & Narrative Tables

### CommunityProjects
Links items to communities as design commissions.

```sql
CREATE TABLE CommunityProjects (
    ProjectId       TEXT PRIMARY KEY,
    CommunityId     TEXT NOT NULL REFERENCES Communities(CommunityId),
    ItemId          TEXT NOT NULL REFERENCES Items(ItemId),
    Status          TEXT DEFAULT 'Commissioned', -- Commissioned, InProgress, Complete
    CommissionedAt  TEXT NOT NULL,
    CompletedAt     TEXT
);
```

### FundTransactions
```sql
CREATE TABLE FundTransactions (
    TransactionId   TEXT PRIMARY KEY,
    CommunityId     TEXT NOT NULL REFERENCES Communities(CommunityId),
    Amount          REAL NOT NULL,
    Type            TEXT NOT NULL,      -- Deposit, ProjectAllocation, Interest
    Description     TEXT,
    TransactedAt    TEXT NOT NULL
);
```

---

## Indexes

```sql
CREATE INDEX idx_requirements_item     ON Requirements(ItemId);
CREATE INDEX idx_cadmodels_item        ON CADModels(ItemId);
CREATE INDEX idx_simscapemodels_item   ON SimscapeModels(ItemId);
CREATE INDEX idx_analyses_item         ON Analyses(ItemId);
CREATE INDEX idx_sessions_item         ON SimulationSessions(ItemId);
CREATE INDEX idx_community_projects    ON CommunityProjects(CommunityId, ItemId);
```
