using System;
using System.Collections.Generic;
using CAD;
using Mathematics;
using SE_Library;
using System.IO;
using System.Reflection.PortableExecutable;

namespace Structures
{
    public class StructuralLoad
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        #region
        //  
        //  Identification
        private String _Name;
        private String _Version;
        private String _Description;
        private String _ID;
        //
        //  Data
        //
        // My Load Type
        private LoadType _MyLoadType;
        //
        //  Units
        private ForceUnit _MyForceUnit;
        private TorqueUnit _MyTorqueUnit;
        //
        //  Load Value
        private Double _LoadValue;
        //
        //  Owned & Owning Objects
        //
        
        //
        //  Coordinate System
        private CoordinateSystem _MyCoordinateSystem;
        //
        //  Vector
        private Vector _MyVector;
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
        //
        //  Load Type
        public enum LoadType
        {
            Force=0,
            Torque
        }
        //
        //  Force Units
        public enum ForceUnit
        {
            PoundForce=0,
            Newton,
            Other
        }
        //
        //  Torque Units
        public enum TorqueUnit
        {
            PoundForceInch=0,
            PoundForceFoot,
            OunceInch,
            NewtonMeter
        }
        #endregion
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  STRUCTURALLOAD CONSTRUCTOR
        //
        //  ************************************************************
        #region
        public StructuralLoad()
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
        //  Name
        public String Name
        {
            set => _Name = value;
            get { return _Name; }
        }
        //
        //  Version
        public String Version
        {
            set => _Version = value;
            get { return _Version; }
        }
        //
        //  Description
        public String Description
        {
            set => _Description = value;
            get { return _Description; }
        }
        //
        //  ID
        public String ID
        {
            set => _ID = value;
            get { return _ID; }
        }
        //
        //  Data
        //
        //  My Load Type
        public LoadType MyLoadType
        {
            set => _MyLoadType = value;
            get { return _MyLoadType; }
        }
        //
        //  Units
        //
        //  Force
        public ForceUnit MyForceUnit
        {
            set => _MyForceUnit = value;
            get { return _MyForceUnit; }
        }
        //
        //  Torque
        public TorqueUnit MyTorqueUnit
        {
            set => _MyTorqueUnit = value;
            get { return _MyTorqueUnit; }
        }
        //
        //  Load Value
        public Double LoadValue
        {
            set => _LoadValue = value;
            get { return _LoadValue; }
        }
        //
        //  Owned & Owning Objects
        //
        
        //
        //  Coordinate System
        public CoordinateSystem MyCoordinateSystem
        {
            set => _MyCoordinateSystem = value;
            get { return _MyCoordinateSystem; }
        }
        //
        //  Vector
        public Vector MyVector
        {
            set => _MyVector = value;
            get { return _MyVector; }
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
