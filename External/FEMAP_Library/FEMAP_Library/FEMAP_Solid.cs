using System;
using System.Collections.Generic;
using CAD;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_SOLID
    //
    //  A solid imported from CAD, with the attributes used to tet / hex mesh it.
    //  ************************************************************
    public class FEMAP_Solid : FEMAP_Entity
    {
        //  *****************************************************************************************
        //  FEMAP_SOLID CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_Solid() { }

        public FEMAP_Solid(int femapId, string? name = null, CAD_Body? sourceBody = null) : base(femapId, name)
        {
            SourceBody = sourceBody;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        public override FEMAP_EntityTypeEnum EntityType => FEMAP_EntityTypeEnum.Solid;
        //
        //  Mesh Attributes
        public FEMAP_Property? MeshProperty { get; set; }
        public double? MeshSize { get; set; }
        public FEMAP_Element.TopologyEnum PreferredTopology { get; set; } = FEMAP_Element.TopologyEnum.Tetra10;
        //
        //  Owned & Owning Objects
        //
        //  CAD body this solid was imported from
        public CAD_Body? SourceBody { get; set; }
        //
        //  Bounding surfaces
        public List<FEMAP_Surface> MySurfaces { get; set; } = new();
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public void AddSurface(FEMAP_Surface surface)
        {
            ArgumentNullException.ThrowIfNull(surface);
            if (!MySurfaces.Contains(surface)) MySurfaces.Add(surface);
            surface.MySolid = this;
            surface.MyBody ??= SourceBody;
        }
        #endregion
        //  *****************************************************************************************
    }
}
