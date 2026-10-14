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
    public class CycloidalDrive : SE_System
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private CycloidalDriveTypeEnum _CycloidalDriveType;
        //
        //  Parameters
        private CAD_Parameter _InputSpeed;               //  RPM
        private CAD_Parameter _OutputSpeed;              //  RPM
        private CAD_Parameter _InputTorque;              //  lb-ft
        private CAD_Parameter _OutputTorque;             //  lb-ft
        private CAD_Parameter _ReductionRatio;
        private CAD_Parameter _Efficiency;               //  percentage
        private CAD_Parameter _Backlash;                 //  arc-min
        private CAD_Parameter _Weight;                   //  lbs
        private CAD_Parameter _MaxRadialLoad;            //  lbf
        private CAD_Parameter _MaxAxialLoad;             //  lbf
        //
        //  Geometry
        private int _NumberOfLobes;                      //  cycloidal disc lobes
        private int _NumberOfRingPins;                   //  housing ring pins (lobes + 1)
        private int _NumberOfOutputPins;                 //  output flange pins
        private int _NumberOfStages;
        private Boolean _IsDualDisc;
        //
        //  Dimensions
        private CAD_Dimension _HousingOuterDiameter;
        private CAD_Dimension _HousingLength;
        private CAD_Dimension _InputShaftDiameter;
        private CAD_Dimension _OutputShaftDiameter;
        private CAD_Dimension _Eccentricity;             //  eccentric offset
        private CAD_Dimension _RingPinCircleDiameter;    //  pin circle on housing
        private CAD_Dimension _RingPinDiameter;
        private CAD_Dimension _OutputPinCircleDiameter;
        private CAD_Dimension _OutputPinDiameter;
        private CAD_Dimension _DiscThickness;
        private CAD_Dimension _DiscOuterDiameter;
        //
        //  Booleans
        private Boolean _IsBackdriveable;
        //
        //  Shafts
        private Shaft _InputShaft;
        private Shaft _OutputShaft;
        //
        //  Bearings
        private Bearing _EccentricBearing;
        private Bearing _InputBearing;
        private Bearing _OutputBearing;
        private List<Bearing> _MyBearings;
        //
        //  Housing
        private StructuralCase _MyHousing;
        //
        //  Material
        private Material _DiscMaterial;
        private Material _PinMaterial;
        private Material _HousingMaterial;


        //  ENUMERATIONS
        public enum CycloidalDriveTypeEnum
        {
            SingleDisc = 0, DualDisc, TwoStage, DifferentialCycloidal, Other
        }


        //  CONSTRUCTOR
        public CycloidalDrive()
        {
            _MyBearings = new List<Bearing>();
            _NumberOfStages = 1;
            _IsDualDisc = false;
            _IsBackdriveable = false;
            _NumberOfLobes = 0;
            _NumberOfRingPins = 0;
            _NumberOfOutputPins = 0;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public CycloidalDriveTypeEnum CycloidalDriveType { get => _CycloidalDriveType; set => _CycloidalDriveType = value; }
        //
        //  Parameters
        public CAD_Parameter InputSpeed { get => _InputSpeed; set => _InputSpeed = value; }
        public CAD_Parameter OutputSpeed { get => _OutputSpeed; set => _OutputSpeed = value; }
        public CAD_Parameter InputTorque { get => _InputTorque; set => _InputTorque = value; }
        public CAD_Parameter OutputTorque { get => _OutputTorque; set => _OutputTorque = value; }
        public CAD_Parameter ReductionRatio { get => _ReductionRatio; set => _ReductionRatio = value; }
        public CAD_Parameter Efficiency { get => _Efficiency; set => _Efficiency = value; }
        public CAD_Parameter Backlash { get => _Backlash; set => _Backlash = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        public CAD_Parameter MaxRadialLoad { get => _MaxRadialLoad; set => _MaxRadialLoad = value; }
        public CAD_Parameter MaxAxialLoad { get => _MaxAxialLoad; set => _MaxAxialLoad = value; }
        //
        //  Geometry
        public int NumberOfLobes { get => _NumberOfLobes; set => _NumberOfLobes = value; }
        public int NumberOfRingPins { get => _NumberOfRingPins; set => _NumberOfRingPins = value; }
        public int NumberOfOutputPins { get => _NumberOfOutputPins; set => _NumberOfOutputPins = value; }
        public int NumberOfStages { get => _NumberOfStages; set => _NumberOfStages = value; }
        public Boolean IsDualDisc { get => _IsDualDisc; set => _IsDualDisc = value; }
        //
        //  Dimensions
        public CAD_Dimension HousingOuterDiameter { get => _HousingOuterDiameter; set => _HousingOuterDiameter = value; }
        public CAD_Dimension HousingLength { get => _HousingLength; set => _HousingLength = value; }
        public CAD_Dimension InputShaftDiameter { get => _InputShaftDiameter; set => _InputShaftDiameter = value; }
        public CAD_Dimension OutputShaftDiameter { get => _OutputShaftDiameter; set => _OutputShaftDiameter = value; }
        public CAD_Dimension Eccentricity { get => _Eccentricity; set => _Eccentricity = value; }
        public CAD_Dimension RingPinCircleDiameter { get => _RingPinCircleDiameter; set => _RingPinCircleDiameter = value; }
        public CAD_Dimension RingPinDiameter { get => _RingPinDiameter; set => _RingPinDiameter = value; }
        public CAD_Dimension OutputPinCircleDiameter { get => _OutputPinCircleDiameter; set => _OutputPinCircleDiameter = value; }
        public CAD_Dimension OutputPinDiameter { get => _OutputPinDiameter; set => _OutputPinDiameter = value; }
        public CAD_Dimension DiscThickness { get => _DiscThickness; set => _DiscThickness = value; }
        public CAD_Dimension DiscOuterDiameter { get => _DiscOuterDiameter; set => _DiscOuterDiameter = value; }
        //
        //  Booleans
        public Boolean IsBackdriveable { get => _IsBackdriveable; set => _IsBackdriveable = value; }
        //
        //  Shafts
        public Shaft InputShaft { get => _InputShaft; set => _InputShaft = value; }
        public Shaft OutputShaft { get => _OutputShaft; set => _OutputShaft = value; }
        //
        //  Bearings
        public Bearing EccentricBearing { get => _EccentricBearing; set => _EccentricBearing = value; }
        public Bearing InputBearing { get => _InputBearing; set => _InputBearing = value; }
        public Bearing OutputBearing { get => _OutputBearing; set => _OutputBearing = value; }
        public List<Bearing> MyBearings { get => _MyBearings; set => _MyBearings = value; }
        //
        //  Housing
        public StructuralCase MyHousing { get => _MyHousing; set => _MyHousing = value; }
        //
        //  Material
        public Material DiscMaterial { get => _DiscMaterial; set => _DiscMaterial = value; }
        public Material PinMaterial { get => _PinMaterial; set => _PinMaterial = value; }
        public Material HousingMaterial { get => _HousingMaterial; set => _HousingMaterial = value; }


        //  METHODS
        //
        //  Single-stage reduction ratio: i = N_lobes / (N_ring_pins - N_lobes)
        public double CalculateReductionRatio(int numberOfLobes, int numberOfRingPins)
        {
            int diff = numberOfRingPins - numberOfLobes;
            if (diff == 0) return 0;
            return (double)numberOfLobes / diff;
        }
        //
        //  Compound ratio: i_total = i_stage1 * i_stage2
        public double CalculateCompoundReductionRatio(double firstStageRatio, double secondStageRatio) =>
            firstStageRatio * secondStageRatio;
        //
        //  Output speed (RPM): n_out = n_in / i
        public double CalculateOutputSpeed(double inputSpeed, double reductionRatio) =>
            reductionRatio == 0 ? 0 : inputSpeed / reductionRatio;
        //
        //  Output torque: T_out = T_in * i * eta
        public double CalculateOutputTorque(double inputTorque, double reductionRatio,
            double efficiency) =>
            inputTorque * reductionRatio * efficiency;
        //
        //  Transmitted power (HP): P = T * n / 5252
        public double CalculatePower(double torque, double rpm) => (torque * rpm) / 5252.0;
        //
        //  Eccentricity (in): e = R_ring / N_ring_pins
        public double CalculateEccentricity(double ringPinCircleRadius, int numberOfRingPins) =>
            numberOfRingPins == 0 ? 0 : ringPinCircleRadius / numberOfRingPins;
        //
        //  Cycloidal disc profile X coordinate at angle t (rad)
        public double CalculateDiscProfileX(double t, double ringPinCircleRadius,
            double ringPinRadius, double eccentricity, int numberOfRingPins)
        {
            double n = numberOfRingPins;
            double psi = Math.Atan2(
                Math.Sin((1.0 - n) * t),
                (ringPinCircleRadius / (eccentricity * n)) - Math.Cos((1.0 - n) * t));
            return ringPinCircleRadius * Math.Cos(t)
                - ringPinRadius * Math.Cos(t + psi)
                - eccentricity * Math.Cos(n * t);
        }
        //
        //  Cycloidal disc profile Y coordinate at angle t (rad)
        public double CalculateDiscProfileY(double t, double ringPinCircleRadius,
            double ringPinRadius, double eccentricity, int numberOfRingPins)
        {
            double n = numberOfRingPins;
            double psi = Math.Atan2(
                Math.Sin((1.0 - n) * t),
                (ringPinCircleRadius / (eccentricity * n)) - Math.Cos((1.0 - n) * t));
            return -ringPinCircleRadius * Math.Sin(t)
                + ringPinRadius * Math.Sin(t + psi)
                + eccentricity * Math.Sin(n * t);
        }
        //
        //  Ring pin contact force (lbf): F = (2 * T_out) / (N_contact * D_ring)
        public double CalculatePinContactForce(double outputTorque, int numberOfRingPins,
            double ringPinCircleDiameter)
        {
            int contactPins = numberOfRingPins / 2;
            if (contactPins == 0 || ringPinCircleDiameter == 0) return 0;
            return (2.0 * outputTorque * 12.0) / (contactPins * ringPinCircleDiameter);
        }
        //
        //  Hertzian contact stress (psi): sigma = sqrt((F * E*) / (pi * L * R*))
        public double CalculateContactStress(double contactForce, double equivalentModulus,
            double contactLength, double equivalentRadius)
        {
            if (contactLength == 0 || equivalentRadius == 0) return 0;
            return Math.Sqrt((contactForce * equivalentModulus) /
                (Math.PI * contactLength * equivalentRadius));
        }
        //
        //  Eccentric bearing load (lbf): F = m * e * omega²
        public double CalculateEccentricBearingLoad(double discMass, double eccentricity,
            double inputAngularVelocity) =>
            discMass * eccentricity * inputAngularVelocity * inputAngularVelocity;
        //
        public void AddBearing(Bearing bearing) => _MyBearings.Add(bearing);
        //
        //  Standard ratio requires |N_ring_pins - N_lobes| == 1
        public Boolean CheckStandardReductionRatio(int numberOfLobes, int numberOfRingPins) =>
            Math.Abs(numberOfRingPins - numberOfLobes) == 1;
    }
}
