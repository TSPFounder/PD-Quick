# Database object properties

Scalar properties have individual columns. Complex properties use JSON columns; existing relationships remain in their related tables. Computed file-existence/display properties are not persisted. ObjectRequirementId distinguishes a library object's identifier from the existing Requirements row key. CAD_AppName maps to the existing CADApp column. Missions.Elements and Missions.MissionRequirements are represented by MissionElement and Requirements rows; MissionElement.MyMission maps to MissionID. ProjectSystem remains a relationship table.

## Analyses

Id, ProjectId, Name, Description, ModelType

## Designs

Id, ProjectId, Name, Description, Version, FilePath, ModelType, CADApp, FileType, CurrentStationJson, MyStationsJson, CurrentSketchJson, MySketchesJson, CurrentFeatureJson, MyFeaturesJson, CurrentPartJson, MyPartsJson, CurrentDrawingJson, MyDrawingsJson, CurrentAssemblyJson, MyAssembliesJson, MySystemJson, MyBoMJson

## FusionProject

ProjectId, FusionId, Name, Description, Hub, CreatedUtc

## MissionElement

MissionElementID, MissionID, Name, Description, MyType

## Missions

MissionID, ProjectId, MissionName, Description, Narrative, Theme, CurrentMissionRequirementJson, CurrentElementJson, CurrentGoalJson, GoalsJson

## ProjectSystem

ProjectId, SystemId

## Requirements

RequirementID, MissionID, RequirementKind, Title, SourceDocumentJson, AssociatedSystemRequirementsJson, Name, ObjectRequirementId, Version, AdoId, MyType, SystemType, Given, When, Then, RequirementNumber, Text, Type, Priority, Verification, UModelDiagramRef, CreatedAt, UpdatedAt, DerivedFromJson, DerivedRequirementsJson, AllocatedToLogicalJson, AllocatedToPhysicalJson, VerificationResultValue, VerificationNotes

## SE_System

ID, Name, Description, SystemType, MyUsersJson, Version, SystemCategoryName, WBS_Level, IsPurchasedPart, CurrentParameterJson, CurrentDimensionJson, CurrentRequirementJson, CurrentUserJson, CurrentSensorGroupJson, CurrentControllerJson, CurrentPlantJson, CurrentCADModelJson, CurrentSystemModelJson, CurrentTestJson, CurrentInterfaceJson, WeightJson, MyAssemblyJson, MyWBSJson, ParametersJson, DimensionsJson, TestsJson, InterfacesJson, SensorGroupsJson, ControllersJson, PlantsJson, CAD_ModelsJson, SystemModelsJson, SubassembliesJson

## Simulations

Id, ProjectId, Name, Description, UnrealProjectPath

## SimulinkModel

ProjectId, Name, FilePath, Kind

## SysMl

Id, ProjectId, Name, Description, UModelProjectPath
