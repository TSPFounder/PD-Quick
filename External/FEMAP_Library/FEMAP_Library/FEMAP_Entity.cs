using System;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  IFEMAP_ENTITY
    //
    //  Every FEMAP entity carries an integer ID that is unique only within its own entity type
    //  (Node 1 and Element 1 can coexist).  Classes that already derive from a Mathematics or
    //  CAD base class implement this interface directly; the rest derive from FEMAP_Entity.
    //  ************************************************************
    public interface IFEMAP_Entity
    {
        int FEMAP_ID { get; set; }
        string? Name { get; set; }
        FEMAP_Entity.FEMAP_EntityTypeEnum EntityType { get; }
    }
    //  *****************************************************************************************


    public abstract class FEMAP_Entity : IFEMAP_Entity
    {
        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        #region
        public enum FEMAP_EntityTypeEnum
        {
            Point = 0,
            Curve,
            Surface,
            Solid,
            CoordinateSystem,
            Node,
            Element,
            Material,
            Property,
            Constraint,
            ConstraintSet,
            Load,
            LoadSet,
            Function,
            Group,
            AnalysisSet,
            AnalysisCase,
            OutputSet,
            OutputVector,
            Other
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FEMAP_ENTITY CONSTRUCTOR
        //
        //  ************************************************************
        #region
        protected FEMAP_Entity() { }

        protected FEMAP_Entity(int femapId, string? name = null)
        {
            FEMAP_ID = femapId;
            Name = name;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        //
        //  Identification
        public int FEMAP_ID { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public abstract FEMAP_EntityTypeEnum EntityType { get; }
        //
        //  Display
        public int Layer { get; set; } = 1;
        public int Color { get; set; }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public override string ToString() =>
            string.IsNullOrEmpty(Name) ? $"{EntityType} {FEMAP_ID}" : $"{EntityType} {FEMAP_ID}: {Name}";
        #endregion
        //  *****************************************************************************************
    }
}
