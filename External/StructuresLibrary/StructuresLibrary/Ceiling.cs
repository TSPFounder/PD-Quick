using System;
using System.Collections.Generic;
using CAD;
using Mathematics;
using Structures;

namespace Simulation
{
    public class Ceiling
    {
        public Ceiling()
        {
        }

        public Ceiling(CAD_Dimension length, CAD_Dimension width, CAD_Dimension thickness)
        {
            Length = length ?? throw new ArgumentNullException(nameof(length));
            Width = width ?? throw new ArgumentNullException(nameof(width));
            Thickness = thickness ?? throw new ArgumentNullException(nameof(thickness));
        }

        public Point? Location { get; set; }

        public CAD_Dimension? Length { get; set; }

        public CAD_Dimension? Width { get; set; }

        public CAD_Dimension? Thickness { get; set; }

        public CAD_Dimension? HeightAboveFinishedFloor { get; set; }

        public CAD_Dimension? PlenumDepth { get; set; }

        public bool IsAcoustic { get; set; }

        public bool HasDropGrid { get; set; }

        public bool HasIntegratedLighting { get; set; }

        public bool SupportsHVACDiffusers { get; set; }

        public bool ContainsSensors { get; set; }

        public Floor? SupportingFloor { get; set; }

        public IList<Wall> Walls { get; } = new List<Wall>();

        public IList<Truss> Trusses { get; } = new List<Truss>();

        public IList<Panel> AccessPanels { get; } = new List<Panel>();

        public IList<StructuralSheet> FinishPanels { get; } = new List<StructuralSheet>();

        public double ComputeArea()
        {
            var length = RequireDimensionValue(Length, nameof(Length));
            var width = RequireDimensionValue(Width, nameof(Width));
            return length * width;
        }

        public double ComputeVolume()
        {
            var area = ComputeArea();
            var thickness = RequireDimensionValue(Thickness, nameof(Thickness));
            return area * thickness;
        }

        public double EstimateSurfaceLoad(double surfaceLoadPerArea)
        {
            if (surfaceLoadPerArea < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(surfaceLoadPerArea), "Surface load cannot be negative.");
            }

            return ComputeArea() * surfaceLoadPerArea;
        }

        public void AttachWall(Wall wall) => AttachUnique(Walls, wall);

        public void AttachTruss(Truss truss) => AttachUnique(Trusses, truss);

        public void RegisterAccessPanel(Panel panel) => AttachUnique(AccessPanels, panel);

        public void RegisterFinishPanel(StructuralSheet sheet) => AttachUnique(FinishPanels, sheet);

        public void ClearConnections()
        {
            Walls.Clear();
            Trusses.Clear();
            AccessPanels.Clear();
            FinishPanels.Clear();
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