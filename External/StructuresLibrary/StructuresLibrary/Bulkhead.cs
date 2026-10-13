using System;
using System.Collections.Generic;
using CAD;
using SE_Library;

namespace Structures
{
    public class Bulkhead : StructuralElement
    {
        public enum BulkheadType
        {
            Pressure,
            Shear,
            Watertight,
            Fireproof,
            Access,
            Custom
        }

        public Bulkhead()
        {
        }

        public Bulkhead(BulkheadType type, CAD_Dimension thickness, CAD_Dimension width, CAD_Dimension height)
        {
            Type = type;
            Thickness = thickness ?? throw new ArgumentNullException(nameof(thickness));
            Width = width ?? throw new ArgumentNullException(nameof(width));
            Height = height ?? throw new ArgumentNullException(nameof(height));
        }

        public BulkheadType Type { get; set; } = BulkheadType.Shear;

        public CAD_Station? Station { get; set; }

        public CAD_Dimension? Width { get; set; }

        public CAD_Dimension? Height { get; set; }

        public CAD_Dimension? Thickness { get; set; }

        public CAD_Dimension? CurvatureRadius { get; set; }

        public CAD_Dimension? DeckElevation { get; set; }

        public CAD_Dimension? CutoutArea { get; set; }

        public CAD_Dimension? StiffenerPitch { get; set; }

        public CAD_Dimension? LighteningHolePitch { get; set; }

        public bool HasWatertightDoor { get; set; }

        public bool HasAccessHoles { get; set; }

        public bool HasFireProtection { get; set; }

        public bool SupportsPressurization { get; set; }

        public IList<Spar> SparAttachments { get; } = new List<Spar>();

        public IList<Stringer> StringerAttachments { get; } = new List<Stringer>();

        public IList<Longeron> LongeronAttachments { get; } = new List<Longeron>();

        public IList<Rib> RibAttachments { get; } = new List<Rib>();

        public IList<Panel> SkinPanels { get; } = new List<Panel>();

        public IList<StructuralSheet> ReinforcementPlates { get; } = new List<StructuralSheet>();

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public double ComputeProjectedArea()
        {
            var width = RequireDimensionValue(Width, nameof(Width));
            var height = RequireDimensionValue(Height, nameof(Height));
            return width * height;
        }

        public double ComputeVolume()
        {
                var area = ComputeProjectedArea();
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

        public double EstimatePressureResultant(double differentialPressure)
        {
            var area = ComputeProjectedArea();
            return differentialPressure * area;
        }

        public double EstimateShearTransferPerAttachment(double totalShear)
        {
            var attachmentCount = SparAttachments.Count + StringerAttachments.Count + LongeronAttachments.Count;
            if (attachmentCount == 0)
            {
                throw new InvalidOperationException("Attach at least one supporting member before distributing shear.");
            }

            return totalShear / attachmentCount;
        }

        public int EstimateFastenerCount(double allowableLoadPerFastener, double totalLoad)
        {
            if (allowableLoadPerFastener <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(allowableLoadPerFastener), "Allowable load must be positive.");
            }

            return (int)Math.Ceiling(totalLoad / allowableLoadPerFastener);
        }

        public void AttachSpar(Spar spar) => AttachUnique(SparAttachments, spar);

        public void AttachStringer(Stringer stringer) => AttachUnique(StringerAttachments, stringer);

        public void AttachLongeron(Longeron longeron) => AttachUnique(LongeronAttachments, longeron);

        public void AttachRib(Rib rib) => AttachUnique(RibAttachments, rib);

        public void RegisterSkinPanel(Panel panel) => AttachUnique(SkinPanels, panel);

        public void RegisterReinforcementPlate(StructuralSheet sheet) => AttachUnique(ReinforcementPlates, sheet);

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
            SparAttachments.Clear();
            StringerAttachments.Clear();
            LongeronAttachments.Clear();
            RibAttachments.Clear();
            SkinPanels.Clear();
            ReinforcementPlates.Clear();
            Fasteners.Clear();
        }

        private static double RequireDimensionValue(CAD_Dimension? dimension, string propertyName)
        {
            if (dimension == null)
            {
                throw new InvalidOperationException($"{propertyName} must be set before performing this calculation.");
            }

            return dimension.DimensionNominalValue;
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
    }
}