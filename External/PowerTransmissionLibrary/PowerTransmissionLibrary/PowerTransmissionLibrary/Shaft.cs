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
    public class Shaft : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Data
        private CAD_Parameter _CriticalSpeed;            //  rev/s
        //
        //  Material Properties
        private CAD_Parameter _Density;                  //  lb/in³
        private CAD_Parameter _ShearModulus;              //  psi (G)
        private CAD_Parameter _YoungsModulus;             //  psi (E)
        //
        //  Stiffness & Inertia
        private CAD_Parameter _TorsionalStiffness;       //  lb-in/rad (GJ/L)
        private CAD_Parameter _TorsionalInertia;         //  in⁴ (polar moment of area, J)
        private CAD_Parameter _BendingRigidity;          //  lb-in² (EI)
        //
        //  Booleans
        private Boolean _HasOffset;
        //
        //  Dimensions
        private CAD_Dimension _Length;
        private CAD_Dimension _OD;
        private CAD_Dimension _ID;                       //  inner diameter (hollow shaft)


        //  CONSTRUCTOR
        public Shaft()
        {
        }


        //  PROPERTIES
        //
        //  Data
        public CAD_Parameter CriticalSpeed { get => _CriticalSpeed; set => _CriticalSpeed = value; }
        //
        //  Material Properties
        public CAD_Parameter Density { get => _Density; set => _Density = value; }
        public CAD_Parameter ShearModulus { get => _ShearModulus; set => _ShearModulus = value; }
        public CAD_Parameter YoungsModulus { get => _YoungsModulus; set => _YoungsModulus = value; }
        //
        //  Stiffness & Inertia
        public CAD_Parameter TorsionalStiffness { get => _TorsionalStiffness; set => _TorsionalStiffness = value; }
        public CAD_Parameter TorsionalInertia { get => _TorsionalInertia; set => _TorsionalInertia = value; }
        public CAD_Parameter BendingRigidity { get => _BendingRigidity; set => _BendingRigidity = value; }
        //
        //  Booleans
        public Boolean HasOffset { get => _HasOffset; set => _HasOffset = value; }
        //
        //  Dimensions
        public CAD_Dimension Length { get => _Length; set => _Length = value; }
        public CAD_Dimension OD { get => _OD; set => _OD = value; }
        public CAD_Dimension ID { get => _ID; set => _ID = value; }
    }
}
