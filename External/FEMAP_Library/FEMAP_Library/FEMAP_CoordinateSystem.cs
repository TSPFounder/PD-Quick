using System;
using Mathematics;

namespace FEMAP_Library
{
    //  *****************************************************************************************
    //  FEMAP_COORDINATESYSTEM
    //
    //  IDs 0, 1 and 2 are FEMAP's built-in Basic Rectangular, Cylindrical and Spherical systems.
    //  ************************************************************
    public class FEMAP_CoordinateSystem : CoordinateSystem, IFEMAP_Entity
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
        //  FEMAP_COORDINATESYSTEM CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public FEMAP_CoordinateSystem() { }

        public FEMAP_CoordinateSystem(int femapId, string? name = null,
                                      CoordinateSystemTypeEnum type = CoordinateSystemTypeEnum.Cartesian)
        {
            FEMAP_ID = femapId;
            Name = name;
            MyType = type;
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        #region
        //
        //  Identification (mirrored into CoordinateSystemID so Mathematics code sees the same ID)
        public int FEMAP_ID
        {
            get => _FEMAP_ID;
            set
            {
                _FEMAP_ID = value;
                CoordinateSystemID = value.ToString();
            }
        }
        public FEMAP_Entity.FEMAP_EntityTypeEnum EntityType => FEMAP_Entity.FEMAP_EntityTypeEnum.CoordinateSystem;
        public bool IsBasic => FEMAP_ID is >= 0 and <= 2;
        //
        //  The system this one is defined in (null = Basic Rectangular)
        public FEMAP_CoordinateSystem? DefinitionCSys { get; set; }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region
        public static FEMAP_CoordinateSystem BasicRectangular() =>
            new(0, "Basic Rectangular", CoordinateSystemTypeEnum.Cartesian) { IsWCS = true };

        public static FEMAP_CoordinateSystem BasicCylindrical() =>
            new(1, "Basic Cylindrical", CoordinateSystemTypeEnum.Cylindrical);

        public static FEMAP_CoordinateSystem BasicSpherical() =>
            new(2, "Basic Spherical", CoordinateSystemTypeEnum.Spherical);
        #endregion
        //  *****************************************************************************************
    }
}
