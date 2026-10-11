using System;
using System.Collections.Generic;
using CAD;
using SE_Library;

namespace AircraftObjects
{
    public class Flap : FlightControl
    {
        public Flap()
        {
            MyComponents = new List<CAD_Component>();
            Airfoils = new List<Airfoil>();
        }

        public String Name { get; set; } = String.Empty;

        public String Version { get; set; } = String.Empty;

        public CAD_Assembly? MyAssembly { get; set; }

        public List<CAD_Component> MyComponents { get; }

        public Aircraft? MyAircraft { get; set; }

        public List<Airfoil> Airfoils { get; }

        public SE_System? MySoI { get; set; }

        public SE_System? MySoS { get; set; }
    }
}
