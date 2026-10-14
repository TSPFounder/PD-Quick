using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CAD;
using Structures;

namespace PowerTransmission
{
    public class RollerChain : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        private int _ANSI_ChainNumber;
        //
        //  Number of Teeth
        private CAD_Parameter NumberTeeth;
        //
        //  Type
        private int _NumberStrands;
        //
        //  Dimensions
        private CAD_Dimension _Length;
        private CAD_Dimension _Width;
        private CAD_Dimension _Pitch;
        private CAD_Dimension _MultipleStrandSpacing;
        private CAD_Dimension _RollerDiameter;
        //
        //  Physical Properties
        private CAD_Parameter _AverageWeight;
        private CAD_Parameter _MinimalTensileStrength;
        //
        //  Performance
        private CAD_Parameter _ToothCorrectionFactor;    //  K1
        private CAD_Parameter _MultipleStrandFactor;     //  K2


        //  CONSTRUCTOR
        public RollerChain()
        {
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Dimensions
        public CAD_Dimension Length { get => _Length; set => _Length = value; }
    }
}
