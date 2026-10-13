using System;

namespace CommonObjects
{
    public sealed class StructuralWire : Wire
    {
        public Double MaximumLoad { get; private set; }

        public Double ElasticStretchRatio { get; private set; }

        public Double SafetyFactor { get; private set; } = 1.0;

        public override WireCategory Category => WireCategory.Structural;

        public void SetMaximumLoad(Double value) => MaximumLoad = EnsureNonNegative(value, nameof(value));

        public void SetElasticStretchRatio(Double value) => ElasticStretchRatio = EnsureNonNegative(value, nameof(value));

        public void SetSafetyFactor(Double value)
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Safety factor must be positive.");
            }

            SafetyFactor = value;
        }

        public Boolean CanLift(Double load)
        {
            EnsureNonNegative(load, nameof(load));
            return load <= MaximumLoad / SafetyFactor;
        }

        public Double EstimateStretch(Double load)
        {
            EnsureNonNegative(load, nameof(load));
            return load * ElasticStretchRatio;
        }

        public Double RequiredCrossSection(Double allowableStress)
        {
            var stress = EnsureNonNegative(allowableStress, nameof(allowableStress));
            if (stress == 0)
            {
                return Double.PositiveInfinity;
            }

            return (MaximumLoad / SafetyFactor) / stress;
        }
    }
}
