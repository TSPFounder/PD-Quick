using System;
using System.Collections.Generic;
using CAD;
using SE_Library;

namespace Structures
{
    public class Empennage : StructuralElement
    {
        public enum EmpennageType
        {
            Horizontal,
            Vertical,
            VTail,
            T_Tail,
            BoomMounted,
            Custom
        }

        public Empennage()
        {
        }

        public Empennage(EmpennageType type, CAD_Dimension span, CAD_Dimension rootChord, CAD_Dimension tipChord)
        {
            Type = type;
            Span = span ?? throw new ArgumentNullException(nameof(span));
            RootChord = rootChord ?? throw new ArgumentNullException(nameof(rootChord));
            TipChord = tipChord ?? throw new ArgumentNullException(nameof(tipChord));
        }

        public EmpennageType Type { get; set; } = EmpennageType.Horizontal;

        public CAD_Dimension? Span { get; set; }

        public CAD_Dimension? RootChord { get; set; }

        public CAD_Dimension? TipChord { get; set; }

        public CAD_Dimension? MeanAerodynamicChordOverride { get; set; }

        public CAD_Dimension? SweepAngle { get; set; }

        public CAD_Dimension? DihedralAngle { get; set; }

        public CAD_Dimension? IncidenceAngle { get; set; }

        public CAD_Dimension? TailArm { get; set; }

        public CAD_Dimension? AverageThickness { get; set; }

        public CAD_Dimension? MountingHeight { get; set; }

        public CAD_Dimension? AttachmentSpacing { get; set; }

        public bool ContainsControlSurface { get; set; }

        public bool HousesSystems { get; set; }

        public bool UsesAllMovingSurface { get; set; }

        public bool HasAntiIceProtection { get; set; }

        public bool ProvidesYawControl { get; set; }

        public bool ProvidesPitchControl { get; set; }

        public IList<Spar> Spars { get; } = new List<Spar>();

        public IList<Rib> Ribs { get; } = new List<Rib>();

        public IList<Stringer> Stringers { get; } = new List<Stringer>();

        public IList<Longeron> Longerons { get; } = new List<Longeron>();

        public IList<Skin> Skins { get; } = new List<Skin>();

        public IList<Frame> AttachmentFrames { get; } = new List<Frame>();

        public IList<Bulkhead> AttachmentBulkheads { get; } = new List<Bulkhead>();

        public IList<Panel> ControlPanels { get; } = new List<Panel>();

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public double ComputePlanformArea()
        {
            var span = RequireDimensionValue(Span, nameof(Span));
            var root = RequireDimensionValue(RootChord, nameof(RootChord));
            var tip = RequireDimensionValue(TipChord, nameof(TipChord));

            return 0.5 * (root + tip) * span;
        }

        public double ComputeAspectRatio()
        {
            var area = ComputePlanformArea();
            var span = RequireDimensionValue(Span, nameof(Span));

            if (area <= 0)
            {
                throw new InvalidOperationException("Planform area must be positive.");
            }

            return span * span / area;
        }

        public double ComputeMeanAerodynamicChord()
        {
            if (MeanAerodynamicChordOverride != null)
            {
                return RequireDimensionValue(MeanAerodynamicChordOverride, nameof(MeanAerodynamicChordOverride));
            }

            var root = RequireDimensionValue(RootChord, nameof(RootChord));
            var tip = RequireDimensionValue(TipChord, nameof(TipChord));

            return (2.0 / 3.0) * ((root * root + root * tip + tip * tip) / (root + tip));
        }

        public double EstimateVolume()
        {
            var area = ComputePlanformArea();
            var thickness = GetOptionalValue(AverageThickness);

            if (thickness <= 0)
            {
                var chord = ComputeMeanAerodynamicChord();
                throw new InvalidOperationException("AverageThickness must be provided before estimating volume.");
            }

            return area * thickness;
        }

        public double EstimateMass(double materialDensity)
        {
            if (materialDensity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(materialDensity), "Material density must be positive.");
            }

            var volume = EstimateVolume();
            return volume * materialDensity;
        }

        public double EstimateTailVolumeCoefficient(double wingArea, double meanAerodynamicChord)
        {
            if (wingArea <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(wingArea), "Wing area must be positive.");
            }

            if (meanAerodynamicChord <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(meanAerodynamicChord), "Mean aerodynamic chord must be positive.");
            }

            var area = ComputePlanformArea();
            var tailArm = RequireDimensionValue(TailArm, nameof(TailArm));

            return area * tailArm / (wingArea * meanAerodynamicChord);
        }

        public void AttachSpar(Spar spar) => AttachUnique(Spars, spar);

        public void AttachRib(Rib rib) => AttachUnique(Ribs, rib);

        public void AttachStringer(Stringer stringer) => AttachUnique(Stringers, stringer);

        public void AttachLongeron(Longeron longeron) => AttachUnique(Longerons, longeron);

        public void AttachSkin(Skin skin) => AttachUnique(Skins, skin);

        public void AttachFrame(Frame frame) => AttachUnique(AttachmentFrames, frame);

        public void AttachBulkhead(Bulkhead bulkhead) => AttachUnique(AttachmentBulkheads, bulkhead);

        public void RegisterControlPanel(Panel panel) => AttachUnique(ControlPanels, panel);

        public void RegisterFastener(Fastener fastener)
        {
            if (fastener == null)
            {
                throw new ArgumentNullException(nameof(fastener));
            }

            Fasteners.Add(fastener);
        }

        public bool UnregisterFastener(Fastener fastener)
        {
            return fastener != null && Fasteners.Remove(fastener);
        }

        public void ClearConnections()
        {
            Spars.Clear();
            Ribs.Clear();
            Stringers.Clear();
            Longerons.Clear();
            Skins.Clear();
            AttachmentFrames.Clear();
            AttachmentBulkheads.Clear();
            ControlPanels.Clear();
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

        private static double GetOptionalValue(CAD_Dimension? dimension)
        {
            return dimension?.DimensionNominalValue ?? 0d;
        }
    }
}