using System;
using CAD;

namespace Structures
{
    public class BoltFastener : Fastener
    {
        public enum BoltHeadStyle
        {
            Hex,
            Socket,
            Button,
            Countersunk,
            Flange,
            Other
        }

        public BoltFastener()
        {
            FastenerType = FastenerTypeEnum.Bolt;
            HasExtThread = true;
        }

        public BoltHeadStyle HeadStyle { get; set; } = BoltHeadStyle.Hex;

        public bool IsPartiallyThreaded { get; set; }

        public CAD_Dimension? ThreadLength { get; set; }

        public CAD_Dimension? GripLength { get; set; }

        public CAD_Dimension? HeadHeight { get; set; }

        public double ProofLoadRating { get; set; }

        public double EstimateTighteningTorque(double desiredPreload, double nutFactor)
        {
            if (desiredPreload <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(desiredPreload), "Preload must be positive.");
            }

            if (nutFactor <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(nutFactor), "Nut factor must be positive.");
            }

            var diameter = GetNominalDiameter();
            return nutFactor * desiredPreload * diameter;
        }

        public bool MatchesThread(CAD.Thread? matingThread)
        {
            return MyThread != null && MyThread.Equals(matingThread);
        }

        private double GetNominalDiameter()
        {
            return NominalDiameter?.DimensionNominalValue
                ?? throw new InvalidOperationException("NominalDiameter must be set.");
        }
    }
}