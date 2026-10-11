using System;
using System.Collections.Generic;
using CAD;
using Mathematics;
using SE_Library;
using PowerTransmission;
using System.IO;
using System.Reflection.PortableExecutable;
using AircraftObjects;

namespace Structures
{
    public class Tire : CAD_Part
    {
        public enum TireTypeEnum
        {
            Aircraft = 0,
            Automobile,
            Other
        }

        private readonly List<CAD_Component> _myComponents = new();
        private readonly List<CAD_Sketch> _myCrossSections = new();

        public string Name { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string ID { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public TireTypeEnum TireType { get; set; } = TireTypeEnum.Aircraft;

        public double Width { get; set; }
        public double InnerDiameter { get; set; }
        public double OuterDiameter { get; set; }
        public double MinPressure { get; set; }
        public double MaxPressure { get; set; }

        public Material MyMaterial { get; set; }
        public Wheel MyWheel { get; set; }
        public LandingGear MyLandingGear { get; set; }

        public CAD_Model MyCAD_Model { get; set; }
        public CAD_Assembly MyAssembly { get; set; }

        public List<CAD_Component> MyComponents
        {
            get => _myComponents;
            set => ReplaceContents(_myComponents, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public CAD_Sketch CurrentCrossSection { get; set; }

        public List<CAD_Sketch> MyCrossSections
        {
            get => _myCrossSections;
            set => ReplaceContents(_myCrossSections, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public SE_System MySoI { get; set; }
        public SE_System MySoS { get; set; }

        public void AddComponent(CAD_Component component)
        {
            ArgumentNullException.ThrowIfNull(component);
            _myComponents.Add(component);
        }

        public void AddCrossSection(CAD_Sketch crossSection)
        {
            ArgumentNullException.ThrowIfNull(crossSection);
            _myCrossSections.Add(crossSection);
            CurrentCrossSection = crossSection;
        }

        private static void ReplaceContents<T>(List<T> target, IEnumerable<T> values)
        {
            ArgumentNullException.ThrowIfNull(values);
            target.Clear();
            target.AddRange(values);
        }
    }
}
