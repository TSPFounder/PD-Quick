using System;
using System.Collections.Generic;
using CAD;
using SE_Library;
using Structures;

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

        // Structural elements from the StructuresLibrary. Each type has the one being worked on and all of them in the airframe.
        // Beams and Fasteners also hold their subtypes (I_Beam, T_Beam, ..., BoltFastener, RivetFastener, ...).

        public Bulkhead? CurrentBulkhead { get; set; }

        public List<Bulkhead> Bulkheads { get; } = new();

        public Frame? CurrentFrame { get; set; }

        public List<Frame> Frames { get; } = new();

        public Longeron? CurrentLongeron { get; set; }

        public List<Longeron> Longerons { get; } = new();

        public Stringer? CurrentStringer { get; set; }

        public List<Stringer> Stringers { get; } = new();

        public Spar? CurrentSpar { get; set; }

        public List<Spar> Spars { get; } = new();

        public Rib? CurrentRib { get; set; }

        public List<Rib> Ribs { get; } = new();

        public Skin? CurrentSkin { get; set; }

        public List<Skin> Skins { get; } = new();

        public Panel? CurrentPanel { get; set; }

        public List<Panel> Panels { get; } = new();

        public StructuralSheet? CurrentStructuralSheet { get; set; }

        public List<StructuralSheet> StructuralSheets { get; } = new();

        public Beam? CurrentBeam { get; set; }

        public List<Beam> Beams { get; } = new();

        public Truss? CurrentTruss { get; set; }

        public List<Truss> Trusses { get; } = new();

        public Boom? CurrentBoom { get; set; }

        public List<Boom> Booms { get; } = new();

        public Nacelle? CurrentNacelle { get; set; }

        public List<Nacelle> Nacelles { get; } = new();

        public Empennage? CurrentEmpennage { get; set; }

        public List<Empennage> Empennages { get; } = new();

        public Door? CurrentDoor { get; set; }

        public List<Door> Doors { get; } = new();

        public Window? CurrentWindow { get; set; }

        public List<Window> Windows { get; } = new();

        public Fastener? CurrentFastener { get; set; }

        public List<Fastener> Fasteners { get; } = new();

        public StructuralCable? CurrentStructuralCable { get; set; }

        public List<StructuralCable> StructuralCables { get; } = new();
    }
}
