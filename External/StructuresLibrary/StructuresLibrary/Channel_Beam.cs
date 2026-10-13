using System;
using CAD;

namespace Structures
{
    public class Channel_Beam : Beam
    {
        public Channel_Beam()
        {
        }

        public Channel_Beam(CAD_Dimension flangeWidth, CAD_Dimension webThickness, CAD_Dimension overallDepth)
        {
            FlangeWidth = flangeWidth ?? throw new ArgumentNullException(nameof(flangeWidth));
            WebThickness = webThickness ?? throw new ArgumentNullException(nameof(webThickness));
            OverallDepth = overallDepth ?? throw new ArgumentNullException(nameof(overallDepth));
        }

        public CAD_Dimension FlangeWidth { get; set; }

        public CAD_Dimension WebThickness { get; set; }

        public CAD_Dimension OverallDepth { get; set; }
    }
}