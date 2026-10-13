using System;
using CAD;
using SE_Library;

namespace Structures
{
    public class Boom
    {
        public Boom()
        {
            Length = new CAD_Dimension();
            Diameter = new CAD_Dimension();
        }

        public String Name { get; set; } = String.Empty;

        public CAD_Dimension Length { get; set; }

        public CAD_Dimension Diameter { get; set; }

        public Material? Material { get; set; }

        //public AircraftObjects.Aircraft? ParentAircraft { get; set; }
    }
}
