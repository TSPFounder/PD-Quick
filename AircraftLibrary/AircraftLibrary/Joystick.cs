using System;

namespace AircraftObjects
{
    public sealed class Joystick
    {
        private Double _xPosition;
        private Double _yPosition;
        private Double _throttlePosition;
        private Double _auxiliary1Position;

        public String Name { get; set; } = String.Empty;

        public Double XPosition
        {
            get => _xPosition;
            set => _xPosition = Clamp(value);
        }

        public Double YPosition
        {
            get => _yPosition;
            set => _yPosition = Clamp(value);
        }

        public Double ThrottlePosition
        {
            get => _throttlePosition;
            set => _throttlePosition = Clamp(value);
        }

        public Double Auxiliary1Position
        {
            get => _auxiliary1Position;
            set => _auxiliary1Position = Clamp(value);
        }

        private static Double Clamp(Double value) => Math.Clamp(value, -1.0, 1.0);
    }
}
