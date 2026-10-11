using System;
using System.Collections.Generic;
using CAD;
using Mathematics;
using SE_Library;
using PowerTransmission;
using System.IO;
using System.Reflection.PortableExecutable;
using Structure;

namespace AircraftObjects
{
    class Propeller
    {
        public enum PropellerTypeEnum
        {
            Aircraft = 0,
            Rotorcraft,
            Watercraft,
            Other
        }

        public double Diameter { get; set; }
        public PropellerTypeEnum PropellerType { get; set; } = PropellerTypeEnum.Aircraft;

        public Aircraft MyAircraft { get; set; }

        private List<PropellerBlade> _blades = new();
        public List<PropellerBlade> Blades
        {
            get => _blades;
            set => _blades = value ?? throw new ArgumentNullException(nameof(value));
        }

        public CAD_Model MyCAD_Model { get; set; }
        public CAD_Assembly MyAssembly { get; set; }

        private List<CAD_Component> _myComponents = new();
        public List<CAD_Component> MyComponents
        {
            get => _myComponents;
            set => _myComponents = value ?? throw new ArgumentNullException(nameof(value));
        }

        public SE_System MySoI { get; set; }
        public SE_System MySoS { get; set; }

        public void AddBlade(PropellerBlade blade)
        {
            ArgumentNullException.ThrowIfNull(blade);
            _blades.Add(blade);
        }

        public void AddComponent(CAD_Component component)
        {
            ArgumentNullException.ThrowIfNull(component);
            _myComponents.Add(component);
        }

        public void AddBlades(int bladeCount, PropellerBlade blade)
        {
            if (bladeCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(bladeCount), "Blade count must be positive.");
            }

            ArgumentNullException.ThrowIfNull(blade);

            for (var i = 0; i < bladeCount; i++)
            {
                _blades.Add(blade);
            }
        }
    }
}
