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
    public class DriveChain : SE_System
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private DriveChainTypeEnum _DriveChainType;
        //
        //  Parameters
        private CAD_Parameter _InputSpeed;               //  RPM
        private CAD_Parameter _OutputSpeed;              //  RPM
        private CAD_Parameter _InputTorque;              //  lb-ft
        private CAD_Parameter _OutputTorque;             //  lb-ft
        private CAD_Parameter _SpeedRatio;
        private CAD_Parameter _Efficiency;               //  percentage
        private CAD_Parameter _ServiceFactor;
        private CAD_Parameter _DesignPower;              //  HP
        private CAD_Parameter _Weight;                   //  lbs
        //
        //  Tension
        private CAD_Parameter _TightSideTension;         //  lbf
        private CAD_Parameter _SlackSideTension;         //  lbf
        private CAD_Parameter _CentrifugalTension;       //  lbf
        //
        //  Dimensions
        private CAD_Dimension _CenterDistance;
        //
        //  Chain Length
        private double _ChainLengthInPitches;
        private int _NumberOfLinks;
        //
        //  Booleans
        private Boolean _HasTensioner;
        private Boolean _IsEndless;
        //
        //  Sprockets
        private Sprocket _DriverSprocket;
        private Sprocket _DrivenSprocket;
        private Sprocket _TensionerSprocket;
        private List<Sprocket> _IdlerSprockets;
        //
        //  Chain
        private RollerChain _MyChain;
        //
        //  Shafts
        private Shaft _InputShaft;
        private Shaft _OutputShaft;
        //
        //  Material
        private Material _MyMaterial;


        //  ENUMERATIONS
        public enum DriveChainTypeEnum
        {
            SingleStrand = 0, MultipleStrand, SilentChain, Offset, Other
        }


        //  CONSTRUCTOR
        public DriveChain()
        {
            _IdlerSprockets = new List<Sprocket>();
            _HasTensioner = false;
            _IsEndless = true;
            _NumberOfLinks = 0;
            _ChainLengthInPitches = 0;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public DriveChainTypeEnum DriveChainType { get => _DriveChainType; set => _DriveChainType = value; }
        //
        //  Parameters
        public CAD_Parameter InputSpeed { get => _InputSpeed; set => _InputSpeed = value; }
        public CAD_Parameter OutputSpeed { get => _OutputSpeed; set => _OutputSpeed = value; }
        public CAD_Parameter InputTorque { get => _InputTorque; set => _InputTorque = value; }
        public CAD_Parameter OutputTorque { get => _OutputTorque; set => _OutputTorque = value; }
        public CAD_Parameter SpeedRatio { get => _SpeedRatio; set => _SpeedRatio = value; }
        public CAD_Parameter Efficiency { get => _Efficiency; set => _Efficiency = value; }
        public CAD_Parameter ServiceFactor { get => _ServiceFactor; set => _ServiceFactor = value; }
        public CAD_Parameter DesignPower { get => _DesignPower; set => _DesignPower = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        //
        //  Tension
        public CAD_Parameter TightSideTension { get => _TightSideTension; set => _TightSideTension = value; }
        public CAD_Parameter SlackSideTension { get => _SlackSideTension; set => _SlackSideTension = value; }
        public CAD_Parameter CentrifugalTension { get => _CentrifugalTension; set => _CentrifugalTension = value; }
        //
        //  Dimensions
        public CAD_Dimension CenterDistance { get => _CenterDistance; set => _CenterDistance = value; }
        //
        //  Chain Length
        public double ChainLengthInPitches { get => _ChainLengthInPitches; set => _ChainLengthInPitches = value; }
        public int NumberOfLinks { get => _NumberOfLinks; set => _NumberOfLinks = value; }
        //
        //  Booleans
        public Boolean HasTensioner { get => _HasTensioner; set => _HasTensioner = value; }
        public Boolean IsEndless { get => _IsEndless; set => _IsEndless = value; }
        //
        //  Sprockets
        public Sprocket DriverSprocket { get => _DriverSprocket; set => _DriverSprocket = value; }
        public Sprocket DrivenSprocket { get => _DrivenSprocket; set => _DrivenSprocket = value; }
        public Sprocket TensionerSprocket { get => _TensionerSprocket; set => _TensionerSprocket = value; }
        public List<Sprocket> IdlerSprockets { get => _IdlerSprockets; set => _IdlerSprockets = value; }
        //
        //  Chain
        public RollerChain MyChain { get => _MyChain; set => _MyChain = value; }
        //
        //  Shafts
        public Shaft InputShaft { get => _InputShaft; set => _InputShaft = value; }
        public Shaft OutputShaft { get => _OutputShaft; set => _OutputShaft = value; }
        //
        //  Material
        public Material MyMaterial { get => _MyMaterial; set => _MyMaterial = value; }


        //  METHODS
        //
        //  Speed ratio: N_driven / N_driver
        public double CalculateSpeedRatio(int driverTeeth, int drivenTeeth) =>
            driverTeeth == 0 ? 0 : (double)drivenTeeth / driverTeeth;
        //
        //  Chain speed (ft/min): v = (N * p * n) / 12
        public double CalculateChainSpeed(int sprocketTeeth, double chainPitch, double rpm) =>
            (sprocketTeeth * chainPitch * rpm) / 12.0;
        //
        //  Output speed (RPM): n_out = n_in * (N_driver / N_driven)
        public double CalculateOutputSpeed(double inputSpeed, int driverTeeth, int drivenTeeth) =>
            drivenTeeth == 0 ? 0 : inputSpeed * ((double)driverTeeth / drivenTeeth);
        //
        //  Transmitted power (HP): P = (T1 - T2) * v / 33000
        public double CalculatePowerTransmitted(double tightSideTension, double slackSideTension,
            double chainSpeed) =>
            ((tightSideTension - slackSideTension) * chainSpeed) / 33000.0;
        //
        //  Design power (HP): Pd = P * Ks
        public double CalculateDesignPower(double transmittedPower, double serviceFactor) =>
            transmittedPower * serviceFactor;
        //
        //  Chain length in pitches: L/p = 2C/p + (N1+N2)/2 + ((N2-N1)/(2pi))² * (p/C)
        public double CalculateChainLengthInPitches(double centerDistance, double chainPitch,
            int smallSprocketTeeth, int largeSprocketTeeth)
        {
            if (chainPitch == 0 || centerDistance == 0) return 0;
            double cOverP = centerDistance / chainPitch;
            double sumTeeth = (smallSprocketTeeth + largeSprocketTeeth) / 2.0;
            double diffTerm = Math.Pow((largeSprocketTeeth - smallSprocketTeeth) / (2.0 * Math.PI), 2)
                * (chainPitch / centerDistance);
            return (2.0 * cOverP) + sumTeeth + diffTerm;
        }
        //
        //  Center distance from chain length in pitches
        public double CalculateCenterDistance(double chainPitch, double chainLengthInPitches,
            int smallSprocketTeeth, int largeSprocketTeeth)
        {
            double halfSumTeeth = (smallSprocketTeeth + largeSprocketTeeth) / 2.0;
            double a = chainLengthInPitches - halfSumTeeth;
            double diffTeeth = largeSprocketTeeth - smallSprocketTeeth;
            double discriminant = (a * a) - ((8.0 / (Math.PI * Math.PI)) * diffTeeth * diffTeeth);
            if (discriminant < 0) return 0;
            return (chainPitch / 4.0) * (a + Math.Sqrt(discriminant));
        }
        //
        //  Tight side tension (lbf): T1 = (33000 * P) / v
        public double CalculateChainTension(double transmittedPower, double chainSpeed) =>
            chainSpeed == 0 ? 0 : (33000.0 * transmittedPower) / chainSpeed;
        //
        //  Centrifugal tension (lbf): Tc = (w/g) * v²
        public double CalculateCentrifugalTension(double weightPerFoot, double chainSpeedFtPerSec) =>
            (weightPerFoot / 32.174) * chainSpeedFtPerSec * chainSpeedFtPerSec;
        //
        //  Sprocket pitch diameter (in): D = p / sin(180°/N)
        public double CalculateSprocketPitchDiameter(double chainPitch, int numberOfTeeth) =>
            numberOfTeeth == 0 ? 0 : chainPitch / Math.Sin(Math.PI / numberOfTeeth);
        //
        //  Output torque: T_out = T_in * ratio * eta
        public double CalculateOutputTorque(double inputTorque, double speedRatio, double efficiency) =>
            inputTorque * speedRatio * efficiency;
        //
        //  Round chain length to nearest even link count
        public int RoundToEvenLinks(double chainLengthInPitches)
        {
            int rounded = (int)Math.Ceiling(chainLengthInPitches);
            if (rounded % 2 != 0) rounded++;
            return rounded;
        }
        //
        public void AddIdlerSprocket(Sprocket idler) => _IdlerSprockets.Add(idler);
        //
        public Boolean CheckChainSpeed(double operatingSpeed, double maxSpeed) => operatingSpeed <= maxSpeed;
    }
}
