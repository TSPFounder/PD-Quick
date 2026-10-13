using System;
using System.Collections.Generic;
using CAD;
using Structures;

namespace Simulation
{
    public class StairCase
    {
        public enum StairCaseTypeEnum
        {
            Straight,
            Curved,
            Spiral,
            UShaped,
            LShaped,
            Split,
            Bifurcated,
            Floating,
            Circular,
            Switchback,
            QuarterTurn,
            Other
        }

        public StairCase()
        {
        }

        public StairCaseTypeEnum StairCaseType { get; set; } = StairCaseTypeEnum.Straight;

        public bool IsEscalator { get; set; }

        public bool IncludesCentralLanding { get; set; }

        public bool IncludesAccessibilityLift { get; set; }

        public CAD_Dimension? TotalRise { get; set; }

        public CAD_Dimension? TotalRun { get; set; }

        public CAD_Dimension? Width { get; set; }

        public CAD_Dimension? LandingLength { get; set; }

        public CAD_Dimension? GuardHeight { get; set; }        

        public IList<Stair> StairSegments { get; } = new List<Stair>();        

        public IList<Panel> Guards { get; } = new List<Panel>();

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public double ComputeOverallSlope()
        {
            var rise = RequireDimensionValue(TotalRise, nameof(TotalRise));
            var run = RequireDimensionValue(TotalRun, nameof(TotalRun));
            return Math.Atan(rise / run) * 180 / Math.PI;
        }

        public double EstimateTravelDistance()
        {
            var run = RequireDimensionValue(TotalRun, nameof(TotalRun));
            var rise = RequireDimensionValue(TotalRise, nameof(TotalRise));
            return Math.Sqrt(run * run + rise * rise);
        }

        public void AddStairSegment(Stair stair) => AttachUnique(StairSegments, stair);        

        public void RegisterGuard(Panel guard) => AttachUnique(Guards, guard);

        public void RegisterFastener(Fastener fastener) => AttachUnique(Fasteners, fastener);

        public void ClearSegments()
        {
            StairSegments.Clear();            
            Guards.Clear();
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