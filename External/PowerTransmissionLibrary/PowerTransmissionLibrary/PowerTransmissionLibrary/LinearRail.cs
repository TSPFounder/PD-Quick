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
    public class LinearRail : StructuralElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private LinearRailTypeEnum _LinearRailType;
        private LinearRailProfileEnum _LinearRailProfile;
        //
        //  Parameters
        private CAD_Parameter _DynamicLoadRating;        //  lbf (C)
        private CAD_Parameter _StaticLoadRating;         //  lbf (C0)
        private CAD_Parameter _MaxLinearSpeed;           //  in/s
        private CAD_Parameter _MaxAcceleration;          //  in/s²
        private CAD_Parameter _CoefficientOfFriction;
        private CAD_Parameter _Preload;                  //  lbf
        private CAD_Parameter _Weight;                   //  lbs (rail only)
        private CAD_Parameter _CarriageWeight;           //  lbs (per carriage)
        //
        //  Accuracy
        private AccuracyClassEnum _AccuracyClass;
        //
        //  Rail Dimensions
        private CAD_Dimension _RailLength;
        private CAD_Dimension _RailWidth;
        private CAD_Dimension _RailHeight;
        //
        //  Carriage Dimensions
        private CAD_Dimension _CarriageLength;
        private CAD_Dimension _CarriageWidth;
        private CAD_Dimension _CarriageHeight;
        //
        //  Mounting
        private CAD_Dimension _BoltHoleSpacing;
        private CAD_Dimension _BoltHoleDiameter;
        //
        //  Travel
        private CAD_Dimension _MaxStroke;
        private double _CurrentPosition;                 //  in
        //
        //  Carriage Count
        private int _NumberOfCarriages;
        //
        //  Booleans
        private Boolean _IsPreloaded;
        private Boolean _IsCorrosionResistant;
        private Boolean _HasDustCover;
        private Boolean _HasEndSeal;
        //
        //  Material
        private Material _RailMaterial;
        private Material _CarriageMaterial;
        //
        //  Fastener
        private Fastener _MyFastener;
        //
        //  Mounting Holes
        private CAD_Hole _MountingHole;
        private List<CAD_Hole> _MountingHoles;
        //
        //  Cross Section
        private CAD_Sketch _MyCrossSection;


        //  ENUMERATIONS
        public enum LinearRailTypeEnum
        {
            BallType = 0, RollerType, CagedBall, Miniature, Wide, Other
        }
        public enum LinearRailProfileEnum
        {
            Square = 0, Flanged, LowProfile, Other
        }
        public enum AccuracyClassEnum
        {
            Normal = 0, High, Precision, SuperPrecision
        }


        //  CONSTRUCTOR
        public LinearRail()
        {
            _MountingHoles = new List<CAD_Hole>();
            _NumberOfCarriages = 1;
            _IsPreloaded = false;
            _IsCorrosionResistant = false;
            _HasDustCover = false;
            _HasEndSeal = false;
            _CurrentPosition = 0;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public LinearRailTypeEnum LinearRailType { get => _LinearRailType; set => _LinearRailType = value; }
        public LinearRailProfileEnum LinearRailProfile { get => _LinearRailProfile; set => _LinearRailProfile = value; }
        //
        //  Parameters
        public CAD_Parameter DynamicLoadRating { get => _DynamicLoadRating; set => _DynamicLoadRating = value; }
        public CAD_Parameter StaticLoadRating { get => _StaticLoadRating; set => _StaticLoadRating = value; }
        public CAD_Parameter MaxLinearSpeed { get => _MaxLinearSpeed; set => _MaxLinearSpeed = value; }
        public CAD_Parameter MaxAcceleration { get => _MaxAcceleration; set => _MaxAcceleration = value; }
        public CAD_Parameter CoefficientOfFriction { get => _CoefficientOfFriction; set => _CoefficientOfFriction = value; }
        public CAD_Parameter Preload { get => _Preload; set => _Preload = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        public CAD_Parameter CarriageWeight { get => _CarriageWeight; set => _CarriageWeight = value; }
        //
        //  Accuracy
        public AccuracyClassEnum AccuracyClass { get => _AccuracyClass; set => _AccuracyClass = value; }
        //
        //  Rail Dimensions
        public CAD_Dimension RailLength { get => _RailLength; set => _RailLength = value; }
        public CAD_Dimension RailWidth { get => _RailWidth; set => _RailWidth = value; }
        public CAD_Dimension RailHeight { get => _RailHeight; set => _RailHeight = value; }
        //
        //  Carriage Dimensions
        public CAD_Dimension CarriageLength { get => _CarriageLength; set => _CarriageLength = value; }
        public CAD_Dimension CarriageWidth { get => _CarriageWidth; set => _CarriageWidth = value; }
        public CAD_Dimension CarriageHeight { get => _CarriageHeight; set => _CarriageHeight = value; }
        //
        //  Mounting
        public CAD_Dimension BoltHoleSpacing { get => _BoltHoleSpacing; set => _BoltHoleSpacing = value; }
        public CAD_Dimension BoltHoleDiameter { get => _BoltHoleDiameter; set => _BoltHoleDiameter = value; }
        //
        //  Travel
        public CAD_Dimension MaxStroke { get => _MaxStroke; set => _MaxStroke = value; }
        public double CurrentPosition { get => _CurrentPosition; set => _CurrentPosition = value; }
        //
        //  Carriage Count
        public int NumberOfCarriages { get => _NumberOfCarriages; set => _NumberOfCarriages = value; }
        //
        //  Booleans
        public Boolean IsPreloaded { get => _IsPreloaded; set => _IsPreloaded = value; }
        public Boolean IsCorrosionResistant { get => _IsCorrosionResistant; set => _IsCorrosionResistant = value; }
        public Boolean HasDustCover { get => _HasDustCover; set => _HasDustCover = value; }
        public Boolean HasEndSeal { get => _HasEndSeal; set => _HasEndSeal = value; }
        //
        //  Material
        public Material RailMaterial { get => _RailMaterial; set => _RailMaterial = value; }
        public Material CarriageMaterial { get => _CarriageMaterial; set => _CarriageMaterial = value; }
        //
        //  Fastener
        public Fastener MyFastener { get => _MyFastener; set => _MyFastener = value; }
        //
        //  Mounting Holes
        public CAD_Hole MountingHole { get => _MountingHole; set => _MountingHole = value; }
        public List<CAD_Hole> MountingHoles { get => _MountingHoles; set => _MountingHoles = value; }
        //
        //  Cross Section
        public CAD_Sketch MyCrossSection { get => _MyCrossSection; set => _MyCrossSection = value; }


        //  METHODS
        //
        //  Service life (km): L = (C/P)^p * 50
        public double CalculateServiceLifeKm(double dynamicLoadRating, double equivalentLoad,
            Boolean isBallType)
        {
            if (equivalentLoad == 0) return 0;
            double exponent = isBallType ? 3.0 : 10.0 / 3.0;
            return Math.Pow(dynamicLoadRating / equivalentLoad, exponent) * 50.0;
        }
        //
        //  Service life (hours) from km, stroke (in), and cycles per minute
        public double CalculateServiceLifeInHours(double serviceLifeKm, double strokeIn,
            double cyclesPerMinute)
        {
            if (strokeIn == 0 || cyclesPerMinute == 0) return 0;
            double totalDistancePerHour = 2.0 * strokeIn * cyclesPerMinute * 60.0;
            double totalLifeInches = serviceLifeKm * 1000.0 * 1000.0 / 25.4;
            return totalLifeInches / totalDistancePerHour;
        }
        //
        //  Equivalent load: P = Fr + Fm
        public double CalculateEquivalentLoad(double radialLoad, double equivalentMomentLoad) =>
            radialLoad + equivalentMomentLoad;
        //
        //  Static safety factor: fs = C0 / P0
        public double CalculateStaticSafetyFactor(double staticLoadRating, double maxStaticLoad) =>
            maxStaticLoad == 0 ? 0 : staticLoadRating / maxStaticLoad;
        //
        //  Friction force (lbf): Ff = mu * (load + preload)
        public double CalculateFrictionForce(double frictionCoefficient, double appliedLoad,
            double preload) =>
            frictionCoefficient * (appliedLoad + preload);
        //
        //  Total driving force (lbf): F = F_load + F_friction + F_accel + F_gravity
        public double CalculateDrivingForce(double externalLoad, double frictionForce,
            double totalMass, double acceleration, double inclineAngleRad)
        {
            double accelForce = totalMass * acceleration;
            double gravityForce = totalMass * 386.09 * Math.Sin(inclineAngleRad);
            return externalLoad + frictionForce + accelForce + gravityForce;
        }
        //
        //  Acceleration force (lbf): F = (W/g) * a
        public double CalculateAccelerationForce(double weight, double acceleration) =>
            (weight / 386.09) * acceleration;
        //
        //  Effective stroke (in): stroke = L_rail - L_carriage
        public double CalculateEffectiveStroke(double railLength, double carriageLength)
        {
            double stroke = railLength - carriageLength;
            return stroke > 0 ? stroke : 0;
        }
        //
        //  Moment load (lb-in): M = F * d
        public double CalculateMomentLoad(double appliedForce, double offsetDistance) =>
            appliedForce * offsetDistance;
        //
        public void AddMountingHole(CAD_Hole hole) => _MountingHoles.Add(hole);
        //
        public Boolean CheckLoadLimit(double appliedLoad, double staticLoadRating) => appliedLoad <= staticLoadRating;
        public Boolean CheckSpeedLimit(double operatingSpeed, double maxSpeed) => operatingSpeed <= maxSpeed;
        public Boolean CheckStrokeLimit(double position, double maxStroke) => Math.Abs(position) <= maxStroke;
    }
}
