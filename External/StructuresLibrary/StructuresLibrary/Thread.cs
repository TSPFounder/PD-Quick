using System;
using System.Reflection;

namespace CAD
{
    public class Thread : CAD_Feature
    {
        public enum ThreadStandardEnum
        {
            UN = 0,
            UNR,
            M,
            MR,
            Other
        }

        public Thread()
        {
        }

        public Thread(ThreadStandardEnum standard, bool isInternal)
        {
            ThreadStandard = standard;
            IsInternal = isInternal;
            IsMetric = standard is ThreadStandardEnum.M or ThreadStandardEnum.MR;
        }

        public string? Designation { get; set; }

        public string? ThreadClass { get; set; }

        public string? MaterialSpecification { get; set; }

        public string? SurfaceFinish { get; set; }

        public bool IsInternal { get; set; }

        public bool IsFine { get; set; }

        public bool IsMultithreaded { get; set; }

        public bool IsReverseThreaded { get; set; }

        public bool IsMetric { get; set; }

        public bool IsSquare { get; set; }

        public int Starts { get; set; } = 1;

        public ThreadStandardEnum ThreadStandard { get; set; } = ThreadStandardEnum.UN;

        public CAD_Parameter? MajorDiameter { get; set; }

        public CAD_Parameter? PitchDiameter { get; set; }

        public CAD_Parameter? MinorDiameter { get; set; }

        public CAD_Parameter? Pitch { get; set; }

        public CAD_Dimension? EngagementLength { get; set; }

        public CAD_Dimension? CrestTruncation { get; set; }

        public CAD_Dimension? RootRadius { get; set; }

        public CAD_Feature? Chamfer { get; set; }

        public CAD_Feature? Relief { get; set; }

        public double? CoatingThickness { get; set; }

        public double ComputeLead()
        {
            if (Starts <= 0)
            {
                throw new InvalidOperationException("Starts must be positive before computing lead.");
            }

            var pitchValue = RequireParameterValue(Pitch, nameof(Pitch));
            return pitchValue * Starts;
        }

        public double ComputeLeadAngle()
        {
            var lead = ComputeLead();
            var pitchDiameterValue = RequireParameterValue(PitchDiameter ?? MajorDiameter ?? MinorDiameter, nameof(PitchDiameter));
            return Math.Atan(lead / (Math.PI * pitchDiameterValue)) * 180.0 / Math.PI;
        }

        public double EstimatePitchDiameter()
        {
            if (PitchDiameter != null)
            {
                return RequireParameterValue(PitchDiameter, nameof(PitchDiameter));
            }

            var major = RequireParameterValue(MajorDiameter, nameof(MajorDiameter));
            var minor = RequireParameterValue(MinorDiameter, nameof(MinorDiameter));
            return (major + minor) / 2.0;
        }

        public double EstimateTensileStressArea()
        {
            var major = RequireParameterValue(MajorDiameter, nameof(MajorDiameter));
            var pitchValue = RequireParameterValue(Pitch, nameof(Pitch));

            var equivalentDiameter = major - 0.938194 * pitchValue;
            return Math.PI * Math.Pow(equivalentDiameter, 2) / 4.0;
        }

        public double EstimateShearArea()
        {
            var minor = RequireParameterValue(MinorDiameter ?? MajorDiameter, nameof(MinorDiameter));
            var engagement = RequireDimensionValue(EngagementLength, nameof(EngagementLength));
            return Math.PI * minor * engagement;
        }

        public double EstimateTorqueCoefficient(double frictionCoefficient)
        {
            if (frictionCoefficient <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(frictionCoefficient), "Friction coefficient must be positive.");
            }

            var leadAngleRadians = ComputeLeadAngle() * Math.PI / 180.0;
            return Math.Tan(leadAngleRadians) + frictionCoefficient / Math.Cos(leadAngleRadians);
        }

        public bool IsCompatibleWith(Thread? other, double diameterTolerance = 0.0005, bool requireSameStandard = true)
        {
            if (other == null)
            {
                return false;
            }

            if (requireSameStandard && ThreadStandard != other.ThreadStandard)
            {
                return false;
            }

            var pitchValue = RequireParameterValue(Pitch, nameof(Pitch));
            var otherPitch = RequireParameterValue(other.Pitch, $"{nameof(Thread)}.{nameof(Pitch)}");

            if (Math.Abs(pitchValue - otherPitch) > diameterTolerance)
            {
                return false;
            }

            var diameter = RequireParameterValue(MajorDiameter ?? PitchDiameter ?? MinorDiameter, nameof(MajorDiameter));
            var otherDiameter = RequireParameterValue(other.MajorDiameter ?? other.PitchDiameter ?? other.MinorDiameter, nameof(other.MajorDiameter));

            if (Math.Abs(diameter - otherDiameter) > diameterTolerance)
            {
                return false;
            }

            return IsInternal != other.IsInternal && IsReverseThreaded == other.IsReverseThreaded;
        }

        public double ConvertPitchToThreadsPerUnit(double unitLength = 1.0)
        {
            if (unitLength <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(unitLength), "Unit length must be positive.");
            }

            var pitchValue = RequireParameterValue(Pitch, nameof(Pitch));
            if (pitchValue <= 0)
            {
                throw new InvalidOperationException("Pitch must be positive before converting to threads per unit.");
            }

            return unitLength / pitchValue;
        }

        public Thread CloneMetadata()
        {
            return new Thread(ThreadStandard, IsInternal)
            {
                Designation = Designation,
                ThreadClass = ThreadClass,
                MaterialSpecification = MaterialSpecification,
                SurfaceFinish = SurfaceFinish,
                IsFine = IsFine,
                IsMultithreaded = IsMultithreaded,
                IsReverseThreaded = IsReverseThreaded,
                IsMetric = IsMetric,
                IsSquare = IsSquare,
                Starts = Starts,
                MajorDiameter = MajorDiameter,
                PitchDiameter = PitchDiameter,
                MinorDiameter = MinorDiameter,
                Pitch = Pitch,
                EngagementLength = EngagementLength,
                CrestTruncation = CrestTruncation,
                RootRadius = RootRadius,
                Chamfer = Chamfer,
                Relief = Relief,
                CoatingThickness = CoatingThickness
            };
        }

        private static double RequireDimensionValue(CAD_Dimension? dimension, string propertyName)
        {
            if (dimension == null)
            {
                throw new InvalidOperationException($"{propertyName} must be set before performing this calculation.");
            }

            return dimension.DimensionNominalValue;
        }

        private static double RequireParameterValue(CAD_Parameter? parameter, string propertyName)
        {
            if (parameter == null)
            {
                throw new InvalidOperationException($"{propertyName} must be set before performing this calculation.");
            }

            if (TryGetNumericProperty(parameter, "ParameterValue", out var value) ||
                TryGetNumericProperty(parameter, "Value", out value) ||
                TryGetNumericProperty(parameter, "NominalValue", out value) ||
                TryGetNumericProperty(parameter, "DimensionNominalValue", out value))
            {
                return value;
            }

            throw new InvalidOperationException($"CAD_Parameter for {propertyName} must expose a numeric property named ParameterValue, Value, NominalValue, or DimensionNominalValue.");
        }

        private static bool TryGetNumericProperty(object instance, string propertyName, out double value)
        {
            var property = instance.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
            if (property?.GetValue(instance) is object raw)
            {
                if (raw is double numeric)
                {
                    value = numeric;
                    return true;
                }

                if (double.TryParse(Convert.ToString(raw), out numeric))
                {
                    value = numeric;
                    return true;
                }
            }

            value = 0;
            return false;
        }
    }
}
