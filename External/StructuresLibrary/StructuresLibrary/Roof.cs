using System;
using System.Collections.Generic;
using CAD;
using Structures;

namespace Simulation
{
    public class Roof
    {
        public enum RoofGeometryTypeEnum
        {
            Gabled,
            ClippedGabled,
            DutchGabled,
            Gambrel,
            Hip,
            Mansard,
            Shed,
            Flat,
            Other
        }

        public enum RoofMaterialTypeEnum
        {
            Asphalt,
            Metal,
            SpanishTile,
            Other
        }

        public Roof()
        {
        }

        public Roof(RoofGeometryTypeEnum geometry, CAD_Dimension length, CAD_Dimension width)
        {
            RoofGeometry = geometry;
            Length = length ?? throw new ArgumentNullException(nameof(length));
            Width = width ?? throw new ArgumentNullException(nameof(width));
        }

        public RoofGeometryTypeEnum RoofGeometry { get; set; } = RoofGeometryTypeEnum.Gabled;

        public RoofMaterialTypeEnum RoofMaterial { get; set; } = RoofMaterialTypeEnum.Asphalt;

        public CAD_Dimension? Length { get; set; }

        public CAD_Dimension? Width { get; set; }

        public CAD_Dimension? Thickness { get; set; }

        public CAD_Dimension? Pitch { get; set; }

        public CAD_Dimension? Overhang { get; set; }

        public CAD_Dimension? RidgeHeight { get; set; }

        public bool HasGutters { get; set; }

        public bool HasSnowGuards { get; set; }

        public bool HasSolarArray { get; set; }

        public bool IncludesSkylights { get; set; }
      
        //public IList<BuildingShingle> Shingles { get; } = new List<BuildingShingle>();

        public IList<Truss> Trusses { get; } = new List<Truss>();

        public IList<Beam> Purlins { get; } = new List<Beam>();

        public IList<Beam> Rafters { get; } = new List<Beam>();

        public IList<StructuralSheet> RoofDeck { get; } = new List<StructuralSheet>();

        public IList<Panel> Skylights { get; } = new List<Panel>();

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public double ComputePlanformArea()
        {
            var length = RequireDimensionValue(Length, nameof(Length));
            var width = RequireDimensionValue(Width, nameof(Width));
            return length * width;
        }

        public double ComputeSurfaceArea()
        {
            var area = ComputePlanformArea();
            var pitch = Pitch?.DimensionNominalValue ?? 0;
            if (pitch <= 0)
            {
                return area;
            }

            var rise = RequireDimensionValue(RidgeHeight, nameof(RidgeHeight));
            var halfSpan = RequireDimensionValue(Width, nameof(Width)) / 2;
            var slopeLength = Math.Sqrt(rise * rise + halfSpan * halfSpan);
            return 2 * slopeLength * RequireDimensionValue(Length, nameof(Length));
        }

        public double EstimateMaterialCoverage(double coverageEfficiency)
        {
            if (coverageEfficiency <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(coverageEfficiency), "Coverage efficiency must be positive.");
            }

            return ComputeSurfaceArea() / coverageEfficiency;
        }

        public void AttachTruss(Truss truss) => AttachUnique(Trusses, truss);

        public void AttachPurlin(Beam beam) => AttachUnique(Purlins, beam);

        public void AttachRafter(Beam beam) => AttachUnique(Rafters, beam);

        public void RegisterDeckPanel(StructuralSheet sheet) => AttachUnique(RoofDeck, sheet);

        public void RegisterSkylight(Panel panel) => AttachUnique(Skylights, panel);

       // public void RegisterShingle(BuildingShingle shingle) => AttachUnique(Shingles, shingle);

        public void RegisterFastener(Fastener fastener) => AttachUnique(Fasteners, fastener);

        public void ClearAttachments()
        {
            //Shingles.Clear();
            Trusses.Clear();
            Purlins.Clear();
            Rafters.Clear();
            RoofDeck.Clear();
            Skylights.Clear();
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