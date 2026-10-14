using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System;
using SE_Library;
using CAD;
using Mathematics;
using Fluidics;
using Structures;

namespace PowerTransmission
{
    public class Bearing : SE_System
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private List<BearingTypeEnum> _BearingTypes;
        //
        //  Dimensions
        private CAD_Dimension _Width;
        private CAD_Dimension _ShaftHoleDiameter;
        private CAD_Dimension _HousingDiameter;
        private CAD_Dimension _RadialClearance;
        private CAD_Dimension _ContactAngle;
        //
        //  Physical Properties
        private CAD_Parameter _Weight;
        private Boolean _PermanentlyLubricated;
        private Boolean _ElectricallyInsulated;
        private Boolean _OneWay;
        private Boolean _ThrustBearing;
        private Boolean _MultipleBearingTypes;
        //
        //  Geometric Properties
        private Boolean _Tapered;
        private Boolean _HexBored;
        private Boolean _SelfAligning;
        private int _NumberOfRollingElements;
        //
        //  Performance
        private BearingLoadTypeEnum _LoadType;
        private CAD_Parameter _MaxSpeed;             //  RPM
        private CAD_Parameter _MaxLoad;              //  lbf
        private CAD_Parameter _DynamicLoadRating;    //  lbf (C)
        private CAD_Parameter _StaticLoadRating;     //  lbf (C0)
        private CAD_Parameter _FrictionCoefficient;
        private CAD_Parameter _Preload;              //  lbf
        //
        //  Lubrication
        private LubricationTypeEnum _LubricationType;
        //
        //  Operating Temperature
        private double _MinOperatingTemp;            //  °F
        private double _MaxOperatingTemp;            //  °F
        //
        //  Material
        private Material _MyMaterial;
        //
        //  Fastener
        private Fastener _MyFastener;
        //
        //  Connected Shaft
        private Shaft _MyShaft;
        //
        //  CAD Objects
        private CAD_Model _MyCAD_Model;
        private CAD_Assembly _MyAssembly;
        private List<CAD_Component> _MyComponents;
        private List<CAD_Sketch> _MyCrossSections;


        //  ENUMERATIONS
        public enum BearingTypeEnum
        {
            Plain = 0, Ball, Roller, Needle, Mounted
        }
        public enum BearingLoadTypeEnum
        {
            Standard = 0, High, LightDuty, Needle, Journal, Mounted
        }
        public enum LubricationTypeEnum
        {
            Grease = 0, Oil, Sealed, DryFilm, None
        }


