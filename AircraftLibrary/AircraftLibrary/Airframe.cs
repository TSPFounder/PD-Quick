using System;
using CAD;
using SE_Library;

namespace AircraftObjects
{
    public class Airframe : SE_System
    {
        public Airframe()
            : this(new CAD_Dimension(), new CAD_Dimension(), new CAD_Parameter(), new CAD_Component())
        {
        }

        public Airframe(CAD_Dimension length, CAD_Dimension height, CAD_Parameter weight, CAD_Component currentComponent)
        {
            Length = length ?? throw new ArgumentNullException(nameof(length));
            Height = height ?? throw new ArgumentNullException(nameof(height));
            Weight = weight ?? throw new ArgumentNullException(nameof(weight));
            CurrentComponent = currentComponent ?? throw new ArgumentNullException(nameof(currentComponent));
        }

        public CAD_Dimension Length { get; set; }

        public CAD_Dimension Height { get; set; }        

        public CAD_Component CurrentComponent { get; set; }

        //  Add Airframe elements like Wings, Fuselage, etc.
        public Wing currentWing { get; set; }
        
    }
}
