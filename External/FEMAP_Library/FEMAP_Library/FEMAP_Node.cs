using System;
using Mathematics;

namespace FEMAP_Library
{
    public class FEMAP_Node : Node, IFEMAP_Entity
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        private int _FEMAP_ID;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FEMAP_NODE CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_Node() { }

        public FEMAP_Node(int femapId, double x, double y, double z = 0.0) : base(x, y, z)
        {
            FEMAP_ID = femapId;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        //
        //  Identification (mirrored into PointID so Mathematics code sees the same ID)
        public int FEMAP_ID
        {
            get => _FEMAP_ID;
            set
            {
                _FEMAP_ID = value;
                PointID = value.ToString();
            }
        }
        public string? Name { get; set; }
        public FEMAP_Entity.FEMAP_EntityTypeEnum EntityType => FEMAP_Entity.FEMAP_EntityTypeEnum.Node;
        //
        //  Coordinate Systems
        //
        //  X/Y/Z are always global rectangular, as FEMAP stores them.  Definition CSys records
        //  the system the node was defined in (null = Basic Rectangular).
        public FEMAP_CoordinateSystem? DefinitionCSys { get; set; }
        //
        //  Output CSys: the system displacements and constraints are expressed in
        public FEMAP_CoordinateSystem? OutputCSys { get; set; }
        //
        //  Permanent Constraint: DOFs fixed on the node itself, independent of any constraint set
        public FEMAP_Constraint.DOFEnum PermanentConstraint { get; set; } = FEMAP_Constraint.DOFEnum.None;
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public override string ToString() =>
            $"Node {FEMAP_ID} ({X_Value:G6}, {Y_Value:G6}, {Z_Value_Cartesian:G6})";
        #endregion
        //  *****************************************************************************************
    }
}
