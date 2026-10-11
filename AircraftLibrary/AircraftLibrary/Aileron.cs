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
    public class Aileron : FlightControl
    {
        private readonly List<Airfoil> _airfoils = new();
        private readonly List<CAD_Model> _myCadModels = new();
        private readonly List<CAD_Component> _myComponents = new();

        public Aileron()
        {
            //MyPlants = new List<Plant>();
        }

        public bool IsRight { get; set; }

        public Aircraft MyAircraft { get; set; }

        public Airfoil CurrentAirfoil { get; set; }

        public List<Airfoil> Airfoils
        {
            get => _airfoils;
            set => ReplaceContents(_airfoils, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public CAD_Model MyCAD_Model { get; set; }

        public List<CAD_Model> MyCAD_Models
        {
            get => _myCadModels;
            set => ReplaceContents(_myCadModels, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public CAD_Assembly MyAssembly { get; set; }

        public List<CAD_Component> MyComponents
        {
            get => _myComponents;
            set => ReplaceContents(_myComponents, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public SE_System MySoI { get; set; }

        public SE_System MySoS { get; set; }

        public void AddAirfoil(Airfoil airfoil)
        {
            ArgumentNullException.ThrowIfNull(airfoil);
            _airfoils.Add(airfoil);
            CurrentAirfoil ??= airfoil;
        }

        public void AddCadModel(CAD_Model cadModel)
        {
            ArgumentNullException.ThrowIfNull(cadModel);
            _myCadModels.Add(cadModel);
            MyCAD_Model ??= cadModel;
        }

        public void AddComponent(CAD_Component component)
        {
            ArgumentNullException.ThrowIfNull(component);
            _myComponents.Add(component);
        }

        private static void ReplaceContents<T>(List<T> target, IEnumerable<T> source)
        {
            ArgumentNullException.ThrowIfNull(source);
            target.Clear();
            target.AddRange(source);
        }
    }
}
