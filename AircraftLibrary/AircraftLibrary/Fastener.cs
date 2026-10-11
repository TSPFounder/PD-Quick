using System;
using System.Collections.Generic;
using CAD;
using Mathematics;
using SE_Library;
using PowerTransmission;
using System.IO;
using System.Reflection.PortableExecutable;
using AircraftObjects;

namespace Structure
{
    public class Fastener : StructuralElement
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Data
        //
        //  Type
        private FastenerTypeEnum _FastenerType;
        //
        //  Dimensions
        private CAD_Dimension _Length;
        private CAD_Dimension _NominaDiameter;
        private CAD_Dimension _Taper;
        //
        //  Has an External Thread
        private Boolean _HasExtThread;
        //
        //  Owned & Owning Objects
        private CAD.CAD_Thread _MyThread;
        //  *****************************************************************************************


        //  ****************************************************************************************
        //  INITIALIZATIONS
        //
        //  ************************************************************

        //  *****************************************************************************************


        //  *****************************************************************************************
        //  ENUMERATIONS
        //
        //  ************************************************************
        public enum FastenerTypeEnum
        {
            Bolt = 0,
            Washer,
            Nut,
            Screw,
            Rivet,
            Ring,
            Key,
            Pin,
            Spline,
            RetainingRing
        }
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  FASTENER CONSTRUCTOR
        //
        //  ************************************************************
        public Fastener()
        {
            
        }
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        //
        //  Identification
        
        //
        //  Data
        //
        //  Type
        public FastenerTypeEnum FastenerType
        {
            set => _FastenerType = value;
            get
            {
                return _FastenerType;
            }
        }
        //
        //  Dimensions
        //
        //  Length
        public CAD_Dimension Length
        {
            set => _Length = value;
            get
            {
                return _Length;
            }
        }
        //
        //  Diameter
        public CAD_Dimension NominalDiameter
        {
            set => _NominaDiameter = value;
            get
            {
                return _NominaDiameter;
            }
        }
        //
        //  Taper
        public CAD_Dimension Taper
        {
            set => _Taper = value;
            get
            {
                return _Taper;
            }
        }
        //
        //  Has an External Thread
        public Boolean HasExtThread
        {
            set => _HasExtThread = value;
            get
            {
                return _HasExtThread;
            }
        }
        //
        //  Owned & Owning Objects
        //
        //  My Thread
        public CAD.CAD_Thread MyThread
        {
            set => _MyThread = value;
            get
            {
                return _MyThread;
            }
        }
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************

        //  *****************************************************************************************


        //  *****************************************************************************************
        //  EVENTS
        //
        //  ************************************************************

        //  *****************************************************************************************
    }
}
