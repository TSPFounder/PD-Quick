using System;
using CAD;

namespace Structures
{
    public class RetainingRingFastener : Fastener
    {
        public RetainingRingFastener()
        {
            FastenerType = FastenerTypeEnum.RetainingRing;
            HasExtThread = false;
        }

        public bool IsInternal { get; set; }

        public CAD_Dimension? FreeDiameter { get; set; }

        public CAD_Dimension? InstalledDiameter { get; set; }

        public CAD_Dimension? SectionThickness { get; set; }

        public CAD_Dimension? GrooveDiameter { get; set; }

        public CAD_Dimension? GrooveWidth { get; set; }

        public double ModulusOfElasticity { get; set; }

        public double EstimateRetentionForce()
        {
            if (ModulusOfElasticity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ModulusOfElasticity), "Modulus must be positive.");
            }

            var free = FreeDiameter?.DimensionNominalValue
                ?? throw new InvalidOperationException("FreeDiameter must be set.");
            var installed = InstalledDiameter?.DimensionNominalValue
                ?? throw new InvalidOperationException("InstalledDiameter must be set.");
            var thickness = SectionThickness?.DimensionNominalValue
                ?? throw new InvalidOperationException("SectionThickness must be set.");

            var deflection = IsInternal ? installed - free : free - installed;
            return ModulusOfElasticity * thickness * deflection;
        }

        public bool FitsGroove(CAD_Dimension grooveDiameter, CAD_Dimension grooveWidth, double tolerance = 0.05)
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
    }
}