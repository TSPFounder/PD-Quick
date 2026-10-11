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
    public class Rudder : FlightControl
    {
        private readonly List<CAD_Dimension> _thicknesses = new();
        private readonly List<CAD_Parameter> _crossSectionAreas = new();
        private readonly List<Airfoil> _airfoils = new();
        private readonly List<CAD_Component> _myComponents = new();
        private CAD_Parameter _area;

        public Rudder()
        {
            _area = new CAD_Parameter
            {
                MyParameterType = CAD_Parameter.ParameterType.Double
            };
        }

        public string Name { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;

        public CAD_Dimension Length { get; set; }
        public CAD_Dimension Height { get; set; }

        public List<CAD_Dimension> Thicknesses
        {
            get => _thicknesses;
            set => ReplaceContents(_thicknesses, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public List<CAD_Parameter> CrossSectionAreas
        {
            get => _crossSectionAreas;
            set => ReplaceContents(_crossSectionAreas, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public CAD_Parameter Area
        {
            get => _area;
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                _area = value;
                _area.MyParameterType = CAD_Parameter.ParameterType.Double;
            }
        }

        public Aircraft MyAircraft { get; set; }

        public List<Airfoil> Airfoils
        {
            get => _airfoils;
            set => ReplaceContents(_airfoils, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public CAD_Model MyCAD_Model { get; set; }
        public CAD_Assembly MyAssembly { get; set; }

        public List<CAD_Component> MyComponents
        {
            get => _myComponents;
            set => ReplaceContents(_myComponents, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public SE_System MySoI { get; set; }
        public SE_System MySoS { get; set; }

        private static void ReplaceContents<T>(List<T> target, IEnumerable<T> values)
        {
            ArgumentNullException.ThrowIfNull(values);
            target.Clear();
            target.AddRange(values);
        }
    }
}
