using System;
using System.Collections.Generic;
using CAD;
using Structures;

namespace Simulation
{
    public class Wall
    {
        public Wall()
        {
        }

        public Wall(CAD_Dimension length, CAD_Dimension height, CAD_Dimension thickness)
        {
            Length = length ?? throw new ArgumentNullException(nameof(length));
            Height = height ?? throw new ArgumentNullException(nameof(height));
            Thickness = thickness ?? throw new ArgumentNullException(nameof(thickness));
        }

        public CAD_Dimension? Length { get; set; }

        public CAD_Dimension? Height { get; set; }

        public CAD_Dimension? Thickness { get; set; }

        public bool IsLoadBearing { get; set; }

        public bool HasInsulation { get; set; }

        public bool HasVaporBarrier { get; set; }

        public string? FireRating { get; set; }

        public int SoundTransmissionClass { get; set; }       

        public Beam? Sill { get; set; }

        public Beam? TopPlate { get; set; }

        public IList<Beam> Studs { get; } = new List<Beam>();

        public IList<StructuralSheet> Sheathing { get; } = new List<StructuralSheet>();

        public IList<StructuralSheet> DrywallSheets { get; } = new List<StructuralSheet>();

        public IList<Window> Windows { get; } = new List<Window>();

        public IList<Door> Doors { get; } = new List<Door>();

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public double ComputeArea()
        {
            var length = RequireDimensionValue(Length, nameof(Length));
            var height = RequireDimensionValue(Height, nameof(Height));
            return length * height;
        }

        public double ComputeVolume()
        {
            return ComputeArea() * RequireDimensionValue(Thickness, nameof(Thickness));
        }

        public int EstimateStudCount(double spacing)
        {
            if (spacing <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(spacing), "Spacing must be positive.");
            }

            var length = RequireDimensionValue(Length, nameof(Length));
            return Math.Max(1, (int)Math.Ceiling(length / spacing) + 1);
        }

        public void AttachStud(Beam stud) => AttachUnique(Studs, stud);

        public void RegisterSheathing(StructuralSheet sheet) => AttachUnique(Sheathing, sheet);

        public void RegisterDrywall(StructuralSheet sheet) => AttachUnique(DrywallSheets, sheet);

        public void AddWindow(Window window) => AttachUnique(Windows, window);

        public void AddDoor(Door door) => AttachUnique(Doors, door);

        public void RegisterFastener(Fastener fastener) => AttachUnique(Fasteners, fastener);

        public void ClearAttachments()
        {
            Studs.Clear();
            Sheathing.Clear();
            DrywallSheets.Clear();
            Windows.Clear();
            Doors.Clear();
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