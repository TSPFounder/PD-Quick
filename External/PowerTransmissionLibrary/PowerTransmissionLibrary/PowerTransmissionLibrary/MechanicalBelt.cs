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
    public class MechanicalBelt : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Parameters
        private CAD_Parameter _Circumference;
        //
        //  Cross Section
        private CAD_Sketch _MyCrossSection;


        //  CONSTRUCTOR
        public MechanicalBelt()
        {
        }


        //  PROPERTIES
        //
        //  Parameters
        public CAD_Parameter Circumference { get => _Circumference; set => _Circumference = value; }
        //
        //  Cross Section
        public CAD_Sketch MyCrossSection { get => _MyCrossSection; set => _MyCrossSection = value; }
    }
}
