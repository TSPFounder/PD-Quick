using System;
using CAD;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_SURFACE
    //
    //  A CAD surface as FEMAP sees it: geometry plus the mesh attributes used when meshing it.
    //  ************************************************************
    public class FEMAP_Surface : CAD_Surface, IFEMAP_Entity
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
        //  FEMAP_SURFACE CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_Surface() { }

        public FEMAP_Surface(int femapId, string? name = null)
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
        //  Identification (mirrored into CAD_Surface.ID so CAD code sees the same ID)
        public int FEMAP_ID
        {
            get => _FEMAP_ID;
            set
            {
                _FEMAP_ID = value;
                ID = value.ToString();
            }
        }
        public FEMAP_Entity.FEMAP_EntityTypeEnum EntityType => FEMAP_Entity.FEMAP_EntityTypeEnum.Surface;
        //
        //  Mesh Attributes
        public FEMAP_Property? MeshProperty { get; set; }
        public double? MeshSize { get; set; }
        public FEMAP_Element.TopologyEnum PreferredTopology { get; set; } = FEMAP_Element.TopologyEnum.Quad4;
        //
        //  Owned & Owning Objects
        public FEMAP_Solid? MySolid { get; set; }
        #endregion
        //  *****************************************************************************************
    }
}
