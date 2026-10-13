using System;
using System.Collections.Generic;
using System.Linq;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_OUTPUTSET
    //
    //  Results for one solution step: a load case, a mode, a time step or a frequency.
    //  ************************************************************
    public class FEMAP_OutputSet : FEMAP_Entity
    {
        //  *****************************************************************************************
        //  FEMAP_OUTPUTSET CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_OutputSet() { }

        public FEMAP_OutputSet(int femapId, string? name = null, double value = 0.0) : base(femapId, name)
        {
            Value = value;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public override FEMAP_EntityTypeEnum EntityType => FEMAP_EntityTypeEnum.OutputSet;
        //
        //  Time, frequency or eigenvalue this set was produced at (0 for linear static)
        public double Value { get; set; }
        //
        //  Owned & Owning Objects
        public FEMAP_AnalysisSet? MyAnalysisSet { get; set; }
        public FEMAP_AnalysisCase? MyAnalysisCase { get; set; }
        public List<FEMAP_OutputVector> MyVectors { get; set; } = new();
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public FEMAP_OutputVector AddVector(FEMAP_OutputVector vector)
        {
            FEMAP_EntityList.Add(MyVectors, vector);
            vector.MyOutputSet = this;
            return vector;
        }

        public FEMAP_OutputVector? FindVector(int femapId) => FEMAP_EntityList.Find(MyVectors, femapId);

        public FEMAP_OutputVector? FindVector(string name) =>
            MyVectors.FirstOrDefault(v => string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase));
        #endregion
        //  *****************************************************************************************
    }


    //  *****************************************************************************************
    //  FEMAP_OUTPUTVECTOR
    //
    //  One scalar result quantity (e.g. "Total Translation", "Plate Top VonMises Stress") with a
    //  value per node or per element, keyed by that entity's FEMAP ID.
    //  ************************************************************
    public class FEMAP_OutputVector : FEMAP_Entity
    {
        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        #region
        public enum ResultLocationEnum
        {
            Nodal = 0,
            Elemental
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FEMAP_OUTPUTVECTOR CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_OutputVector() { }

        public FEMAP_OutputVector(int femapId, string? name, ResultLocationEnum location) : base(femapId, name)
        {
            Location = location;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public override FEMAP_EntityTypeEnum EntityType => FEMAP_EntityTypeEnum.OutputVector;
        public ResultLocationEnum Location { get; set; } = ResultLocationEnum.Nodal;
        public Dictionary<int, double> Values { get; } = new();
        public FEMAP_OutputSet? MyOutputSet { get; set; }
        //
        //  Summary (null when the vector is empty)
        public double? Min => Values.Count == 0 ? null : Values.Values.Min();
        public double? Max => Values.Count == 0 ? null : Values.Values.Max();
        public double? MaxAbs => Values.Count == 0 ? null : Values.Values.Max(Math.Abs);
        //
        //  FEMAP ID of the node / element holding the largest absolute value
        public int? MaxAbsID => Values.Count == 0 ? null : Values.MaxBy(kv => Math.Abs(kv.Value)).Key;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public void SetValue(int entityId, double value) => Values[entityId] = value;

        public double? GetValue(int entityId) => Values.TryGetValue(entityId, out var value) ? value : null;

        public double? GetValue(IFEMAP_Entity entity) => GetValue(entity.FEMAP_ID);
        #endregion
        //  *****************************************************************************************
    }
}
