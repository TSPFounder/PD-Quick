using System;
using System.Collections.Generic;
using CAD;
using SE_Library;

namespace Structures
{
    public class Longeron : StructuralElement
    {
        public enum LongeronLocation
        {
            Upper,
            Lower,
            Side,
            Corner,
            Custom
        }

        public Longeron()
        {
        }

        public Longeron(LongeronLocation location, CAD_Dimension length, CAD_Dimension webThickness)
        {
            Location = location;
            Length = length ?? throw new ArgumentNullException(nameof(length));
            WebThickness = webThickness ?? throw new ArgumentNullException(nameof(webThickness));
        }

        public LongeronLocation Location { get; set; } = LongeronLocation.Upper;

        public CAD_Dimension? Station { get; set; }

        public CAD_Dimension? OffsetFromDatum { get; set; }

        public CAD_Dimension? Length { get; set; }

        public CAD_Dimension? WebHeight { get; set; }

        public CAD_Dimension? WebThickness { get; set; }

        public CAD_Dimension? FlangeWidth { get; set; }

        public CAD_Dimension? FlangeThickness { get; set; }

        public CAD_Dimension? CapWidth { get; set; }

        public CAD_Dimension? CapThickness { get; set; }

        public CAD_Dimension? SkinGauge { get; set; }

        public bool IsIntegralWithSkin { get; set; }

        public bool HasBuiltUpCaps { get; set; }

        public bool UsesTieClips { get; set; }

        public IList<Rib> RibAttachments { get; } = new List<Rib>();

        public IList<Spar> SparAttachments { get; } = new List<Spar>();

        public IList<Stringer> StringerSplices { get; } = new List<Stringer>();

        public IList<Panel> SkinPanels { get; } = new List<Panel>();

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public double ComputeCrossSectionArea()
        {
            var area = 0d;

            var webHeight = GetDimension(WebHeight);
            var webThickness = GetDimension(WebThickness);
            if (webHeight > 0 && webThickness > 0)
            {
                area += webHeight * webThickness;
            }

            var flangeWidth = GetDimension(FlangeWidth);
            var flangeThickness = GetDimension(FlangeThickness);
            if (flangeWidth > 0 && flangeThickness > 0)
            {
                area += 2 * flangeWidth * flangeThickness;
            }

            var capWidth = GetDimension(CapWidth);
            var capThickness = GetDimension(CapThickness);
            if (capWidth > 0 && capThickness > 0)
            {
                area += 2 * capWidth * capThickness;
            }

            if (area <= 0)
            {
                throw new InvalidOperationException("Cross-section area cannot be computed without valid geometry.");
            }

            return area;
        }

        public double ComputeMomentOfInertiaAboutSkin()
        {
            var webHeight = RequireDimension(WebHeight, nameof(WebHeight));
            var webThickness = RequireDimension(WebThickness, nameof(WebThickness));
            var flangeWidth = GetDimension(FlangeWidth);
            var flangeThickness = GetDimension(FlangeThickness);

            var inertia = webThickness * Math.Pow(webHeight, 3) / 12.0;

            if (flangeWidth > 0 && flangeThickness > 0)
            {
                var flangeInertiaLocal = flangeWidth * Math.Pow(flangeThickness, 3) / 12.0;
                var distance = (webHeight / 2.0) + (flangeThickness / 2.0);
                var flangeArea = flangeWidth * flangeThickness;
                inertia += 2 * (flangeInertiaLocal + flangeArea * Math.Pow(distance, 2));
            }

            return inertia;
        }

        public double ComputeLinearMass(double materialDensity)
        {
            if (materialDensity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(materialDensity), "Material density must be positive.");
            }

            var area = ComputeCrossSectionArea();
            return area * materialDensity;
        }

        public double EstimateBucklingLoad(double modulusOfElasticity)
        {
            if (modulusOfElasticity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(modulusOfElasticity), "Modulus must be positive.");
            }

            var inertia = ComputeMomentOfInertiaAboutSkin();
            var length = RequireDimension(Length, nameof(Length));
            return Math.PI * Math.PI * modulusOfElasticity * inertia / Math.Pow(length, 2);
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

        public void AttachSpar(Spar spar)
        {
            if (spar == null)
            {
                throw new ArgumentNullException(nameof(spar));
            }

            if (!SparAttachments.Contains(spar))
            {
                SparAttachments.Add(spar);
            }
        }

        public void AddStringerSplice(Stringer stringer)
        {
            if (stringer == null)
            {
                throw new ArgumentNullException(nameof(stringer));
            }

            StringerSplices.Add(stringer);
        }

        public void RegisterSkinPanel(Panel panel)
        {
            if (panel == null)
            {
                throw new ArgumentNullException(nameof(panel));
            }

            SkinPanels.Add(panel);
        }

        public void RegisterFastener(Fastener fastener)
        {
            if (fastener == null)
            {
                throw new ArgumentNullException(nameof(fastener));
            }

            Fasteners.Add(fastener);
        }

        public void ClearConnections()
        {
            RibAttachments.Clear();
            SparAttachments.Clear();
            StringerSplices.Clear();
            SkinPanels.Clear();
            Fasteners.Clear();
        }

        private static double RequireDimension(CAD_Dimension? dimension, string propertyName)
        {
            if (dimension == null)
            {
                throw new InvalidOperationException($"{propertyName} must be set before performing this calculation.");
            }

            return dimension.DimensionNominalValue;
        }

        private static double GetDimension(CAD_Dimension? dimension)
        {
            return dimension?.DimensionNominalValue ?? 0d;
        }
    }
}