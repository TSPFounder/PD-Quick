using System;
using System.Collections.Generic;
using CAD;
using SE_Library;

namespace Structures
{
    public class Skin : StructuralElement
    {
        public enum SkinLocation
        {
            Upper,
            Lower,
            Fuselage,
            Wing,
            Tail,
            Custom
        }

        public Skin()
        {
        }

        public Skin(SkinLocation location, CAD_Dimension thickness, CAD_Dimension length, CAD_Dimension width)
        {
            Location = location;
            Thickness = thickness ?? throw new ArgumentNullException(nameof(thickness));
            PanelLength = length ?? throw new ArgumentNullException(nameof(length));
            PanelWidth = width ?? throw new ArgumentNullException(nameof(width));
        }

        public SkinLocation Location { get; set; } = SkinLocation.Fuselage;

        public CAD_Station? StationStart { get; set; }

        public CAD_Station? StationEnd { get; set; }

        public CAD_Dimension? PanelLength { get; set; }

        public CAD_Dimension? PanelWidth { get; set; }

        public CAD_Dimension? Thickness { get; set; }

        public CAD_Dimension? CurvatureRadius { get; set; }

        public CAD_Dimension? StiffenerPitch { get; set; }

        public CAD_Dimension? FastenerPitch { get; set; }

        public CAD_Dimension? EdgeDistance { get; set; }

        public CAD_Dimension? SealantThickness { get; set; }

        public bool IsIntegralWithStringers { get; set; }

        public bool HasThermalProtection { get; set; }

        public bool IsPressurizedPanel { get; set; }

        public bool IsFuelWetArea { get; set; }

        public IList<Stringer> StringerAttachments { get; } = new List<Stringer>();

        public IList<Rib> RibAttachments { get; } = new List<Rib>();

        public IList<Spar> SparAttachments { get; } = new List<Spar>();

        public IList<Frame> FrameAttachments { get; } = new List<Frame>();

        public IList<Longeron> LongeronAttachments { get; } = new List<Longeron>();

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public double ComputePlanformArea()
        {
            var length = RequireDimensionValue(PanelLength, nameof(PanelLength));
            var width = RequireDimensionValue(PanelWidth, nameof(PanelWidth));

            return length * width;
        }

        public double ComputeSurfaceArea()
        {
            var planform = ComputePlanformArea();

            var radius = GetOptionalValue(CurvatureRadius);
            if (radius <= 0)
            {
                return planform;
            }

            var length = RequireDimensionValue(PanelLength, nameof(PanelLength));
            return 2 * Math.PI * radius * (length / (2 * Math.PI * radius)) * planform / (RequireDimensionValue(PanelWidth, nameof(PanelWidth)));
        }

        public double ComputeVolume()
        {
            var area = ComputePlanformArea();
            var thickness = RequireDimensionValue(Thickness, nameof(Thickness));

            return area * thickness;
        }

        public double EstimateMass(double materialDensity)
        {
            if (materialDensity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(materialDensity), "Material density must be positive.");
            }

            return ComputeVolume() * materialDensity;
        }

        public double EstimateBucklingLoad(double modulusOfElasticity)
        {
            if (modulusOfElasticity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(modulusOfElasticity), "Modulus must be positive.");
            }

            var thickness = RequireDimensionValue(Thickness, nameof(Thickness));
            var b = RequireDimensionValue(PanelWidth, nameof(PanelWidth));
            var k = 4.0;
            var poisson = 0.33;

            return (k * Math.PI * Math.PI * modulusOfElasticity / (12 * (1 - Math.Pow(poisson, 2)))) * Math.Pow(thickness, 3) / b;
        }

        public int EstimateFastenerCount(double allowableFastenerLoad, double designLoad)
        {
            if (allowableFastenerLoad <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(allowableFastenerLoad), "Allowable load must be positive.");
            }

            if (designLoad <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(designLoad), "Design load must be positive.");
            }

            return (int)Math.Ceiling(designLoad / allowableFastenerLoad);
        }

        public void AttachStringer(Stringer stringer) => AttachUnique(StringerAttachments, stringer);

        public void AttachRib(Rib rib) => AttachUnique(RibAttachments, rib);

        public void AttachSpar(Spar spar) => AttachUnique(SparAttachments, spar);

        public void AttachFrame(Frame frame) => AttachUnique(FrameAttachments, frame);

        public void AttachLongeron(Longeron longeron) => AttachUnique(LongeronAttachments, longeron);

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
            StringerAttachments.Clear();
            RibAttachments.Clear();
            SparAttachments.Clear();
            FrameAttachments.Clear();
            LongeronAttachments.Clear();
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