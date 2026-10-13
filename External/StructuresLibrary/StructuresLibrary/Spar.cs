using System;
using System.Collections.Generic;
using CAD;
using SE_Library;

namespace Structures
{
    public class Spar : StructuralElement
    {
        public enum SparType
        {
            Front,
            Rear,
            Center,
            False,
            TorqueBox,
            Auxiliary
        }

        public Spar()
        {
        }

        public Spar(SparType type, CAD_Dimension span, CAD_Dimension webThickness)
        {
            Type = type;
            Span = span ?? throw new ArgumentNullException(nameof(span));
            WebThickness = webThickness ?? throw new ArgumentNullException(nameof(webThickness));
        }

        public SparType Type { get; set; } = SparType.Front;

        public CAD_Dimension? Span { get; set; }

        public CAD_Dimension? ChordStation { get; set; }

        public CAD_Dimension? WebThickness { get; set; }

        public CAD_Dimension? CapThickness { get; set; }

        public CAD_Dimension? CapWidth { get; set; }

        public CAD_Dimension? BoxHeight { get; set; }

        public CAD_Dimension? BoxWidth { get; set; }

        public CAD_Dimension? RibPitch { get; set; }

        public CAD_Dimension? StringerPitch { get; set; }

        public CAD_Dimension? FastenerPitch { get; set; }

        public bool HasIntegralFuelCell { get; set; }

        public bool IncludesCarryThrough { get; set; }

        public bool UsesBuiltUpCaps { get; set; }

        public IList<Rib> RibAttachments { get; } = new List<Rib>();

        public IList<Stringer> StringerAttachments { get; } = new List<Stringer>();

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public double ComputeCapArea()
        {
            var width = RequireDimensionValue(CapWidth, nameof(CapWidth));
            var thickness = RequireDimensionValue(CapThickness, nameof(CapThickness));
            return 2 * width * thickness;
        }

        public double ComputeWebArea()
        {
            var thickness = RequireDimensionValue(WebThickness, nameof(WebThickness));
            var height = RequireDimensionValue(BoxHeight, nameof(BoxHeight));
            return 2 * thickness * height;
        }

        public double ComputeSectionArea()
        {
            var capArea = CapWidth == null || CapThickness == null ? 0 : ComputeCapArea();
            var webArea = BoxHeight == null ? 0 : ComputeWebArea();
            return capArea + webArea;
        }

        public double ComputeMomentOfInertiaAboutNeutralAxis()
        {
            var height = RequireDimensionValue(BoxHeight, nameof(BoxHeight));
            var width = RequireDimensionValue(BoxWidth, nameof(BoxWidth));
            var thickness = RequireDimensionValue(WebThickness, nameof(WebThickness));
            var capThickness = RequireDimensionValue(CapThickness, nameof(CapThickness));

            var outer = width * Math.Pow(height, 3) / 12.0;
            var innerHeight = height - 2 * capThickness;
            var innerWidth = width - 2 * thickness;
            var inner = innerWidth <= 0 || innerHeight <= 0
                ? 0
                : innerWidth * Math.Pow(innerHeight, 3) / 12.0;

            return outer - inner;
        }

        public double EstimateBendingStress(double bendingMoment)
        {
            var inertia = ComputeMomentOfInertiaAboutNeutralAxis();
            var c = RequireDimensionValue(BoxHeight, nameof(BoxHeight)) / 2.0;
            return bendingMoment * c / inertia;
        }

        public double EstimateShearFlow(double shearForce)
        {
            var thickness = RequireDimensionValue(WebThickness, nameof(WebThickness));
            var height = RequireDimensionValue(BoxHeight, nameof(BoxHeight));
            return shearForce / (2 * thickness * height);
        }

        public double ComputeVolume()
        {
            var span = RequireDimensionValue(Span, nameof(Span));
            var area = ComputeSectionArea();

            if (area <= 0)
            {
                throw new InvalidOperationException("Section area must be positive before computing volume.");
            }

            return area * span;
        }

        public double EstimateMass(double materialDensity)
        {
            if (materialDensity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(materialDensity), "Density must be positive.");
            }

            var volume = ComputeVolume();
            return volume * materialDensity;
        }

        public void AttachRib(Rib rib)
        {
            if (rib == null)
            {
                throw new ArgumentNullException(nameof(rib));
            }

            if (!RibAttachments.Contains(rib))
            {
                RibAttachments.Add(rib);
            }
        }

        public bool DetachRib(Rib rib)
        {
            if (rib == null)
            {
                return false;
            }

            return RibAttachments.Remove(rib);
        }

        public void AttachStringer(Stringer stringer)
        {
            if (stringer == null)
            {
                throw new ArgumentNullException(nameof(stringer));
            }

            if (!StringerAttachments.Contains(stringer))
            {
                StringerAttachments.Add(stringer);
            }
        }

        public bool DetachStringer(Stringer stringer)
        {
            if (stringer == null)
            {
                return false;
            }

            return StringerAttachments.Remove(stringer);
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
            if (fastener == null)
            {
                return false;
            }

            return Fasteners.Remove(fastener);
        }

        public void ClearFasteners()
        {
            if (Fasteners.Count == 0)
            {
                return;
            }

            Fasteners.Clear();
        }

        private static double RequireDimensionValue(CAD_Dimension? dimension, string propertyName)
        {
            if (dimension == null)
            {
                throw new InvalidOperationException($"{propertyName} must be set before performing this operation.");
            }

            return dimension.DimensionNominalValue;
        }
    }
}