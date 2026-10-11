using System;
using System.Collections.Generic;
using CAD;
using SE_Library;
using AircraftObjects;

namespace Structures
{
    public sealed class Fuselage
    {
        public Fuselage()
        {
            MyComponents = new List<CAD_Component>();
            Airframes = new List<Airframe>();
        }

        public String Name { get; set; } = String.Empty;

        public String Version { get; set; } = String.Empty;

        public CAD_Dimension Length { get; set; } = new();

        public CAD_Dimension Height { get; set; } = new();

        public CAD_Dimension Width { get; set; } = new();

        public CAD_Parameter TotalWeight { get; set; } = new();

        public CAD_Model? MyCAD_Model { get; set; }

        public CAD_Assembly? MyAssembly { get; set; }

        public List<CAD_Component> MyComponents { get; }

        public Aircraft? MyAircraft { get; set; }

        public Airframe? CurrentAirframe { get; set; }

        public List<Airframe> Airframes { get; }

        public SE_System? MySoI { get; set; }

        public SE_System? MySoS { get; set; }
    }
}
