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
    public class Wheel
    {
        public enum WheelTypeEnum
        {
            Aircraft = 0,
            Automobile,
            Mechanical,
            Other
        }

        private readonly List<CAD_Component> _myComponents = new();
        private readonly List<CAD_Sketch> _myCrossSections = new();

        public string Name { get; set; } = string.Empty;
        public string ID { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;

        public CAD_Dimension Width { get; set; }
        public CAD_Dimension InnerDiameter { get; set; }
        public CAD_Dimension OuterDiameter { get; set; }

        public CAD_Parameter MinPressure { get; set; }
        public CAD_Parameter MaxPressure { get; set; }

        public WheelTypeEnum WheelType { get; set; } = WheelTypeEnum.Aircraft;

        public CAD_Model MyCAD_Model { get; set; }
        public CAD_Assembly MyAssembly { get; set; }

        public List<CAD_Component> MyComponents
        {
            get => _myComponents;
            set => ReplaceContents(_myComponents, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public List<CAD_Sketch> MyCrossSections
        {
            get => _myCrossSections;
            set => ReplaceContents(_myCrossSections, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public LandingGear MyLandingGear { get; set; }
        public Tire MyTire { get; set; }
        public Material MyMaterial { get; set; }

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
        }

        private static void ReplaceContents<T>(List<T> target, IEnumerable<T> values)
        {
            ArgumentNullException.ThrowIfNull(values);
            target.Clear();
            target.AddRange(values);
        }
    }
}
