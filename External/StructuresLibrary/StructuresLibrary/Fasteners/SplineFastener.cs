using System;
using CAD;

namespace Structures
{
    public class SplineFastener : Fastener
    {
        public SplineFastener()
        {
            FastenerType = FastenerTypeEnum.Spline;
            HasExtThread = false;
        }

        public int TeethCount { get; set; }

        public CAD_Dimension? MajorDiameter { get; set; }

        public CAD_Dimension? MinorDiameter { get; set; }

        public CAD_Dimension? FaceWidth { get; set; }

        public CAD_Dimension PressureAngle { get; set; }

        public double EstimateTorqueCapacity(double allowableContactPressure)
        {
            if (allowableContactPressure <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(allowableContactPressure), "Pressure must be positive.");
            }

            if (TeethCount <= 0)
            {
                throw new InvalidOperationException("TeethCount must be positive.");
            }

            var major = MajorDiameter?.DimensionNominalValue
                ?? throw new InvalidOperationException("MajorDiameter must be set.");
            var minor = MinorDiameter?.DimensionNominalValue
                ?? throw new InvalidOperationException("MinorDiameter must be set.");
            var faceWidth = FaceWidth?.DimensionNominalValue
                ?? throw new InvalidOperationException("FaceWidth must be set.");

            var pitchDiameter = (major + minor) / 2.0;
            var toothHeight = (major - minor) / 2.0;
            var contactAreaPerTooth = faceWidth * toothHeight;

            return TeethCount * contactAreaPerTooth * allowableContactPressure * pitchDiameter / 2.0;
        }
    }
}