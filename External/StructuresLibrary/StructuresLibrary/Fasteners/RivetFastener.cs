using System;
using CAD;

namespace Structures
{
    public class RivetFastener : Fastener
    {
        public RivetFastener()
        {
            FastenerType = FastenerTypeEnum.Rivet;
            HasExtThread = false;
        }

        public CAD_Dimension? BodyDiameter { get; set; }

        public CAD_Dimension? HeadDiameter { get; set; }

        public CAD_Dimension? SetLength { get; set; }

        public bool IsBlindRivet { get; set; }

        public double ShearStrength { get; set; }

        public double TensileStrength { get; set; }

        public double EstimateShearCapacity(int shearPlanes = 1)
        {
            if (shearPlanes <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(shearPlanes), "Shear planes must be positive.");
            }

            if (ShearStrength <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ShearStrength), "Shear strength must be positive.");
            }

            var diameter = BodyDiameter?.DimensionNominalValue
                ?? NominalDiameter?.DimensionNominalValue
                ?? throw new InvalidOperationException("BodyDiameter or NominalDiameter must be set.");

            var area = Math.PI * Math.Pow(diameter, 2) / 4.0;
            return area * ShearStrength * shearPlanes;
        }

        public double EstimateTensileCapacity()
        {
            if (TensileStrength <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(TensileStrength), "Tensile strength must be positive.");
            }

            var diameter = BodyDiameter?.DimensionNominalValue
                ?? NominalDiameter?.DimensionNominalValue
                ?? throw new InvalidOperationException("BodyDiameter or NominalDiameter must be set.");

            var area = Math.PI * Math.Pow(diameter, 2) / 4.0;
            return area * TensileStrength;
        }
    }
}