        //  CONSTRUCTOR
        public Bearing()
        {
            _BearingTypes = new List<BearingTypeEnum>();
            _MyComponents = new List<CAD_Component>();
            _MyCrossSections = new List<CAD_Sketch>();
            _NumberOfRollingElements = 0;
            _MinOperatingTemp = -40.0;
            _MaxOperatingTemp = 250.0;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public List<BearingTypeEnum> BearingTypes { get => _BearingTypes; set => _BearingTypes = value; }
        //
        //  Dimensions
        public CAD_Dimension Width { get => _Width; set => _Width = value; }
        public CAD_Dimension ShaftHoleDiameter { get => _ShaftHoleDiameter; set => _ShaftHoleDiameter = value; }
        public CAD_Dimension HousingDiameter { get => _HousingDiameter; set => _HousingDiameter = value; }
        public CAD_Dimension RadialClearance { get => _RadialClearance; set => _RadialClearance = value; }
        public CAD_Dimension ContactAngle { get => _ContactAngle; set => _ContactAngle = value; }
        //
        //  Physical Properties
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        public Boolean PermanentlyLubricated { get => _PermanentlyLubricated; set => _PermanentlyLubricated = value; }
        public Boolean ElectricallyInsulated { get => _ElectricallyInsulated; set => _ElectricallyInsulated = value; }
        public Boolean OneWay { get => _OneWay; set => _OneWay = value; }
        public Boolean ThrustBearing { get => _ThrustBearing; set => _ThrustBearing = value; }
        public Boolean MultipleBearingTypes { get => _MultipleBearingTypes; set => _MultipleBearingTypes = value; }
        //
        //  Geometric Properties
        public Boolean Tapered { get => _Tapered; set => _Tapered = value; }
        public Boolean HexBored { get => _HexBored; set => _HexBored = value; }
        public Boolean SelfAligning { get => _SelfAligning; set => _SelfAligning = value; }
        public int NumberOfRollingElements { get => _NumberOfRollingElements; set => _NumberOfRollingElements = value; }
        //
        //  Performance
        public BearingLoadTypeEnum LoadType { get => _LoadType; set => _LoadType = value; }
        public CAD_Parameter MaxSpeed { get => _MaxSpeed; set => _MaxSpeed = value; }
        public CAD_Parameter MaxLoad { get => _MaxLoad; set => _MaxLoad = value; }
        public CAD_Parameter DynamicLoadRating { get => _DynamicLoadRating; set => _DynamicLoadRating = value; }
        public CAD_Parameter StaticLoadRating { get => _StaticLoadRating; set => _StaticLoadRating = value; }
        public CAD_Parameter FrictionCoefficient { get => _FrictionCoefficient; set => _FrictionCoefficient = value; }
        public CAD_Parameter Preload { get => _Preload; set => _Preload = value; }
        //
        //  Lubrication
        public LubricationTypeEnum LubricationType { get => _LubricationType; set => _LubricationType = value; }
        //
        //  Operating Temperature
        public double MinOperatingTemp { get => _MinOperatingTemp; set => _MinOperatingTemp = value; }
        public double MaxOperatingTemp { get => _MaxOperatingTemp; set => _MaxOperatingTemp = value; }
        //
        //  Material
        public Material MyMaterial { get => _MyMaterial; set => _MyMaterial = value; }
        //
        //  Fastener
        public Fastener MyFastener { get => _MyFastener; set => _MyFastener = value; }
        //
        //  Connected Shaft
        public Shaft MyShaft { get => _MyShaft; set => _MyShaft = value; }
        //
        //  CAD Objects
        public CAD_Model MyCAD_Model { get => _MyCAD_Model; set => _MyCAD_Model = value; }
        public CAD_Assembly MyAssembly { get => _MyAssembly; set => _MyAssembly = value; }
        public List<CAD_Component> MyComponents { get => _MyComponents; set => _MyComponents = value; }
        public List<CAD_Sketch> MyCrossSections { get => _MyCrossSections; set => _MyCrossSections = value; }


        //  METHODS
        //
        //  Basic rating life L10 (millions of revolutions): L10 = (C/P)^p
        public double CalculateBasicRatingLife(double dynamicLoadRating, double equivalentLoad,
            Boolean isBallBearing)
        {
            if (equivalentLoad == 0) return 0;
            double exponent = isBallBearing ? 3.0 : 10.0 / 3.0;
            return Math.Pow(dynamicLoadRating / equivalentLoad, exponent);
        }
        //
        //  Adjusted rating life: L10a = a1 * a2 * a3 * L10
        public double CalculateAdjustedRatingLife(double basicRatingLife, double reliabilityFactor,
            double materialFactor, double operatingConditionFactor) =>
            reliabilityFactor * materialFactor * operatingConditionFactor * basicRatingLife;
        //
        //  Life in hours: Lh = (L10 * 10⁶) / (60 * n)
        public double CalculateLifeInHours(double basicRatingLife, double rpm) =>
            rpm == 0 ? 0 : (basicRatingLife * 1000000.0) / (60.0 * rpm);
        //
        //  Equivalent dynamic load: P = X*Fr + Y*Fa
        public double CalculateEquivalentDynamicLoad(double radialLoad, double axialLoad,
            double radialFactor, double thrustFactor) =>
            (radialFactor * radialLoad) + (thrustFactor * axialLoad);
        //
        //  Equivalent static load: P0 = max(X0*Fr + Y0*Fa, Fr)
        public double CalculateEquivalentStaticLoad(double radialLoad, double axialLoad,
            double radialFactor, double thrustFactor) =>
            Math.Max((radialFactor * radialLoad) + (thrustFactor * axialLoad), radialLoad);
        //
        //  DN value: bore_mm * RPM
        public double CalculateDN(double boreDiameter, double rpm) => boreDiameter * rpm;
        //
        //  Friction torque (lb-in): M = mu * P * d / 2
        public double CalculateFrictionTorque(double frictionCoefficient, double bearingLoad,
            double boreDiameter) =>
            frictionCoefficient * bearingLoad * boreDiameter / 2.0;
        //
        //  Power loss (HP): P = (M * n) / 63025
        public double CalculatePowerLoss(double frictionTorque, double rpm) =>
            (frictionTorque * rpm) / 63025.0;
        //
        public Boolean CheckSpeedLimit(double operatingSpeed, double maxSpeed) => operatingSpeed <= maxSpeed;
        public Boolean CheckLoadLimit(double appliedLoad, double maxLoad) => appliedLoad <= maxLoad;
        public Boolean CheckTemperatureRange(double operatingTemp) => operatingTemp >= _MinOperatingTemp && operatingTemp <= _MaxOperatingTemp;
    }
}
