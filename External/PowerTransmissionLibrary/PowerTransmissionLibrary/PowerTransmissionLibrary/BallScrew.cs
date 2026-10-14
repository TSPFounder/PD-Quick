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
    public class BallScrew : SE_System
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private BallScrewTypeEnum _BallScrewType;
        private AccuracyClassEnum _AccuracyClass;
        //
        //  Parameters
        private CAD_Parameter _DynamicLoadRating;        //  lbf (Ca)
        private CAD_Parameter _StaticLoadRating;         //  lbf (C0a)
        private CAD_Parameter _MaxRPM;                   //  RPM
        private CAD_Parameter _MaxLinearSpeed;            //  in/s
        private CAD_Parameter _Efficiency;               //  percentage (typically 90%+)
        private CAD_Parameter _Backlash;                 //  in
        private CAD_Parameter _Preload;                  //  lbf
        private CAD_Parameter _AxialRigidity;            //  lbf/in
        private CAD_Parameter _Weight;                   //  lbs
        //
        //  Lead & Pitch
        private CAD_Dimension _Lead;                     //  in (linear travel per revolution)
        private CAD_Dimension _Pitch;                    //  in (distance between threads)
        private int _NumberOfStarts;
        //
        //  Screw Dimensions
        private CAD_Dimension _NominalDiameter;
        private CAD_Dimension _RootDiameter;
        private CAD_Dimension _BallCircleDiameter;
        private CAD_Dimension _ScrewLength;
        private CAD_Dimension _ThreadLength;
        //
        //  Nut Dimensions
        private CAD_Dimension _NutOuterDiameter;
        private CAD_Dimension _NutLength;
        private CAD_Dimension _NutFlangeDiameter;
        private CAD_Dimension _NutFlangeThickness;
        //
        //  Ball
        private CAD_Dimension _BallDiameter;
        private int _NumberOfBallsPerCircuit;
        private int _NumberOfCircuits;
        //
        //  Travel
        private CAD_Dimension _MaxStroke;
        private double _CurrentPosition;                 //  in
        //
        //  Booleans
        private Boolean _IsPreloaded;
        private Boolean _IsRightHand;
        private Boolean _HasWiper;
        private Boolean _IsGroundFinish;
        //
        //  Material
        private Material _ScrewMaterial;
        private Material _NutMaterial;
        private Material _BallMaterial;
        //
        //  Support Bearings
        private Bearing _FixedEndBearing;
        private Bearing _SupportEndBearing;
        private List<Bearing> _MyBearings;
        //
        //  Fastener
        private Fastener _MyFastener;
        //
        //  Mounting Hole
        private CAD_Hole _MountingHole;
        //
        //  Cross Section
        private CAD_Sketch _MyCrossSection;


        //  ENUMERATIONS
        public enum BallScrewTypeEnum
        {
            PrecisionGround = 0, Rolled, Miniature, LargeLoad, Other
        }
        public enum AccuracyClassEnum
        {
            C0 = 0, C1, C3, C5, C7, C10
        }


        //  CONSTRUCTOR
        public BallScrew()
        {
            _MyBearings = new List<Bearing>();
            _NumberOfStarts = 1;
            _NumberOfBallsPerCircuit = 0;
            _NumberOfCircuits = 0;
            _IsPreloaded = false;
            _IsRightHand = true;
            _HasWiper = false;
            _IsGroundFinish = false;
            _CurrentPosition = 0;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public BallScrewTypeEnum BallScrewType { get => _BallScrewType; set => _BallScrewType = value; }
        public AccuracyClassEnum AccuracyClass { get => _AccuracyClass; set => _AccuracyClass = value; }
        //
        //  Parameters
        public CAD_Parameter DynamicLoadRating { get => _DynamicLoadRating; set => _DynamicLoadRating = value; }
        public CAD_Parameter StaticLoadRating { get => _StaticLoadRating; set => _StaticLoadRating = value; }
        public CAD_Parameter MaxRPM { get => _MaxRPM; set => _MaxRPM = value; }
        public CAD_Parameter MaxLinearSpeed { get => _MaxLinearSpeed; set => _MaxLinearSpeed = value; }
        public CAD_Parameter Efficiency { get => _Efficiency; set => _Efficiency = value; }
        public CAD_Parameter Backlash { get => _Backlash; set => _Backlash = value; }
        public CAD_Parameter Preload { get => _Preload; set => _Preload = value; }
        public CAD_Parameter AxialRigidity { get => _AxialRigidity; set => _AxialRigidity = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        //
        //  Lead & Pitch
        public CAD_Dimension Lead { get => _Lead; set => _Lead = value; }
        public CAD_Dimension Pitch { get => _Pitch; set => _Pitch = value; }
        public int NumberOfStarts { get => _NumberOfStarts; set => _NumberOfStarts = value; }
        //
        //  Screw Dimensions
        public CAD_Dimension NominalDiameter { get => _NominalDiameter; set => _NominalDiameter = value; }
        public CAD_Dimension RootDiameter { get => _RootDiameter; set => _RootDiameter = value; }
        public CAD_Dimension BallCircleDiameter { get => _BallCircleDiameter; set => _BallCircleDiameter = value; }
        public CAD_Dimension ScrewLength { get => _ScrewLength; set => _ScrewLength = value; }
        public CAD_Dimension ThreadLength { get => _ThreadLength; set => _ThreadLength = value; }
        //
        //  Nut Dimensions
        public CAD_Dimension NutOuterDiameter { get => _NutOuterDiameter; set => _NutOuterDiameter = value; }
        public CAD_Dimension NutLength { get => _NutLength; set => _NutLength = value; }
        public CAD_Dimension NutFlangeDiameter { get => _NutFlangeDiameter; set => _NutFlangeDiameter = value; }
        public CAD_Dimension NutFlangeThickness { get => _NutFlangeThickness; set => _NutFlangeThickness = value; }
        //
        //  Ball
        public CAD_Dimension BallDiameter { get => _BallDiameter; set => _BallDiameter = value; }
        public int NumberOfBallsPerCircuit { get => _NumberOfBallsPerCircuit; set => _NumberOfBallsPerCircuit = value; }
        public int NumberOfCircuits { get => _NumberOfCircuits; set => _NumberOfCircuits = value; }
        //
        //  Travel
        public CAD_Dimension MaxStroke { get => _MaxStroke; set => _MaxStroke = value; }
        public double CurrentPosition { get => _CurrentPosition; set => _CurrentPosition = value; }
        //
        //  Booleans
        public Boolean IsPreloaded { get => _IsPreloaded; set => _IsPreloaded = value; }
        public Boolean IsRightHand { get => _IsRightHand; set => _IsRightHand = value; }
        public Boolean HasWiper { get => _HasWiper; set => _HasWiper = value; }
        public Boolean IsGroundFinish { get => _IsGroundFinish; set => _IsGroundFinish = value; }
        //
        //  Material
        public Material ScrewMaterial { get => _ScrewMaterial; set => _ScrewMaterial = value; }
        public Material NutMaterial { get => _NutMaterial; set => _NutMaterial = value; }
        public Material BallMaterial { get => _BallMaterial; set => _BallMaterial = value; }
        //
        //  Support Bearings
        public Bearing FixedEndBearing { get => _FixedEndBearing; set => _FixedEndBearing = value; }
        public Bearing SupportEndBearing { get => _SupportEndBearing; set => _SupportEndBearing = value; }
        public List<Bearing> MyBearings { get => _MyBearings; set => _MyBearings = value; }
        //
        //  Fastener
        public Fastener MyFastener { get => _MyFastener; set => _MyFastener = value; }
        //
        //  Mounting Hole
        public CAD_Hole MountingHole { get => _MountingHole; set => _MountingHole = value; }
        //
        //  Cross Section
        public CAD_Sketch MyCrossSection { get => _MyCrossSection; set => _MyCrossSection = value; }


        //  METHODS
        //
        //  Linear travel (in): d = n_rev * lead
        public double CalculateLinearTravel(double revolutions, double lead) => revolutions * lead;
        //
        //  Linear speed (in/s): v = (n * lead) / 60
        public double CalculateLinearSpeed(double rpm, double lead) => (rpm * lead) / 60.0;
        //
        //  Required RPM: n = (60 * v) / lead
        public double CalculateRequiredRPM(double linearSpeed, double lead) =>
            lead == 0 ? 0 : (60.0 * linearSpeed) / lead;
        //
        //  Required revolutions: n_rev = d / lead
        public double CalculateRequiredRevolutions(double linearDistance, double lead) =>
            lead == 0 ? 0 : linearDistance / lead;
        //
        //  Driving torque (lb-in): T = (F * lead) / (2pi * eta)
        public double CalculateDrivingTorque(double axialForce, double lead, double efficiency) =>
            efficiency == 0 ? 0 : (axialForce * lead) / (2.0 * Math.PI * efficiency);
        //
        //  Backdriving torque (lb-in): T = (F * lead * eta) / (2pi)
        public double CalculateBackdrivingTorque(double axialForce, double lead, double efficiency) =>
            (axialForce * lead * efficiency) / (2.0 * Math.PI);
        //
        //  Axial force (lbf): F = (2pi * eta * T) / lead
        public double CalculateAxialForce(double torque, double lead, double efficiency) =>
            lead == 0 ? 0 : (2.0 * Math.PI * efficiency * torque) / lead;
        //
        //  Efficiency: eta = tan(alpha) / tan(alpha + phi)
        public double CalculateEfficiency(double leadAngleRad, double frictionAngleRad)
        {
            double denominator = Math.Tan(leadAngleRad + frictionAngleRad);
            if (denominator == 0) return 0;
            return Math.Tan(leadAngleRad) / denominator;
        }
        //
        //  Lead angle (rad): alpha = atan(lead / (pi * d))
        public double CalculateLeadAngle(double lead, double ballCircleDiameter) =>
            ballCircleDiameter == 0 ? 0 : Math.Atan(lead / (Math.PI * ballCircleDiameter));
        //
        //  Lead from pitch: lead = pitch * starts
        public double CalculateLead(double pitch, int numberOfStarts) => pitch * numberOfStarts;
        //
        //  Critical speed (RPM): N_cr = (f * d_root * 10^7) / L²
        public double CalculateCriticalSpeed(double endFixityFactor, double rootDiameter,
            double unsupportedLength) =>
            unsupportedLength == 0 ? 0 :
            (endFixityFactor * rootDiameter * 1e7) / (unsupportedLength * unsupportedLength);
        //
        //  Column buckling load (lbf): P_cr = (f * pi² * E * I) / L²
        public double CalculateColumnBucklingLoad(double endFixityFactor, double elasticModulus,
            double rootDiameter, double unsupportedLength)
        {
            if (unsupportedLength == 0) return 0;
            double momentOfInertia = Math.PI * Math.Pow(rootDiameter, 4) / 64.0;
            return (endFixityFactor * Math.PI * Math.PI * elasticModulus * momentOfInertia) /
                (unsupportedLength * unsupportedLength);
        }
        //
        //  Service life (revolutions): L = (Ca / Fa)³ * 10⁶
        public double CalculateServiceLifeRevolutions(double dynamicLoadRating, double axialLoad) =>
            axialLoad == 0 ? 0 : Math.Pow(dynamicLoadRating / axialLoad, 3) * 1e6;
        //
        //  Service life (hours): Lh = L_rev / (60 * n)
        public double CalculateServiceLifeInHours(double serviceLifeRevolutions, double rpm) =>
            rpm == 0 ? 0 : serviceLifeRevolutions / (60.0 * rpm);
        //
        //  Service life distance (in): L_dist = L_rev * lead
        public double CalculateServiceLifeDistance(double serviceLifeRevolutions, double lead) =>
            serviceLifeRevolutions * lead;
        //
        //  DN value: DN = nominal_dia_mm * RPM
        public double CalculateDN(double nominalDiameterMM, double rpm) => nominalDiameterMM * rpm;
        //
        //  Transmitted power (HP): P = (F * v) / 6600
        public double CalculatePowerTransmitted(double axialForce, double linearSpeed) =>
            (axialForce * linearSpeed) / 6600.0;
        //
        //  Backdriveable when efficiency > 50%
        public Boolean IsBackdriveable(double efficiency) => efficiency > 0.50;
        //
        public void AddBearing(Bearing bearing) => _MyBearings.Add(bearing);
        //
        //  Speed limit check (typically operate below 80% of critical speed)
        public Boolean CheckSpeedLimit(double operatingRPM, double criticalSpeed,
            double safetyFactor) =>
            safetyFactor == 0 ? false : operatingRPM <= (criticalSpeed / safetyFactor);
        //
        public Boolean CheckBucklingLimit(double axialLoad, double bucklingLoad,
            double safetyFactor) =>
            safetyFactor == 0 ? false : axialLoad <= (bucklingLoad / safetyFactor);
        //
        public Boolean CheckStrokeLimit(double position, double maxStroke) =>
            Math.Abs(position) <= maxStroke;
    }
}
