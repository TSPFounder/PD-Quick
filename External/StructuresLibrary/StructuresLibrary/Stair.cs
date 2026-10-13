using System;
using System.Collections.Generic;
using CAD;
using Structures;

namespace Simulation
{
    public class Stair
    {
        public enum StairMaterial
        {
            Concrete,
            Steel,
            Wood,
            Composite,
            Other
        }

        public Stair()
        {
        }

        public Stair(CAD_Dimension totalRise, CAD_Dimension totalRun, CAD_Dimension width)
        {
            TotalRise = totalRise ?? throw new ArgumentNullException(nameof(totalRise));
            TotalRun = totalRun ?? throw new ArgumentNullException(nameof(totalRun));
            Width = width ?? throw new ArgumentNullException(nameof(width));
        }

        public StairMaterial Material { get; set; } = StairMaterial.Wood;

        public CAD_Dimension? TotalRise { get; set; }

        public CAD_Dimension? TotalRun { get; set; }

        public CAD_Dimension? Width { get; set; }

        public CAD_Dimension? Thickness { get; set; }

        public CAD_Dimension? TreadDepth { get; set; }

        public CAD_Dimension? RiserHeight { get; set; }

        public CAD_Dimension? LandingLength { get; set; }

        public CAD_Dimension? StringerThickness { get; set; }

        public int StepCount { get; set; } = 1;

        public bool HasHandrail { get; set; }

        public bool HasGuardrail { get; set; }

        public bool IsFireEscape { get; set; }

        public bool IsAccessibilityCompliant { get; set; }

        public IList<Beam> Stringers { get; } = new List<Beam>();

        public IList<StructuralSheet> Treads { get; } = new List<StructuralSheet>();

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public double ComputeSlopeDegrees()
        {
            var rise = RequireDimensionValue(TotalRise, nameof(TotalRise));
            var run = RequireDimensionValue(TotalRun, nameof(TotalRun));
            return Math.Atan(rise / run) * 180 / Math.PI;
        }

        public double ComputeRunLength()
        {
            return RequireDimensionValue(TotalRun, nameof(TotalRun));
        }

        public double EstimateStringerLength()
        {
            var rise = RequireDimensionValue(TotalRise, nameof(TotalRise));
            var run = RequireDimensionValue(TotalRun, nameof(TotalRun));
            return Math.Sqrt(rise * rise + run * run);
        }

        public double ResolveRiserHeight()
        {
            if (StepCount <= 0)
            {
                throw new InvalidOperationException("StepCount must be positive.");
            }

            var rise = RequireDimensionValue(TotalRise, nameof(TotalRise));
            return rise / StepCount;
        }

        public double ResolveTreadDepth()
        {
            if (StepCount <= 0)
            {
                throw new InvalidOperationException("StepCount must be positive.");
            }

            var run = RequireDimensionValue(TotalRun, nameof(TotalRun));
            return run / StepCount;
        }

        public void AttachStringer(Beam beam) => AttachUnique(Stringers, beam);

        public void RegisterTread(StructuralSheet tread) => AttachUnique(Treads, tread);

        public void RegisterFastener(Fastener fastener) => AttachUnique(Fasteners, fastener);

        public void ClearComponents()
        {
            Stringers.Clear();
            Treads.Clear();
            Fasteners.Clear();
        }

        private static void AttachUnique<T>(ICollection<T> collection, T item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            if (!collection.Contains(item))
            {
                collection.Add(item);
            }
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