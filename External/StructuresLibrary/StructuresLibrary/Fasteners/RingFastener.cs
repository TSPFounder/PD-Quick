using System;
using CAD;

namespace Structures
{
    public class RingFastener : Fastener
    {
        public RingFastener()
        {
            FastenerType = FastenerTypeEnum.Ring;
            HasExtThread = false;
        }

        public bool IsInternal { get; set; }

        public CAD_Dimension? GrooveDiameter { get; set; }

        public CAD_Dimension? GrooveWidth { get; set; }

        public CAD_Dimension? CrossSectionDiameter { get; set; }

        public double MaterialHardness { get; set; }

        public bool IsGrooveCompatible(CAD_Dimension grooveDiameter, CAD_Dimension grooveWidth, double tolerance = 0.05)
        {
            var requiredDiameter = GrooveDiameter?.DimensionNominalValue
                ?? throw new InvalidOperationException("GrooveDiameter must be set.");
            var requiredWidth = GrooveWidth?.DimensionNominalValue
                ?? throw new InvalidOperationException("GrooveWidth must be set.");

            var diameter = grooveDiameter.DimensionNominalValue;
            var width = grooveWidth.DimensionNominalValue;

            return Math.Abs(diameter - requiredDiameter) <= requiredDiameter * tolerance
                   && Math.Abs(width - requiredWidth) <= requiredWidth * tolerance;
        }

        public double EstimateCompression(double installedDiameter)
        {
            var crossSection = CrossSectionDiameter?.DimensionNominalValue
                ?? throw new InvalidOperationException("CrossSectionDiameter must be set.");

            if (installedDiameter <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(installedDiameter), "Installed diameter must be positive.");
            }

            return (crossSection - installedDiameter) / crossSection;
        }
    }
}