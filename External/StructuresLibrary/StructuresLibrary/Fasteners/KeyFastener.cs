using System;
using CAD;

namespace Structures
{
    public class KeyFastener : Fastener
    {
        public KeyFastener()
        {
            FastenerType = FastenerTypeEnum.Key;
            HasExtThread = false;
        }

        public bool IsWoodruff { get; set; }

        public CAD_Dimension? KeyWidth { get; set; }

        public CAD_Dimension? KeyHeight { get; set; }

        public CAD_Dimension? KeyLength { get; set; }

        public double MaterialShearStrength { get; set; }

        public double EstimateShearCapacity()
        {
            if (MaterialShearStrength <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(MaterialShearStrength), "Strength must be positive.");
            }

            var width = KeyWidth?.DimensionNominalValue
                ?? throw new InvalidOperationException("KeyWidth must be set.");
            var height = KeyHeight?.DimensionNominalValue
                ?? throw new InvalidOperationException("KeyHeight must be set.");

            return width * height * MaterialShearStrength;
        }

        public double EstimateTorqueCapacity(double shaftDiameter)
        {
            if (shaftDiameter <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(shaftDiameter), "Shaft diameter must be positive.");
            }

            var length = KeyLength?.DimensionNominalValue
                ?? throw new InvalidOperationException("KeyLength must be set.");
            var height = KeyHeight?.DimensionNominalValue
                ?? throw new InvalidOperationException("KeyHeight must be set.");

            var bearingArea = length * height;
            return bearingArea * MaterialShearStrength * shaftDiameter / 2.0;
        }
    }
}