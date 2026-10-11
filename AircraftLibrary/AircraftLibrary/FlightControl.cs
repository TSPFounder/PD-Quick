using System;
using System.Collections.Generic;
using CAD;
using SE_Library;

namespace AircraftObjects
{
    public class FlightControl :SE_System
    {
        protected FlightControl()
        {
            MyCAD_Models = new List<CAD_Model>();
            Airframes = new List<Airframe>();
        }

        public enum ControlTypeEnum
        {
            Aileron = 0,
            Rudder,
            Elevator,
            Elevon,
            Canard,
            Flap,
            Fin,
            TrimTab,
            ACS,
            Other
        }

        public List<CAD_Model> MyCAD_Models { get; }
        public ControlTypeEnum ControlType { get; set; }

        public Airframe? CurrentAirframe { get; set; }

        public List<Airframe> Airframes { get; }
    }
}
