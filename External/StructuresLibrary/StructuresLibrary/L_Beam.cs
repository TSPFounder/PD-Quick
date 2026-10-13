using System;
using CAD;

namespace Structures
{
    public class L_Beam : Beam
    {
        public L_Beam()
        {
        }

        public L_Beam(CAD_Dimension legLength, CAD_Dimension legWidth)
        {
            LegLength = legLength ?? throw new ArgumentNullException(nameof(legLength));
            LegWidth = legWidth ?? throw new ArgumentNullException(nameof(legWidth));
        }

        public CAD_Dimension LegLength { get; set; }

        public CAD_Dimension LegWidth { get; set; }
    }
}