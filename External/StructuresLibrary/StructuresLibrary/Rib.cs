using System;
using System.Collections.Generic;
using CAD;
using SE_Library;

namespace Structures
{
    public class Rib : StructuralElement
    {
        public enum RibRole
        {
            Nose,
            Intermediate,
            Main,
            Aft,
            Tip,
            Bulkhead
        }

        public Rib()
        {
        }

        public Rib(CAD_Dimension thickness, CAD_Sketch sketch, IEnumerable<CAD_Hole>? holes = null)
        {
            Thickness = thickness ?? throw new ArgumentNullException(nameof(thickness));
            MySketch = sketch ?? throw new ArgumentNullException(nameof(sketch));

            if (holes == null)
            {
                return;
            }

            foreach (var hole in holes)
            {
                AddHole(hole);
            }
        }

        public RibRole Role { get; set; } = RibRole.Intermediate;

        public CAD_Dimension? ChordStation { get; set; }

        public CAD_Dimension? ChordLength { get; set; }

        public CAD_Dimension? WebHeight { get; set; }

        public CAD_Dimension? RibPitch { get; set; }

        public CAD_Dimension? NoseRadius { get; set; }

        public CAD_Dimension? CapStripWidth { get; set; }

        public CAD_Dimension? CapStripThickness { get; set; }

        public CAD_Dimension? CapStripSpan { get; set; }

        public CAD_Dimension? StringerPitch { get; set; }

        public CAD_Dimension? SparSpacing { get; set; }

        public CAD_Dimension? LeadingEdgeOffset { get; set; }

        public CAD_Dimension? TrailingEdgeOffset { get; set; }

        public CAD_Dimension? SkinThickness { get; set; }

        public bool HasIntegralShearTie { get; set; }

        public bool HasFuelSealing { get; set; }

        public bool HasSystemsRouting { get; set; }

        public bool IncludesHingeFittings { get; set; }

        public bool SupportsControlSurface { get; set; }

        public bool HasLighteningHoles => MyHoles.Count > 0 || Holes.Count > 0;

        public IList<Stringer> StringerAttachments { get; } = new List<Stringer>();

        public IList<Spar> SparAttachments { get; } = new List<Spar>();

        public IList<Longeron> LongeronAttachments { get; } = new List<Longeron>();

        public IList<Panel> SkinPanels { get; } = new List<Panel>();

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public CAD_Dimension Thickness { get; set; }

        public CAD_Sketch MySketch { get; set; }

        public CAD_Hole CurrentHole { get; private set; }

        public List<CAD_Hole> MyHoles { get; } = new();

        public void AttachStringer(Stringer stringer)
        {
            AttachUnique(StringerAttachments, stringer);
        }

        public bool DetachStringer(Stringer stringer)
        {
            return stringer != null && StringerAttachments.Remove(stringer);
        }

        public void AttachSpar(Spar spar)
        {
            AttachUnique(SparAttachments, spar);
        }

        public bool DetachSpar(Spar spar)
        {
            return spar != null && SparAttachments.Remove(spar);
        }

        public void AttachLongeron(Longeron longeron)
        {
            AttachUnique(LongeronAttachments, longeron);
        }

        public bool DetachLongeron(Longeron longeron)
        {
            return longeron != null && LongeronAttachments.Remove(longeron);
        }

        public void RegisterSkinPanel(Panel panel)
        {
            AttachUnique(SkinPanels, panel);
        }

        public bool UnregisterSkinPanel(Panel panel)
        {
            return panel != null && SkinPanels.Remove(panel);
        }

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

        public void ClearFasteners()
        {
            if (Fasteners.Count == 0)
            {
                return;
            }

            Fasteners.Clear();
        }

        public void ClearConnections()
        {
            StringerAttachments.Clear();
            SparAttachments.Clear();
            LongeronAttachments.Clear();
            SkinPanels.Clear();
            Fasteners.Clear();
        }

        public double ComputeWebSurfaceArea()
        {
            var chord = RequireDimensionValue(ChordLength, nameof(ChordLength));
            var height = RequireDimensionValue(WebHeight, nameof(WebHeight));

            return chord * height;
        }

