using Boom = Structure.Boom;
using Structure;
﻿using System;
using System.Collections.Generic;
using CAD;
using Mathematics;
using SE_Library;
using PowerTransmission;
using Structures;

namespace AircraftObjects
{
    public class Aircraft : SE_System
    {
        public enum AircraftTypeEnum
        {
            FixedWing = 0,
            SwingWing,
            Helicopter,
            Quadcopter,
            Multicopter
        }

        public enum PropulsionTypeEnum
        {
            Propeller = 0,
            Jet,
            Tiltrotor,
            DuctedFan,
            Rocket,
            Multi,
            Other
        }

        public Aircraft()
        {
            MyCAD_Model = new CAD_Model();
            LeftWing = new Wing();
            RightWing = new Wing();
            MyFuselage = new Fuselage();
            MyCanard = new Canard();
            MySoI = new SE_System();
            MySoS = new SE_System();

            HorizontalStabilizers = new List<HorizontalStabilizer>();
            VerticalStabilizers = new List<VerticalStabilizer>();
            VerticalFins = new List<VerticalFin>();
            MyLandingGears = new List<LandingGear>();
            MyPowerPlants = new List<PowerPlant>();
            MyBooms = new List<Boom>();
            MyControllers = new List<FlightController>();
            // SE_System initializes its SensorGroups collection.
            // SE_System initializes its Plants collection.
            CrossSectionAreas = new List<CAD_Parameter>();

            TotalWeight = new CAD_Parameter { MyParameterType = CAD_Parameter.ParameterType.Double };
            PayloadWeight = new CAD_Parameter { MyParameterType = CAD_Parameter.ParameterType.Double };
        }

        // Identification & configuration
        public AircraftTypeEnum MyType { get; set; }
        public PropulsionTypeEnum PropulsionType { get; set; }
        public Boolean IsManned { get; set; }

        // Dimensions
        public CAD_Dimension Length { get; set; } = new();
        public CAD_Dimension Height { get; set; } = new();
        public CAD_Dimension Wingspan { get; set; } = new();

        // Parameters
        public CAD_Parameter TotalWeight { get; set; }
        public CAD_Parameter PayloadWeight { get; set; }
        public List<CAD_Parameter> CrossSectionAreas { get; }

        // CAD
        public CAD_Model MyCAD_Model { get; set; }

        // Primary assemblies
        public Wing LeftWing { get; set; }
        public Wing RightWing { get; set; }
        public Fuselage MyFuselage { get; set; }
        public Canard MyCanard { get; set; }

        // Control surfaces / aero surfaces
        public List<VerticalStabilizer> VerticalStabilizers { get; }
        public List<HorizontalStabilizer> HorizontalStabilizers { get; }
        public List<VerticalFin> VerticalFins { get; }

        // Landing gear / booms
        public LandingGear? CurrentLandingGear { get; set; }
        public List<LandingGear> MyLandingGears { get; }
        public Boom? CurrentBoom { get; set; }
        public List<Boom> MyBooms { get; }

        // Propulsion
        public PowerPlant? CurrentPowerPlant { get; set; }
        public List<PowerPlant> MyPowerPlants { get; }

        // Electronics
        public FlightController? CurrentFlightController { get; set; }
        public List<FlightController> MyControllers { get; }

        // Systems engineering
        public SE_System MySoI { get; set; }
        public SE_System MySoS { get; set; }

        
    }
}

