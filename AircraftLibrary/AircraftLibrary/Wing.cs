using Structure;
using Rib = Structure.Rib;
using Panel = Structure.Panel;
using Boom = Structure.Boom;
using Fastener = Structure.Fastener;
﻿using System;
using System.Collections.Generic;
using CAD;
using Mathematics;
using SE_Library;
using PowerTransmission;
using Structures;
using System.IO;
using System.Reflection.PortableExecutable;

namespace AircraftObjects
{
    public class Wing
    {
        private readonly List<double> _crossSectionAreas = new();
        private readonly List<CAD_Component> _myComponents = new();
        private readonly List<Airfoil> _airfoils = new();
        private readonly List<Aileron> _myAilerons = new();
        private readonly List<Flap> _myFlaps = new();
        private readonly List<Airframe> _airframes = new();
        private readonly List<Rib> _ribs = new();
        private readonly List<Panel> _skinPanels = new();
        private readonly List<Boom> _booms = new();
        private readonly List<Fastener> _fasteners = new();

        public string Name { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;

        public double Sweep { get; set; }
        public double Span { get; set; }
        public double AverageChord { get; set; }

        public List<double> CrossSectionAreas
        {
            get => _crossSectionAreas;
            set => ReplaceContents(_crossSectionAreas, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public double Area { get; set; }
        public bool RightWing { get; set; }

        public CAD_Model MyCAD_Model { get; set; }
        public CAD_Assembly MyAssembly { get; set; }

        public List<CAD_Component> MyComponents
        {
            get => _myComponents;
            set => ReplaceContents(_myComponents, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public List<Airfoil> Airfoils
        {
            get => _airfoils;
            set => ReplaceContents(_airfoils, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public Aircraft MyAircraft { get; set; }

        public List<Aileron> MyAilerons
        {
            get => _myAilerons;
            set => ReplaceContents(_myAilerons, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public List<Flap> MyFlaps
        {
            get => _myFlaps;
            set => ReplaceContents(_myFlaps, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public Wing Mate { get; set; }
        public Airframe CurrentAirframe { get; set; }

        public List<Airframe> Airframes
        {
            get => _airframes;
            set => ReplaceContents(_airframes, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public List<Rib> Ribs
        {
            get => _ribs;
            set => ReplaceContents(_ribs, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public List<Panel> SkinPanels
        {
            get => _skinPanels;
            set => ReplaceContents(_skinPanels, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public List<Boom> Booms
        {
            get => _booms;
            set => ReplaceContents(_booms, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public List<Fastener> Fasteners
        {
            get => _fasteners;
            set => ReplaceContents(_fasteners, value ?? throw new ArgumentNullException(nameof(value)));
        }

        public SE_System MySoI { get; set; }
        public SE_System MySoS { get; set; }

        public void AddCrossSectionArea(double area)
        {
            _crossSectionAreas.Add(area);
        }

        public void AddAirfoil(Airfoil airfoil)
        {
            ArgumentNullException.ThrowIfNull(airfoil);
            _airfoils.Add(airfoil);
        }

        public void AddRib(Rib rib)
        {
            ArgumentNullException.ThrowIfNull(rib);
            _ribs.Add(rib);
        }

        public void AddSkinPanel(Panel panel)
        {
            ArgumentNullException.ThrowIfNull(panel);
            _skinPanels.Add(panel);
        }

        public void AddBoom(Boom boom)
        {
            ArgumentNullException.ThrowIfNull(boom);
            _booms.Add(boom);
        }

        public void AddFastener(Fastener fastener)
        {
            ArgumentNullException.ThrowIfNull(fastener);
            _fasteners.Add(fastener);
        }

        private static void ReplaceContents<T>(List<T> target, IEnumerable<T> values)
        {
            ArgumentNullException.ThrowIfNull(values);
            target.Clear();
            target.AddRange(values);
        }
    }
}
