using System;
using System.Collections.Generic;
using CAD;
using Mathematics;
using SE_Library;
using AircraftObjects;
using System.IO;
using System.Reflection.PortableExecutable;
using PowerTransmission;

namespace PowerTransmission
{
    public class Shaft 
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        //  
        //  Identification

        //
        //  Data
        private CAD_Parameter _CriticalSpeed;  //  rev/s
        //
        //  Booleans
        private Boolean _HasOffset;
        //
        //  Dimensions
        private CAD_Dimension _Length, _OD;
        //
        //  Owned & Owning Objects
        
        #endregion
        //  *****************************************************************************************


        //  ****************************************************************************************
        //  INITIALIZATIONS
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  SHAFT CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public Shaft()
        {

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

        //  
        //  Data
        public CAD_Parameter CriticalSpeed
        {
            set => _CriticalSpeed = value;
            get { return _CriticalSpeed; }
        }
        //
        //  Booleans
        public Boolean HasOffset
        {
            set => _HasOffset = value;
            get { return _HasOffset; }
        }
        //
        //  Dimensions
        //
        //  Length
        public CAD_Dimension Length
        {
            set => _Length = value;
            get { return _Length; }
        }
        //
        //  Outer Diameter
        public CAD_Dimension OD
        {
            set => _OD = value;
            get { return _OD; }
        }
        //
        //  Owned & Owning Objects
        
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  EVENTS
        //
        //  ************************************************************
        #region

        #endregion
        //  *****************************************************************************************
    }
}
