using System;
using System.Collections.Generic;
using CAD;
using CommonObjects;

namespace Structures
{
    public class Cable
    {
        public enum CableUsage
        {
            Power,
            Signal,
            Data,
            Control,
            Hybrid,
            Custom
        }

        public Cable()
        {
        }

        public Cable(string partNumber, CableUsage usage)
        {
            PartNumber = partNumber ?? throw new ArgumentNullException(nameof(partNumber));
            Usage = usage;
        }

        public string? PartNumber { get; set; }

        public string? Revision { get; set; }

        public string? Description { get; set; }

        public CableUsage Usage { get; set; } = CableUsage.Custom;

        public string? JacketMaterial { get; set; }

        public string? ShieldMaterial { get; set; }

        public string? DrainWireMaterial { get; set; }

        public string? ArmorMaterial { get; set; }

        public CAD_Dimension? OverallDiameter { get; set; }

        public CAD_Dimension? MinimumBendRadius { get; set; }

        public CAD_Dimension? NominalLength { get; set; }

        public CAD_Dimension? JacketThickness { get; set; }

        public CAD_Dimension? ShieldThickness { get; set; }

        public CAD_Dimension? ArmorThickness { get; set; }

        public double? MaxOperatingVoltage { get; set; }

        public double? MaxContinuousCurrent { get; set; }

        public double? TemperatureRatingLow { get; set; }

        public double? TemperatureRatingHigh { get; set; }

        public double? WeightPerLength { get; set; }

        public bool IsShielded { get; set; }

        public bool HasDrainWire { get; set; }

        public bool IsArmored { get; set; }

        public bool UsesHalogenFreeMaterials { get; set; }

        public bool IsTwistedPairBundle { get; set; }

        public bool IsPlenumRated { get; set; }

        public IList<Wire> Wires { get; } = new List<Wire>();

        public IList<string> ComplianceStandards { get; } = new List<string>();

        public IList<string> Certifications { get; } = new List<string>();

        public int WireCount => Wires.Count;

        public bool HasConductors => WireCount > 0;

        public double? OperatingTemperatureRange =>
            TemperatureRatingLow.HasValue && TemperatureRatingHigh.HasValue
                ? TemperatureRatingHigh - TemperatureRatingLow
                : null;

        public void AddWire(Wire wire)
        {
            if (wire == null)
            {
                throw new ArgumentNullException(nameof(wire));
            }

            if (!Wires.Contains(wire))
            {
                Wires.Add(wire);
            }
        }

        public bool RemoveWire(Wire wire)
        {
            return wire != null && Wires.Remove(wire);
        }

        public void ClearWires()
        {
            if (Wires.Count == 0)
            {
                return;
            }

            Wires.Clear();
        }

        public void RegisterStandard(string standard)
        {
            if (string.IsNullOrWhiteSpace(standard))
            {
                throw new ArgumentException("Standard cannot be null or whitespace.", nameof(standard));
            }

            if (!ComplianceStandards.Contains(standard))
            {
                ComplianceStandards.Add(standard);
            }
        }

        public void RegisterCertification(string certification)
        {
            if (string.IsNullOrWhiteSpace(certification))
            {
                throw new ArgumentException("Certification cannot be null or whitespace.", nameof(certification));
            }

            if (!Certifications.Contains(certification))
            {
                Certifications.Add(certification);
            }
        }

        public double? ComputeApproximateInnerDiameter()
        {
            if (OverallDiameter == null || JacketThickness == null)
            {
                return null;
            }

            var od = RequireDimensionValue(OverallDiameter, nameof(OverallDiameter));
            var jacket = RequireDimensionValue(JacketThickness, nameof(JacketThickness));
            var inner = od - 2 * jacket;

            return inner > 0 ? inner : null;
        }

        public double? ComputeAvailableCrossSectionArea()
        {
            var innerDiameter = ComputeApproximateInnerDiameter();
            if (innerDiameter == null)
            {
                return null;
            }

            var radius = innerDiameter.Value / 2.0;
            return Math.PI * radius * radius;
        }

        public double? EstimateFillFactor(double aggregateConductorArea)
        {
            if (aggregateConductorArea <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(aggregateConductorArea), "Aggregate area must be positive.");
            }

            var availableArea = ComputeAvailableCrossSectionArea();
            if (availableArea == null || availableArea <= 0)
            {
                return null;
            }

            return Math.Min(1.0, aggregateConductorArea / availableArea.Value);
        }

        public bool MeetsVoltageRequirement(double requiredVoltage)
        {
            if (requiredVoltage <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(requiredVoltage), "Required voltage must be positive.");
            }

            return MaxOperatingVoltage.HasValue && MaxOperatingVoltage.Value >= requiredVoltage;
        }

        public bool MeetsCurrentRequirement(double requiredCurrent)
        {
            if (requiredCurrent <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(requiredCurrent), "Required current must be positive.");
            }

            return MaxContinuousCurrent.HasValue && MaxContinuousCurrent.Value >= requiredCurrent;
        }

        public bool MeetsBendRadiusRequirement(CAD_Dimension? appliedRadius)
        {
            if (MinimumBendRadius == null || appliedRadius == null)
            {
                return true;
            }

            var minRadius = RequireDimensionValue(MinimumBendRadius, nameof(MinimumBendRadius));
            var applied = RequireDimensionValue(appliedRadius, nameof(appliedRadius));

            return applied >= minRadius;
        }

        public double? EstimateMass(double lengthOverride = 0)
        {
            var length = lengthOverride > 0
                ? lengthOverride
                : NominalLength?.DimensionNominalValue;

            if (!length.HasValue || length.Value <= 0 || !WeightPerLength.HasValue)
            {
                return null;
            }

            return WeightPerLength.Value * length.Value;
        }

        public Cable CloneMetadata()
        {
            var clone = new Cable
            {
                PartNumber = PartNumber,
                Revision = Revision,
                Description = Description,
                Usage = Usage,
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
                IsPlenumRated = IsPlenumRated
            };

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

            return clone;
        }

        private static double RequireDimensionValue(CAD_Dimension? dimension, string propertyName)
        {
            if (dimension == null)
            {
                throw new InvalidOperationException($"{propertyName} must be set before performing this calculation.");
            }

            return dimension.DimensionNominalValue;
        }
    }
}
