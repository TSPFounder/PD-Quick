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
    class PropellerBlade
    {
        public string Name { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public double Length { get; set; }
        public double Pitch { get; set; }

        public Aircraft MyAircraft { get; set; }

        private List<Airfoil> _airfoils = new();
        public List<Airfoil> Airfoils
        {
            get => _airfoils;
            set => _airfoils = value ?? throw new ArgumentNullException(nameof(value));
        }

        public CAD_Model MyCAD_Model { get; set; }

        private List<CAD_Component> _myComponents = new();
        public List<CAD_Component> MyComponents
        {
            get => _myComponents;
            set => _myComponents = value ?? throw new ArgumentNullException(nameof(value));
        }

        public SE_System MySoI { get; set; }
        public SE_System MySoS { get; set; }

        public void AddAirfoil(Airfoil airfoil)
        {
            ArgumentNullException.ThrowIfNull(airfoil);
            _airfoils.Add(airfoil);
        }

        public void AddComponent(CAD_Component component)
        {
            ArgumentNullException.ThrowIfNull(component);
            _myComponents.Add(component);
        }
    }
}
