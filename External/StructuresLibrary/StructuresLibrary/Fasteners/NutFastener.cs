using System;
using CAD;

namespace Structures
{
    public class NutFastener : Fastener
    {
        public NutFastener()
        {
            FastenerType = FastenerTypeEnum.Nut;
            HasExtThread = false;
        }

        public CAD_Dimension? WidthAcrossFlats { get; set; }

        public CAD_Dimension? Thickness { get; set; }

        public bool HasPrevailingTorqueFeature { get; set; }

        public bool IsJamNut { get; set; }

        public double ProofStrength { get; set; }

        public double TensileStressArea { get; set; }

        public double EstimateProofLoad()
        {
            if (ProofStrength <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ProofStrength), "Proof strength must be positive.");
            }

            if (TensileStressArea <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(TensileStressArea), "Stress area must be positive.");
            }

            return ProofStrength * TensileStressArea;
        }

        public bool IsThreadCompatible(CAD. Thread? externalThread)
        {
            return MyThread != null && MyThread.Equals(externalThread);
        }

        public double RecommendWrenchSize(double toleranceFactor = 1.0)
        {
            if (toleranceFactor <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(toleranceFactor), "Tolerance factor must be positive.");
            }

            var acrossFlats = WidthAcrossFlats?.DimensionNominalValue
                ?? throw new InvalidOperationException("WidthAcrossFlats must be set.");

            return acrossFlats * toleranceFactor;
        }
    }
}