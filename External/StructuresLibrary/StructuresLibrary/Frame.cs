using System;
using System.Collections.Generic;
using CAD;
using SE_Library;

namespace Structures
{
    public class Frame : StructuralElement
    {
        public enum FrameType
        {
            Circumferential,
            Web,
            Deep,
            Ring,
            Waterline,
            Custom
        }

        public Frame()
        {
        }

        public Frame(FrameType type, CAD_Station station, CAD_Dimension radius, CAD_Dimension thickness)
        {
            Type = type;
            Station = station ?? throw new ArgumentNullException(nameof(station));
            Radius = radius ?? throw new ArgumentNullException(nameof(radius));
            Thickness = thickness ?? throw new ArgumentNullException(nameof(thickness));
        }

        public FrameType Type { get; set; } = FrameType.Circumferential;

        public CAD_Station? Station { get; set; }

        public CAD_Dimension? Radius { get; set; }

        public CAD_Dimension? Thickness { get; set; }

        public CAD_Dimension? WebHeight { get; set; }

        public CAD_Dimension? FlangeWidth { get; set; }

        public CAD_Dimension? FlangeThickness { get; set; }

        public CAD_Dimension? SpacingToNextFrame { get; set; }

        public CAD_Dimension? SkinThickness { get; set; }

        public CAD_Dimension? CutoutArea { get; set; }

        public bool HasDoublers { get; set; }

        public bool HasPressureSeals { get; set; }

        public bool SupportsDeck { get; set; }

        public bool InterfacesWithBulkhead { get; set; }

        public IList<Stringer> StringerAttachments { get; } = new List<Stringer>();

        public IList<Longeron> LongeronAttachments { get; } = new List<Longeron>();

        public IList<Spar> SparAttachments { get; } = new List<Spar>();

        public IList<Rib> RibAttachments { get; } = new List<Rib>();

        public IList<Bulkhead> BulkheadAttachments { get; } = new List<Bulkhead>();

        public IList<Panel> SkinPanels { get; } = new List<Panel>();

        public IList<StructuralSheet> Doublers { get; } = new List<StructuralSheet>();

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public double ComputePerimeter()
        {
            var radius = RequireDimensionValue(Radius, nameof(Radius));
            return 2 * Math.PI * radius;
        }

        public double ComputeSectionArea()
        {
            var thickness = RequireDimensionValue(Thickness, nameof(Thickness));
            var webHeight = GetOptionalValue(WebHeight);
            var flangeWidth = GetOptionalValue(FlangeWidth);
            var flangeThickness = GetOptionalValue(FlangeThickness);

            var area = thickness * webHeight;

            if (flangeWidth > 0 && flangeThickness > 0)
            {
                area += 2 * flangeWidth * flangeThickness;
            }

            if (area <= 0)
            {
                throw new InvalidOperationException("Section area must be positive.");
            }

            return area;
        }

        public double ComputeLinearMass(double materialDensity)
        {
            if (materialDensity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(materialDensity), "Material density must be positive.");
            }

            var area = ComputeSectionArea();
            return area * materialDensity;
        }

        public double EstimatePressureHoopForce(double differentialPressure)
        {
            if (differentialPressure == 0)
            {
                return 0;
            }

            var radius = RequireDimensionValue(Radius, nameof(Radius));
            return differentialPressure * radius * 2 * Math.PI;
        }

        public double EstimateHoopStress(double differentialPressure)
        {
            var hoopForce = EstimatePressureHoopForce(differentialPressure);
            var area = ComputeSectionArea();

            return hoopForce / area;
        }

        public double EstimateShearLoadPerAttachment(double totalShear)
        {
            var attachmentCount = StringerAttachments.Count + LongeronAttachments.Count + SparAttachments.Count + RibAttachments.Count;
            if (attachmentCount == 0)
            {
                throw new InvalidOperationException("No attachments available to take shear.");
            }

            return totalShear / attachmentCount;
        }

        public void AttachStringer(Stringer stringer) => AttachUnique(StringerAttachments, stringer);

        public void AttachLongeron(Longeron longeron) => AttachUnique(LongeronAttachments, longeron);

        public void AttachSpar(Spar spar) => AttachUnique(SparAttachments, spar);

        public void AttachRib(Rib rib) => AttachUnique(RibAttachments, rib);

        public void AttachBulkhead(Bulkhead bulkhead) => AttachUnique(BulkheadAttachments, bulkhead);

        public void RegisterSkinPanel(Panel panel) => AttachUnique(SkinPanels, panel);

        public void RegisterDoubler(StructuralSheet sheet) => AttachUnique(Doublers, sheet);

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
            LongeronAttachments.Clear();
            SparAttachments.Clear();
            RibAttachments.Clear();
            BulkheadAttachments.Clear();
            SkinPanels.Clear();
            Doublers.Clear();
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
                throw new InvalidOperationException($"{propertyName} must be set before performing this operation.");
            }

            return dimension.DimensionNominalValue;
        }

        private static double GetOptionalValue(CAD_Dimension? dimension)
        {
            return dimension?.DimensionNominalValue ?? 0d;
        }
    }
}