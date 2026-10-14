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
    public class Sprocket : StructuralElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Parameters
        private CAD_Parameter NumberTeeth;
        private CAD_Parameter _Pitch;
        private CAD_Parameter _MaxSpeed;
        //
        //  Dimensions
        private CAD_Dimension _Length;
        private CAD_Dimension _BossLength;
        private CAD_Dimension _GearWidth;
        private CAD_Dimension _RollerDiameter;
        private CAD_Dimension _ToothTipRounding;
        private CAD_Dimension _RoundingWidth;
        private CAD_Dimension _PitchDiameter;
        //
        //  Booleans
        private Boolean _HasBoss;
        //
        //  Material
        private Material _MyMaterial;
        //
        //  Fastener
        private Fastener _MyFastener;
        //
        //  Mounting Hole
        private CAD_Hole _MountingHole;


        //  CONSTRUCTOR
        public Sprocket()
        {
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Parameters
        public CAD_Parameter NumberOfTeeth { get => NumberTeeth; set => NumberTeeth = value; }
        public CAD_Parameter Pitch { get => _Pitch; set => _Pitch = value; }
        public CAD_Parameter MaxSpeed { get => _MaxSpeed; set => _MaxSpeed = value; }
        //
        //  Dimensions
        public CAD_Dimension Length { get => _Length; set => _Length = value; }
        public CAD_Dimension BossLength { get => _BossLength; set => _BossLength = value; }
        public CAD_Dimension GearWidth { get => _GearWidth; set => _GearWidth = value; }
        public CAD_Dimension RollerDiameter { get => _RollerDiameter; set => _RollerDiameter = value; }
        public CAD_Dimension ToothTipRounding { get => _ToothTipRounding; set => _ToothTipRounding = value; }
        public CAD_Dimension RoundingWidth { get => _RoundingWidth; set => _RoundingWidth = value; }
        public CAD_Dimension PitchDiameter { get => _PitchDiameter; set => _PitchDiameter = value; }
        //
        //  Booleans
        public Boolean HasBoss { get => _HasBoss; set => _HasBoss = value; }
        //
        //  Material
        public Material Material { get => _MyMaterial; set => _MyMaterial = value; }
        //
        //  Fastener
        public Fastener Fastener { get => _MyFastener; set => _MyFastener = value; }
        //
        //  Mounting Hole
        public CAD_Hole MountingHole { get => _MountingHole; set => _MountingHole = value; }
    }
}
