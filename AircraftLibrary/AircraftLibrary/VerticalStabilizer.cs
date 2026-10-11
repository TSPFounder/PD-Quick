using System;
using System.Collections.Generic;
using CAD;
using SE_Library;

namespace AircraftObjects
{
    public class VerticalStabilizer
    {
        public VerticalStabilizer()
        {
            Thicknesses = new List<Double>();
            CrossSectionAreas = new List<Double>();
            MyComponents = new List<CAD_Component>();
            Airfoils = new List<Airfoil>();
            MyRudders = new List<Rudder>();
        }

        public String Name { get; set; } = String.Empty;

        public String ID { get; set; } = String.Empty;

        public String Description { get; set; } = String.Empty;

        public String Version { get; set; } = String.Empty;

        public Double Length { get; set; }

        public Double Height { get; set; }

        public List<Double> Thicknesses { get; }

        public List<Double> CrossSectionAreas { get; }

        public Double Area { get; set; }

        public List<Airfoil> Airfoils { get; }

        public Aircraft? MyAircraft { get; set; }

        public List<Rudder> MyRudders { get; }

        public CAD_Model? MyCAD_Model { get; set; }

        public CAD_Assembly? MyAssembly { get; set; }

        public List<CAD_Component> MyComponents { get; }

        public SE_System? MySoI { get; set; }

        public SE_System? MySoS { get; set; }
    }
}
