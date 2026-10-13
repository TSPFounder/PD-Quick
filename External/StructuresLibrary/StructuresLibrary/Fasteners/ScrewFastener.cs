using System;
using CAD;

namespace Structures
{
    public class ScrewFastener : Fastener
    {
        public enum DriveStyle
        {
            Slotted,
            Phillips,
            Torx,
            HexSocket,
            Robertson,
            Pozidriv,
            Other
        }

        public ScrewFastener()
        {
            FastenerType = FastenerTypeEnum.Screw;
            HasExtThread = true;
        }

        public DriveStyle DriveType { get; set; } = DriveStyle.Slotted;

        public bool IsSelfTapping { get; set; }

        public bool IsSelfDrilling { get; set; }

        public CAD_Dimension? ThreadEngagementLength { get; set; }

        public CAD_Dimension? ThreadPitch { get; set; }

        public double EstimatePullOutForce(double substrateShearStrength)
        {
            if (substrateShearStrength <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(substrateShearStrength), "Strength must be positive.");
            }

            var diameter = NominalDiameter?.DimensionNominalValue
                ?? throw new InvalidOperationException("NominalDiameter must be set.");
            var engagement = ThreadEngagementLength?.DimensionNominalValue
                ?? throw new InvalidOperationException("ThreadEngagementLength must be set.");

            var engagementArea = Math.PI * diameter * engagement;
            return engagementArea * substrateShearStrength;
        }

        public bool MatchesThread(CAD. Thread? matingThread)
        {
            return MyThread != null && MyThread.Equals(matingThread);
        }

        public double PilotHoleRecommendation(double percentFullThread = 60)
        {
            if (percentFullThread <= 0 || percentFullThread >= 100)
            {
                throw new ArgumentOutOfRangeException(nameof(percentFullThread), "Percent must be between 0 and 100.");
            }

            var diameter = NominalDiameter?.DimensionNominalValue
                ?? throw new InvalidOperationException("NominalDiameter must be set.");

            return diameter * (1.0 - percentFullThread / 200.0);
        }
    }
}