using System;
using System.Collections.Generic;
using CAD;
using Mathematics;
using SE_Library;
using AircraftObjects;
using System.IO;
using System.Reflection.PortableExecutable;
using PowerTransmission;
using Structure;

namespace PowerTransmission
{
    public class MotorMount 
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

        //
        //  Owned & Owning Objects
        //
        //  Features
        //
        //  WireGuide
        private CAD_Feature _WireGuide;
        //
        //  Holes
        private CAD_Hole _CurrentMountingHole;
        private List<CAD_Hole> _MyMountingHoles;
        //
        //  Motors
        /*
        private ElectricMotor _CurrentMotor;
        private List<ElectricMotor> _MyElectricMotors;
        */
        //
        //  Fasteners
        private List<Fastener> _MyFasteners;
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
        //  MOTORMOUNT CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public MotorMount()
        {
            //  Lists            
            //this.MyElectricMotors = new List<ElectricMotor>();
            this.MyFasteners = new List<Fastener>();
            this.MyMountingHoles = new List<CAD_Hole>();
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

        //
        //  Owned & Owning Objects
        //
        //  Features
        //
        //  Wire Guide
        public CAD_Feature WireGuide
        {
            set => _WireGuide = value;
            get { return _WireGuide; }
        }
        //
        //  Holes
        public CAD_Hole CurrentMountingHole
        {
            set => _CurrentMountingHole = value;
            get { return _CurrentMountingHole; }
        }
        public List<CAD_Hole> MyMountingHoles
        {
            set => _MyMountingHoles = value;
            get { return _MyMountingHoles; }
        }
        //
        //  Motors
        /*
        public ElectricMotor CurrentMotor
        {
            set => _CurrentMotor = value;
            get { return _CurrentMotor; }
        }
        public List<ElectricMotor> MyElectricMotors
        {
            set => _MyElectricMotors = value;
            get { return _MyElectricMotors; }
        }
        */
        //
        //  Fasteners
       public List<Fastener> MyFasteners
        {
            set => _MyFasteners = value;
            get { return _MyFasteners; }
        }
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
