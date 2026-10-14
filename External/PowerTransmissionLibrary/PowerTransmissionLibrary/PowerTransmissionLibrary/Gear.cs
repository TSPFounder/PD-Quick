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
    public class Gear : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Type
        private GearTypeEnum _GearType;
        //
        //  Booleans
        private Boolean _IsPlanetary;
        private Boolean _IsSun;
        //
        //  Parameters
        private CAD_Parameter _NumTeeth;
        //
        //  Dimensions
        private CAD_Dimension _CircularPitch;
        private CAD_Dimension _ToothThickness;
        private CAD_Dimension _FaceWidth;
        private CAD_Dimension _FilletRadius;
        //
        //  CAD Features
        private Circle _PitchCircle;
        private Circle _AddendumCircle;
        private Circle _DedendumCircle;
        private Circle _ClearanceCircle;
        private Circle _BaseCircle;


        //  ENUMERATIONS
        public enum GearTypeEnum
        {
            Spur = 0, Helical, Herringbone, Bevel, Hypoid, Spiroid, Worm, Other
        }


        //  CONSTRUCTOR
        public Gear()
        {
        }


        //  PROPERTIES
        //
        //  Type
        public GearTypeEnum GearType { get => _GearType; set => _GearType = value; }
        //
        //  Booleans
        public Boolean IsPlanetary { get => _IsPlanetary; set => _IsPlanetary = value; }
        public Boolean IsSun { get => _IsSun; set => _IsSun = value; }
        //
        //  Parameters
        public CAD_Parameter NumTeeth { get => _NumTeeth; set => _NumTeeth = value; }
        //
        //  Dimensions
        public CAD_Dimension CircularPitch { get => _CircularPitch; set => _CircularPitch = value; }
        public CAD_Dimension ToothThickness { get => _ToothThickness; set => _ToothThickness = value; }
        public CAD_Dimension FaceWidth { get => _FaceWidth; set => _FaceWidth = value; }
        public CAD_Dimension FilletRadius { get => _FilletRadius; set => _FilletRadius = value; }
        //
        //  CAD Features
        public Circle PitchCircle { get => _PitchCircle; set => _PitchCircle = value; }
        public Circle AddendumCircle { get => _AddendumCircle; set => _AddendumCircle = value; }
        public Circle DedendumCircle { get => _DedendumCircle; set => _DedendumCircle = value; }
        public Circle ClearanceCircle { get => _ClearanceCircle; set => _ClearanceCircle = value; }
        public Circle BaseCircle { get => _BaseCircle; set => _BaseCircle = value; }
    }
}
