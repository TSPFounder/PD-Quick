using System;
using System.Collections.Generic;
using CAD;
using Mathematics;
using SE_Library;
using Structures;

namespace Simulation
{
    public class Room : StructuralElement
    {
        public enum OccupancyType
        {
            Residential,
            Commercial,
            Industrial,
            Assembly,
            Storage,
            Utility,
            Custom
        }

        public Room()
        {
        }

        public Room(CAD_Dimension length, CAD_Dimension width, CAD_Dimension height)
        {
            Length = length ?? throw new ArgumentNullException(nameof(length));
            Width = width ?? throw new ArgumentNullException(nameof(width));
            Height = height ?? throw new ArgumentNullException(nameof(height));
        }

        public OccupancyType OccupancyClassification { get; set; } = OccupancyType.Residential;

        public Point? Location { get; set; }

        public CAD_Dimension? Length { get; set; }

        public CAD_Dimension? Width { get; set; }

        public CAD_Dimension? Height { get; set; }

        public CAD_Dimension? FinishedFloorElevation { get; set; }

        public CAD_Dimension? PlenumHeight { get; set; }

        public bool HasRaisedFloor { get; set; }

        public bool HasDropCeiling { get; set; }

        public bool HasFireSuppression { get; set; }

        public bool IsPressurizedSpace { get; set; }

        public bool IsCriticalEnvironment { get; set; }

        public int DesignOccupantCount { get; set; }
       
        public Floor? Floor { get; set; }

        public Ceiling? Ceiling { get; set; }

        public IList<Wall> Walls { get; } = new List<Wall>();

        public IList<Door> Doors { get; } = new List<Door>();

        public IList<Window> Windows { get; } = new List<Window>();

        public IList<Panel> EquipmentPanels { get; } = new List<Panel>();

        public IList<Fastener> EmbeddedFasteners { get; } = new List<Fastener>();

        public double ComputeFloorArea()
        {
            var length = RequireDimensionValue(Length, nameof(Length));
            var width = RequireDimensionValue(Width, nameof(Width));
            return length * width;
        }

        public double ComputePerimeter()
        {
            var length = RequireDimensionValue(Length, nameof(Length));
            var width = RequireDimensionValue(Width, nameof(Width));
            return 2 * (length + width);
        }

        public double ComputeVolume()
        {
            var height = RequireDimensionValue(Height, nameof(Height));
            return ComputeFloorArea() * height;
        }

        public double ComputeWallSurfaceArea()
        {
            var perimeter = ComputePerimeter();
            var height = RequireDimensionValue(Height, nameof(Height));
            return perimeter * height;
        }

        public double EstimateOccupantLoad(double areaPerOccupant)
        {
            if (areaPerOccupant <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(areaPerOccupant), "Area per occupant must be positive.");
            }

            var area = ComputeFloorArea();
            return Math.Max(DesignOccupantCount, Math.Ceiling(area / areaPerOccupant));
        }

        public double EstimateHvacAirVolume(double airChangesPerHour)
        {
            if (airChangesPerHour < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(airChangesPerHour), "Air changes per hour cannot be negative.");
            }

            return ComputeVolume() * airChangesPerHour;
        }

        public void AttachWall(Wall wall) => AttachUnique(Walls, wall);

        public void AddDoor(Door door) => AttachUnique(Doors, door);

        public void AddWindow(Window window) => AttachUnique(Windows, window);

        public void RegisterEquipmentPanel(Panel panel) => AttachUnique(EquipmentPanels, panel);

        public void RegisterFastener(Fastener fastener) => AttachUnique(EmbeddedFasteners, fastener);

        public void ClearConnections()
        {
            Walls.Clear();
            Doors.Clear();
            Windows.Clear();
            EquipmentPanels.Clear();
            EmbeddedFasteners.Clear();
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