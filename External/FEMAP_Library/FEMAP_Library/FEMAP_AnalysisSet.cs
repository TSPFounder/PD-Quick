using System;
using System.Collections.Generic;
using SystemsEngineeringLibrary;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_ANALYSISSET
    //
    //  Solver, solution type and output requests for one run, split into cases that each pair
    //  a constraint set with a load set.
    //  ************************************************************
    public class FEMAP_AnalysisSet : FEMAP_Entity
    {
        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        #region
        public enum AnalysisProgramEnum
        {
            Simcenter_Nastran = 0,
            MSC_Nastran,
            ANSYS,
            ABAQUS,
            LS_DYNA,
            Marc,
            Other
        }

        public enum AnalysisTypeEnum
        {
            LinearStatic = 0,
            NormalModes,
            Buckling,
            NonlinearStatic,
            TransientDynamic,
            FrequencyResponse,
            RandomResponse,
            ResponseSpectrum,
            SteadyStateHeatTransfer,
            TransientHeatTransfer,
            Other
        }

        [Flags]
        public enum OutputRequestEnum
        {
            None = 0,
            Displacement = 1,
            Velocity = 2,
            Acceleration = 4,
            AppliedLoad = 8,
            ConstraintForce = 16,
            ElementForce = 32,
            Stress = 64,
            Strain = 128,
            StrainEnergy = 256,
            Temperature = 512,
            HeatFlux = 1024
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FEMAP_ANALYSISSET CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_AnalysisSet() { }

        public FEMAP_AnalysisSet(int femapId, string? name, AnalysisTypeEnum type,
                                 AnalysisProgramEnum program = AnalysisProgramEnum.Simcenter_Nastran) : base(femapId, name)
        {
            AnalysisType = type;
            AnalysisProgram = program;
            OutputRequests = DefaultOutputRequests(type);
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public override FEMAP_EntityTypeEnum EntityType => FEMAP_EntityTypeEnum.AnalysisSet;
        public AnalysisProgramEnum AnalysisProgram { get; set; } = AnalysisProgramEnum.Simcenter_Nastran;
        public AnalysisTypeEnum AnalysisType { get; set; } = AnalysisTypeEnum.LinearStatic;
        public OutputRequestEnum OutputRequests { get; set; } = OutputRequestEnum.Displacement | OutputRequestEnum.Stress;
        //
        //  Eigenvalue analyses (normal modes / buckling)
        public int? NumberOfModes { get; set; }
        public double? MinFrequency { get; set; }
        public double? MaxFrequency { get; set; }
        //
        //  Transient analyses
        public double? TimeStep { get; set; }
        public int? NumberOfTimeSteps { get; set; }
        //
        //  Owned & Owning Objects
        public FEMAP_AnalysisCase? CurrentCase { get; set; }
        public List<FEMAP_AnalysisCase> MyCases { get; set; } = new();
        //
        //  Systems-engineering analysis this run verifies
        public SE_Analysis? MyAnalysis { get; set; }

        public bool IsThermal => AnalysisType is AnalysisTypeEnum.SteadyStateHeatTransfer or AnalysisTypeEnum.TransientHeatTransfer;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public FEMAP_AnalysisCase AddCase(FEMAP_ConstraintSet? constraintSet, FEMAP_LoadSet? loadSet, string? name = null)
        {
            var analysisCase = FEMAP_EntityList.Add(MyCases, new FEMAP_AnalysisCase(0, name, constraintSet, loadSet));
            CurrentCase = analysisCase;
            return analysisCase;
        }
        //
        //  Map onto the systems-engineering analysis type
        public SE_Analysis.AnalysisTypeEnum ToSEAnalysisType() => AnalysisType switch
        {
            AnalysisTypeEnum.LinearStatic or AnalysisTypeEnum.NonlinearStatic or AnalysisTypeEnum.Buckling
                => SE_Analysis.AnalysisTypeEnum.Structural,
            AnalysisTypeEnum.SteadyStateHeatTransfer or AnalysisTypeEnum.TransientHeatTransfer
                => SE_Analysis.AnalysisTypeEnum.Thermal,
            AnalysisTypeEnum.Other
                => SE_Analysis.AnalysisTypeEnum.Other,
            _ => SE_Analysis.AnalysisTypeEnum.Dynamics
        };

        public static OutputRequestEnum DefaultOutputRequests(AnalysisTypeEnum type) => type switch
        {
            AnalysisTypeEnum.SteadyStateHeatTransfer or AnalysisTypeEnum.TransientHeatTransfer
                => OutputRequestEnum.Temperature | OutputRequestEnum.HeatFlux,
            AnalysisTypeEnum.NormalModes or AnalysisTypeEnum.Buckling
                => OutputRequestEnum.Displacement,
            AnalysisTypeEnum.TransientDynamic or AnalysisTypeEnum.FrequencyResponse or AnalysisTypeEnum.RandomResponse
                => OutputRequestEnum.Displacement | OutputRequestEnum.Velocity | OutputRequestEnum.Acceleration | OutputRequestEnum.Stress,
            _ => OutputRequestEnum.Displacement | OutputRequestEnum.ConstraintForce | OutputRequestEnum.Stress
        };
        #endregion
        //  *****************************************************************************************
    }


    public class FEMAP_AnalysisCase : FEMAP_Entity
    {
        //  *****************************************************************************************
        //  FEMAP_ANALYSISCASE CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_AnalysisCase() { }

        public FEMAP_AnalysisCase(int femapId, string? name,
                                  FEMAP_ConstraintSet? constraintSet, FEMAP_LoadSet? loadSet) : base(femapId, name)
        {
            MyConstraintSet = constraintSet;
            MyLoadSet = loadSet;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public override FEMAP_EntityTypeEnum EntityType => FEMAP_EntityTypeEnum.AnalysisCase;
        public FEMAP_ConstraintSet? MyConstraintSet { get; set; }
        public FEMAP_LoadSet? MyLoadSet { get; set; }
        #endregion
        //  *****************************************************************************************
    }
}