        public double ComputeWebVolume()
        {
            var area = ComputeWebSurfaceArea();
            var thickness = RequireDimensionValue(Thickness, nameof(Thickness));

            return area * thickness;
        }

        public double ComputeCapStripVolume()
        {
            var width = GetOptionalValue(CapStripWidth);
            var thickness = GetOptionalValue(CapStripThickness);
            var spanDimension = CapStripSpan ?? ChordLength;
            var span = GetOptionalValue(spanDimension);

            if (width <= 0 || thickness <= 0 || span <= 0)
            {
                return 0;
            }

            return 2 * width * thickness * span;
        }

        public double EstimateMass(double materialDensity)
        {
            if (materialDensity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(materialDensity), "Density must be positive.");
            }

            var totalVolume = ComputeWebVolume() + ComputeCapStripVolume();
            return totalVolume * materialDensity;
        }

        public double EstimateShearFlow(double appliedShear)
        {
            var thickness = RequireDimensionValue(Thickness, nameof(Thickness));
            var height = RequireDimensionValue(WebHeight, nameof(WebHeight));

            return appliedShear / (thickness * height);
        }

        public double ComputeWebMomentOfInertia()
        {
            var thickness = RequireDimensionValue(Thickness, nameof(Thickness));
            var height = RequireDimensionValue(WebHeight, nameof(WebHeight));

            return thickness * Math.Pow(height, 3) / 12.0;
        }

        public double EstimatePanelBucklingLoad(double modulusOfElasticity)
        {
            if (modulusOfElasticity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(modulusOfElasticity), "Modulus must be positive.");
            }

            var effectiveLengthDimension = RibPitch ?? StringerPitch ?? ChordLength;

            if (effectiveLengthDimension == null)
            {
                throw new InvalidOperationException("Set RibPitch, StringerPitch, or ChordLength before estimating panel buckling load.");
            }

            var effectiveLengthName = ReferenceEquals(effectiveLengthDimension, RibPitch)
                ? nameof(RibPitch)
                : ReferenceEquals(effectiveLengthDimension, StringerPitch)
                    ? nameof(StringerPitch)
                    : nameof(ChordLength);

            var effectiveLength = RequireDimensionValue(effectiveLengthDimension, effectiveLengthName);
            var inertia = ComputeWebMomentOfInertia();

            return Math.PI * Math.PI * modulusOfElasticity * inertia / Math.Pow(effectiveLength, 2);
        }

        public double EstimateLoadPerSpar(double appliedShear)
        {
            if (SparAttachments.Count == 0)
            {
                throw new InvalidOperationException("Attach at least one spar before estimating load transfer.");
            }

            return appliedShear / SparAttachments.Count;
        }

        public double EstimateStringerReaction(double axialLoad)
        {
            if (StringerAttachments.Count == 0)
            {
                throw new InvalidOperationException("Attach at least one stringer before estimating reactions.");
            }

            return axialLoad / StringerAttachments.Count;
        }

        public int EstimateFastenerCount(double perimeter, double fastenerPitch)
        {
            if (perimeter <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(perimeter), "Perimeter must be positive.");
            }

            if (fastenerPitch <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(fastenerPitch), "Fastener pitch must be positive.");
            }

            return (int)Math.Ceiling(perimeter / fastenerPitch);
        }

        public void AddHole(CAD_Hole hole)
        {
            if (hole == null)
            {
                throw new ArgumentNullException(nameof(hole));
            }

            MyHoles.Add(hole);
            CurrentHole = hole;
        }

        public bool RemoveHole(CAD_Hole hole)
        {
            if (hole == null)
            {
                return false;
            }

            var removed = MyHoles.Remove(hole);

            if (removed && ReferenceEquals(CurrentHole, hole))
            {
                CurrentHole = MyHoles.Count > 0 ? MyHoles[^1] : null;
            }

            return removed;
        }

        public void ClearHoles()
        {
            if (MyHoles.Count == 0)
            {
                return;
            }

            MyHoles.Clear();
            CurrentHole = null;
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
