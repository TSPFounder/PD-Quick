using System;
using CAD;

namespace Sensor
{
    public sealed class InertialMeasurementUnit : Sensor
    {
        public InertialMeasurementUnit()
        {
            Length = new CAD_Dimension();
            Width = new CAD_Dimension();
            Height = new CAD_Dimension();
            HoleOffset = new CAD_Dimension();
            MountingTabLength = new CAD_Dimension();
            Weight = new CAD_Parameter();
        }

        public String Make { get; set; } = String.Empty;

        public String Model { get; set; } = String.Empty;

        public String Version { get; set; } = String.Empty;

        public CAD_Dimension Length { get; set; }

        public CAD_Dimension Width { get; set; }

        public CAD_Dimension Height { get; set; }

        public CAD_Dimension HoleOffset { get; set; }

        public CAD_Dimension MountingTabLength { get; set; }

        public CAD_Parameter Weight { get; set; }

        public Double MountingArea => Length.DimensionNominalValue * Width.DimensionNominalValue;
    }
}
