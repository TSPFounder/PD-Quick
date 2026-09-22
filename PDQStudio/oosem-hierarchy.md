# OOSEM Class Hierarchy — Phase 0 Design

## What is OOSEM?

The Object-Oriented Systems Engineering Method (OOSEM) applies object-oriented concepts to systems engineering. The key principles for DWM are:

1. **Use-case driven** — requirements are discovered by analysing what actors do with the system
2. **Black-box before white-box** — define what the system does before defining how it does it
3. **Logical before physical** — define logical components and interfaces before assigning them to physical implementations
4. **Traceable** — every physical component traces back through logical components to use cases and requirements
5. **SysML as notation** — all models are expressed in SysML diagrams managed via Altova UModel

---

## SystemsEngineeringLibrary — OOSEM Primitives

### Mission Layer
```
DWM_Project
├── CommunityProfile         (TerrainType, EnvironmentType, FundBalance)
└── List<MissionObjective>

MissionObjective
├── Name, Description
├── List<MissionScenario>
└── List<UseCase>

MissionScenario (existing — flesh out)
├── Name, Description
├── List<MissionStage>        (existing — flesh out)
├── List<Actor>
└── ScenarioDesigner          (existing — flesh out)

MissionScene (existing — flesh out)
├── TerrainType
├── EnvironmentType
└── List<Actor>
```

### Actor Layer
```
Actor  (base)
├── Name, Description, Role
├── ActorType                 (Human, System, ExternalSystem)
└── List<UseCase>             (use cases this actor participates in)

HumanActor : Actor
SystemActor : Actor
ExternalSystemActor : Actor
```

### Use Case Layer
```
UseCase
├── Name, Description
├── PrimaryActor : Actor
├── List<Actor> SecondaryActors
├── Precondition, Postcondition
├── MainSuccessScenario : List<UseCaseStep>
├── AlternativeFlows : List<AlternativeFlow>
├── List<Requirement>         (requirements derived from this use case)
└── UseCaseDiagramRef         (UModel diagram reference)

UseCaseStep
├── StepNumber, Description
└── ActorOrSystem             (who performs this step)

UseCaseRelationship
├── Type                      (Include, Extend, Generalize)
├── BaseUseCase : UseCase
└── RelatedUseCase : UseCase
```

### Requirement Layer
```
SE_Requirement (base)
├── RequirementNumber         (e.g. "SYS-001")
├── Title, Text
├── Type                      (Functional, Performance, Interface, Physical, Quality, Constraint)
├── Priority                  (Shall, Should, May)
├── VerificationMethod        (Analysis, Test, Inspection, Demonstration)
├── List<UseCase>             DerivedFrom
├── List<SE_Requirement>      DerivedRequirements
├── List<LogicalComponent>    AllocatedTo
└── RequirementsDiagramRef

FunctionalRequirement : SE_Requirement
PerformanceRequirement : SE_Requirement
    ├── Threshold : double
    ├── Objective : double
    └── Unit : string
InterfaceRequirement : SE_Requirement
PhysicalRequirement : SE_Requirement
QualityRequirement : SE_Requirement
```

### Architecture Layer — Black Box
```
SystemBlackBox
├── Name, Description
├── List<SystemPort>          (inputs and outputs)
├── List<SE_Requirement>      AllocatedRequirements
└── BehaviorModel             (activity or sequence diagram ref)

SystemPort
├── Name
├── Direction                 (In, Out, InOut)
├── FlowType                  (Material, Energy, Signal, Data)
└── InterfaceRequirementRef
```

### Architecture Layer — Logical (White Box)
```
LogicalArchitecture
├── ItemId
└── List<LogicalComponent>

LogicalComponent
├── Name, Description
├── List<LogicalPort>
├── List<SE_Requirement>      AllocatedRequirements
├── List<LogicalComponent>    SubComponents
├── List<LogicalInterface>    Interfaces
└── BDD_DiagramRef, IBD_DiagramRef

LogicalPort
├── Name, Direction, FlowType
└── ConnectedTo : LogicalPort

LogicalInterface
├── Name
├── ProvidedComponent : LogicalComponent
├── RequiredComponent : LogicalComponent
└── ItemFlowType
```

### Architecture Layer — Physical
```
PhysicalArchitecture
├── ItemId
└── List<PhysicalComponent>

PhysicalComponent
├── Name, Description
├── LogicalComponentRef       (traces to logical)
├── List<PhysicalPort>
├── List<SE_Requirement>      AllocatedRequirements
├── Material, Manufacturer, PartNumber
└── CADModelRef

PhysicalInterface
├── ProvidedComponent : PhysicalComponent
├── RequiredComponent : PhysicalComponent
└── ConnectorType
```

### Analysis Layer (SE_Analysis — expand existing)
```
SE_Analysis (existing — expand)
├── Name, ID, Version, Description
├── AnalysisType              (enum — already defined)
├── AnalysisTool              (enum — already defined)
├── AnalysisMethodology       (enum — already defined)
├── List<SE_Requirement>      RequirementsVerified
├── List<CAD_Model>           CAD_Models (existing)
├── List<EngineeringNotebook> LiveScripts (existing)
├── AnalysisPlan : SE_Document
├── AnalysisReport : SE_Document
└── VerificationResult        (Pass, Fail, Inconclusive)

+ new methods:
├── AddRequirementVerification(req, result, notes)
├── GenerateVerificationMatrix() → VerificationMatrix
└── LinkToSimscapeModel(simscapeModelId)
```

