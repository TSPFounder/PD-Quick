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
using Electrical;

namespace PowerTransmission
{
    public class Tire : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        private String _SizeDesignation;                 //  e.g. "P225/65R17"
        //
        //  Type
        private TireTypeEnum _TireType;
        private TireConstructionEnum _TireConstruction;
        //
        //  Parameters
        private CAD_Parameter _MaxLoadRating;            //  lbs
        private CAD_Parameter _MaxSpeedRating;           //  mph
        private CAD_Parameter _InflationPressure;        //  psi
        private CAD_Parameter _RollingResistanceCoefficient;
        private CAD_Parameter _LongitudinalFrictionCoefficient;
        private CAD_Parameter _LateralFrictionCoefficient;
        private CAD_Parameter _CorneringStiffness;       //  lb/rad
        private CAD_Parameter _VerticalSpringRate;       //  lb/in
        private CAD_Parameter _Weight;                   //  lbs
        //
        //  UTQG Ratings
        private int _TreadwearRating;
        private String _TractionRating;                  //  AA, A, B, C
        private String _TemperatureRating;               //  A, B, C
        //
        //  Load & Speed Index
        private int _LoadIndex;
        private String _SpeedRating;                     //  letter code (S, T, H, V, W, Y, Z)
        //
        //  Dimensions
        private CAD_Dimension _SectionWidth;
        private CAD_Dimension _OverallDiameter;
        private CAD_Dimension _RimDiameter;
        private CAD_Dimension _SidewallHeight;
        private CAD_Dimension _TreadWidth;
        private CAD_Dimension _TreadDepth;
        private CAD_Dimension _LoadedRadius;
        private CAD_Dimension _RollingCircumference;
        //
        //  Aspect Ratio
        private double _AspectRatio;                     //  percentage (sidewall height / section width)
        //
        //  Wear
        private double _CurrentTreadDepth;               //  in (remaining)
        private double _MinimumTreadDepth;               //  in (legal minimum, typically 2/32")
        //
        //  Booleans
        private Boolean _IsPneumatic;
        private Boolean _IsRadial;
        private Boolean _IsRunFlat;
        private Boolean _IsDirectional;
        private Boolean _HasTPMS;
        //
        //  Material
        private Material _TreadMaterial;
        private Material _SidewallMaterial;
        private Material _CarcassMaterial;
        //
        //  Fastener
        private Fastener _MyFastener;
        //
        //  Cross Section
        private CAD_Sketch _MyCrossSection;


        //  ENUMERATIONS
        public enum TireTypeEnum
        {
            AllSeason = 0, Summer, Winter, AllTerrain, MudTerrain,
            Performance, Touring, Commercial, Solid, Other
        }
        public enum TireConstructionEnum
        {
            Radial = 0, BiasPly, BiasBelted, Solid, Other
        }


