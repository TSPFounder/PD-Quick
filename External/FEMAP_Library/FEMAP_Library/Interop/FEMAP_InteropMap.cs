using System;
using System.Collections.Generic;
using femap;
using Mathematics;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_INTEROPMAP
    //
    //  Translation between FEMAP_Library enumerations and the FEMAP COM API's z* enumerations,
    //  plus the fixed array layouts the API uses.  Index layouts are from the FEMAP v10.2 API
    //  reference ("Accessing Element Nodes", "Property Array Index Values").
    //  ************************************************************
    internal static class FEMAP_InteropMap
    {
        //  *****************************************************************************************
        //  ELEMENTS
        //
        //  ************************************************************
        #region
        //
        //  FEMAP's element node array has 20 slots and several shapes leave gaps in it.  These
        //  are the slots used, in FEMAP_Element connectivity order (corners, then midsides).
        //  Line3 and Pyramid5 are not documented for v10.2, so they are not mapped.
        private static readonly Dictionary<FEMAP_Element.TopologyEnum, int[]> NodeSlots = new()
        {
            [FEMAP_Element.TopologyEnum.Point] = new[] { 0 },
            [FEMAP_Element.TopologyEnum.Line2] = new[] { 0, 1 },
            [FEMAP_Element.TopologyEnum.Tri3] = new[] { 0, 1, 2 },
            [FEMAP_Element.TopologyEnum.Tri6] = new[] { 0, 1, 2, 4, 5, 6 },
            [FEMAP_Element.TopologyEnum.Quad4] = new[] { 0, 1, 2, 3 },
            [FEMAP_Element.TopologyEnum.Quad8] = new[] { 0, 1, 2, 3, 4, 5, 6, 7 },
            [FEMAP_Element.TopologyEnum.Tetra4] = new[] { 0, 1, 2, 4 },
            [FEMAP_Element.TopologyEnum.Tetra10] = new[] { 0, 1, 2, 4, 8, 9, 10, 12, 13, 14 },
            [FEMAP_Element.TopologyEnum.Wedge6] = new[] { 0, 1, 2, 4, 5, 6 },
            [FEMAP_Element.TopologyEnum.Wedge15] = new[] { 0, 1, 2, 4, 5, 6, 8, 9, 10, 12, 13, 14, 16, 17, 18 },
            [FEMAP_Element.TopologyEnum.Brick8] = new[] { 0, 1, 2, 3, 4, 5, 6, 7 },
            [FEMAP_Element.TopologyEnum.Brick20] = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19 },
        };

        private static readonly Dictionary<FEMAP_Element.TopologyEnum, zTopologyType> Topologies = new()
        {
            [FEMAP_Element.TopologyEnum.Point] = zTopologyType.FTO_POINT1,
            [FEMAP_Element.TopologyEnum.Line2] = zTopologyType.FTO_LINE2,
            [FEMAP_Element.TopologyEnum.Tri3] = zTopologyType.FTO_TRIA3,
            [FEMAP_Element.TopologyEnum.Tri6] = zTopologyType.FTO_TRIA6,
            [FEMAP_Element.TopologyEnum.Quad4] = zTopologyType.FTO_QUAD4,
            [FEMAP_Element.TopologyEnum.Quad8] = zTopologyType.FTO_QUAD8,
            [FEMAP_Element.TopologyEnum.Tetra4] = zTopologyType.FTO_TETRA4,
            [FEMAP_Element.TopologyEnum.Tetra10] = zTopologyType.FTO_TETRA10,
            [FEMAP_Element.TopologyEnum.Wedge6] = zTopologyType.FTO_WEDGE6,
            [FEMAP_Element.TopologyEnum.Wedge15] = zTopologyType.FTO_WEDGE15,
            [FEMAP_Element.TopologyEnum.Brick8] = zTopologyType.FTO_BRICK8,
            [FEMAP_Element.TopologyEnum.Brick20] = zTopologyType.FTO_BRICK20,
        };

        public static bool TryGetNodeSlots(FEMAP_Element.TopologyEnum topology, out int[] slots) =>
            NodeSlots.TryGetValue(topology, out slots!);

        public static bool TryToFemap(FEMAP_Element.TopologyEnum topology, out zTopologyType femapTopology) =>
            Topologies.TryGetValue(topology, out femapTopology);

        public static FEMAP_Element.TopologyEnum FromFemap(zTopologyType femapTopology)
        {
            foreach (var (topology, value) in Topologies)
                if (value == femapTopology) return topology;
            return FEMAP_Element.TopologyEnum.Other;
        }

        public static bool IsParabolic(FEMAP_Element.TopologyEnum topology) =>
            topology is FEMAP_Element.TopologyEnum.Line3 or FEMAP_Element.TopologyEnum.Tri6
                or FEMAP_Element.TopologyEnum.Quad8 or FEMAP_Element.TopologyEnum.Tetra10
                or FEMAP_Element.TopologyEnum.Wedge15 or FEMAP_Element.TopologyEnum.Brick20
                or FEMAP_Element.TopologyEnum.Pyramid13;
        //
        //  FEMAP numbers linear and parabolic versions of plane and solid families separately
        public static zElementType ToFemap(FEMAP_Element.ElementFamilyEnum family, bool parabolic) => family switch
        {
            FEMAP_Element.ElementFamilyEnum.Rod => zElementType.FET_L_ROD,
            FEMAP_Element.ElementFamilyEnum.Bar => zElementType.FET_L_BAR,
            FEMAP_Element.ElementFamilyEnum.Tube => zElementType.FET_L_TUBE,
            FEMAP_Element.ElementFamilyEnum.Link => zElementType.FET_L_LINK,
            FEMAP_Element.ElementFamilyEnum.Beam => parabolic ? zElementType.FET_P_BEAM : zElementType.FET_L_BEAM,
            FEMAP_Element.ElementFamilyEnum.Spring => zElementType.FET_L_SPRING,
            FEMAP_Element.ElementFamilyEnum.DOFSpring => zElementType.FET_L_DOF_SPRING,
            FEMAP_Element.ElementFamilyEnum.CurvedBeam => zElementType.FET_L_CURVED_BEAM,
            FEMAP_Element.ElementFamilyEnum.Gap => zElementType.FET_L_GAP,
            FEMAP_Element.ElementFamilyEnum.PlotOnly => zElementType.FET_L_PLOT,
            FEMAP_Element.ElementFamilyEnum.Shear => parabolic ? zElementType.FET_P_SHEAR : zElementType.FET_L_SHEAR,
            FEMAP_Element.ElementFamilyEnum.Membrane => parabolic ? zElementType.FET_P_MEMBRANE : zElementType.FET_L_MEMBRANE,
            FEMAP_Element.ElementFamilyEnum.Bending => parabolic ? zElementType.FET_P_BENDING : zElementType.FET_L_BENDING,
            FEMAP_Element.ElementFamilyEnum.Plate => parabolic ? zElementType.FET_P_PLATE : zElementType.FET_L_PLATE,
            FEMAP_Element.ElementFamilyEnum.PlaneStrain => parabolic ? zElementType.FET_P_PLANE_STRAIN : zElementType.FET_L_PLANE_STRAIN,
            FEMAP_Element.ElementFamilyEnum.Laminate => parabolic ? zElementType.FET_P_LAMINATE_PLATE : zElementType.FET_L_LAMINATE_PLATE,
            FEMAP_Element.ElementFamilyEnum.Axisymmetric => parabolic ? zElementType.FET_P_AXISYM : zElementType.FET_L_AXISYM,
            FEMAP_Element.ElementFamilyEnum.Solid => parabolic ? zElementType.FET_P_SOLID : zElementType.FET_L_SOLID,
            FEMAP_Element.ElementFamilyEnum.Mass => zElementType.FET_L_MASS,
            FEMAP_Element.ElementFamilyEnum.MassMatrix => zElementType.FET_L_MASS_MATRIX,
            FEMAP_Element.ElementFamilyEnum.StiffnessMatrix => zElementType.FET_L_STIFF_MATRIX,
            FEMAP_Element.ElementFamilyEnum.Rigid => zElementType.FET_L_RIGID,
            FEMAP_Element.ElementFamilyEnum.Weld => zElementType.FET_L_WELD,
            _ => zElementType.FET_NONE
        };

        public static FEMAP_Element.ElementFamilyEnum FromFemap(zElementType type) => type switch
        {
            zElementType.FET_L_ROD => FEMAP_Element.ElementFamilyEnum.Rod,
            zElementType.FET_L_BAR => FEMAP_Element.ElementFamilyEnum.Bar,
            zElementType.FET_L_TUBE or zElementType.FET_L_CURVED_TUBE => FEMAP_Element.ElementFamilyEnum.Tube,
            zElementType.FET_L_LINK => FEMAP_Element.ElementFamilyEnum.Link,
            zElementType.FET_L_BEAM or zElementType.FET_P_BEAM => FEMAP_Element.ElementFamilyEnum.Beam,
            zElementType.FET_L_SPRING => FEMAP_Element.ElementFamilyEnum.Spring,
            zElementType.FET_L_DOF_SPRING => FEMAP_Element.ElementFamilyEnum.DOFSpring,
            zElementType.FET_L_CURVED_BEAM => FEMAP_Element.ElementFamilyEnum.CurvedBeam,
            zElementType.FET_L_GAP => FEMAP_Element.ElementFamilyEnum.Gap,
            zElementType.FET_L_PLOT or zElementType.FET_L_PLOT_PLATE => FEMAP_Element.ElementFamilyEnum.PlotOnly,
            zElementType.FET_L_SHEAR or zElementType.FET_P_SHEAR => FEMAP_Element.ElementFamilyEnum.Shear,
            zElementType.FET_L_MEMBRANE or zElementType.FET_P_MEMBRANE => FEMAP_Element.ElementFamilyEnum.Membrane,
            zElementType.FET_L_BENDING or zElementType.FET_P_BENDING => FEMAP_Element.ElementFamilyEnum.Bending,
            zElementType.FET_L_PLATE or zElementType.FET_P_PLATE => FEMAP_Element.ElementFamilyEnum.Plate,
            zElementType.FET_L_PLANE_STRAIN or zElementType.FET_P_PLANE_STRAIN => FEMAP_Element.ElementFamilyEnum.PlaneStrain,
            zElementType.FET_L_LAMINATE_PLATE or zElementType.FET_P_LAMINATE_PLATE => FEMAP_Element.ElementFamilyEnum.Laminate,
            zElementType.FET_L_AXISYM or zElementType.FET_P_AXISYM
                or zElementType.FET_L_AXISYM_SHELL or zElementType.FET_P_AXISYM_SHELL => FEMAP_Element.ElementFamilyEnum.Axisymmetric,
            zElementType.FET_L_SOLID or zElementType.FET_P_SOLID => FEMAP_Element.ElementFamilyEnum.Solid,
            zElementType.FET_L_MASS => FEMAP_Element.ElementFamilyEnum.Mass,
            zElementType.FET_L_MASS_MATRIX => FEMAP_Element.ElementFamilyEnum.MassMatrix,
            zElementType.FET_L_STIFF_MATRIX => FEMAP_Element.ElementFamilyEnum.StiffnessMatrix,
            zElementType.FET_L_RIGID => FEMAP_Element.ElementFamilyEnum.Rigid,
            zElementType.FET_L_WELD => FEMAP_Element.ElementFamilyEnum.Weld,
            _ => FEMAP_Element.ElementFamilyEnum.Other
        };
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTY VALUES (pval array indices)
        //
        //  ************************************************************
        #region
        public const int PvalArea = 0;
        public const int PvalI1 = 1;
        public const int PvalI2 = 2;
        public const int PvalI12 = 3;
        public const int PvalJ = 4;
        public const int PvalThickness = 0;
        public const int PvalNSM = 7;
        //
        //  Mass elements: translational mass in each direction (verified on a CONM2 read by FEMAP 10.2)
        public static readonly int[] PvalMassXYZ = { 7, 11, 12 };
        public const int PvalPlateBendingRatio = 10;    //  12I/T^3
        public const int PvalPlateShearRatio = 11;      //  Ts/T
        public const int PvalCount = 189;              //  pval[0..188]
        //
        //  Values the Values dictionary can address directly, e.g. Values["pval[12]"] = 0.5
        public const string RawPvalPrefix = "pval[";

        public static bool HasSection(FEMAP_Element.ElementFamilyEnum family) =>
            family is FEMAP_Element.ElementFamilyEnum.Bar or FEMAP_Element.ElementFamilyEnum.Beam
                or FEMAP_Element.ElementFamilyEnum.CurvedBeam;

        public static bool HasAreaAndJ(FEMAP_Element.ElementFamilyEnum family) =>
            HasSection(family) || family == FEMAP_Element.ElementFamilyEnum.Rod;

        public static bool HasThickness(FEMAP_Element.ElementFamilyEnum family) =>
            family is FEMAP_Element.ElementFamilyEnum.Plate or FEMAP_Element.ElementFamilyEnum.PlaneStrain
                or FEMAP_Element.ElementFamilyEnum.Shear or FEMAP_Element.ElementFamilyEnum.Membrane
                or FEMAP_Element.ElementFamilyEnum.Bending;

        public static bool HasNSM(FEMAP_Element.ElementFamilyEnum family) =>
            HasAreaAndJ(family) || HasThickness(family) || family == FEMAP_Element.ElementFamilyEnum.Tube;

        public static bool TryParseRawPval(string key, out int index)
        {
            index = -1;
            return key.StartsWith(RawPvalPrefix, StringComparison.OrdinalIgnoreCase) && key.EndsWith(']')
                && int.TryParse(key.AsSpan(RawPvalPrefix.Length, key.Length - RawPvalPrefix.Length - 1), out index)
                && index is >= 0 and < PvalCount;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  MATERIALS, COORDINATE SYSTEMS, FUNCTIONS
        //
        //  ************************************************************
        #region
        public static zMaterialType ToFemap(FEMAP_Material.MaterialTypeEnum type) => type switch
        {
            FEMAP_Material.MaterialTypeEnum.Orthotropic2D => zMaterialType.FMT_ORTHOTROPIC_2D,
            FEMAP_Material.MaterialTypeEnum.Orthotropic3D => zMaterialType.FMT_ORTHOTROPIC_3D,
            FEMAP_Material.MaterialTypeEnum.Anisotropic2D => zMaterialType.FMT_ANISOTROPIC_2D,
            FEMAP_Material.MaterialTypeEnum.Anisotropic3D => zMaterialType.FMT_ANISOTROPIC_3D,
            FEMAP_Material.MaterialTypeEnum.HyperElastic => zMaterialType.FMT_HYPERELASTIC,
            FEMAP_Material.MaterialTypeEnum.Fluid => zMaterialType.FMT_FLUID,
            FEMAP_Material.MaterialTypeEnum.Other => zMaterialType.FMT_GENERAL,
            _ => zMaterialType.FMT_ISOTROPIC
        };

        public static FEMAP_Material.MaterialTypeEnum FromFemap(zMaterialType type) => type switch
        {
            zMaterialType.FMT_ISOTROPIC => FEMAP_Material.MaterialTypeEnum.Isotropic,
            zMaterialType.FMT_ORTHOTROPIC_2D => FEMAP_Material.MaterialTypeEnum.Orthotropic2D,
            zMaterialType.FMT_ORTHOTROPIC_3D => FEMAP_Material.MaterialTypeEnum.Orthotropic3D,
            zMaterialType.FMT_ANISOTROPIC_2D => FEMAP_Material.MaterialTypeEnum.Anisotropic2D,
            zMaterialType.FMT_ANISOTROPIC_3D => FEMAP_Material.MaterialTypeEnum.Anisotropic3D,
            zMaterialType.FMT_HYPERELASTIC => FEMAP_Material.MaterialTypeEnum.HyperElastic,
            zMaterialType.FMT_FLUID => FEMAP_Material.MaterialTypeEnum.Fluid,
            _ => FEMAP_Material.MaterialTypeEnum.Other
        };

        public static zCSysType ToFemap(CoordinateSystem.CoordinateSystemTypeEnum type) => type switch
        {
            CoordinateSystem.CoordinateSystemTypeEnum.Cylindrical or CoordinateSystem.CoordinateSystemTypeEnum.Polar
                => zCSysType.FCS_CYLINDRICAL,
            CoordinateSystem.CoordinateSystemTypeEnum.Spherical => zCSysType.FCS_SPHERICAL,
            _ => zCSysType.FCS_RECTANGULAR
        };

        public static CoordinateSystem.CoordinateSystemTypeEnum FromFemap(zCSysType type) => type switch
        {
            zCSysType.FCS_CYLINDRICAL => CoordinateSystem.CoordinateSystemTypeEnum.Cylindrical,
            zCSysType.FCS_SPHERICAL => CoordinateSystem.CoordinateSystemTypeEnum.Spherical,
            _ => CoordinateSystem.CoordinateSystemTypeEnum.Cartesian
        };

        public static zFunctionType ToFemap(FEMAP_Function.FunctionTypeEnum type) => type switch
        {
            FEMAP_Function.FunctionTypeEnum.VsTime => zFunctionType.FTB_TIME,
            FEMAP_Function.FunctionTypeEnum.VsTemperature => zFunctionType.FTB_TEMP,
            FEMAP_Function.FunctionTypeEnum.VsFrequency => zFunctionType.FTB_FREQ,
            FEMAP_Function.FunctionTypeEnum.StressVsStrain => zFunctionType.FTB_STRESSSTRAIN,
            FEMAP_Function.FunctionTypeEnum.DampingVsFrequency => zFunctionType.FTB_CRITDAMP,
            _ => zFunctionType.FTB_NONE
        };

        public static FEMAP_Function.FunctionTypeEnum FromFemap(zFunctionType type) => type switch
        {
            zFunctionType.FTB_NONE => FEMAP_Function.FunctionTypeEnum.Dimensionless,
            zFunctionType.FTB_TIME => FEMAP_Function.FunctionTypeEnum.VsTime,
            zFunctionType.FTB_TEMP => FEMAP_Function.FunctionTypeEnum.VsTemperature,
            zFunctionType.FTB_FREQ => FEMAP_Function.FunctionTypeEnum.VsFrequency,
            zFunctionType.FTB_STRESSSTRAIN => FEMAP_Function.FunctionTypeEnum.StressVsStrain,
            zFunctionType.FTB_GDAMP or zFunctionType.FTB_CRITDAMP or zFunctionType.FTB_QDAMP
                => FEMAP_Function.FunctionTypeEnum.DampingVsFrequency,
            _ => FEMAP_Function.FunctionTypeEnum.Other
        };
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  LOADS
        //
        //  ************************************************************
        #region
        //
        //  Loads written as one LoadMesh record per node.  Temperature is written separately
        //  (LoadNTemp) and body accelerations live on the load set itself.
        public static bool TryGetNodalLoadType(FEMAP_Load.LoadTypeEnum type, out zLoadType femapType)
        {
            femapType = type switch
            {
                FEMAP_Load.LoadTypeEnum.Force => zLoadType.FLT_NFORCE,
                FEMAP_Load.LoadTypeEnum.Moment => zLoadType.FLT_NMOMENT,
                FEMAP_Load.LoadTypeEnum.EnforcedDisplacement => zLoadType.FLT_NDISPLACEMENT,
                FEMAP_Load.LoadTypeEnum.EnforcedRotation => zLoadType.FLT_NROTDISPLACEMENT,
                FEMAP_Load.LoadTypeEnum.Velocity => zLoadType.FLT_NVELOCITY,
                FEMAP_Load.LoadTypeEnum.Acceleration => zLoadType.FLT_NACCELERATION,
                FEMAP_Load.LoadTypeEnum.HeatGeneration => zLoadType.FLT_NHEATGEN,
                FEMAP_Load.LoadTypeEnum.HeatFlux => zLoadType.FLT_NHEATFLUX,
                _ => (zLoadType)(-1)
            };
            return (int)femapType >= 0;
        }
        //
        //  Loads written as one LoadMesh record per element face
        public static bool TryGetElementLoadType(FEMAP_Load.LoadTypeEnum type, out zLoadType femapType)
        {
            femapType = type switch
            {
                FEMAP_Load.LoadTypeEnum.Pressure => zLoadType.FLT_EPRESSURE,
                FEMAP_Load.LoadTypeEnum.HeatFlux => zLoadType.FLT_EHEATFLUX,
                FEMAP_Load.LoadTypeEnum.HeatGeneration => zLoadType.FLT_EHEATGEN,
                _ => (zLoadType)(-1)
            };
            return (int)femapType >= 0;
        }

        public static FEMAP_Load.LoadTypeEnum? FromFemap(zLoadType type) => type switch
        {
            zLoadType.FLT_NFORCE => FEMAP_Load.LoadTypeEnum.Force,
            zLoadType.FLT_NMOMENT => FEMAP_Load.LoadTypeEnum.Moment,
            zLoadType.FLT_NDISPLACEMENT => FEMAP_Load.LoadTypeEnum.EnforcedDisplacement,
            zLoadType.FLT_NROTDISPLACEMENT => FEMAP_Load.LoadTypeEnum.EnforcedRotation,
            zLoadType.FLT_NVELOCITY => FEMAP_Load.LoadTypeEnum.Velocity,
            zLoadType.FLT_NACCELERATION => FEMAP_Load.LoadTypeEnum.Acceleration,
            zLoadType.FLT_NHEATGEN or zLoadType.FLT_EHEATGEN => FEMAP_Load.LoadTypeEnum.HeatGeneration,
            zLoadType.FLT_NHEATFLUX or zLoadType.FLT_EHEATFLUX => FEMAP_Load.LoadTypeEnum.HeatFlux,
            zLoadType.FLT_EPRESSURE => FEMAP_Load.LoadTypeEnum.Pressure,
            _ => null
        };

        public static bool IsVector(zLoadType type) =>
            type is zLoadType.FLT_NFORCE or zLoadType.FLT_NMOMENT or zLoadType.FLT_NDISPLACEMENT
                or zLoadType.FLT_NROTDISPLACEMENT or zLoadType.FLT_NVELOCITY or zLoadType.FLT_NACCELERATION;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  ANALYSIS & OUTPUT
        //
        //  ************************************************************
        #region
        public static zAnalysisMgrProgram ToFemap(FEMAP_AnalysisSet.AnalysisProgramEnum program) => program switch
        {
            FEMAP_AnalysisSet.AnalysisProgramEnum.Simcenter_Nastran => zAnalysisMgrProgram.FAM_NX_NASTRAN,
            FEMAP_AnalysisSet.AnalysisProgramEnum.MSC_Nastran => zAnalysisMgrProgram.FAM_MSC_NASTRAN,
            FEMAP_AnalysisSet.AnalysisProgramEnum.ANSYS => zAnalysisMgrProgram.FAM_ANSYS,
            FEMAP_AnalysisSet.AnalysisProgramEnum.ABAQUS => zAnalysisMgrProgram.FAM_ABAQUS,
            FEMAP_AnalysisSet.AnalysisProgramEnum.LS_DYNA => zAnalysisMgrProgram.FAM_LS_DYNA,
            FEMAP_AnalysisSet.AnalysisProgramEnum.Marc => zAnalysisMgrProgram.FAM_MARC,
            _ => zAnalysisMgrProgram.FAM_UNKNOWN
        };

        public static FEMAP_AnalysisSet.AnalysisProgramEnum FromFemap(zAnalysisMgrProgram program) => program switch
        {
            zAnalysisMgrProgram.FAM_NX_NASTRAN => FEMAP_AnalysisSet.AnalysisProgramEnum.Simcenter_Nastran,
            zAnalysisMgrProgram.FAM_MSC_NASTRAN => FEMAP_AnalysisSet.AnalysisProgramEnum.MSC_Nastran,
            zAnalysisMgrProgram.FAM_ANSYS => FEMAP_AnalysisSet.AnalysisProgramEnum.ANSYS,
            zAnalysisMgrProgram.FAM_ABAQUS => FEMAP_AnalysisSet.AnalysisProgramEnum.ABAQUS,
            zAnalysisMgrProgram.FAM_LS_DYNA => FEMAP_AnalysisSet.AnalysisProgramEnum.LS_DYNA,
            zAnalysisMgrProgram.FAM_MARC => FEMAP_AnalysisSet.AnalysisProgramEnum.Marc,
            _ => FEMAP_AnalysisSet.AnalysisProgramEnum.Other
        };

        public static zAnalysisType ToFemap(FEMAP_AnalysisSet.AnalysisTypeEnum type) => type switch
        {
            FEMAP_AnalysisSet.AnalysisTypeEnum.LinearStatic => zAnalysisType.FAT_STATIC,
            FEMAP_AnalysisSet.AnalysisTypeEnum.NormalModes => zAnalysisType.FAT_MODES,
            FEMAP_AnalysisSet.AnalysisTypeEnum.Buckling => zAnalysisType.FAT_LINEAR_BUCKLING,
            FEMAP_AnalysisSet.AnalysisTypeEnum.NonlinearStatic => zAnalysisType.FAT_NONLINEAR_STATIC,
            FEMAP_AnalysisSet.AnalysisTypeEnum.TransientDynamic => zAnalysisType.FAT_TRANSIENT,
            FEMAP_AnalysisSet.AnalysisTypeEnum.FrequencyResponse => zAnalysisType.FAT_FREQUENCY_RESPONSE,
            FEMAP_AnalysisSet.AnalysisTypeEnum.RandomResponse => zAnalysisType.FAT_RANDOM,
            FEMAP_AnalysisSet.AnalysisTypeEnum.ResponseSpectrum => zAnalysisType.FAT_RESPONSE_SPECTRUM,
            FEMAP_AnalysisSet.AnalysisTypeEnum.SteadyStateHeatTransfer => zAnalysisType.FAT_STEADY_STATE_HEAT,
            FEMAP_AnalysisSet.AnalysisTypeEnum.TransientHeatTransfer => zAnalysisType.FAT_TRANSIENT_HEAT,
            _ => zAnalysisType.FAT_UNKNOWN
        };

        public static FEMAP_AnalysisSet.AnalysisTypeEnum FromFemap(zAnalysisType type) => type switch
        {
            zAnalysisType.FAT_STATIC => FEMAP_AnalysisSet.AnalysisTypeEnum.LinearStatic,
            zAnalysisType.FAT_MODES => FEMAP_AnalysisSet.AnalysisTypeEnum.NormalModes,
            zAnalysisType.FAT_LINEAR_BUCKLING => FEMAP_AnalysisSet.AnalysisTypeEnum.Buckling,
            zAnalysisType.FAT_NONLINEAR_STATIC => FEMAP_AnalysisSet.AnalysisTypeEnum.NonlinearStatic,
            zAnalysisType.FAT_TRANSIENT or zAnalysisType.FAT_NONLINEAR_TRANSIENT => FEMAP_AnalysisSet.AnalysisTypeEnum.TransientDynamic,
            zAnalysisType.FAT_FREQUENCY_RESPONSE => FEMAP_AnalysisSet.AnalysisTypeEnum.FrequencyResponse,
            zAnalysisType.FAT_RANDOM => FEMAP_AnalysisSet.AnalysisTypeEnum.RandomResponse,
            zAnalysisType.FAT_RESPONSE_SPECTRUM => FEMAP_AnalysisSet.AnalysisTypeEnum.ResponseSpectrum,
            zAnalysisType.FAT_STEADY_STATE_HEAT => FEMAP_AnalysisSet.AnalysisTypeEnum.SteadyStateHeatTransfer,
            zAnalysisType.FAT_TRANSIENT_HEAT => FEMAP_AnalysisSet.AnalysisTypeEnum.TransientHeatTransfer,
            _ => FEMAP_AnalysisSet.AnalysisTypeEnum.Other
        };

        public static zAnalysisProgram ToOutputProgram(FEMAP_AnalysisSet.AnalysisProgramEnum program) =>
            (zAnalysisProgram)(int)ToFemap(program);
        //
        //  Output request flag -> index into the analysis case Output[] array
        public static readonly (FEMAP_AnalysisSet.OutputRequestEnum Flag, zAnalysisOutputRequest Index)[] OutputRequests =
        {
            (FEMAP_AnalysisSet.OutputRequestEnum.AppliedLoad, zAnalysisOutputRequest.FABC_ND_APPLIED_LOAD),
            (FEMAP_AnalysisSet.OutputRequestEnum.ConstraintForce, zAnalysisOutputRequest.FABC_ND_REACTION_FORCE),
            (FEMAP_AnalysisSet.OutputRequestEnum.Displacement, zAnalysisOutputRequest.FABC_ND_DISPLACEMENT),
            (FEMAP_AnalysisSet.OutputRequestEnum.Velocity, zAnalysisOutputRequest.FABC_ND_VELOCITY),
            (FEMAP_AnalysisSet.OutputRequestEnum.Acceleration, zAnalysisOutputRequest.FABC_ND_ACCELERATION),
            (FEMAP_AnalysisSet.OutputRequestEnum.Temperature, zAnalysisOutputRequest.FABC_ND_TEMPERATURE),
            (FEMAP_AnalysisSet.OutputRequestEnum.ElementForce, zAnalysisOutputRequest.FABC_EL_FORCE),
            (FEMAP_AnalysisSet.OutputRequestEnum.Stress, zAnalysisOutputRequest.FABC_EL_STRESS),
            (FEMAP_AnalysisSet.OutputRequestEnum.Strain, zAnalysisOutputRequest.FABC_EL_STRAIN),
            (FEMAP_AnalysisSet.OutputRequestEnum.StrainEnergy, zAnalysisOutputRequest.FABC_EL_STRAIN_ENERGY),
            (FEMAP_AnalysisSet.OutputRequestEnum.HeatFlux, zAnalysisOutputRequest.FABC_EL_HEAT_FLUX),
        };
        //
        //  Output request value: 0 = off, -1 = full model (a positive value would be a group ID)
        public const int OutputOff = 0;
        public const int OutputFullModel = -1;

        public static zDataType? ToFemapDataType(FEMAP_Entity.FEMAP_EntityTypeEnum type) => type switch
        {
            FEMAP_Entity.FEMAP_EntityTypeEnum.Point => zDataType.FT_POINT,
            FEMAP_Entity.FEMAP_EntityTypeEnum.Curve => zDataType.FT_CURVE,
            FEMAP_Entity.FEMAP_EntityTypeEnum.Surface => zDataType.FT_SURFACE,
            FEMAP_Entity.FEMAP_EntityTypeEnum.Solid => zDataType.FT_SOLID,
            FEMAP_Entity.FEMAP_EntityTypeEnum.CoordinateSystem => zDataType.FT_CSYS,
            FEMAP_Entity.FEMAP_EntityTypeEnum.Node => zDataType.FT_NODE,
            FEMAP_Entity.FEMAP_EntityTypeEnum.Element => zDataType.FT_ELEM,
            FEMAP_Entity.FEMAP_EntityTypeEnum.Material => zDataType.FT_MATL,
            FEMAP_Entity.FEMAP_EntityTypeEnum.Property => zDataType.FT_PROP,
            _ => null
        };
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  VARIANT ARRAYS
        //
        //  COM returns SAFEARRAYs as typed arrays or as object[] depending on the element type.
        //  ************************************************************
        #region
        public static int[] ToIntArray(object? value) => value switch
        {
            null => Array.Empty<int>(),
            int[] ints => ints,
            Array array => ConvertArray(array, Convert.ToInt32),
            _ => new[] { Convert.ToInt32(value) }
        };

        public static double[] ToDoubleArray(object? value) => value switch
        {
            null => Array.Empty<double>(),
            double[] doubles => doubles,
            Array array => ConvertArray(array, Convert.ToDouble),
            _ => new[] { Convert.ToDouble(value) }
        };

        private static T[] ConvertArray<T>(Array array, Func<object?, T> convert)
        {
            var result = new T[array.Length];
            int i = 0;
            foreach (var item in array) result[i++] = convert(item);
            return result;
        }
        #endregion
        //  *****************************************************************************************
    }
}
