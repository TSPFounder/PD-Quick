using System;
using CAD;

namespace Structures
{
    public class WasherFastener : Fastener
    {
        public WasherFastener()
        {
            FastenerType = FastenerTypeEnum.Washer;
            HasExtThread = false;
        }

        public CAD_Dimension? OuterDiameter { get; set; }

        public CAD_Dimension? InnerDiameter { get; set; }

        public CAD_Dimension? Thickness { get; set; }

        public bool IsLockingWasher { get; set; }

        public bool HasSerrations { get; set; }

        public double ComputeBearingArea()
        {
            var od = RequireDiameter(nameof(OuterDiameter), OuterDiameter);
            var id = RequireDiameter(nameof(InnerDiameter), InnerDiameter);

            if (od <= id)
            {
                throw new InvalidOperationException("Outer diameter must exceed inner diameter.");
            }

            return Math.PI * (Math.Pow(od, 2) - Math.Pow(id, 2)) / 4.0;
        }

        public double EstimateAxialStiffness(double elasticModulus)
        {
            if (elasticModulus <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(elasticModulus), "Elastic modulus must be positive.");
            }

            var area = ComputeBearingArea();
            var thickness = Thickness?.DimensionNominalValue
                ?? throw new InvalidOperationException("Thickness must be set.");
            return elasticModulus * area / thickness;
        }

        private static double RequireDiameter(string name, CAD_Dimension? dimension)
        {
            return dimension?.DimensionNominalValue
                ?? throw new InvalidOperationException($"{name} must be set.");
        }
    }
}