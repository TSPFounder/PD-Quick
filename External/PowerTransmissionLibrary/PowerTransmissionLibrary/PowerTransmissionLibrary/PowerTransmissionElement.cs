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
    public class PowerTransmissionElement : CAD_Component
    {
        //  DECLARATIONS
        //
        //  Parameters
        private CAD_Parameter _MaxTorque;
        private CAD_Parameter _MaxRPM;


        //  CONSTRUCTOR
        public PowerTransmissionElement()
        {
        }


        //  PROPERTIES
        //
        //  Parameters
        public CAD_Parameter MaxTorque { get => _MaxTorque; set => _MaxTorque = value; }
        public CAD_Parameter MaxRPM { get => _MaxRPM; set => _MaxRPM = value; }
    }
}
