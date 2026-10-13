using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using femap;
using Mathematics;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_MODELIMPORTER
    //
    //  Reads the model open in FEMAP into a new FEMAP_Model.  FEMAP stores unset values as 0,
    //  so zero-valued optional material and property values come back as null.
    //  ************************************************************
    [SupportedOSPlatform("windows")]
    internal sealed class FEMAP_ModelImporter
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        private readonly model _Api;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FEMAP_MODELIMPORTER CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_ModelImporter(model api)
        {
            _Api = api;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public FEMAP_TransferReport Report { get; } = new();
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public FEMAP_Model Import(string? name, bool includeResults)
        {
            var target = new FEMAP_Model(name ?? "FEMAP Model");

            ReadCoordinateSystems(target);
            ReadFunctions(target);
            ReadMaterials(target);
            ReadProperties(target);
            ReadNodes(target);
            ReadElements(target);
            ReadConstraintSets(target);
            ReadLoadSets(target);
            ReadGroups(target);
            ReadAnalysisSets(target);
            if (includeResults) ReadOutputSets(target);

            return target;
        }
        //
        //  Walk every entity of one type: Reset, then Next loads each in ID order
        private static IEnumerable<int> Each(Func<zReturnCode> reset, Func<zReturnCode> next, Func<int> id)
        {
            reset();
            while (next() == zReturnCode.FE_OK)
                yield return id();
        }
        //
        //  Coordinate systems.  Definition systems are linked once all have been read.
        private void ReadCoordinateSystems(FEMAP_Model target)
        {
            var cs = _Api.feCSys;
            try
            {
                var definedIn = new Dictionary<FEMAP_CoordinateSystem, int>();
                foreach (int id in Each(cs.Reset, cs.Next, () => cs.ID))
                {
                    if (id <= 2) continue;
                    var csys = new FEMAP_CoordinateSystem(id, cs.title, FEMAP_InteropMap.FromFemap(cs.type))
                    {
                        OriginLocation = new Mathematics.Point(cs.x, cs.y, cs.z)
                    };
                    definedIn[csys] = cs.defCSys;
                    target.AddCoordinateSystem(csys);
                    Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.CoordinateSystem);

                    if (cs.rotx != 0.0 || cs.roty != 0.0 || cs.rotz != 0.0)
                        Report.Skip($"Coordinate system {id}: rotation ({cs.rotx}, {cs.roty}, {cs.rotz}) not imported.");
                }
                foreach (var (csys, defId) in definedIn)
                    csys.DefinitionCSys = CSys(target, defId);
                target.CurrentCSys = target.MyCSyses[0];
            }
            finally { Release(cs); }
        }
        //
        //  Functions
        private void ReadFunctions(FEMAP_Model target)
        {
            var fn = _Api.feFunction;
            try
            {
                foreach (int id in Each(fn.Reset, fn.Next, () => fn.ID))
                {
                    var function = new FEMAP_Function(id, fn.title, FEMAP_InteropMap.FromFemap(fn.type));
                    if (fn.GetFunctionList(out int count, out object xs, out object ys) == zReturnCode.FE_OK)
                    {
                        var x = FEMAP_InteropMap.ToDoubleArray(xs);
                        var y = FEMAP_InteropMap.ToDoubleArray(ys);
                        for (int i = 0; i < Math.Min(count, Math.Min(x.Length, y.Length)); i++)
                            function.AddPoint(x[i], y[i]);
                    }
                    target.AddFunction(function);
                    Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Function);
                }
            }
            finally { Release(fn); }
        }
        //
        //  Materials
        private void ReadMaterials(FEMAP_Model target)
        {
            var mt = _Api.feMatl;
            try
            {
                foreach (int id in Each(mt.Reset, mt.Next, () => mt.ID))
                {
                    var material = new FEMAP_Material(id, mt.title, FEMAP_InteropMap.FromFemap(mt.type))
                    {
                        YoungsModulus = Set(mt.Ex),
                        ShearModulus = Set(mt.Gx),
                        PoissonsRatio = Set(mt.Nuxy),
                        Density = Set(mt.Density),
                        ThermalExpansion = Set(mt.Alphaxx),
                        ReferenceTemperature = Set(mt.RefTemp),
                        ThermalConductivity = Set(mt.Kxx),
                        SpecificHeat = Set(mt.Cp),
                        TensionLimit = Set(mt.TensionLimit1),
                        CompressionLimit = Set(mt.CompressionLimit1),
                        ShearLimit = Set(mt.ShearLimit)
                    };
                    target.AddMaterial(material);
                    Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Material);

                    if (material.MaterialType != FEMAP_Material.MaterialTypeEnum.Isotropic)
                        Report.Skip($"{material}: only the isotropic constants were imported.");
                }
                target.CurrentMaterial = target.MyMaterials.FirstOrDefault();
            }
            finally { Release(mt); }
        }
        //
        //  Properties.  pval entries with no named property are kept as Values["pval[n]"].
        private void ReadProperties(FEMAP_Model target)
        {
            var pr = _Api.feProp;
            try
            {
                foreach (int id in Each(pr.Reset, pr.Next, () => pr.ID))
                {
                    var family = FEMAP_InteropMap.FromFemap(pr.type);
                    var material = FEMAP_EntityList.Find(target.MyMaterials, pr.matlID);
                    var property = new FEMAP_Property(id, pr.title, family, material);
                    var pval = FEMAP_InteropMap.ToDoubleArray((object)pr.vpval);
                    var used = new HashSet<int>();

                    double? Take(int index)
                    {
                        used.Add(index);
                        return index < pval.Length ? Set(pval[index]) : null;
                    }

                    if (FEMAP_InteropMap.HasAreaAndJ(family))
                    {
                        property.Area = Take(FEMAP_InteropMap.PvalArea);
                        property.TorsionalConstant = Take(FEMAP_InteropMap.PvalJ);
                    }
                    if (FEMAP_InteropMap.HasSection(family))
                    {
                        property.I1 = Take(FEMAP_InteropMap.PvalI1);
                        property.I2 = Take(FEMAP_InteropMap.PvalI2);
                        property.I12 = Take(FEMAP_InteropMap.PvalI12);
                    }
                    if (FEMAP_InteropMap.HasThickness(family))
                    {
                        property.Thickness = Take(FEMAP_InteropMap.PvalThickness);
                        if (family == FEMAP_Element.ElementFamilyEnum.Plate)
                        {
                            //  Corner thicknesses equal to the average are the uniform case
                            for (int i = 1; i <= 3; i++)
                                if (i < pval.Length && (pval[i] == 0.0 || pval[i] == pval[0])) used.Add(i);
                            if (pval.Length > 11 && pval[10] == 1.0) used.Add(10);
                            if (pval.Length > 11 && Math.Abs(pval[11] - 5.0 / 6.0) < 1e-6) used.Add(11);
                        }
                    }
                    if (FEMAP_InteropMap.HasNSM(family))
                        property.NonStructuralMass = Take(FEMAP_InteropMap.PvalNSM);
                    //  A lumped mass is typed only when it is the same in all three directions;
                    //  a directional mass stays in Values as raw pval entries.
                    if (family == FEMAP_Element.ElementFamilyEnum.Mass
                        && FEMAP_InteropMap.PvalMassXYZ.All(i => i < pval.Length && pval[i] == pval[FEMAP_InteropMap.PvalMassXYZ[0]]))
                        property.Mass = FEMAP_InteropMap.PvalMassXYZ.Select(Take).First();

                    for (int i = 0; i < pval.Length; i++)
                        if (!used.Contains(i) && pval[i] != 0.0)
                            property.Values[$"{FEMAP_InteropMap.RawPvalPrefix}{i}]"] = pval[i];

                    FEMAP_EntityList.Add(target.MyProperties, property);
                    Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Property);
                }
                target.CurrentProperty = target.MyProperties.FirstOrDefault();
            }
            finally { Release(pr); }
        }
        //
        //  Nodes, in one bulk call
        private void ReadNodes(FEMAP_Model target)
        {
            var nd = _Api.feNode;
            try
            {
                Check(nd.GetAllArray(0, out int n, out object ids, out object xyz, out _, out _, out _,
                                     out object defCSys, out object outCSys, out object permBC), "read the nodes");
                if (n <= 0) return;

                var id = FEMAP_InteropMap.ToIntArray(ids);
                var x = FEMAP_InteropMap.ToDoubleArray(xyz);
                var def = FEMAP_InteropMap.ToIntArray(defCSys);
                var output = FEMAP_InteropMap.ToIntArray(outCSys);
                var perm = FEMAP_InteropMap.ToIntArray(permBC);

                for (int i = 0; i < n; i++)
                {
                    var node = new FEMAP_Node(id[i], x[3 * i], x[3 * i + 1], x[3 * i + 2])
                    {
                        DefinitionCSys = def[i] == 0 ? null : CSys(target, def[i]),
                        OutputCSys = output[i] == 0 ? null : CSys(target, output[i])
                    };
                    int dofs = 0;
                    for (int d = 0; d < 6; d++)
                        if (6 * i + d < perm.Length && perm[6 * i + d] != 0) dofs |= 1 << d;
                    node.PermanentConstraint = (FEMAP_Constraint.DOFEnum)dofs;
                    target.MyMesh.AddNode(node);
                }
                Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Node, n);
            }
            finally { Release(nd); }
        }
        //
        //  Elements, in one bulk call
        private void ReadElements(FEMAP_Model target)
        {
            var el = _Api.feElem;
            try
            {
                Check(el.GetAllArray(0, out int n, out object ids, out object propIds, out object types, out object topologies,
                                     out _, out _, out _, out object orient, out _, out _, out _, out _,
                                     out object nodes, out _, out _), "read the elements");
                if (n <= 0) return;

                var id = FEMAP_InteropMap.ToIntArray(ids);
                var prop = FEMAP_InteropMap.ToIntArray(propIds);
                var type = FEMAP_InteropMap.ToIntArray(types);
                var shape = FEMAP_InteropMap.ToIntArray(topologies);
                var vec = FEMAP_InteropMap.ToDoubleArray(orient);
                var slotNodes = FEMAP_InteropMap.ToIntArray(nodes);
                int read = 0;

                for (int i = 0; i < n; i++)
                {
                    var topology = FEMAP_InteropMap.FromFemap((zTopologyType)shape[i]);
                    if (!FEMAP_InteropMap.TryGetNodeSlots(topology, out var slots))
                    {
                        Report.Skip($"Element {id[i]}: FEMAP shape {(zTopologyType)shape[i]} is not supported.");
                        continue;
                    }

                    var connectivity = new List<FEMAP_Node>(slots.Length);
                    foreach (int slot in slots)
                        if (target.MyMesh.FindNode(slotNodes[20 * i + slot]) is FEMAP_Node node) connectivity.Add(node);
                    if (connectivity.Count != slots.Length)
                    {
                        Report.Skip($"Element {id[i]}: references nodes that do not exist.");
                        continue;
                    }

                    var element = new FEMAP_Element(id[i], FEMAP_InteropMap.FromFemap((zElementType)type[i]), topology,
                                                    FEMAP_EntityList.Find(target.MyProperties, prop[i]));
                    if (3 * i + 2 < vec.Length && (vec[3 * i] != 0.0 || vec[3 * i + 1] != 0.0 || vec[3 * i + 2] != 0.0))
                        element.Orientation = Vector.FromCartesian(vec[3 * i], vec[3 * i + 1], vec[3 * i + 2]);
                    element.Connect(connectivity);
                    target.MyMesh.AddElement(element);
                    read++;
                }
                Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Element, read);
            }
            finally { Release(el); }
        }
        //
        //  Constraint sets.  Nodes with the same DOFs become one constraint.
        private void ReadConstraintSets(FEMAP_Model target)
        {
            var bs = _Api.feBCSet;
            var bn = _Api.feBCNode;
            try
            {
                foreach (int setId in Each(bs.Reset, bs.Next, () => bs.ID).ToList())
                {
                    var set = new FEMAP_ConstraintSet(setId, bs.title);
                    FEMAP_EntityList.Add(target.MyConstraintSets, set);
                    Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.ConstraintSet);

                    var byDofs = new SortedDictionary<FEMAP_Constraint.DOFEnum, FEMAP_Constraint>();
                    bn.SetID = setId;
                    foreach (int nodeId in Each(bn.Reset, bn.Next, () => bn.ID))
                    {
                        if (bn.SetID != setId) break;
                        int dofs = 0;
                        for (int d = 0; d < 6; d++)
                            if (bn.dof[d]) dofs |= 1 << d;
                        var key = (FEMAP_Constraint.DOFEnum)dofs;
                        if (!byDofs.TryGetValue(key, out var constraint))
                            byDofs[key] = constraint = set.Add(new FEMAP_Constraint(0, key.ToString(), key));
                        if (target.MyMesh.FindNode(nodeId) is FEMAP_Node node)
                            constraint.ApplyTo(node);
                    }
                    Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Constraint, byDofs.Count);
                }
                target.CurrentConstraintSet = target.MyConstraintSets.FirstOrDefault();
            }
            finally
            {
                Release(bn);
                Release(bs);
            }
        }
        //
        //  Load sets: nodal / element loads, nodal temperatures and body acceleration.
        //  Records with the same type, value, face and function are grouped into one load.
        private void ReadLoadSets(FEMAP_Model target)
        {
            var ls = _Api.feLoadSet;
            var lm = _Api.feLoadMesh;
            var nt = _Api.feLoadNTemp;
            try
            {
                foreach (int setId in Each(ls.Reset, ls.Next, () => ls.ID).ToList())
                {
                    ls.Get(setId);
                    var set = new FEMAP_LoadSet(setId, ls.title);
                    FEMAP_EntityList.Add(target.MyLoadSets, set);
                    Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.LoadSet);

                    if (ls.BodyAccelOn)
                    {
                        var a = new[] { ls.BodyAccel[0], ls.BodyAccel[1], ls.BodyAccel[2] };
                        if (a.Length >= 3 && (a[0] != 0.0 || a[1] != 0.0 || a[2] != 0.0))
                            set.Add(FEMAP_Load.Gravity(a[0], a[1], a[2]));
                    }

                    var grouped = new Dictionary<(zLoadType, double, double, double, int, int), FEMAP_Load>();
                    lm.SetID = setId;
                    foreach (int _ in Each(lm.Reset, lm.Next, () => lm.ID))
                    {
                        if (lm.SetID != setId) break;
                        var femapType = lm.type;
                        if (FEMAP_InteropMap.FromFemap(femapType) is not FEMAP_Load.LoadTypeEnum loadType)
                        {
                            Report.Skip($"Load set {setId}: {femapType} on {lm.meshID} not imported.");
                            continue;
                        }
                        var v = new[] { lm.load[0], lm.load[1], lm.load[2] };
                        bool isVector = FEMAP_InteropMap.IsVector(femapType);
                        var key = (femapType, v.ElementAtOrDefault(0), isVector ? v.ElementAtOrDefault(1) : 0.0,
                                   isVector ? v.ElementAtOrDefault(2) : 0.0, lm.FaceNumber, lm.LoadFunction);

                        if (!grouped.TryGetValue(key, out var load))
                        {
                            load = isVector
                                ? VectorLoad(loadType, key.Item2, key.Item3, key.Item4)
                                : new FEMAP_Load(0, loadType.ToString(), loadType, key.Item2);
                            load.FaceNumber = lm.FaceNumber;
                            load.MyFunction = FEMAP_EntityList.Find(target.MyFunctions, lm.LoadFunction);
                            grouped[key] = set.Add(load);
                        }
                        if (femapType >= zLoadType.FLT_ELINELOAD && femapType < zLoadType.FLT_PNFORCE)
                        {
                            if (target.MyMesh.FindElement(lm.meshID) is FEMAP_Element element) load.ApplyTo(element);
                        }
                        else if (target.MyMesh.FindNode(lm.meshID) is FEMAP_Node node)
                            load.ApplyTo(node);
                    }

                    var temperatures = new Dictionary<(double, int), FEMAP_Load>();
                    nt.SetID = setId;
                    foreach (int nodeId in Each(nt.Reset, nt.Next, () => nt.ID))
                    {
                        if (nt.SetID != setId) break;
                        var key = (nt.temp, nt.Function);
                        if (!temperatures.TryGetValue(key, out var load))
                        {
                            load = FEMAP_Load.Temperature(nt.temp);
                            load.MyFunction = FEMAP_EntityList.Find(target.MyFunctions, nt.Function);
                            temperatures[key] = set.Add(load);
                        }
                        if (target.MyMesh.FindNode(nodeId) is FEMAP_Node node) load.ApplyTo(node);
                    }

                    Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Load, set.MyLoads.Count);
                }
                target.CurrentLoadSet = target.MyLoadSets.FirstOrDefault();
            }
            finally
            {
                Release(nt);
                Release(lm);
                Release(ls);
            }
        }

        private static FEMAP_Load VectorLoad(FEMAP_Load.LoadTypeEnum type, double x, double y, double z) =>
            new(0, type.ToString(), type, Math.Sqrt(x * x + y * y + z * z), Vector.FromCartesian(x, y, z));
        //
        //  Groups: the members FEMAP lists for each entity type
        private void ReadGroups(FEMAP_Model target)
        {
            var gr = _Api.feGroup;
            try
            {
                foreach (int id in Each(gr.Reset, gr.Next, () => gr.ID).ToList())
                {
                    gr.Get(id);
                    var group = FEMAP_EntityList.Add(target.MyGroups, new FEMAP_Group(id, gr.title));
                    foreach (FEMAP_Entity.FEMAP_EntityTypeEnum type in Enum.GetValues<FEMAP_Entity.FEMAP_EntityTypeEnum>())
                    {
                        if (FEMAP_InteropMap.ToFemapDataType(type) is not zDataType dataType) continue;
                        var members = _Api.feSet;
                        try
                        {
                            if (members.AddGroup(dataType, id) != zReturnCode.FE_OK) continue;
                            members.Reset();
                            for (int member = members.Next(); member > 0; member = members.Next())
                                group.Add(type, member);
                        }
                        finally { Release(members); }
                    }
                    Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.Group);
                }
            }
            finally { Release(gr); }
        }
        //
        //  Analysis sets: the master case, plus any subcases
        private void ReadAnalysisSets(FEMAP_Model target)
        {
            var am = _Api.feAnalysisMgr;
            var ac = _Api.feAnalysisCase;
            try
            {
                foreach (int id in Each(am.Reset, am.Next, () => am.ID).ToList())
                {
                    am.Get(id);
                    var set = new FEMAP_AnalysisSet(id, am.title, FEMAP_InteropMap.FromFemap(am.AnalysisType),
                                                    FEMAP_InteropMap.FromFemap(am.Solver));
                    var requests = FEMAP_AnalysisSet.OutputRequestEnum.None;
                    foreach (var (flag, index) in FEMAP_InteropMap.OutputRequests)
                        if (am.Output[(int)index] != FEMAP_InteropMap.OutputOff) requests |= flag;
                    set.OutputRequests = requests;
                    if (set.AnalysisType is FEMAP_AnalysisSet.AnalysisTypeEnum.NormalModes or FEMAP_AnalysisSet.AnalysisTypeEnum.Buckling)
                    {
                        //  EstRoots first: a deck FEMAP reads sets it from the EIGRL
                        int roots = am.NasModeEstRoots > 0 ? am.NasModeEstRoots : am.NasModeDesiredRoots;
                        if (roots > 0) set.NumberOfModes = roots;
                        set.MinFrequency = Set(am.NasModeFreqRange[0]);
                        set.MaxFrequency = Set(am.NasModeFreqRange[1]);
                    }

                    var subcases = new List<(int CaseId, string? Title, int Constraints, int Loads)>();
                    ac.SetID = id;
                    foreach (int caseId in Each(ac.Reset, ac.Next, () => ac.ID))
                    {
                        if (ac.SetID != id) break;
                        subcases.Add((caseId, ac.CaseTitle, (int)ac.BCSet[(int)zAnalysisBCType.FABT_CONSTRAINTS],
                                      (int)ac.BCSet[(int)zAnalysisBCType.FABT_LOADS]));
                    }
                    if (subcases.Count == 0)
                        subcases.Add((1, am.CaseTitle, am.BCSet[(int)zAnalysisBCType.FABT_CONSTRAINTS], am.BCSet[(int)zAnalysisBCType.FABT_LOADS]));

                    FEMAP_EntityList.Add(target.MyAnalysisSets, set);
                    foreach (var (caseId, title, constraints, loads) in subcases)
                    {
                        var analysisCase = new FEMAP_AnalysisCase(caseId, string.IsNullOrEmpty(title) ? null : title,
                                                                  FEMAP_EntityList.Find(target.MyConstraintSets, constraints),
                                                                  FEMAP_EntityList.Find(target.MyLoadSets, loads));
                        FEMAP_EntityList.Add(set.MyCases, analysisCase);
                        set.CurrentCase = analysisCase;
                        Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.AnalysisCase);
                    }
                    Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.AnalysisSet);
                }
                target.CurrentAnalysisSet = target.MyAnalysisSets.FirstOrDefault();
            }
            finally
            {
                Release(ac);
                Release(am);
            }
        }
        //
        //  Output sets and every scalar vector in them
        private void ReadOutputSets(FEMAP_Model target)
        {
            var os = _Api.feOutputSet;
            var ov = _Api.feOutput;
            var vectorIds = _Api.feSet;
            try
            {
                foreach (int setId in Each(os.Reset, os.Next, () => os.ID).ToList())
                {
                    os.Get(setId);
                    var set = new FEMAP_OutputSet(setId, os.title, os.Value) { Description = os.notes };
                    set.MyAnalysisSet = target.MyAnalysisSets.FirstOrDefault(a => a.AnalysisType == FEMAP_InteropMap.FromFemap(os.analysis));
                    target.AddOutputSet(set);
                    Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.OutputSet);

                    Check(vectorIds.clear(), "clear the vector list");
                    os.OutputVectors(vectorIds.ID);
                    vectorIds.Reset();
                    for (int vecId = vectorIds.Next(); vecId > 0; vecId = vectorIds.Next())
                    {
                        ov.SetID = setId;
                        if (ov.Get(vecId) != zReturnCode.FE_OK) continue;
                        var location = ov.location == zDataType.FT_ELEM
                            ? FEMAP_OutputVector.ResultLocationEnum.Elemental
                            : FEMAP_OutputVector.ResultLocationEnum.Nodal;
                        var vector = new FEMAP_OutputVector(vecId, ov.title, location);
                        if (!TryReadOutputList(ov, vector))
                            ReadOutputPerEntity(ov, vector, location == FEMAP_OutputVector.ResultLocationEnum.Elemental
                                ? target.MyElements.Select(e => e.FEMAP_ID)
                                : target.MyNodes.Select(n => n.FEMAP_ID));
                        set.AddVector(vector);
                        Report.Add(FEMAP_Entity.FEMAP_EntityTypeEnum.OutputVector);
                    }
                }
            }
            finally
            {
                Release(vectorIds);
                Release(ov);
                Release(os);
            }
        }

        //
        //  One call for the whole vector.  FEMAP v10.2 refuses it (a COM type mismatch) for the
        //  vectors it reads from a solver's .op2 after the first one, so a refusal is not an
        //  error here; the caller falls back to reading entity by entity.
        private static bool TryReadOutputList(Output ov, FEMAP_OutputVector vector)
        {
            try
            {
                if (ov.GetOutputList(out int count, out object ids, out object values) != zReturnCode.FE_OK)
                    return false;
                var entity = FEMAP_InteropMap.ToIntArray(ids);
                var value = FEMAP_InteropMap.ToDoubleArray(values);
                for (int i = 0; i < Math.Min(count, Math.Min(entity.Length, value.Length)); i++)
                    vector.SetValue(entity[i], value[i]);
                return true;
            }
            catch (COMException)
            {
                return false;
            }
        }
        //
        //  One call per node or element: slower, but accepted for every vector
        private static void ReadOutputPerEntity(Output ov, FEMAP_OutputVector vector, IEnumerable<int> entityIds)
        {
            foreach (int id in entityIds)
            {
                try { vector.SetValue(id, ov.Value[id]); }
                catch (COMException) { }
            }
        }

        private static FEMAP_CoordinateSystem? CSys(FEMAP_Model target, int id) =>
            FEMAP_EntityList.Find(target.MyCSyses, id);

        private static double? Set(double value) => value == 0.0 ? null : value;

        private static void Check(zReturnCode code, string action) => FEMAP_Connection.Check(code, action);

        private static void Release(object? comObject)
        {
            if (comObject is not null && Marshal.IsComObject(comObject))
                Marshal.ReleaseComObject(comObject);
        }
        #endregion
        //  *****************************************************************************************
    }
}
