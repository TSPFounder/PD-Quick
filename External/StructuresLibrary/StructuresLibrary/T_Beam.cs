using System;
using CAD;

namespace Structures
{
    public class T_Beam : Beam
    {
        public T_Beam()
        {
        }

        public T_Beam(CAD_Dimension topFlangeWidth, CAD_Dimension webThickness, CAD_Dimension overallDepth)
        {
            TopFlangeWidth = topFlangeWidth ?? throw new ArgumentNullException(nameof(topFlangeWidth));
            WebThickness = webThickness ?? throw new ArgumentNullException(nameof(webThickness));
            OverallDepth = overallDepth ?? throw new ArgumentNullException(nameof(overallDepth));
        }

        public CAD_Dimension TopFlangeWidth { get; set; }

        public CAD_Dimension WebThickness { get; set; }

        public CAD_Dimension OverallDepth { get; set; }
    }
}