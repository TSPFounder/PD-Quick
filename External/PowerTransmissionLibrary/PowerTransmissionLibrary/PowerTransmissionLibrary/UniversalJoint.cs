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
    public class UniversalJoint : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private UniversalJointTypeEnum _UniversalJointType;
        //
        //  Parameters
        private CAD_Parameter _MaxTorqueCapacity;        //  lb-ft
        private CAD_Parameter _MaxRPM;                   //  RPM
        private CAD_Parameter _MaxOperatingAngle;        //  degrees
        private CAD_Parameter _OperatingAngle;           //  degrees (current joint angle)
        private CAD_Parameter _PhaseAngle;               //  degrees (for double cardan)
        private CAD_Parameter _Efficiency;               //  percentage
        private CAD_Parameter _Weight;                   //  lbs
        //
        //  Cross / Spider
        private CAD_Dimension _CrossSpan;                //  trunnion tip-to-tip (in)
        private CAD_Dimension _TrunnionDiameter;
        private CAD_Dimension _TrunnionLength;
        //
        //  Bearing Cap
        private CAD_Dimension _CapDiameter;
        private CAD_Dimension _CapLength;
        private int _NumberOfNeedleRollers;
        //
        //  Yoke
        private CAD_Dimension _YokeBoreDiameter;
        private CAD_Dimension _YokeWidth;
        private CAD_Dimension _YokeEarSpacing;
        //
        //  Snap Ring
        private CAD_Dimension _SnapRingGrooveDiameter;
        private CAD_Dimension _SnapRingGrooveWidth;
        //
        //  Dimensions
        private CAD_Dimension _OverallLength;
        private CAD_Dimension _OuterDiameter;
        //
        //  Booleans
        private Boolean _IsConstantVelocity;
        private Boolean _IsPhased;
        private Boolean _HasGreaseZerk;
        private Boolean _IsFullRound;
        //
        //  Material
        private Material _CrossMaterial;
        private Material _YokeMaterial;
        private Material _CapMaterial;
        //
        //  Shafts
        private Shaft _InputShaft;
        private Shaft _OutputShaft;
        //
        //  Bearings
        private List<Bearing> _TrunnionBearings;
        //
        //  Fastener
        private Fastener _MyFastener;
        //
        //  Cross Section
        private CAD_Sketch _MyCrossSection;


        //  ENUMERATIONS
        public enum UniversalJointTypeEnum
        {
            SingleCardan = 0,
            DoubleCardan,
            Rzeppa,
            Tripod,
            PotType,
            Thompson,
            Other
        }


        //  CONSTRUCTOR
        public UniversalJoint()
        {
            _TrunnionBearings = new List<Bearing>();
            _NumberOfNeedleRollers = 0;
            _IsConstantVelocity = false;
            _IsPhased = false;
            _HasGreaseZerk = true;
            _IsFullRound = false;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public UniversalJointTypeEnum UniversalJointType { get => _UniversalJointType; set => _UniversalJointType = value; }
        //
        //  Parameters
        public CAD_Parameter MaxTorqueCapacity { get => _MaxTorqueCapacity; set => _MaxTorqueCapacity = value; }
        public CAD_Parameter MaxRPM { get => _MaxRPM; set => _MaxRPM = value; }
        public CAD_Parameter MaxOperatingAngle { get => _MaxOperatingAngle; set => _MaxOperatingAngle = value; }
        public CAD_Parameter OperatingAngle { get => _OperatingAngle; set => _OperatingAngle = value; }
        public CAD_Parameter PhaseAngle { get => _PhaseAngle; set => _PhaseAngle = value; }
        public CAD_Parameter Efficiency { get => _Efficiency; set => _Efficiency = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        //
        //  Cross / Spider
        public CAD_Dimension CrossSpan { get => _CrossSpan; set => _CrossSpan = value; }
        public CAD_Dimension TrunnionDiameter { get => _TrunnionDiameter; set => _TrunnionDiameter = value; }
        public CAD_Dimension TrunnionLength { get => _TrunnionLength; set => _TrunnionLength = value; }
        //
        //  Bearing Cap
        public CAD_Dimension CapDiameter { get => _CapDiameter; set => _CapDiameter = value; }
        public CAD_Dimension CapLength { get => _CapLength; set => _CapLength = value; }
        public int NumberOfNeedleRollers { get => _NumberOfNeedleRollers; set => _NumberOfNeedleRollers = value; }
        //
        //  Yoke
        public CAD_Dimension YokeBoreDiameter { get => _YokeBoreDiameter; set => _YokeBoreDiameter = value; }
        public CAD_Dimension YokeWidth { get => _YokeWidth; set => _YokeWidth = value; }
        public CAD_Dimension YokeEarSpacing { get => _YokeEarSpacing; set => _YokeEarSpacing = value; }
        //
        //  Snap Ring
        public CAD_Dimension SnapRingGrooveDiameter { get => _SnapRingGrooveDiameter; set => _SnapRingGrooveDiameter = value; }
        public CAD_Dimension SnapRingGrooveWidth { get => _SnapRingGrooveWidth; set => _SnapRingGrooveWidth = value; }
        //
        //  Dimensions
        public CAD_Dimension OverallLength { get => _OverallLength; set => _OverallLength = value; }
        public CAD_Dimension OuterDiameter { get => _OuterDiameter; set => _OuterDiameter = value; }
        //
        //  Booleans
        public Boolean IsConstantVelocity { get => _IsConstantVelocity; set => _IsConstantVelocity = value; }
        public Boolean IsPhased { get => _IsPhased; set => _IsPhased = value; }
        public Boolean HasGreaseZerk { get => _HasGreaseZerk; set => _HasGreaseZerk = value; }
        public Boolean IsFullRound { get => _IsFullRound; set => _IsFullRound = value; }
        //
        //  Material
        public Material CrossMaterial { get => _CrossMaterial; set => _CrossMaterial = value; }
        public Material YokeMaterial { get => _YokeMaterial; set => _YokeMaterial = value; }
        public Material CapMaterial { get => _CapMaterial; set => _CapMaterial = value; }
        //
        //  Shafts
        public Shaft InputShaft { get => _InputShaft; set => _InputShaft = value; }
        public Shaft OutputShaft { get => _OutputShaft; set => _OutputShaft = value; }
        //
        //  Bearings
        public List<Bearing> TrunnionBearings { get => _TrunnionBearings; set => _TrunnionBearings = value; }
        //
        //  Fastener
        public Fastener MyFastener { get => _MyFastener; set => _MyFastener = value; }
        //
        //  Cross Section
        public CAD_Sketch MyCrossSection { get => _MyCrossSection; set => _MyCrossSection = value; }


        //  METHODS
        //
        //  Instantaneous output angular velocity (rad/s) for a single Cardan joint
        //  omega_out = omega_in * cos(beta) / (1 - sin²(beta) * sin²(theta))
        public double CalculateOutputAngularVelocity(double inputAngularVelocity,
            double jointAngleRad, double inputRotationAngleRad)
        {
            double sinBeta = Math.Sin(jointAngleRad);
            double sinTheta = Math.Sin(inputRotationAngleRad);
            double denominator = 1.0 - (sinBeta * sinBeta * sinTheta * sinTheta);
            if (denominator == 0)
                return 0;
            return (inputAngularVelocity * Math.Cos(jointAngleRad)) / denominator;
        }
        //
        //  Maximum output speed ratio: ratio_max = 1 / cos(beta)
        public double CalculateMaxSpeedRatio(double jointAngleRad)
        {
            double cosBeta = Math.Cos(jointAngleRad);
            if (cosBeta == 0)
                return 0;
            return 1.0 / cosBeta;
        }
        //
        //  Minimum output speed ratio: ratio_min = cos(beta)
        public double CalculateMinSpeedRatio(double jointAngleRad)
        {
            return Math.Cos(jointAngleRad);
        }
        //
        //  Speed variation: (1/cos(beta) - cos(beta)) * 100
        public double CalculateSpeedVariationPercent(double jointAngleRad)
        {
            double cosBeta = Math.Cos(jointAngleRad);
            if (cosBeta == 0)
                return 0;
            return ((1.0 / cosBeta) - cosBeta) * 100.0;
        }
        //
        //  Instantaneous angular acceleration (rad/s²) for torsional vibration analysis
        public double CalculateOutputAngularAcceleration(double inputAngularVelocity,
            double jointAngleRad, double inputRotationAngleRad)
        {
            double sinBeta = Math.Sin(jointAngleRad);
            double cosBeta = Math.Cos(jointAngleRad);
            double sinTheta = Math.Sin(inputRotationAngleRad);
            double sin2Theta = Math.Sin(2.0 * inputRotationAngleRad);
            double denominator = 1.0 - (sinBeta * sinBeta * sinTheta * sinTheta);
            if (denominator == 0)
                return 0;
            return (inputAngularVelocity * inputAngularVelocity * sinBeta * cosBeta * sin2Theta) /
                (denominator * denominator);
        }
        //
        //  Secondary couple bearing reaction force (lbf): F = T * tan(beta) / r
        public double CalculateSecondaryCouple(double transmittedTorque, double jointAngleRad,
            double yokeRadius)
        {
            if (yokeRadius == 0)
                return 0;
            return (transmittedTorque * Math.Tan(jointAngleRad)) / yokeRadius;
        }
        //
        //  Trunnion bearing load (lbf): F_bearing = T / (2 * L)
        public double CalculateTrunnionBearingLoad(double transmittedTorque,
            double crossCenterToBearing)
        {
            if (crossCenterToBearing == 0)
                return 0;
            return transmittedTorque / (2.0 * crossCenterToBearing);
        }
        //
        //  Combined bearing load: F_total = sqrt(F_torque² + F_secondary²)
        public double CalculateCombinedBearingLoad(double torqueBearingLoad,
            double secondaryCoupleForce)
        {
            return Math.Sqrt(torqueBearingLoad * torqueBearingLoad +
                secondaryCoupleForce * secondaryCoupleForce);
        }
        //
        //  Critical speed (RPM) for steel driveshaft: N_cr = 4,720,000 * d / L²
        public double CalculateCriticalSpeed(double shaftOuterDiameter, double shaftLength)
        {
            if (shaftLength == 0)
                return 0;
            return 4720000.0 * shaftOuterDiameter / (shaftLength * shaftLength);
        }
        //
        //  Transmitted power (HP): P = T * n / 5252
        public double CalculatePower(double torque, double rpm)
        {
            return (torque * rpm) / 5252.0;
        }
        //
        //  Service life (hours) via Lundberg-Palmgren: L10h = (C/P)^(10/3) * 10^6 / (60*n)
        public double CalculateServiceLife(double dynamicLoadRating, double equivalentLoad,
            double rpm)
        {
            if (equivalentLoad == 0 || rpm == 0)
                return 0;
            double lifeRevolutions = Math.Pow(dynamicLoadRating / equivalentLoad, 10.0 / 3.0) * 1e6;
            return lifeRevolutions / (60.0 * rpm);
        }
        //
        public void AddTrunnionBearing(Bearing bearing) => _TrunnionBearings.Add(bearing);
        //
        public Boolean CheckOperatingAngle(double operatingAngleDeg, double maxAngleDeg) => operatingAngleDeg <= maxAngleDeg;
        //
        public Boolean CheckSpeedLimit(double operatingRPM, double maxRPM) => operatingRPM <= maxRPM;
        //
        //  Verify double Cardan phasing (equal angles, 0° offset)
        public Boolean CheckDoubleCardanPhasing(double jointAngle1Deg, double jointAngle2Deg,
            double phaseOffsetDeg, double tolerance)
        {
            Boolean anglesEqual = Math.Abs(jointAngle1Deg - jointAngle2Deg) <= tolerance;
            Boolean phaseCorrect = Math.Abs(phaseOffsetDeg) <= tolerance;
            return anglesEqual && phaseCorrect;
        }
    }
}
