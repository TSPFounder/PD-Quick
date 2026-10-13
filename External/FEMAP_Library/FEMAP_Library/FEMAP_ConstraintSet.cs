using System;
using System.Collections.Generic;

namespace FEMAP_Library
{
    public class FEMAP_ConstraintSet : FEMAP_Entity
    {
        //  *****************************************************************************************
        //  FEMAP_CONSTRAINTSET CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_ConstraintSet() { }

        public FEMAP_ConstraintSet(int femapId, string? name = null) : base(femapId, name) { }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public override FEMAP_EntityTypeEnum EntityType => FEMAP_EntityTypeEnum.ConstraintSet;
        public List<FEMAP_Constraint> MyConstraints { get; set; } = new();
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        //
        //  Add a constraint, numbering it within this set when it has no ID yet
        public FEMAP_Constraint Add(FEMAP_Constraint constraint)
        {
            FEMAP_EntityList.Add(MyConstraints, constraint);
            return constraint;
        }
        #endregion
        //  *****************************************************************************************
    }
}
