using System;
using CAD;

namespace AircraftObjects
{
    public sealed class FlightController
    {
        public FlightController()
            : this(String.Empty, String.Empty)
        {
        }

        public FlightController(String make, String model)
        {
            Make = make ?? String.Empty;
            Model = model ?? String.Empty;
        }

        public String Make { get; set; }

        public String Model { get; set; }

        public CAD_Dimension Length { get; set; } = new();

        public CAD_Dimension Width { get; set; } = new();

        public CAD_Dimension Height { get; set; } = new();

        public Double Volume => Length.DimensionNominalValue * Width.DimensionNominalValue * Height.DimensionNominalValue;
    }
}
