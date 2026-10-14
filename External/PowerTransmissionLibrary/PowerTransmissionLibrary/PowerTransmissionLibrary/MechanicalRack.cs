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
    public class MechanicalRack : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private RackTypeEnum _RackType;
        //
        //  Parameters
        private CAD_Parameter _NumberOfTeeth;
        private CAD_Parameter _MaxLinearSpeed;           //  in/s
        private CAD_Parameter _MaxLinearForce;           //  lbf
        private CAD_Parameter _Weight;                   //  lbs
        private CAD_Parameter _CoefficientOfFriction;
        //
        //  Tooth Geometry
        private CAD_Dimension _Module;                   //  in (metric: mm)
        private CAD_Dimension _DiametralPitch;           //  teeth/in
        private CAD_Dimension _CircularPitch;
        private CAD_Dimension _PressureAngle;            //  degrees
        private CAD_Dimension _ToothThickness;
        private CAD_Dimension _Addendum;
        private CAD_Dimension _Dedendum;
        private CAD_Dimension _FaceWidth;
        private CAD_Dimension _FilletRadius;
        //
        //  Helix
        private CAD_Dimension _HelixAngle;               //  degrees
        //
        //  Dimensions
        private CAD_Dimension _Length;
        private CAD_Dimension _Width;
        private CAD_Dimension _Height;
        //
        //  Stroke
        private CAD_Dimension _MaxStroke;
        private double _CurrentPosition;                 //  in (linear position along rack)
        //
        //  Booleans
        private Boolean _IsHardened;
        private Boolean _IsGroundFinish;
        //
        //  Material
        private Material _MyMaterial;
        //
        //  Fastener
        private Fastener _MyFastener;
        //
        //  Mounting Holes
        private CAD_Hole _MountingHole;
        private List<CAD_Hole> _MountingHoles;
        //
        //  Connected Pinion Gear
        private Gear _PinionGear;
        //
        //  Cross Section
        private CAD_Sketch _MyCrossSection;


        //  ENUMERATIONS
        public enum RackTypeEnum
        {
            StraightTooth = 0, Helical, Other
        }


        //  CONSTRUCTOR
        public MechanicalRack()
        {
            _MountingHoles = new List<CAD_Hole>();
            _IsHardened = false;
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
        public RackTypeEnum RackType { get => _RackType; set => _RackType = value; }
        //
        //  Parameters
        public CAD_Parameter NumberOfTeeth { get => _NumberOfTeeth; set => _NumberOfTeeth = value; }
        public CAD_Parameter MaxLinearSpeed { get => _MaxLinearSpeed; set => _MaxLinearSpeed = value; }
        public CAD_Parameter MaxLinearForce { get => _MaxLinearForce; set => _MaxLinearForce = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        public CAD_Parameter CoefficientOfFriction { get => _CoefficientOfFriction; set => _CoefficientOfFriction = value; }
        //
        //  Tooth Geometry
        public CAD_Dimension Module { get => _Module; set => _Module = value; }
        public CAD_Dimension DiametralPitch { get => _DiametralPitch; set => _DiametralPitch = value; }
        public CAD_Dimension CircularPitch { get => _CircularPitch; set => _CircularPitch = value; }
        public CAD_Dimension PressureAngle { get => _PressureAngle; set => _PressureAngle = value; }
        public CAD_Dimension ToothThickness { get => _ToothThickness; set => _ToothThickness = value; }
        public CAD_Dimension Addendum { get => _Addendum; set => _Addendum = value; }
        public CAD_Dimension Dedendum { get => _Dedendum; set => _Dedendum = value; }
        public CAD_Dimension FaceWidth { get => _FaceWidth; set => _FaceWidth = value; }
        public CAD_Dimension FilletRadius { get => _FilletRadius; set => _FilletRadius = value; }
        //
        //  Helix
        public CAD_Dimension HelixAngle { get => _HelixAngle; set => _HelixAngle = value; }
        //
        //  Dimensions
        public CAD_Dimension Length { get => _Length; set => _Length = value; }
        public CAD_Dimension Width { get => _Width; set => _Width = value; }
        public CAD_Dimension Height { get => _Height; set => _Height = value; }
        //
        //  Stroke
        public CAD_Dimension MaxStroke { get => _MaxStroke; set => _MaxStroke = value; }
        public double CurrentPosition { get => _CurrentPosition; set => _CurrentPosition = value; }
        //
        //  Booleans
        public Boolean IsHardened { get => _IsHardened; set => _IsHardened = value; }
        public Boolean IsGroundFinish { get => _IsGroundFinish; set => _IsGroundFinish = value; }
        //
        //  Material
        public Material MyMaterial { get => _MyMaterial; set => _MyMaterial = value; }
        //
        //  Fastener
        public Fastener MyFastener { get => _MyFastener; set => _MyFastener = value; }
        //
        //  Mounting Holes
        public CAD_Hole MountingHole { get => _MountingHole; set => _MountingHole = value; }
        public List<CAD_Hole> MountingHoles { get => _MountingHoles; set => _MountingHoles = value; }
        //
        //  Connected Pinion Gear
        public Gear PinionGear { get => _PinionGear; set => _PinionGear = value; }
        //
        //  Cross Section
        public CAD_Sketch MyCrossSection { get => _MyCrossSection; set => _MyCrossSection = value; }


        //  METHODS
        //
        //  Linear travel (in) from pinion rotation: d = theta * Dp / 2
        public double CalculateLinearTravel(double pinionRotationRad, double pinionPitchDiameter) =>
            pinionRotationRad * pinionPitchDiameter / 2.0;
        //
        //  Linear travel from revolutions: d = revolutions * N_pinion * p
        public double CalculateLinearTravelFromRevolutions(double pinionRevolutions,
            int pinionTeeth, double circularPitch) =>
            pinionRevolutions * pinionTeeth * circularPitch;
        //
        //  Pinion rotation (rad) for linear distance: theta = 2d / Dp
        public double CalculatePinionRotation(double linearDistance, double pinionPitchDiameter) =>
            pinionPitchDiameter == 0 ? 0 : (2.0 * linearDistance) / pinionPitchDiameter;
        //
        //  Linear speed (in/s): v = (pi * Dp * n) / 60
        public double CalculateLinearSpeed(double pinionPitchDiameter, double pinionRPM) =>
            (Math.PI * pinionPitchDiameter * pinionRPM) / 60.0;
        //
        //  Required pinion RPM: n = (60 * v) / (pi * Dp)
        public double CalculateRequiredPinionRPM(double linearSpeed, double pinionPitchDiameter) =>
            pinionPitchDiameter == 0 ? 0 : (60.0 * linearSpeed) / (Math.PI * pinionPitchDiameter);
        //
        //  Linear force (lbf): F = (2T) / Dp
        public double CalculateLinearForce(double pinionTorque, double pinionPitchDiameter) =>
            pinionPitchDiameter == 0 ? 0 : (2.0 * pinionTorque) / pinionPitchDiameter;
        //
        //  Required pinion torque (lb-in): T = F * Dp / 2
        public double CalculateRequiredTorque(double linearForce, double pinionPitchDiameter) =>
            linearForce * pinionPitchDiameter / 2.0;
        //
        //  Transmitted power (HP): P = F * v / 6600
        public double CalculatePowerTransmitted(double linearForce, double linearSpeed) =>
            (linearForce * linearSpeed) / 6600.0;
        //
        //  Circular pitch from diametral pitch: p = pi / Pd
        public double CalculateCircularPitch(double diametralPitch) =>
            diametralPitch == 0 ? 0 : Math.PI / diametralPitch;
        //
        //  Rack length for tooth count: L = N * p
        public double CalculateRackLength(int numberOfTeeth, double circularPitch) =>
            numberOfTeeth * circularPitch;
        //
        //  Tooth separation force (lbf): Fn = F * tan(pressure_angle)
        public double CalculateSeparationForce(double tangentialForce, double pressureAngleRad) =>
            tangentialForce * Math.Tan(pressureAngleRad);
        //
        //  Normal tooth load (lbf): Wn = F / cos(pressure_angle)
        public double CalculateNormalToothLoad(double tangentialForce, double pressureAngleRad)
        {
            double cosAngle = Math.Cos(pressureAngleRad);
            if (cosAngle == 0) return 0;
            return tangentialForce / cosAngle;
        }
        //
        public void AddMountingHole(CAD_Hole hole) => _MountingHoles.Add(hole);
        //
        public Boolean CheckStrokeLimit(double position, double maxStroke) => Math.Abs(position) <= maxStroke;
    }
}
