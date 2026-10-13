using System;
using System.Collections.Generic;
using CAD;
using SE_Library;

namespace CommonObjects
{
    public class Bearing
    {
        public enum BearingTypeEnum
        {
            Plain = 0,
            Ball,
            Roller,
            Needle,
            Mounted
        }

        public enum BearingLoadTypeEnum
        {
            Standard = 0,
            High,
            LightDuty,
            Needle,
            Journal,
            Mounted
        }

        public Bearing()
        {
            BearingTypes = new List<BearingTypeEnum>();
            MyComponents = new List<CAD_Component>();
            MyCrossSections = new List<CAD_Sketch>();
        }

        public String Name { get; set; } = String.Empty;

        public String Version { get; set; } = String.Empty;

        public List<BearingTypeEnum> BearingTypes { get; }

        public CAD_Dimension Width { get; set; } = new();

        public CAD_Dimension ShaftHoleDiameter { get; set; } = new();

        public CAD_Dimension HousingDiameter { get; set; } = new();

        public CAD_Parameter Weight { get; set; } = new();

        public Boolean PermanentlyLubricated { get; set; }

        public Boolean ElectricallyInsulated { get; set; }

        public Boolean OneWay { get; set; }

        public Boolean ThrustBearing { get; set; }

        public Boolean MultipleBearingTypes { get; set; }

        public Boolean Tapered { get; set; }

        public Boolean HexBored { get; set; }

        public Boolean SelfAligning { get; set; }

        public BearingLoadTypeEnum LoadType { get; set; }

        public CAD_Parameter MaxSpeed { get; set; } = new();

        public CAD_Parameter MaxLoad { get; set; } = new();

        public Material? MyMaterial { get; set; }

        public CAD_Model? MyCAD_Model { get; set; }

        public CAD_Assembly? MyAssembly { get; set; }

        public List<CAD_Component> MyComponents { get; }

        public List<CAD_Sketch> MyCrossSections { get; }

        public void ConfigurePerformance(BearingLoadTypeEnum loadType, CAD_Parameter maxLoad, CAD_Parameter maxSpeed)
        {
            LoadType = loadType;
            MaxLoad = maxLoad ?? throw new ArgumentNullException(nameof(maxLoad));
            MaxSpeed = maxSpeed ?? throw new ArgumentNullException(nameof(maxSpeed));
        }
    }
}
