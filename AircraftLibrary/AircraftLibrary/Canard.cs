using System;
using System.Collections.Generic;
using CAD;
using Mathematics;
using SE_Library;
using PowerTransmission;
using System.IO;
using System.Reflection.PortableExecutable;

namespace AircraftObjects
{
    public class Canard 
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
        //  Sweep
        private CAD_Parameter _Sweep;
        //
        //  Span
        private CAD_Parameter _Span;
        //
        //  Average Chord
        private CAD_Parameter _AverageChord;

        //  Owned & Owning Objects
        //
        //  Aircraft Objects
        private Aircraft _MyAircraft;
        private List<Airfoil> _Airfoils;
        //
        //  CAD Objects
        private CAD_Model _MyCAD_Model;
        private CAD_Assembly _MyAssembly;
        private List<CAD_Component> _MyComponents;

        //
        //  System Objects
        private SE_System _MySoI;
        private SE_System _MySoS;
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

        //  *****************************************************************************************


        //  *****************************************************************************************
        //  CANARD CONSTRUCTOR
        //
        //  ************************************************************
        public Canard()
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
        //  Name
        public String Name
        {
            set => _Name = value;
            get
            {
                return _Name;
            }
        }
        //
        //  Version
        public String Version
        {
            set => _Version = value;
            get
            {
                return _Version;
            }
        }
        //
        //  Data
        //
        //  Sweep
        public CAD_Parameter Sweep
        {
            set => _Sweep = value;
            get { return _Sweep; }
        }
        //
        //  Span
        public CAD_Parameter Span
        {
            set => _Span = value;
            get { return _Span; }
        }
        //
        //  Average Chord
        public CAD_Parameter AverageChord
        {
            set => _AverageChord = value;
            get { return _AverageChord; }
        }
        //
        //  Owned & Owning Objects
        //
        //  Aircraft Objects
        //
        //  My Aircraft
        public Aircraft MyAircraft
        {
            set => _MyAircraft = value;
            get
            {
                return _MyAircraft;
            }
        }
        //
        //  Airfoils
        public List<Airfoil> Airfoils
        {
            set => _Airfoils = value;
            get
            {
                return _Airfoils;
            }
        }
        //
        //  CAD Objects
        //
        //  CAD Model
        public CAD_Model MyCAD_Model
        {
            set => _MyCAD_Model = value;
            get
            {
                return _MyCAD_Model;
            }
        }
        //
        //  My CAD Assembly
        public CAD_Assembly MyAssembly
        {
            set => _MyAssembly = value;
            get
            {
                return _MyAssembly;
            }
        }
        //
        //  My CAD Assemblies
        public List<CAD_Component> MyComponents
        {
            set => _MyComponents = value;
            get
            {
                return _MyComponents;
            }
        }
        //
        //  System Objects
        //
        //  System of Interest
        public SE_System MySoI
        {
            set => _MySoI = value;
            get
            {
                return _MySoI;
            }
        }
        //
        //  System of Systems
        public SE_System MySoS
        {
            set => _MySoS = value;
            get
            {
                return _MySoS;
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
