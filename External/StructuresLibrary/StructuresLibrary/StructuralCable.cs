using System;
using System.Collections.Generic;
using CAD;

namespace Structures
{
    public sealed class StructuralCable : Cable
    {
        public StructuralCable()
        {
        }

        public StructuralCable(string partNumber, CableUsage usage)
            : base(partNumber, usage)
        {
        }

        public double MaximumDesignTension { get; private set; }

        public double MinimumBreakingLoad { get; private set; }

        public double SafetyFactor { get; private set; } = 2.0;

        public double? AxialStiffness { get; set; }

        public double? DampingRatio { get; set; }

        public double? ShockLoadRating { get; set; }

        public CAD_Dimension? TypicalSpan { get; set; }

        public CAD_Dimension? AnchorHardwareLength { get; set; }

        public CAD_Dimension? PrestressExtension { get; set; }

        public bool IsPrestressed { get; set; }

        public bool RequiresRedundancy { get; set; }

        public bool IncludesHealthMonitoring { get; set; }

        public IList<string> AnchorPointIds { get; } = new List<string>();

        public IList<string> InspectionRecords { get; } = new List<string>();

        public IList<string> SensorIdentifiers { get; } = new List<string>();

        public IList<string> AssociatedStructuralMembers { get; } = new List<string>();

        public void SetMaximumDesignTension(double value) => MaximumDesignTension = EnsureNonNegative(value, nameof(value));

        public void SetMinimumBreakingLoad(double value) => MinimumBreakingLoad = EnsureNonNegative(value, nameof(value));

        public void SetSafetyFactor(double value)
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Safety factor must be positive.");
            }

            SafetyFactor = value;
        }

        public bool HasAdequateBreakingCapacity()
        {
            if (MinimumBreakingLoad <= 0 || MaximumDesignTension <= 0)
            {
                return false;
            }

            return MinimumBreakingLoad >= MaximumDesignTension * SafetyFactor;
        }

        public bool CanSupportLoad(double load)
        {
            EnsureNonNegative(load, nameof(load));

            if (MaximumDesignTension <= 0)
            {
                throw new InvalidOperationException("Set MaximumDesignTension before evaluating loads.");
            }

            return load <= MaximumDesignTension / SafetyFactor;
        }

        public double ComputeUtilization(double load)
        {
            EnsureNonNegative(load, nameof(load));

            if (MaximumDesignTension <= 0)
            {
                throw new InvalidOperationException("Set MaximumDesignTension before computing utilization.");
            }

            return load / (MaximumDesignTension / SafetyFactor);
        }

        public double? EstimateElongation(double load)
        {
            EnsureNonNegative(load, nameof(load));

            if (!AxialStiffness.HasValue || AxialStiffness.Value <= 0)
            {
                return null;
            }

            return load / AxialStiffness.Value;
        }

        public double? EstimateSag(CAD_Dimension? spanLength, double distributedLoad)
        {
            if (spanLength == null || distributedLoad <= 0 || MaximumDesignTension <= 0)
            {
                return null;
            }

            var span = spanLength.DimensionNominalValue;
            var allowableTension = MaximumDesignTension / SafetyFactor;

            return (distributedLoad * Math.Pow(span, 2)) / (8.0 * allowableTension);
        }

        public void AddAnchorPoint(string anchorId)
        {
            if (string.IsNullOrWhiteSpace(anchorId))
            {
                throw new ArgumentException("Anchor ID cannot be null or whitespace.", nameof(anchorId));
            }

            if (!AnchorPointIds.Contains(anchorId))
            {
                AnchorPointIds.Add(anchorId);
            }
        }

        public void RecordInspection(string note, DateTime? inspectionDate = null)
        {
            if (string.IsNullOrWhiteSpace(note))
            {
                throw new ArgumentException("Inspection note cannot be null or whitespace.", nameof(note));
            }

            var entry = inspectionDate.HasValue
                ? $"{inspectionDate:yyyy-MM-dd}: {note}"
                : note;

            InspectionRecords.Add(entry);
        }

        public void RegisterSensor(string sensorId)
        {
            if (string.IsNullOrWhiteSpace(sensorId))
            {
                throw new ArgumentException("Sensor identifier cannot be null or whitespace.", nameof(sensorId));
            }

            if (!SensorIdentifiers.Contains(sensorId))
            {
                SensorIdentifiers.Add(sensorId);
            }
        }

        public void AssociateStructuralMember(string memberId)
        {
            if (string.IsNullOrWhiteSpace(memberId))
            {
                throw new ArgumentException("Member identifier cannot be null or whitespace.", nameof(memberId));
            }

            if (!AssociatedStructuralMembers.Contains(memberId))
            {
                AssociatedStructuralMembers.Add(memberId);
            }
        }

        public StructuralCable CloneStructuralMetadata()
        {
            var clone = new StructuralCable(PartNumber ?? string.Empty, Usage)
            {
                Revision = Revision,
                Description = Description,
                JacketMaterial = JacketMaterial,
                ShieldMaterial = ShieldMaterial,
                DrainWireMaterial = DrainWireMaterial,
                ArmorMaterial = ArmorMaterial,
                OverallDiameter = OverallDiameter,
                MinimumBendRadius = MinimumBendRadius,
                NominalLength = NominalLength,
                JacketThickness = JacketThickness,
                ShieldThickness = ShieldThickness,
                ArmorThickness = ArmorThickness,
                MaxOperatingVoltage = MaxOperatingVoltage,
                MaxContinuousCurrent = MaxContinuousCurrent,
                TemperatureRatingLow = TemperatureRatingLow,
                TemperatureRatingHigh = TemperatureRatingHigh,
                WeightPerLength = WeightPerLength,
                IsShielded = IsShielded,
                HasDrainWire = HasDrainWire,
                IsArmored = IsArmored,
                UsesHalogenFreeMaterials = UsesHalogenFreeMaterials,
                IsTwistedPairBundle = IsTwistedPairBundle,
                IsPlenumRated = IsPlenumRated,
                AxialStiffness = AxialStiffness,
                DampingRatio = DampingRatio,
                ShockLoadRating = ShockLoadRating,
                TypicalSpan = TypicalSpan,
                AnchorHardwareLength = AnchorHardwareLength,
                PrestressExtension = PrestressExtension,
                IsPrestressed = IsPrestressed,
                RequiresRedundancy = RequiresRedundancy,
                IncludesHealthMonitoring = IncludesHealthMonitoring
            };

            clone.SetMaximumDesignTension(MaximumDesignTension);
            clone.SetMinimumBreakingLoad(MinimumBreakingLoad);
            clone.SetSafetyFactor(SafetyFactor);

            foreach (var standard in ComplianceStandards)
            {
                clone.ComplianceStandards.Add(standard);
            }

            foreach (var certification in Certifications)
            {
                clone.Certifications.Add(certification);
            }

            foreach (var wire in Wires)
            {
                clone.Wires.Add(wire);
            }

            foreach (var anchor in AnchorPointIds)
            {
                clone.AnchorPointIds.Add(anchor);
            }

            foreach (var record in InspectionRecords)
            {
                clone.InspectionRecords.Add(record);
            }

            foreach (var sensor in SensorIdentifiers)
            {
                clone.SensorIdentifiers.Add(sensor);
            }

            foreach (var member in AssociatedStructuralMembers)
            {
                clone.AssociatedStructuralMembers.Add(member);
            }

            return clone;
        }

        private static double EnsureNonNegative(double value, string parameterName)
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(parameterName, "Value must be non-negative.");
            }

            return value;
        }
    }
}