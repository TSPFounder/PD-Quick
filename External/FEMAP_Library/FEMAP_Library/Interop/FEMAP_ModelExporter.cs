using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using femap;
using static FEMAP_Library.FEMAP_Connection;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_MODELEXPORTER
    //
    //  Writes a FEMAP_Model into the model open in FEMAP, in dependency order.  Anything that
    //  has no FEMAP API equivalent is recorded in the report instead of stopping the export.
    //  ************************************************************
    [SupportedOSPlatform("windows")]
    internal sealed class FEMAP_ModelExporter
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        private readonly model _Api;
        private readonly FEMAP_TransferReport _Report = new();
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FEMAP_MODELEXPORTER CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_ModelExporter(model api)
        {
            _Api = api;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public FEMAP_TransferReport Export(FEMAP_Model source)
        {
            ArgumentNullException.ThrowIfNull(source);

            foreach (var solid in source.MySolids)
                _Report.Skip($"{solid}: geometry is not exported; mesh it in FEMAP or export its mesh.");
            foreach (var surface in source.MySurfaces)
                _Report.Skip($"Surface {surface.FEMAP_ID}: geometry is not exported.");

            _Api.feAppLockDraw();
            try
            {
                WriteCoordinateSystems(source);
                WriteFunctions(source);
                WriteMaterials(source);
                WriteProperties(source);
                WriteNodes(source);
                WriteElements(source);
                WriteConstraintSets(source);
                WriteLoadSets(source);
                WriteGroups(source);
                WriteAnalysisSets(source);
                WriteOutputSets(source);
            }
            finally
            {
                _Api.feAppUnlockDraw();
                _Api.feViewRegenerate(0);
            }
            return _Report;
        }
        //
        //  Coordinate Systems (the basic systems 0-2 already exist in every FEMAP model)
        private void WriteCoordinateSystems(FEMAP_Model source)
        {
            var cs = _Api.feCSys;
            try
            {
                foreach (var csys in source.MyCSyses.Where(c => !c.IsBasic))
                {
                    cs.title = csys.Name ?? string.Empty;
                    cs.type = FEMAP_InteropMap.ToFemap(csys.MyType);
                    cs.defCSys = csys.DefinitionCSys?.FEMAP_ID ?? 0;
                    cs.x = csys.OriginLocation?.X_Value ?? 0.0;
                    cs.y = csys.OriginLocation?.Y_Value ?? 0.0;
                    cs.z = csys.OriginLocation?.Z_Value_Cartesian ?? 0.0;
                    cs.rotx = 0.0;
                    cs.roty = 0.0;
                    cs.rotz = 0.0;
                    Check(cs.Put(csys.FEMAP_ID), $"store coordinate system {csys.FEMAP_ID}");
                    _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.CoordinateSystem);

                    if (csys.BaseVector is not null)
                        _Report.Skip($"Coordinate system {csys.FEMAP_ID}: orientation not exported (one base vector does not fix the axes); written aligned with its definition system.");
                }
            }
            finally { Release(cs); }
        }
        //
        //  Functions
        private void WriteFunctions(FEMAP_Model source)
        {
            var fn = _Api.feFunction;
            try
            {
                foreach (var function in source.MyFunctions)
                {
                    fn.title = function.Name ?? string.Empty;
                    fn.type = FEMAP_InteropMap.ToFemap(function.FunctionType);
                    var xs = function.Points.Select(p => p.X).ToArray();
                    var ys = function.Points.Select(p => p.Y).ToArray();
                    Check(fn.PutFunctionList(xs.Length, xs, ys), $"store the points of function {function.FEMAP_ID}");
                    Check(fn.Put(function.FEMAP_ID), $"store function {function.FEMAP_ID}");
                    _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Function);
                }
            }
            finally { Release(fn); }
        }
        //
        //  Materials
        private void WriteMaterials(FEMAP_Model source)
        {
            var mt = _Api.feMatl;
            try
            {
                foreach (var material in source.MyMaterials)
                {
                    mt.title = material.Name ?? string.Empty;
                    mt.type = FEMAP_InteropMap.ToFemap(material.MaterialType);
                    mt.Ex = material.YoungsModulus ?? 0.0;
                    mt.Gx = material.ShearModulus ?? 0.0;
                    mt.Nuxy = material.PoissonsRatio ?? 0.0;
                    mt.Density = material.Density ?? 0.0;
                    mt.Alphaxx = material.ThermalExpansion ?? 0.0;
                    mt.RefTemp = material.ReferenceTemperature ?? 0.0;
                    mt.Kxx = material.ThermalConductivity ?? 0.0;
                    mt.Cp = material.SpecificHeat ?? 0.0;
                    mt.TensionLimit1 = material.TensionLimit ?? 0.0;
                    mt.CompressionLimit1 = material.CompressionLimit ?? 0.0;
                    mt.ShearLimit = material.ShearLimit ?? 0.0;
                    Check(mt.Put(material.FEMAP_ID), $"store material {material.FEMAP_ID}");
                    _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Material);

                    if (material.MaterialType != FEMAP_Material.MaterialTypeEnum.Isotropic)
                        _Report.Skip($"{material}: only isotropic constants are exported; set the {material.MaterialType} constants in FEMAP.");
                }
            }
            finally { Release(mt); }
        }
        //
        //  Properties.  A property is written as parabolic when any element using it is.
        private void WriteProperties(FEMAP_Model source)
        {
            var parabolic = source.MyElements
                .Where(e => e.Property is not null && FEMAP_InteropMap.IsParabolic(e.Topology))
                .Select(e => e.Property!)
                .ToHashSet();

            var pr = _Api.feProp;
            try
            {
                foreach (var property in source.MyProperties)
                {
                    var type = FEMAP_InteropMap.ToFemap(property.Family, parabolic.Contains(property));
                    if (type == zElementType.FET_NONE)
                    {
                        _Report.Skip($"{property}: family {property.Family} has no FEMAP property type.");
                        continue;
                    }

                    pr.title = property.Name ?? string.Empty;
                    pr.type = type;
                    pr.matlID = property.Material?.FEMAP_ID ?? 0;
                    pr.vpval = PropertyValues(property);
                    Check(pr.Put(property.FEMAP_ID), $"store property {property.FEMAP_ID}");
                    _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Property);
                }
            }
            finally { Release(pr); }
        }

        private double[] PropertyValues(FEMAP_Property property)
        {
            var pval = new double[FEMAP_InteropMap.PvalCount];
            var family = property.Family;

            if (FEMAP_InteropMap.HasAreaAndJ(family))
            {
                pval[FEMAP_InteropMap.PvalArea] = property.Area ?? 0.0;
                pval[FEMAP_InteropMap.PvalJ] = property.TorsionalConstant ?? 0.0;
            }
            if (FEMAP_InteropMap.HasSection(family))
            {
                pval[FEMAP_InteropMap.PvalI1] = property.I1 ?? 0.0;
                pval[FEMAP_InteropMap.PvalI2] = property.I2 ?? 0.0;
                pval[FEMAP_InteropMap.PvalI12] = property.I12 ?? 0.0;
            }
            if (FEMAP_InteropMap.HasThickness(family))
            {
                double t = property.Thickness ?? 0.0;
                pval[FEMAP_InteropMap.PvalThickness] = t;
                if (family == FEMAP_Element.ElementFamilyEnum.Plate)
                {
                    //  Uniform thickness at all four corners, and FEMAP's default bending / shear ratios
                    pval[1] = pval[2] = pval[3] = t;
                    pval[FEMAP_InteropMap.PvalPlateBendingRatio] = 1.0;
                    pval[FEMAP_InteropMap.PvalPlateShearRatio] = 5.0 / 6.0;
                }
            }
            if (FEMAP_InteropMap.HasNSM(family))
                pval[FEMAP_InteropMap.PvalNSM] = property.NonStructuralMass ?? 0.0;
            if (family == FEMAP_Element.ElementFamilyEnum.Mass && property.Mass is double mass)
                foreach (int index in FEMAP_InteropMap.PvalMassXYZ) pval[index] = mass;
            //
            //  Raw overrides: Values["pval[n]"]
            foreach (var (key, value) in property.Values)
            {
                if (FEMAP_InteropMap.TryParseRawPval(key, out int index))
                    pval[index] = value;
                else
                    _Report.Skip($"{property}: value '{key}' has no FEMAP location; use the key \"pval[n]\" to place it.");
            }
            return pval;
        }
        //
        //  Nodes, in one bulk call.  Coordinates are global rectangular.
        private void WriteNodes(FEMAP_Model source)
        {
            var nodes = source.MyNodes.ToArray();
            if (nodes.Length == 0) return;

            int n = nodes.Length;
            var ids = new int[n];
            var xyz = new double[3 * n];
            var layer = new int[n];
            var color = new int[n];
            var type = new int[n];
            var defCSys = new int[n];
            var outCSys = new int[n];
            var permBC = new int[6 * n];

            int activeLayer = ActiveLayer();
            int nodeColor = (int)_Api.Info_Color[zDataType.FT_NODE];

            for (int i = 0; i < n; i++)
            {
                var node = nodes[i];
                ids[i] = node.FEMAP_ID;
                xyz[3 * i] = node.X_Value;
                xyz[3 * i + 1] = node.Y_Value;
                xyz[3 * i + 2] = node.Z_Value_Cartesian;
                layer[i] = activeLayer;
                color[i] = nodeColor;
                type[i] = (int)zNodeType.FND_NODE;
                defCSys[i] = node.DefinitionCSys?.FEMAP_ID ?? 0;
                outCSys[i] = node.OutputCSys?.FEMAP_ID ?? 0;
                for (int d = 0; d < 6; d++)
                    permBC[6 * i + d] = ((int)node.PermanentConstraint & (1 << d)) != 0 ? 1 : 0;
            }

            var nd = _Api.feNode;
            try
            {
                Check(nd.PutAllArray(n, ids, xyz, layer, color, type, defCSys, outCSys, permBC), $"store {n} nodes");
                _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Node, n);
            }
            finally { Release(nd); }
        }
        //
        //  Elements, one at a time (the bulk call cannot express every element type)
        private void WriteElements(FEMAP_Model source)
        {
            var el = _Api.feElem;
            try
            {
                int activeLayer = ActiveLayer();
                var elemColor = _Api.Info_Color[zDataType.FT_ELEM];

                foreach (var element in source.MyElements)
                {
                    if (!FEMAP_InteropMap.TryToFemap(element.Topology, out var topology)
                        || !FEMAP_InteropMap.TryGetNodeSlots(element.Topology, out var slots))
                    {
                        _Report.Skip($"{element}: {element.Topology} elements are not supported by the FEMAP v10.2 API mapping.");
                        continue;
                    }
                    var type = FEMAP_InteropMap.ToFemap(element.Family, FEMAP_InteropMap.IsParabolic(element.Topology));
                    if (type == zElementType.FET_NONE || element.Family == FEMAP_Element.ElementFamilyEnum.Rigid)
                    {
                        _Report.Skip($"{element}: {element.Family} elements are not exported.");
                        continue;
                    }
                    var nodeIds = element.FEMAP_Nodes.Select(nd => nd.FEMAP_ID).ToArray();
                    if (nodeIds.Length != slots.Length)
                    {
                        _Report.Skip($"{element}: has {nodeIds.Length} nodes, {element.Topology} needs {slots.Length}.");
                        continue;
                    }

                    var slotNodes = new int[20];
                    for (int i = 0; i < slots.Length; i++) slotNodes[slots[i]] = nodeIds[i];

                    el.type = type;
                    el.topology = topology;
                    el.propID = element.Property?.FEMAP_ID ?? 0;
                    el.vnode = slotNodes;
                    el.vorient = element.Orientation is null
                        ? new double[3]
                        : ToArray(element.Orientation.ToCartesianComponents());
                    el.layer = activeLayer;
                    el.color = elemColor;
                    Check(el.Put(element.FEMAP_ID), $"store element {element.FEMAP_ID}");
                    _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Element);
                }
            }
            finally { Release(el); }
        }
        //
        //  Constraint sets.  FEMAP keys a nodal constraint by (set, node), so constraints that
        //  share a node within a set are merged by combining their DOFs.
        private void WriteConstraintSets(FEMAP_Model source)
        {
            var bs = _Api.feBCSet;
            var bn = _Api.feBCNode;
            try
            {
                foreach (var set in source.MyConstraintSets)
                {
                    bs.title = set.Name ?? string.Empty;
                    Check(bs.Put(set.FEMAP_ID), $"store constraint set {set.FEMAP_ID}");
                    _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.ConstraintSet);

                    var dofsByNode = new SortedDictionary<int, FEMAP_Constraint.DOFEnum>();
                    foreach (var constraint in set.MyConstraints)
                    {
                        if (constraint.IsGeometryBased)
                            _Report.Skip($"{constraint} in {set}: geometry-based constraints are not exported; apply them to nodes.");
                        foreach (var node in constraint.MyNodes)
                            dofsByNode[node.FEMAP_ID] = (dofsByNode.TryGetValue(node.FEMAP_ID, out var dofs) ? dofs : 0) | constraint.DOFs;
                        _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Constraint);
                    }

                    foreach (var (nodeId, dofs) in dofsByNode)
                    {
                        bn.SetID = set.FEMAP_ID;
                        for (int d = 0; d < 6; d++)
                            bn.dof[d] = ((int)dofs & (1 << d)) != 0;
                        Check(bn.Put(nodeId), $"store the constraint on node {nodeId} in set {set.FEMAP_ID}");
                    }
                }
            }
            finally
            {
                Release(bn);
                Release(bs);
            }
        }
        //
        //  Load sets
        private void WriteLoadSets(FEMAP_Model source)
        {
            var ls = _Api.feLoadSet;
            var lm = _Api.feLoadMesh;
            var nt = _Api.feLoadNTemp;
            var et = _Api.feLoadETemp;
            var ld = _Api.feLoadDefinition;
            try
            {
                foreach (var set in source.MyLoadSets)
                {
                    //  Body accelerations live on the load set record itself
                    var body = set.MyLoads.Where(l => l.LoadType == FEMAP_Load.LoadTypeEnum.BodyAcceleration).ToList();
                    ls.title = set.Name ?? string.Empty;
                    ls.BodyAccelOn = body.Count > 0;
                    var accel = new double[6];
                    foreach (var load in body)
                    {
                        var (x, y, z) = load.GetComponents();
                        accel[0] += x;
                        accel[1] += y;
                        accel[2] += z;
                    }
                    for (int i = 0; i < accel.Length; i++) ls.BodyAccel[i] = accel[i];
                    Check(ls.Put(set.FEMAP_ID), $"store load set {set.FEMAP_ID}");
                    _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.LoadSet);
                    _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Load, body.Count);

                    var ids = new LoadIds();
                    foreach (var load in set.MyLoads.Except(body))
                        WriteLoad(set, load, lm, nt, et, ld, ids);
                }
            }
            finally
            {
                Release(ld);
                Release(et);
                Release(nt);
                Release(lm);
                Release(ls);
            }
        }

        //
        //  Per load set: load records number 1..N, and so do load definitions
        private sealed class LoadIds
        {
            public int NextLoad = 1;
            public int NextDefinition = 1;
        }
        //
        //  Every load record belongs to a load definition, one per FEMAP_Load per kind of record
        //  and titled after the load, the way FEMAP's own dialogs group loads in the model tree.
        //  (Added while chasing a FORCE card missing from written decks. That turned out to be
        //  FaceNumber clearing the X flag -- see PutLoadMesh -- not missing definitions.)
        private static int Define(LoadDefinition ld, FEMAP_LoadSet set, FEMAP_Load load, zDataType dataType, zLoadType loadType, LoadIds ids)
        {
            int id = ids.NextDefinition++;
            ld.SetID = set.FEMAP_ID;
            Check(ld.PutAll(id, dataType, loadType, load.Name ?? load.LoadType.ToString()),
                  $"define load {load.FEMAP_ID} in load set {set.FEMAP_ID}");
            return id;
        }

        private void WriteLoad(FEMAP_LoadSet set, FEMAP_Load load, LoadMesh lm, LoadNTemp nt, LoadETemp et, LoadDefinition ld, LoadIds ids)
        {
            if (load.IsGeometryBased)
                _Report.Skip($"{load} in {set}: geometry-based loads are not exported; apply them to nodes or elements.");

            int functionId = load.MyFunction?.FEMAP_ID ?? 0;
            bool written = false;

            if (load.LoadType == FEMAP_Load.LoadTypeEnum.Temperature)
            {
                int nodalDefinition = load.MyNodes.Count > 0
                    ? Define(ld, set, load, zDataType.FT_NTHERM_LOAD, zLoadType.FLT_NTEMPERATURE, ids) : 0;
                foreach (var node in load.MyNodes)
                {
                    nt.SetID = set.FEMAP_ID;
                    nt.LoadDefinitionID = nodalDefinition;
                    nt.temp = load.Magnitude;
                    nt.Function = functionId;
                    Check(nt.Put(node.FEMAP_ID), $"store the temperature on node {node.FEMAP_ID}");
                    written = true;
                }
                int elementDefinition = load.MyElements.Count > 0
                    ? Define(ld, set, load, zDataType.FT_ETHERM_LOAD, zLoadType.FLT_ETEMPERATURE, ids) : 0;
                foreach (var element in load.MyElements)
                {
                    et.SetID = set.FEMAP_ID;
                    et.LoadDefinitionID = elementDefinition;
                    et.temp = load.Magnitude;
                    et.Function = functionId;
                    Check(et.Put(element.FEMAP_ID), $"store the temperature on element {element.FEMAP_ID}");
                    written = true;
                }
            }
            else
            {
                if (load.MyNodes.Count > 0)
                {
                    if (FEMAP_InteropMap.TryGetNodalLoadType(load.LoadType, out var nodalType))
                    {
                        var values = FEMAP_InteropMap.IsVector(nodalType)
                            ? ToArray(load.GetComponents())
                            : new[] { load.Magnitude, 0.0, 0.0 };
                        int definition = Define(ld, set, load, zDataType.FT_SURF_LOAD, nodalType, ids);
                        foreach (var node in load.MyNodes)
                        {
                            PutLoadMesh(lm, set, nodalType, node.FEMAP_ID, values, FEMAP_InteropMap.IsVector(nodalType), 0, functionId, definition, ids.NextLoad++);
                            written = true;
                        }
                    }
                    else
                        _Report.Skip($"{load} in {set}: {load.LoadType} cannot be applied to nodes.");
                }
                if (load.MyElements.Count > 0)
                {
                    if (FEMAP_InteropMap.TryGetElementLoadType(load.LoadType, out var elementType))
                    {
                        var values = new[] { load.Magnitude, 0.0, 0.0 };
                        int definition = Define(ld, set, load, zDataType.FT_SURF_LOAD, elementType, ids);
                        foreach (var element in load.MyElements)
                        {
                            PutLoadMesh(lm, set, elementType, element.FEMAP_ID, values, false, load.FaceNumber, functionId, definition, ids.NextLoad++);
                            written = true;
                        }
                    }
                    else
                        _Report.Skip($"{load} in {set}: {load.LoadType} cannot be applied to elements.");
                }
            }

            if (written)
                _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Load);
            else if (!load.IsGeometryBased)
                _Report.Skip($"{load} in {set}: not applied to any nodes or elements.");
        }

        private static void PutLoadMesh(LoadMesh lm, FEMAP_LoadSet set, zLoadType type, int meshId, double[] values,
                                        bool isVector, int face, int functionId, int definitionId, int loadId)
        {
            lm.SetID = set.FEMAP_ID;
            lm.LoadDefinitionID = definitionId;
            lm.type = type;
            lm.meshID = meshId;
            lm.CSys = 0;
            lm.LoadFunction = functionId;
            //  FaceNumber AND THE X FLAG SHARE STORAGE in FEMAP v10.2: whichever is set last wins.
            //  A force whose X flag was cleared that way is left out of the Nastran deck entirely,
            //  and a pressure whose face was cleared lands on face 0. They never both apply -- a
            //  nodal vector load has directions, an element face load has a face -- so only the
            //  one that applies is set.
            if (isVector)
            {
                lm.XOn = true;
                lm.YOn = true;
                lm.ZOn = true;
            }
            else
                lm.FaceNumber = face;
            //  Values by index: assigning the whole vload array stores garbage
            for (int i = 0; i < 3; i++) lm.load[i] = values[i];
            Check(lm.Put(loadId), $"store {type} on {meshId} in load set {set.FEMAP_ID}");
        }
        //
        //  Groups.  A fresh COM object per group so members never carry over.
        private void WriteGroups(FEMAP_Model source)
        {
            foreach (var group in source.MyGroups)
            {
                var gr = _Api.feGroup;
                try
                {
                    gr.title = group.Name ?? string.Empty;
                    foreach (FEMAP_Entity.FEMAP_EntityTypeEnum type in Enum.GetValues<FEMAP_Entity.FEMAP_EntityTypeEnum>())
                    {
                        var ids = group.IDsOf(type);
                        if (ids.Count == 0) continue;
                        if (FEMAP_InteropMap.ToFemapDataType(type) is not zDataType dataType)
                        {
                            _Report.Skip($"{group}: FEMAP groups cannot hold {type} entities.");
                            continue;
                        }
                        foreach (int id in ids)
                            Check(gr.Add(dataType, id), $"add {type} {id} to group {group.FEMAP_ID}");
                    }
                    Check(gr.Put(group.FEMAP_ID), $"store group {group.FEMAP_ID}");
                    _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Group);
                }
                finally { Release(gr); }
            }
        }
        //
        //  Analysis sets.  The first case becomes the master case; with more than one case,
        //  every case is also written as its own subcase.
        private void WriteAnalysisSets(FEMAP_Model source)
        {
            foreach (var set in source.MyAnalysisSets)
            {
                var am = _Api.feAnalysisMgr;
                try
                {
                    Check(am.InitAnalysisMgr(FEMAP_InteropMap.ToFemap(set.AnalysisProgram), FEMAP_InteropMap.ToFemap(set.AnalysisType), true),
                          $"initialize analysis set {set.FEMAP_ID}");
                    am.title = set.Name ?? string.Empty;
                    am.Solver = FEMAP_InteropMap.ToFemap(set.AnalysisProgram);
                    am.AnalysisType = FEMAP_InteropMap.ToFemap(set.AnalysisType);

                    var master = set.MyCases.FirstOrDefault();
                    am.BCSet[(int)zAnalysisBCType.FABT_CONSTRAINTS] = master?.MyConstraintSet?.FEMAP_ID ?? 0;
                    am.BCSet[(int)zAnalysisBCType.FABT_LOADS] = master?.MyLoadSet?.FEMAP_ID ?? 0;
                    foreach (var (flag, index) in FEMAP_InteropMap.OutputRequests)
                        am.Output[(int)index] = set.OutputRequests.HasFlag(flag) ? FEMAP_InteropMap.OutputFullModel : FEMAP_InteropMap.OutputOff;

                    //  Stored on the analysis set, but FEMAP v10.2's Nastran writer does not use either:
                    //  its EIGRL asks for 10 roots for modes and 1 for buckling regardless
                    if (set.NumberOfModes is int modes)
                    {
                        am.NasModeEstRoots = modes;
                        am.NasModeDesiredRoots = modes;
                    }
                    if (set.MinFrequency is double fMin) am.NasModeFreqRange[0] = fMin;
                    if (set.MaxFrequency is double fMax) am.NasModeFreqRange[1] = fMax;
                    if (set.AnalysisProgram is not (FEMAP_AnalysisSet.AnalysisProgramEnum.Simcenter_Nastran or FEMAP_AnalysisSet.AnalysisProgramEnum.MSC_Nastran)
                        && (set.NumberOfModes is not null || set.MinFrequency is not null || set.MaxFrequency is not null))
                        _Report.Skip($"{set}: mode count / frequency range are only exported for Nastran.");
                    if (set.TimeStep is not null || set.NumberOfTimeSteps is not null)
                        _Report.Skip($"{set}: time-step settings are not exported; set them in the load set's dynamic options.");

                    Check(am.Put(set.FEMAP_ID), $"store analysis set {set.FEMAP_ID}");
                    _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.AnalysisSet);

                    if (set.MyCases.Count > 1)
                        WriteAnalysisCases(set);
                }
                finally { Release(am); }
            }
        }

        private void WriteAnalysisCases(FEMAP_AnalysisSet set)
        {
            var ac = _Api.feAnalysisCase;
            try
            {
                foreach (var analysisCase in set.MyCases)
                {
                    Check(ac.InitAnalysisCase(set.FEMAP_ID, analysisCase.FEMAP_ID), $"initialize case {analysisCase.FEMAP_ID} of analysis set {set.FEMAP_ID}");
                    ac.CaseTitle = analysisCase.Name ?? string.Empty;
                    ac.SetID = set.FEMAP_ID;
                    ac.BCSet[(int)zAnalysisBCType.FABT_CONSTRAINTS] = (zAnalysisBCType)(analysisCase.MyConstraintSet?.FEMAP_ID ?? 0);
                    ac.BCSet[(int)zAnalysisBCType.FABT_LOADS] = (zAnalysisBCType)(analysisCase.MyLoadSet?.FEMAP_ID ?? 0);
                    foreach (var (flag, index) in FEMAP_InteropMap.OutputRequests)
                        ac.Output[(int)index] = (zAnalysisOutputRequest)(set.OutputRequests.HasFlag(flag) ? FEMAP_InteropMap.OutputFullModel : FEMAP_InteropMap.OutputOff);
                    Check(ac.Put(analysisCase.FEMAP_ID), $"store case {analysisCase.FEMAP_ID} of analysis set {set.FEMAP_ID}");
                    _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.AnalysisCase);
                }
            }
            finally { Release(ac); }
        }
        //
        //  Output sets and their scalar vectors
        private void WriteOutputSets(FEMAP_Model source)
        {
            var os = _Api.feOutputSet;
            var ov = _Api.feOutput;
            try
            {
                foreach (var set in source.MyOutputSets)
                {
                    os.title = set.Name ?? string.Empty;
                    os.notes = set.Description ?? string.Empty;
                    os.Value = set.Value;
                    if (set.MyAnalysisSet is not null)
                    {
                        os.analysis = FEMAP_InteropMap.ToFemap(set.MyAnalysisSet.AnalysisType);
                        os.program = FEMAP_InteropMap.ToOutputProgram(set.MyAnalysisSet.AnalysisProgram);
                    }
                    Check(os.Put(set.FEMAP_ID), $"store output set {set.FEMAP_ID}");
                    _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.OutputSet);

                    foreach (var vector in set.MyVectors)
                    {
                        var ids = vector.Values.Keys.ToArray();
                        var values = ids.Select(id => vector.Values[id]).ToArray();
                        string title = vector.Name ?? $"Vector {vector.FEMAP_ID}";
                        if (vector.Location == FEMAP_OutputVector.ResultLocationEnum.Nodal)
                        {
                            Check(ov.InitScalarAtNode(set.FEMAP_ID, vector.FEMAP_ID, title, zOutputType.FOT_ANY, false), $"create output vector {vector.FEMAP_ID}");
                            Check(ov.PutScalarAtNode(ids.Length, ids, values), $"store the values of output vector {vector.FEMAP_ID}");
                        }
                        else
                        {
                            Check(ov.InitScalarAtElem(set.FEMAP_ID, vector.FEMAP_ID, title, zOutputType.FOT_ANY, false), $"create output vector {vector.FEMAP_ID}");
                            Check(ov.PutScalarAtElem(ids.Length, ids, values), $"store the values of output vector {vector.FEMAP_ID}");
                        }
                        Check(ov.Put(vector.FEMAP_ID), $"store output vector {vector.FEMAP_ID}");
                        _Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.OutputVector);
                    }
                }
            }
            finally
            {
                Release(ov);
                Release(os);
            }
        }

        private int ActiveLayer() => Math.Max(1, _Api.Info_ActiveID[zDataType.FT_LAYER]);

        private static double[] ToArray((double X, double Y, double Z) v) => new[] { v.X, v.Y, v.Z };

        private static void Release(object? comObject)
        {
            if (comObject is not null && Marshal.IsComObject(comObject))
                Marshal.ReleaseComObject(comObject);
        }
        #endregion
        //  *****************************************************************************************
    }
}
