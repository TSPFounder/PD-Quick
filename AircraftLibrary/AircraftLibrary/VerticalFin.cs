using System;
using System.Collections.Generic;
using CAD;
using Mathematics;
using SE_Library;
using PowerTransmission;
using System.IO;
using System.Reflection.PortableExecutable;

namespace AircraftObjects
{
    public class VerticalFin
    {
        public string Name { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;

        public CAD_Assembly MyAssembly { get; set; }

        private List<CAD_Component> _myComponents = new();
        public List<CAD_Component> MyComponents
        {
            get => _myComponents;
            set => _myComponents = value ?? throw new ArgumentNullException(nameof(value));
        }

        public Aircraft MyAircraft { get; set; }

        private List<Airfoil> _airfoils = new();
        public List<Airfoil> Airfoils
        {
            get => _airfoils;
            set => _airfoils = value ?? throw new ArgumentNullException(nameof(value));
        }

        public SE_System MySoI { get; set; }
        public SE_System MySoS { get; set; }
    }
}
