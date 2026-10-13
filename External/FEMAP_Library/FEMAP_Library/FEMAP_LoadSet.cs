using System;
using System.Collections.Generic;
using System.Linq;

namespace FEMAP_Library
{
    public class FEMAP_LoadSet : FEMAP_Entity
    {
        //  *****************************************************************************************
        //  FEMAP_LOADSET CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_LoadSet() { }

        public FEMAP_LoadSet(int femapId, string? name = null) : base(femapId, name) { }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public override FEMAP_EntityTypeEnum EntityType => FEMAP_EntityTypeEnum.LoadSet;
        public List<FEMAP_Load> MyLoads { get; set; } = new();
        //
        //  Stress-free temperature for thermal loads in this set
        public double? ReferenceTemperature { get; set; }
        public bool HasThermalLoads => MyLoads.Any(l => l.IsThermal);
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        //
        //  Add a load, numbering it within this set when it has no ID yet
        public FEMAP_Load Add(FEMAP_Load load)
        {
            FEMAP_EntityList.Add(MyLoads, load);
            return load;
        }
        #endregion
        //  *****************************************************************************************
    }
}
