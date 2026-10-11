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
    public class StructuralElement 
    {
        //  *****************************************************************************************
        //  DECLARATIONS
        //
        //  ************************************************************
        //
        //  Identification

        //
        //  Data
        //
        //  Physical Properties
        private CAD_Parameter _Weight;
        //
        //  Material
        private Material _MyMaterial;
        //
        //  Owned & Owning Objects
        
        //
        //  Current CAD Hole
        private CAD_Hole _CurrentHole;
        //
        //  Loads
        /*
        private StructuralLoad _CurrentLoad;
        private List<StructuralLoad> _MyLoads;
        */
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
        //  STRUCTURALELEMENT CONSTRUCTOR
        //
        //  ************************************************************
        public StructuralElement()
        {
             //
            //  Lists
            MyCAD_Model = new CAD_Model();
            MyFeatures = new List<CAD_Feature>();
            //this.MyLoads = new List<StructuralLoad>();
            
           
            
        }
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        //
        //  Data
        //
        //  Material
        public Material MyMaterial
        {
            set => _MyMaterial = value;
            get { return _MyMaterial; }
        }
        //
        //  Physical Properties
        public CAD_Parameter Weight
        {
            set => _Weight = value;
            get
            {
                return _Weight;
            }
        }
        //
        //  Owned & Owning Objects

        public CAD_Model MyCAD_Model { get; set; }

        // -----------------------------
        // Features
        // -----------------------------
        public CAD_Feature? CurrentFeature { get; set; }
        public List<CAD_Feature> MyFeatures { get; set; }

        //
        //  Current CAD Hole
        public CAD_Hole CurrentHole
        {
            set => _CurrentHole = value;
            get { return _CurrentHole; }
        }
        //
        //  Loads
        /*
        public StructuralLoad CurrentLoad
        {
            set => _CurrentLoad = value;
            get { return _CurrentLoad; }
        }
        public List<StructuralLoad> MyLoads
        {
            set => _MyLoads = value;
            get { return _MyLoads; }
        }
        */
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  METHODS
        //
        //  ************************************************************
        public CAD_Hole CreateHole(CAD_Hole newCAD_Hole)
        {
            CurrentHole = new CAD_Hole();
            MyFeatures.Add(newCAD_Hole);
            return this.CurrentHole;
        }
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  EVENTS
        //
        //  ************************************************************

        //  *****************************************************************************************
    }
}
