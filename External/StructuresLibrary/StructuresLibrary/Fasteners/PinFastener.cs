using System;
using CAD;

namespace Structures
{
    public class PinFastener : Fastener
    {
        public PinFastener()
        {
            FastenerType = FastenerTypeEnum.Pin;
            HasExtThread = false;
        }

        public bool IsTapered { get; set; }

        public bool HasRetainingFeature { get; set; }

        public CAD_Dimension? EngagedLength { get; set; }

        public double MaterialShearStrength { get; set; }

        public double EstimateShearCapacity(bool doubleShear = true)
        {
            if (MaterialShearStrength <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(MaterialShearStrength), "Strength must be positive.");
            }

            var diameter = NominalDiameter?.DimensionNominalValue
                ?? throw new InvalidOperationException("NominalDiameter must be set.");

            var area = Math.PI * Math.Pow(diameter, 2) / 4.0;
            return area * MaterialShearStrength * (doubleShear ? 2 : 1);
        }

        public double EstimateBendingStrength(double allowableStress)
        {
            if (allowableStress <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(allowableStress), "Allowable stress must be positive.");
            }

            var length = EngagedLength?.DimensionNominalValue
                ?? throw new InvalidOperationException("EngagedLength must be set.");
            var diameter = NominalDiameter?.DimensionNominalValue
                ?? throw new InvalidOperationException("NominalDiameter must be set.");

            var sectionModulus = Math.PI * Math.Pow(diameter, 3) / 32.0;
            return allowableStress * sectionModulus * 2 / length;
        }
    }
}