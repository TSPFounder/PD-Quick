using Structure;
﻿using System;
using System.Collections.Generic;
using CAD;
using SE_Library;
using AircraftObjects;
using CommonObjects;

namespace Structures
{
    public sealed class LandingGear : SE_System
    {
        public enum GearTypeEnum
        {
            NoseGear = 0,
            RightGear,
            LeftGear,
            TailGear
        }

        public LandingGear()
        {
            MyWheels = new List<Wheel>();
            MyTires = new List<Tire>();
            TorqueLinks = new List<StructuralElement>();
            MyFasteners = new List<Fastener>();
            MyBearings = new List<Structure.Bearing>();
            MyComponents = new List<CAD_Component>();
        }

        public String Make { get; set; } = String.Empty;

        public String Model { get; set; } = String.Empty;

        public GearTypeEnum MyType { get; set; }

        public Aircraft? MyAircraft { get; set; }

        public List<Wheel> MyWheels { get; }

        public List<Tire> MyTires { get; }

        public List<StructuralElement> TorqueLinks { get; }

        public StructuralElement? DragBrace { get; set; }

        public StructuralElement? OleoStrut { get; set; }

        public StructuralElement? SideBrace { get; set; }

        public StructuralElement? TorqueLink { get; set; }

        public List<Fastener> MyFasteners { get; }

        public List<Structure.Bearing> MyBearings { get; }

        public CAD_Model? MyCAD_Model { get; set; }

        public CAD_Assembly? MyAssembly { get; set; }

        public List<CAD_Component> MyComponents { get; }

        public SE_System? MySoI { get; set; }

        public SE_System? MySoS { get; set; }
    }
}