### System Model Builder (expand existing)
```
SystemModelBuilder (existing — flesh out)
├── BuildFromUseCases(List<UseCase>) → SystemBlackBox
├── DecomposeToLogical(SystemBlackBox) → LogicalArchitecture
├── MapToPhysical(LogicalArchitecture) → PhysicalArchitecture
├── AllocateRequirements(architecture)
└── GenerateVerificationMatrix() → VerificationMatrix
```

---

## SysML_Library — Diagram Model Classes

One class per SysML diagram type, each holding the typed model elements that appear in that diagram.

```
SysML_Diagram (base)
├── DiagramId, Title
├── UModelDocumentRef
└── ItemId

Umodel_UseCase_Diagram : SysML_Diagram (existing stub → implement)
├── List<SysML_Actor>
├── List<SysML_UseCase>
└── List<SysML_UseCaseRelationship>

Umodel_Requirements_Diagram : SysML_Diagram (existing stub → implement)
├── List<SysML_Requirement>
└── List<SysML_RequirementRelationship>
    (DeriveReqt, Refine, Trace, Copy, Satisfy, Verify)

SysML_BDD_Diagram : SysML_Diagram         (new)
├── List<SysML_Block>
├── List<SysML_Association>
└── List<SysML_Generalization>

SysML_IBD_Diagram : SysML_Diagram (existing stub → implement)
├── ContextBlock : SysML_Block
├── List<SysML_Part>
├── List<SysML_Port>
└── List<SysML_Connector>

Umodel_Activity_Diagram : SysML_Diagram (existing stub → implement)
├── List<SysML_Action>
├── List<SysML_ControlFlow>
├── List<SysML_ObjectFlow>
└── List<SysML_Swimlane>

Umodel_Sequence_Diagram : SysML_Diagram (existing stub → implement)
├── List<SysML_Lifeline>
├── List<SysML_Message>
└── List<SysML_CombinedFragment>

Umodel_StateMachine_Diagram : SysML_Diagram (existing stub → implement)
├── List<SysML_State>
├── List<SysML_Transition>
└── List<SysML_PseudoState>

Umodel_Parametric_Diagram : SysML_Diagram (existing stub → implement)
├── ContextBlock : SysML_Block
├── List<SysML_ConstraintBlock>
└── List<SysML_ConstraintParameter>
```

### Core SysML Element Classes

```
SysML_Block
├── Name, Description
├── List<SysML_ValueProperty>  (typed properties with units)
├── List<SysML_Port>
├── List<SysML_Operation>
└── IsAbstract : bool

SysML_ValueProperty
├── Name, Type, DefaultValue
└── Unit : string

SysML_Port
├── Name, Direction, FlowType
└── IsConjugated : bool

SysML_Requirement
├── Id, Text, DerivedFrom
├── List<SysML_RequirementRelationship>
└── IsAbstract : bool

SysML_RequirementRelationship
├── Type  (DeriveReqt, Satisfy, Verify, Refine, Trace, Copy)
├── Client, Supplier

SysML_Actor
├── Name, Description
└── IsExternal : bool

SysML_UseCase
├── Name, Description
├── List<SysML_UseCaseStep>
└── AssociatedRequirements : List<SysML_Requirement>

SysML_ConstraintBlock
├── Name
├── ConstraintExpression : string
└── List<SysML_ConstraintParameter>

SysML_ConstraintParameter
├── Name, Type
└── BoundTo : SysML_ValueProperty
```

---

## UModelLibrary — COM Method Implementations

Each diagram creation method follows this pattern:
1. Open or create a UModel document
2. Add a diagram of the specified type
3. Add elements to the diagram from the SysML model class
4. Layout and save

```
UModelDocument
├── Open(filePath) / Create(filePath)
├── Save() / SaveAs(filePath)
└── Close()

UModelDiagram (base — existing)
├── MyDoc : UModelDocument
└── MySysML_Interface : IUMLGuiDiagram

// Diagram creation methods (all currently stubs):

Umodel_UseCase_Diagram
└── CreateUseCaseDiagram(title, actors, useCases, relationships)

Umodel_Requirements_Diagram
└── CreateRequirementsDiagram(title, requirements, relationships)

SysML_BDD_Diagram (new)
└── CreateBDD(title, blocks, associations)

Umodel_IBD_Diagram (existing stub)
└── CreateIBD(title, contextBlock, parts, ports, connectors)

Umodel_Activity_Diagram (existing stub)
└── CreateActivityDiagram(title, actions, flows, swimlanes)

Umodel_Sequence_Diagram (existing stub)
└── CreateSequenceDiagram(title, lifelines, messages)

Umodel_StateMachine_Diagram (existing stub)
└── CreateStateMachineDiagram(title, states, transitions)

Umodel_Parametric_Diagram (existing stub)
└── CreateParametricDiagram(title, contextBlock, constraints)
```

---

## Build Order for These Classes

```
Phase 1 implementation order:
1. SysML element classes (SysML_Block, SysML_Requirement, etc.)    → SysML_Library
2. OOSEM primitives (Actor, UseCase, SE_Requirement, LogicalComponent, PhysicalComponent) → SystemsEngineeringLibrary
3. Architecture layer (LogicalArchitecture, PhysicalArchitecture, SystemModelBuilder)     → SystemsEngineeringLibrary
4. Diagram model classes (Umodel_*_Diagram with full element lists)                       → SysML_Library + UModelLibrary
5. UModelLibrary COM method implementations                                               → UModelLibrary
```
