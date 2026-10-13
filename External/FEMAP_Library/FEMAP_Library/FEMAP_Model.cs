using System;
using System.Collections.Generic;
using System.Linq;
using Applications;
using CAD;
using SE_Library;
using SystemsEngineeringLibrary;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_MODEL
    //
    //  A FEMAP model file (.modfem).  Each entity type has its own list and ID space; the
    //  "Current" properties mirror FEMAP's active coordinate system, material, property,
    //  load set, constraint set and analysis set.
    //  ************************************************************
    public class FEMAP_Model : AppFile
    {
        //  *****************************************************************************************
        //  FEMAPMODEL CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_Model()
        {
            Extension = ".modfem";
            MyCSyses.Add(FEMAP_CoordinateSystem.BasicRectangular());
            MyCSyses.Add(FEMAP_CoordinateSystem.BasicCylindrical());
            MyCSyses.Add(FEMAP_CoordinateSystem.BasicSpherical());
            CurrentCSys = MyCSyses[0];
        }

        public FEMAP_Model(string name, string path = "") : this()
        {
            Name = name;
            Path = path;
            MyMesh.Name = name;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        //
        //  Units (FEMAP itself is unitless; this records the system the values are entered in)
        public UnitOfMeasure.SystemOfUnitsEnum SystemOfUnits { get; set; } = UnitOfMeasure.SystemOfUnitsEnum.SI;
        //
        //  Owned & Owning Objects
        //
        //  Systems-engineering analysis this model supports
        public SE_Analysis? MyAnalysis { get; set; }
        //
        //  CAD Models the geometry was imported from
        public CAD_Model? CurrentCAD_Model { get; set; }
        public List<CAD_Model> MyCAD_Models { get; set; } = new();
        //
        //  Coordinate Systems (0, 1, 2 are the basic systems)
        public FEMAP_CoordinateSystem CurrentCSys { get; set; }
        public List<FEMAP_CoordinateSystem> MyCSyses { get; set; } = new();
        //
        //  Geometry
        public List<FEMAP_Surface> MySurfaces { get; set; } = new();
        public List<FEMAP_Solid> MySolids { get; set; } = new();
        //
        //  Mesh: all nodes and elements
        public FEMAP_Mesh MyMesh { get; set; } = new();
        public IEnumerable<FEMAP_Node> MyNodes => MyMesh.FEMAP_Nodes;
        public IEnumerable<FEMAP_Element> MyElements => MyMesh.FEMAP_Elements;
        //
        //  Materials & Properties
        public FEMAP_Material? CurrentMaterial { get; set; }
        public List<FEMAP_Material> MyMaterials { get; set; } = new();
        public FEMAP_Property? CurrentProperty { get; set; }
        public List<FEMAP_Property> MyProperties { get; set; } = new();
        //
        //  Boundary Condition Sets
        public FEMAP_ConstraintSet? CurrentConstraintSet { get; set; }
        public List<FEMAP_ConstraintSet> MyConstraintSets { get; set; } = new();
        public FEMAP_LoadSet? CurrentLoadSet { get; set; }
        public List<FEMAP_LoadSet> MyLoadSets { get; set; } = new();
        //
        //  Functions & Groups
        public List<FEMAP_Function> MyFunctions { get; set; } = new();
        public List<FEMAP_Group> MyGroups { get; set; } = new();
        //
        //  Analysis & Results
        public FEMAP_AnalysisSet? CurrentAnalysisSet { get; set; }
        public List<FEMAP_AnalysisSet> MyAnalysisSets { get; set; } = new();
        public FEMAP_OutputSet? CurrentOutputSet { get; set; }
        public List<FEMAP_OutputSet> MyOutputSets { get; set; } = new();
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  Each Add method numbers an unnumbered entity (FEMAP_ID <= 0) with the next free ID for
        //  its type, rejects duplicate IDs, and makes the entity current where FEMAP has an
        //  active entity of that type.
        //  ************************************************************
        #region
        //
        //  CAD
        public CAD_Model AddCAD_Model(CAD_Model cadModel)
        {
            ArgumentNullException.ThrowIfNull(cadModel);
            if (!MyCAD_Models.Contains(cadModel)) MyCAD_Models.Add(cadModel);
            if (MyAnalysis is not null && !MyAnalysis.CAD_Models.Contains(cadModel)) MyAnalysis.CAD_Models.Add(cadModel);
            CurrentCAD_Model = cadModel;
            return cadModel;
        }
        //
        //  Coordinate Systems
        public FEMAP_CoordinateSystem AddCoordinateSystem(FEMAP_CoordinateSystem csys)
        {
            FEMAP_EntityList.Add(MyCSyses, csys);
            CurrentCSys = csys;
            return csys;
        }
        //
        //  Geometry
        public FEMAP_Surface AddSurface(FEMAP_Surface surface) => FEMAP_EntityList.Add(MySurfaces, surface);

        public FEMAP_Solid AddSolid(FEMAP_Solid solid)
        {
            FEMAP_EntityList.Add(MySolids, solid);
            foreach (var surface in solid.MySurfaces.Where(s => !MySurfaces.Contains(s)))
                AddSurface(surface);
            return solid;
        }
        //
        //  Materials & Properties
        public FEMAP_Material AddMaterial(FEMAP_Material material)
        {
            FEMAP_EntityList.Add(MyMaterials, material);
            CurrentMaterial = material;
            return material;
        }

        public FEMAP_Material AddMaterial(Material seMaterial) => AddMaterial(FEMAP_Material.FromSEMaterial(seMaterial));

        public FEMAP_Property AddProperty(FEMAP_Property property)
        {
            FEMAP_EntityList.Add(MyProperties, property);
            if (property.Material is not null && !MyMaterials.Contains(property.Material))
                AddMaterial(property.Material);
            CurrentProperty = property;
            return property;
        }
        //
        //  Mesh
        public FEMAP_Node AddNode(double x, double y, double z = 0.0, FEMAP_CoordinateSystem? definitionCSys = null)
        {
            var node = new FEMAP_Node(0, x, y, z) { DefinitionCSys = definitionCSys };
            return MyMesh.AddNode(node);
        }

        public FEMAP_Element AddElement(FEMAP_Element.TopologyEnum topology, FEMAP_Property property,
                                        params FEMAP_Node[] nodes)
        {
            ArgumentNullException.ThrowIfNull(property);
            int required = FEMAP_Element.RequiredNodeCount(topology);
            if (required > 0 && nodes.Length != required)
                throw new ArgumentException($"{topology} needs {required} nodes, got {nodes.Length}.", nameof(nodes));

            if (!MyProperties.Contains(property)) AddProperty(property);

            var element = new FEMAP_Element(0, property.Family, topology, property);
            element.Connect(nodes);
            return MyMesh.AddElement(element);
        }

        public FEMAP_Node? FindNode(int femapId) => MyMesh.FindNode(femapId);
        public FEMAP_Element? FindElement(int femapId) => MyMesh.FindElement(femapId);
        //
        //  Boundary Condition Sets
        public FEMAP_ConstraintSet AddConstraintSet(string? name = null)
        {
            var set = FEMAP_EntityList.Add(MyConstraintSets, new FEMAP_ConstraintSet(0, name));
            CurrentConstraintSet = set;
            return set;
        }

        public FEMAP_LoadSet AddLoadSet(string? name = null)
        {
            var set = FEMAP_EntityList.Add(MyLoadSets, new FEMAP_LoadSet(0, name));
            CurrentLoadSet = set;
            return set;
        }
        //
        //  Functions & Groups
        public FEMAP_Function AddFunction(FEMAP_Function function) => FEMAP_EntityList.Add(MyFunctions, function);

        public FEMAP_Group AddGroup(string? name = null) => FEMAP_EntityList.Add(MyGroups, new FEMAP_Group(0, name));
        //
        //  Analysis & Results
        public FEMAP_AnalysisSet AddAnalysisSet(string? name, FEMAP_AnalysisSet.AnalysisTypeEnum type,
            FEMAP_AnalysisSet.AnalysisProgramEnum program = FEMAP_AnalysisSet.AnalysisProgramEnum.Simcenter_Nastran)
        {
            var set = FEMAP_EntityList.Add(MyAnalysisSets, new FEMAP_AnalysisSet(0, name, type, program));
            set.MyAnalysis = MyAnalysis;
            CurrentAnalysisSet = set;
            return set;
        }

        public FEMAP_OutputSet AddOutputSet(FEMAP_OutputSet outputSet)
        {
            FEMAP_EntityList.Add(MyOutputSets, outputSet);
            outputSet.MyAnalysisSet ??= CurrentAnalysisSet;
            CurrentOutputSet = outputSet;
            return outputSet;
        }
        //
        //  Create the systems-engineering analysis record for this model and link it to the
        //  CAD models and analysis sets
        public SE_Analysis CreateSEAnalysis()
        {
            var analysis = new SE_Analysis
            {
                Name = Name,
                MyTool = SE_Analysis.AnalysisToolEnum.Other,
                MyAnalysisType = CurrentAnalysisSet?.ToSEAnalysisType() ?? SE_Analysis.AnalysisTypeEnum.Structural
            };
            foreach (var cadModel in MyCAD_Models) analysis.CAD_Models.Add(cadModel);
            if (CurrentCAD_Model is not null) analysis.CurrentCAD_Model = CurrentCAD_Model;
            foreach (var set in MyAnalysisSets) set.MyAnalysis = analysis;

            MyAnalysis = analysis;
            return analysis;
        }
        //
        //  Problems that would stop the model from being analyzed; empty when it is ready
        public List<string> Validate()
        {
            var issues = new List<string>();

            foreach (var element in MyElements)
            {
                if (element.Property is null)
                    issues.Add($"{element} has no property.");
                if (element.Orientation is null && element.Family is FEMAP_Element.ElementFamilyEnum.Bar
                        or FEMAP_Element.ElementFamilyEnum.Beam or FEMAP_Element.ElementFamilyEnum.CurvedBeam)
                    issues.Add($"{element} has no orientation vector.");
                if (!element.IsComplete)
                    issues.Add($"{element} has {element.Nodes.Count} nodes; {element.Topology} needs {FEMAP_Element.RequiredNodeCount(element.Topology)}.");
            }

            foreach (var property in MyProperties.Where(p => p.Material is null && NeedsMaterial(p.Family)))
                issues.Add($"{property} has no material.");

            foreach (var set in MyAnalysisSets)
            {
                if (set.MyCases.Count == 0)
                    issues.Add($"{set} has no analysis cases.");

                foreach (var analysisCase in set.MyCases)
                {
                    bool needsConstraints = !set.IsThermal && set.AnalysisType != FEMAP_AnalysisSet.AnalysisTypeEnum.NormalModes;
                    if (needsConstraints && (analysisCase.MyConstraintSet is null || analysisCase.MyConstraintSet.MyConstraints.Count == 0))
                        issues.Add($"{set}, {analysisCase} has no constraints.");
                    if (set.AnalysisType == FEMAP_AnalysisSet.AnalysisTypeEnum.LinearStatic
                        && (analysisCase.MyLoadSet is null || analysisCase.MyLoadSet.MyLoads.Count == 0))
                        issues.Add($"{set}, {analysisCase} has no loads.");
                }

                bool structural = !set.IsThermal;
                foreach (var material in MyMaterials.Where(m => m.MaterialType == FEMAP_Material.MaterialTypeEnum.Isotropic))
                {
                    if (structural && material.YoungsModulus is null)
                        issues.Add($"{material} has no Young's modulus (needed by {set}).");
                    if (set.IsThermal && material.ThermalConductivity is null)
                        issues.Add($"{material} has no thermal conductivity (needed by {set}).");
                }
            }

            return issues.Distinct().ToList();
        }
        //
        //  Families whose stiffness comes from a material.  Springs, masses, matrices, gaps,
        //  rigid and plot-only elements carry their values on the property instead.
        private static bool NeedsMaterial(FEMAP_Element.ElementFamilyEnum family) => family is
            FEMAP_Element.ElementFamilyEnum.Rod or FEMAP_Element.ElementFamilyEnum.Bar or FEMAP_Element.ElementFamilyEnum.Tube
            or FEMAP_Element.ElementFamilyEnum.Beam or FEMAP_Element.ElementFamilyEnum.CurvedBeam or FEMAP_Element.ElementFamilyEnum.Shear
            or FEMAP_Element.ElementFamilyEnum.Membrane or FEMAP_Element.ElementFamilyEnum.Bending or FEMAP_Element.ElementFamilyEnum.Plate
            or FEMAP_Element.ElementFamilyEnum.PlaneStrain or FEMAP_Element.ElementFamilyEnum.Axisymmetric or FEMAP_Element.ElementFamilyEnum.Solid;
        #endregion
        //  *****************************************************************************************
    }
}
