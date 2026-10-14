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
    public class Pulley : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private PulleyTypeEnum _PulleyType;
        //
        //  Parameters
        private CAD_Parameter _MaxSpeed;                 //  RPM
        private CAD_Parameter _MaxLoad;                  //  lbf
        private CAD_Parameter _Weight;                   //  lbs
        private CAD_Parameter _CoefficientOfFriction;
        //
        //  Groove
        private int _NumberOfGrooves;
        private CAD_Dimension _GrooveAngle;              //  degrees
        private CAD_Dimension _GrooveDepth;
        private CAD_Dimension _GrooveWidth;
        //
        //  Dimensions
        private CAD_Dimension _OuterDiameter;
        private CAD_Dimension _PitchDiameter;
        private CAD_Dimension _BoreDiameter;
        private CAD_Dimension _FaceWidth;
        private CAD_Dimension _HubDiameter;
        private CAD_Dimension _HubLength;
        private CAD_Dimension _CrownHeight;
        //
        //  Booleans
        private Boolean _IsCrowned;
        private Boolean _IsIdler;
        private Boolean _HasKeyway;
        private Boolean _HasSetScrew;
        //
        //  Material
        private Material _MyMaterial;
        //
        //  Fastener
        private Fastener _MyFastener;
        //
        //  Mounting Hole
        private CAD_Hole _MountingHole;
        //
        //  Keyway
        private CAD_Dimension _KeywayWidth;
        private CAD_Dimension _KeywayDepth;
        //
        //  Connected Shaft
        private Shaft _MyShaft;
        //
        //  Belt
        private Belt _MyBelt;
        //
        //  Cross Section
        private CAD_Sketch _MyCrossSection;


        //  ENUMERATIONS
        public enum PulleyTypeEnum
        {
            VBelt = 0, Timing, Flat, Ribbed, Round, Idler, Other
        }


        //  CONSTRUCTOR
        public Pulley()
        {
            _NumberOfGrooves = 1;
            _IsCrowned = false;
            _IsIdler = false;
            _HasKeyway = false;
            _HasSetScrew = false;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public PulleyTypeEnum PulleyType { get => _PulleyType; set => _PulleyType = value; }
        //
        //  Parameters
        public CAD_Parameter MaxSpeed { get => _MaxSpeed; set => _MaxSpeed = value; }
        public CAD_Parameter MaxLoad { get => _MaxLoad; set => _MaxLoad = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        public CAD_Parameter CoefficientOfFriction { get => _CoefficientOfFriction; set => _CoefficientOfFriction = value; }
        //
        //  Groove
        public int NumberOfGrooves { get => _NumberOfGrooves; set => _NumberOfGrooves = value; }
        public CAD_Dimension GrooveAngle { get => _GrooveAngle; set => _GrooveAngle = value; }
        public CAD_Dimension GrooveDepth { get => _GrooveDepth; set => _GrooveDepth = value; }
        public CAD_Dimension GrooveWidth { get => _GrooveWidth; set => _GrooveWidth = value; }
        //
        //  Dimensions
        public CAD_Dimension OuterDiameter { get => _OuterDiameter; set => _OuterDiameter = value; }
        public CAD_Dimension PitchDiameter { get => _PitchDiameter; set => _PitchDiameter = value; }
        public CAD_Dimension BoreDiameter { get => _BoreDiameter; set => _BoreDiameter = value; }
        public CAD_Dimension FaceWidth { get => _FaceWidth; set => _FaceWidth = value; }
        public CAD_Dimension HubDiameter { get => _HubDiameter; set => _HubDiameter = value; }
        public CAD_Dimension HubLength { get => _HubLength; set => _HubLength = value; }
        public CAD_Dimension CrownHeight { get => _CrownHeight; set => _CrownHeight = value; }
        //
        //  Booleans
        public Boolean IsCrowned { get => _IsCrowned; set => _IsCrowned = value; }
        public Boolean IsIdler { get => _IsIdler; set => _IsIdler = value; }
        public Boolean HasKeyway { get => _HasKeyway; set => _HasKeyway = value; }
        public Boolean HasSetScrew { get => _HasSetScrew; set => _HasSetScrew = value; }
        //
        //  Material
        public Material MyMaterial { get => _MyMaterial; set => _MyMaterial = value; }
        //
        //  Fastener
        public Fastener MyFastener { get => _MyFastener; set => _MyFastener = value; }
        //
        //  Mounting Hole
        public CAD_Hole MountingHole { get => _MountingHole; set => _MountingHole = value; }
        //
        //  Keyway
        public CAD_Dimension KeywayWidth { get => _KeywayWidth; set => _KeywayWidth = value; }
        public CAD_Dimension KeywayDepth { get => _KeywayDepth; set => _KeywayDepth = value; }
        //
        //  Connected Shaft
        public Shaft MyShaft { get => _MyShaft; set => _MyShaft = value; }
        //
        //  Belt
        public Belt MyBelt { get => _MyBelt; set => _MyBelt = value; }
        //
        //  Cross Section
        public CAD_Sketch MyCrossSection { get => _MyCrossSection; set => _MyCrossSection = value; }


        //  METHODS
        //
        //  Surface speed (ft/min): v = (pi * d * n) / 12
        public double CalculateSurfaceSpeed(double pitchDiameter, double rpm) =>
            (Math.PI * pitchDiameter * rpm) / 12.0;
        //
        //  Speed ratio: n2/n1 = D1/D2
        public double CalculateSpeedRatio(double driverDiameter, double drivenDiameter) =>
            drivenDiameter == 0 ? 0 : driverDiameter / drivenDiameter;
        //
        //  Driven speed (RPM): n2 = n1 * (D1/D2)
        public double CalculateDrivenSpeed(double driverSpeed, double driverDiameter,
            double drivenDiameter) =>
            drivenDiameter == 0 ? 0 : driverSpeed * (driverDiameter / drivenDiameter);
        //
        //  Torque (lb-in): T = (T1 - T2) * d / 2
        public double CalculateTorque(double tightSideTension, double slackSideTension,
            double pitchDiameter) =>
            (tightSideTension - slackSideTension) * pitchDiameter / 2.0;
        //
        //  Transmitted power (HP): P = (T * n) / 63025
        public double CalculatePowerTransmitted(double torque, double rpm) =>
            (torque * rpm) / 63025.0;
        //
        //  Resultant shaft load (lbf): R = sqrt(T1² + T2² - 2*T1*T2*cos(theta))
        public double CalculateShaftLoad(double tightSideTension, double slackSideTension,
            double wrapAngle)
        {
            double t1Sq = tightSideTension * tightSideTension;
            double t2Sq = slackSideTension * slackSideTension;
            double cross = 2.0 * tightSideTension * slackSideTension * Math.Cos(wrapAngle);
            return Math.Sqrt(t1Sq + t2Sq - cross);
        }
        //
        //  Effective V-belt friction: mu_eff = mu / sin(alpha/2)
        public double CalculateEffectiveFriction(double frictionCoefficient, double grooveAngle)
        {
            double halfAngle = grooveAngle / 2.0;
            if (Math.Sin(halfAngle) == 0) return 0;
            return frictionCoefficient / Math.Sin(halfAngle);
        }
        //
        //  Timing pulley pitch diameter (in): Dp = (N * p) / pi
        public double CalculateTimingPitchDiameter(int numberOfTeeth, double beltPitch) =>
            (numberOfTeeth * beltPitch) / Math.PI;
        //
        public Boolean CheckSpeedLimit(double operatingSpeed, double maxSpeed) => operatingSpeed <= maxSpeed;
    }
}
