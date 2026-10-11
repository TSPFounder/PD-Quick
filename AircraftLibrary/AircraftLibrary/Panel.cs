using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CAD;
using PowerTransmission;
using SE_Library;
using Mathematics;
using AircraftObjects;

namespace Structure
{
    public class Panel 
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
        //  Dimensions
        private CAD_Dimension _Length;
        private CAD_Dimension _Width;
        private CAD_Dimension _Height;
        private CAD_Dimension _OuterArcAngle;
        //
        //  Physical Properties
        private CAD_Parameter _Weight;
        private Boolean _Is2D;
        
        //
        //  Owned & Owning Objects        
        //
        //  CAD Bodies
        private List<CAD_Body> _MyBodies;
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
        //  PANEL CONSTRUCTOR
        //
        //  ************************************************************
        public Panel()
        {
            
        }
        //  *****************************************************************************************


        //  *****************************************************************************************
        //  PROPERTIES
        //
        //  ************************************************************
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Data
        //
        //  Data
        //
        //  Dimensions
        public CAD_Dimension Length
        {
            set => _Length = value;
            get
            {
                return _Length;
            }
        }
        public CAD_Dimension Width
        {
            set => _Width = value;
            get
            {
                return _Width;
            }
        }
        public CAD_Dimension Height
        {
            set => _Height = value;
            get
            {
                return _Height;
            }
        }
        public CAD_Dimension OuterArcAngle
        {
            set => _OuterArcAngle = value;
            get
            {
                return _OuterArcAngle;
            }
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
        public Boolean Is2D
        {
            set => _Is2D = value;
            get
            {
                return _Is2D;
            }
        }
        
        //
        //  Owned & Owning Objects        
        //
        //  CAD Bodies
        public List<CAD_Body> MyBodies
        {
            set => _MyBodies = value;
            get
            {
                return _MyBodies;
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