        //  CONSTRUCTOR
        public Tire()
        {
            _IsPneumatic = true;
            _IsRadial = true;
            _IsRunFlat = false;
            _IsDirectional = false;
            _HasTPMS = false;
            _AspectRatio = 0;
            _CurrentTreadDepth = 0;
            _MinimumTreadDepth = 0.0625;  //  2/32 in
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        public String SizeDesignation { get => _SizeDesignation; set => _SizeDesignation = value; }
        //
        //  Type
        public TireTypeEnum TireType { get => _TireType; set => _TireType = value; }
        public TireConstructionEnum TireConstruction { get => _TireConstruction; set => _TireConstruction = value; }
        //
        //  Parameters
        public CAD_Parameter MaxLoadRating { get => _MaxLoadRating; set => _MaxLoadRating = value; }
        public CAD_Parameter MaxSpeedRating { get => _MaxSpeedRating; set => _MaxSpeedRating = value; }
        public CAD_Parameter InflationPressure { get => _InflationPressure; set => _InflationPressure = value; }
        public CAD_Parameter RollingResistanceCoefficient { get => _RollingResistanceCoefficient; set => _RollingResistanceCoefficient = value; }
        public CAD_Parameter LongitudinalFrictionCoefficient { get => _LongitudinalFrictionCoefficient; set => _LongitudinalFrictionCoefficient = value; }
        public CAD_Parameter LateralFrictionCoefficient { get => _LateralFrictionCoefficient; set => _LateralFrictionCoefficient = value; }
        public CAD_Parameter CorneringStiffness { get => _CorneringStiffness; set => _CorneringStiffness = value; }
        public CAD_Parameter VerticalSpringRate { get => _VerticalSpringRate; set => _VerticalSpringRate = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        //
        //  UTQG Ratings
        public int TreadwearRating { get => _TreadwearRating; set => _TreadwearRating = value; }
        public String TractionRating { get => _TractionRating; set => _TractionRating = value; }
        public String TemperatureRating { get => _TemperatureRating; set => _TemperatureRating = value; }
        //
        //  Load & Speed Index
        public int LoadIndex { get => _LoadIndex; set => _LoadIndex = value; }
        public String SpeedRating { get => _SpeedRating; set => _SpeedRating = value; }
        //
        //  Dimensions
        public CAD_Dimension SectionWidth { get => _SectionWidth; set => _SectionWidth = value; }
        public CAD_Dimension OverallDiameter { get => _OverallDiameter; set => _OverallDiameter = value; }
        public CAD_Dimension RimDiameter { get => _RimDiameter; set => _RimDiameter = value; }
        public CAD_Dimension SidewallHeight { get => _SidewallHeight; set => _SidewallHeight = value; }
        public CAD_Dimension TreadWidth { get => _TreadWidth; set => _TreadWidth = value; }
        public CAD_Dimension TreadDepth { get => _TreadDepth; set => _TreadDepth = value; }
        public CAD_Dimension LoadedRadius { get => _LoadedRadius; set => _LoadedRadius = value; }
        public CAD_Dimension RollingCircumference { get => _RollingCircumference; set => _RollingCircumference = value; }
        //
        //  Aspect Ratio
        public double AspectRatio { get => _AspectRatio; set => _AspectRatio = value; }
        //
        //  Wear
        public double CurrentTreadDepth { get => _CurrentTreadDepth; set => _CurrentTreadDepth = value; }
        public double MinimumTreadDepth { get => _MinimumTreadDepth; set => _MinimumTreadDepth = value; }
        //
        //  Booleans
        public Boolean IsPneumatic { get => _IsPneumatic; set => _IsPneumatic = value; }
        public Boolean IsRadial { get => _IsRadial; set => _IsRadial = value; }
        public Boolean IsRunFlat { get => _IsRunFlat; set => _IsRunFlat = value; }
        public Boolean IsDirectional { get => _IsDirectional; set => _IsDirectional = value; }
        public Boolean HasTPMS { get => _HasTPMS; set => _HasTPMS = value; }
        //
        //  Material
        public Material TreadMaterial { get => _TreadMaterial; set => _TreadMaterial = value; }
        public Material SidewallMaterial { get => _SidewallMaterial; set => _SidewallMaterial = value; }
        public Material CarcassMaterial { get => _CarcassMaterial; set => _CarcassMaterial = value; }
        //
        //  Fastener
        public Fastener MyFastener { get => _MyFastener; set => _MyFastener = value; }
        //
        //  Cross Section
        public CAD_Sketch MyCrossSection { get => _MyCrossSection; set => _MyCrossSection = value; }


        //  METHODS
        //
        //  Sidewall height (in): H = W * (AR / 100)
        public double CalculateSidewallHeight(double sectionWidth, double aspectRatio) =>
            sectionWidth * (aspectRatio / 100.0);
        //
        //  Overall diameter (in): D = d_rim + 2 * W * (AR / 100)
        public double CalculateOverallDiameter(double rimDiameter, double sectionWidth,
            double aspectRatio) =>
            rimDiameter + 2.0 * CalculateSidewallHeight(sectionWidth, aspectRatio);
        //
        //  Free rolling radius (in): R = D / 2
        public double CalculateFreeRollingRadius(double overallDiameter) => overallDiameter / 2.0;
        //
        //  Loaded radius (in): R_loaded = R_free - delta
        public double CalculateLoadedRadius(double freeRadius, double deflection) =>
            freeRadius - deflection;
        //
        //  Tire deflection (in): delta = F / k
        public double CalculateDeflection(double verticalLoad, double verticalSpringRate) =>
            verticalSpringRate == 0 ? 0 : verticalLoad / verticalSpringRate;
        //
        //  Rolling circumference (in): C = 2 * pi * R_eff
        public double CalculateRollingCircumference(double effectiveRollingRadius) =>
            2.0 * Math.PI * effectiveRollingRadius;
        //
        //  Vehicle speed (mph): v = (RPM * C) / 1056
        public double CalculateVehicleSpeed(double wheelRPM, double effectiveRollingRadius) =>
            (wheelRPM * CalculateRollingCircumference(effectiveRollingRadius)) / 1056.0;
        //
        //  Wheel RPM from speed (mph): RPM = (v * 1056) / C
        public double CalculateWheelRPM(double vehicleSpeedMPH, double effectiveRollingRadius)
        {
            double circumference = CalculateRollingCircumference(effectiveRollingRadius);
            if (circumference == 0) return 0;
            return (vehicleSpeedMPH * 1056.0) / circumference;
        }
        //
        //  Rolling resistance (lbf): F_rr = Crr * W
        public double CalculateRollingResistance(double rollingResistanceCoefficient,
            double verticalLoad) =>
            rollingResistanceCoefficient * verticalLoad;
        //
        //  Rolling resistance power loss (HP): P = (F_rr * v) / 375
        public double CalculateRollingResistancePowerLoss(double rollingResistanceForce,
            double vehicleSpeedMPH) =>
            (rollingResistanceForce * vehicleSpeedMPH) / 375.0;
        //
        //  Longitudinal traction force (lbf): F = mu * Fn
        public double CalculateTractionForce(double frictionCoefficient, double normalLoad) =>
            frictionCoefficient * normalLoad;
        //
        //  Lateral force, linear model (lbf): F_lat = C_alpha * alpha
        public double CalculateLateralForce(double corneringStiffness, double slipAngleRad) =>
            corneringStiffness * slipAngleRad;
        //
        //  Longitudinal slip ratio: s = (V_wheel - V_vehicle) / V_vehicle
        public double CalculateSlipRatio(double wheelSpeed, double vehicleSpeed) =>
            vehicleSpeed == 0 ? 0 : (wheelSpeed - vehicleSpeed) / vehicleSpeed;
        //
        //  Contact patch area (in²): A = F / P
        public double CalculateContactPatchArea(double verticalLoad, double inflationPressure) =>
            inflationPressure == 0 ? 0 : verticalLoad / inflationPressure;
        //
        //  Centrifugal tread force (lbf): F_c = (W/g) * R * omega²
        public double CalculateCentrifugalForce(double treadWeight, double radius,
            double angularVelocityRadPerSec) =>
            (treadWeight / 386.09) * radius * angularVelocityRadPerSec * angularVelocityRadPerSec;
        //
        //  Revolutions per mile: 63360 / C
        public double CalculateRevolutionsPerMile(double rollingCircumference) =>
            rollingCircumference == 0 ? 0 : 63360.0 / rollingCircumference;
        //
        //  Tread life remaining (%): ((current - min) / (original - min)) * 100
        public double CalculateTreadLifeRemaining(double currentDepth, double originalDepth,
            double minimumDepth)
        {
            double usableRange = originalDepth - minimumDepth;
            if (usableRange <= 0) return 0;
            double remaining = currentDepth - minimumDepth;
            if (remaining < 0) return 0;
            return (remaining / usableRange) * 100.0;
        }
        //
        public Boolean CheckTreadDepth() => _CurrentTreadDepth >= _MinimumTreadDepth;
        public Boolean CheckLoadLimit(double verticalLoad, double maxLoadRating) => verticalLoad <= maxLoadRating;
        public Boolean CheckSpeedLimit(double vehicleSpeedMPH, double maxSpeedRating) => vehicleSpeedMPH <= maxSpeedRating;
    }
}
