using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System;
using SE_Library;
using CAD;
using Mathematics;
using Fluidics;
using Structures;
using Electrical;

namespace PowerTransmission
{
    public class GearSet : CAD_Interface
    {
        //  DECLARATIONS
        //
        //  Data
        private Boolean _IsPlanetary;
        private CAD_Dimension _PressureAngle;
        //
        //  Gears
        private Gear _CurrentGear;
        private List<Gear> _MyGears;
        //
        //  Geometry
        private Segment _PressureLine;


        //  CONSTRUCTOR
        public GearSet()
        {
        }


        //  PROPERTIES
        //
        //  Data
        public Boolean IsPlanetary { get => _IsPlanetary; set => _IsPlanetary = value; }
        public CAD_Dimension PressureAngle { get => _PressureAngle; set => _PressureAngle = value; }
        //
        //  Gears
        public Gear CurrentGear { get => _CurrentGear; set => _CurrentGear = value; }
        public List<Gear> MyGears { get => _MyGears; set => _MyGears = value; }
        //
        //  Geometry
        public Segment PressureLine { get => _PressureLine; set => _PressureLine = value; }
    }
}
