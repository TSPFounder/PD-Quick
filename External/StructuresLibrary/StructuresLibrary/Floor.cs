using System;
using System.Collections.Generic;
using CAD;
using Structures;

namespace Simulation
{
    public class Floor
    {
        public Floor()
        {
        }

        public Floor(CAD_Dimension length, CAD_Dimension width, CAD_Dimension thickness)
        {
            Length = length ?? throw new ArgumentNullException(nameof(length));
            Width = width ?? throw new ArgumentNullException(nameof(width));
            Thickness = thickness ?? throw new ArgumentNullException(nameof(thickness));
        }

        public CAD_Dimension? Length { get; set; }

        public CAD_Dimension? Width { get; set; }

        public CAD_Dimension? Thickness { get; set; }

        public CAD_Dimension? Elevation { get; set; }

        public CAD_Dimension? LiveLoadRating { get; set; }

        public bool HasRadiantHeating { get; set; }

        public bool HasRaisedFloor { get; set; }

        public bool IncludesAccessPanels { get; set; }

        public bool ProvidesAcousticIsolation { get; set; }        

        public Ceiling? CeilingAbove { get; set; }

        public IList<Wall> Walls { get; } = new List<Wall>();

        public IList<Truss> Trusses { get; } = new List<Truss>();

        public IList<Beam> Joists { get; } = new List<Beam>();

        public IList<StructuralSheet> DeckPanels { get; } = new List<StructuralSheet>();

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public double ComputeArea()
        {
            var length = RequireDimensionValue(Length, nameof(Length));
            var width = RequireDimensionValue(Width, nameof(Width));
            return length * width;
        }

        public double ComputeVolume()
        {
            return ComputeArea() * RequireDimensionValue(Thickness, nameof(Thickness));
        }

        public double EstimateLoadCapacity()
        {
            var load = LiveLoadRating?.DimensionNominalValue ?? 0;
            return load * ComputeArea();
        }

        public void AttachWall(Wall wall) => AttachUnique(Walls, wall);

        public void AttachTruss(Truss truss) => AttachUnique(Trusses, truss);

        public void AttachJoist(Beam joist) => AttachUnique(Joists, joist);

        public void RegisterDeckPanel(StructuralSheet sheet) => AttachUnique(DeckPanels, sheet);

        public void RegisterFastener(Fastener fastener) => AttachUnique(Fasteners, fastener);

        public void ClearAttachments()
        {
            Walls.Clear();
            Trusses.Clear();
            Joists.Clear();
            DeckPanels.Clear();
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