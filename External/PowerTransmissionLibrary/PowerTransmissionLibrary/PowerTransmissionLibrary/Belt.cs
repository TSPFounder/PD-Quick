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
    public class Belt : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        private String _StandardDesignation;
        //
        //  Type
        private BeltTypeEnum _BeltType;
        //
        //  Parameters
        private CAD_Parameter _Circumference;            //  in
        private CAD_Parameter _MaxSpeed;                 //  ft/min
        private CAD_Parameter _MaxPowerRating;           //  HP
        private CAD_Parameter _TensileStrength;          //  lbf
        private CAD_Parameter _CoefficientOfFriction;
        private CAD_Parameter _WeightPerUnitLength;      //  lb/ft
        private CAD_Parameter _ServiceFactor;
        //
        //  Tension
        private CAD_Parameter _TightSideTension;         //  lbf (T1)
        private CAD_Parameter _SlackSideTension;         //  lbf (T2)
        private CAD_Parameter _CentrifugalTension;       //  lbf (Tc)
        private CAD_Parameter _InitialTension;           //  lbf
        //
        //  Teeth (timing/synchronous belts)
        private int _NumberOfTeeth;
        //
        //  Dimensions
        private CAD_Dimension _Length;
        private CAD_Dimension _Width;
        private CAD_Dimension _Thickness;
        private CAD_Dimension _TopWidth;
        private CAD_Dimension _Pitch;                    //  tooth pitch
        //
        //  Booleans
        private Boolean _IsReinforced;
        private Boolean _IsEndless;
        //
        //  Material
        private Material _MyMaterial;
        private Material _ReinforcementMaterial;
        //
        //  Cross Section
        private CAD_Sketch _MyCrossSection;


        //  ENUMERATIONS
        public enum BeltTypeEnum
        {
            VBelt = 0, Timing, Flat, Ribbed, Round, Other
        }


        //  CONSTRUCTOR
        public Belt()
        {
            _IsEndless = true;
            _IsReinforced = false;
            _NumberOfTeeth = 0;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        public String StandardDesignation { get => _StandardDesignation; set => _StandardDesignation = value; }
        //
        //  Type
        public BeltTypeEnum BeltType { get => _BeltType; set => _BeltType = value; }
        //
        //  Parameters
        public CAD_Parameter Circumference { get => _Circumference; set => _Circumference = value; }
        public CAD_Parameter MaxSpeed { get => _MaxSpeed; set => _MaxSpeed = value; }
        public CAD_Parameter MaxPowerRating { get => _MaxPowerRating; set => _MaxPowerRating = value; }
        public CAD_Parameter TensileStrength { get => _TensileStrength; set => _TensileStrength = value; }
        public CAD_Parameter CoefficientOfFriction { get => _CoefficientOfFriction; set => _CoefficientOfFriction = value; }
        public CAD_Parameter WeightPerUnitLength { get => _WeightPerUnitLength; set => _WeightPerUnitLength = value; }
        public CAD_Parameter ServiceFactor { get => _ServiceFactor; set => _ServiceFactor = value; }
        //
        //  Tension
        public CAD_Parameter TightSideTension { get => _TightSideTension; set => _TightSideTension = value; }
        public CAD_Parameter SlackSideTension { get => _SlackSideTension; set => _SlackSideTension = value; }
        public CAD_Parameter CentrifugalTension { get => _CentrifugalTension; set => _CentrifugalTension = value; }
        public CAD_Parameter InitialTension { get => _InitialTension; set => _InitialTension = value; }
        //
        //  Teeth
        public int NumberOfTeeth { get => _NumberOfTeeth; set => _NumberOfTeeth = value; }
        //
        //  Dimensions
        public CAD_Dimension Length { get => _Length; set => _Length = value; }
        public CAD_Dimension Width { get => _Width; set => _Width = value; }
        public CAD_Dimension Thickness { get => _Thickness; set => _Thickness = value; }
        public CAD_Dimension TopWidth { get => _TopWidth; set => _TopWidth = value; }
        public CAD_Dimension Pitch { get => _Pitch; set => _Pitch = value; }
        //
        //  Booleans
        public Boolean IsReinforced { get => _IsReinforced; set => _IsReinforced = value; }
        public Boolean IsEndless { get => _IsEndless; set => _IsEndless = value; }
        //
        //  Material
        public Material MyMaterial { get => _MyMaterial; set => _MyMaterial = value; }
        public Material ReinforcementMaterial { get => _ReinforcementMaterial; set => _ReinforcementMaterial = value; }
        //
        //  Cross Section
        public CAD_Sketch MyCrossSection { get => _MyCrossSection; set => _MyCrossSection = value; }


        //  METHODS
        //
        //  Belt speed (ft/min): v = pi * d * n / 12
        public double CalculateBeltSpeed(double pulleyDiameter, double rpm) =>
            (Math.PI * pulleyDiameter * rpm) / 12.0;
        //
        //  Transmitted power (HP): P = (T1 - T2) * v / 33000
        public double CalculatePowerTransmitted(double tightSideTension, double slackSideTension,
            double beltSpeed) =>
            ((tightSideTension - slackSideTension) * beltSpeed) / 33000.0;
        //
        //  Tension ratio (Euler-Eytelwein): T1/T2 = e^(mu * theta)
        public double CalculateTensionRatio(double frictionCoefficient, double wrapAngle) =>
            Math.Exp(frictionCoefficient * wrapAngle);
        //
        //  Centrifugal tension (lbf): Tc = (w/g) * v²
        public double CalculateCentrifugalTension(double weightPerUnitLength, double beltSpeedFtPerSec) =>
            (weightPerUnitLength / 32.174) * beltSpeedFtPerSec * beltSpeedFtPerSec;
        //
        //  Open belt length (in): L = 2C + (pi/2)(D+d) + (D-d)²/(4C)
        public double CalculateBeltLength(double centerDistance, double largePulleyDiameter,
            double smallPulleyDiameter)
        {
            double sumTerm = (Math.PI / 2.0) * (largePulleyDiameter + smallPulleyDiameter);
            double diffTerm = Math.Pow(largePulleyDiameter - smallPulleyDiameter, 2) / (4.0 * centerDistance);
            return (2.0 * centerDistance) + sumTerm + diffTerm;
        }
        //
        //  Crossed belt length (in): L = 2C + (pi/2)(D+d) + (D+d)²/(4C)
        public double CalculateCrossedBeltLength(double centerDistance, double largePulleyDiameter,
            double smallPulleyDiameter)
        {
            double sumTerm = (Math.PI / 2.0) * (largePulleyDiameter + smallPulleyDiameter);
            double diffTerm = Math.Pow(largePulleyDiameter + smallPulleyDiameter, 2) / (4.0 * centerDistance);
            return (2.0 * centerDistance) + sumTerm + diffTerm;
        }
        //
        //  Speed ratio: D_driven / D_driver
        public double CalculateSpeedRatio(double driverDiameter, double drivenDiameter) =>
            driverDiameter == 0 ? 0 : drivenDiameter / driverDiameter;
        //
        //  Wrap angle (rad): theta = pi - 2*arcsin((D-d)/(2C))
        public double CalculateWrapAngle(double largePulleyDiameter, double smallPulleyDiameter,
            double centerDistance)
        {
            if (centerDistance == 0) return 0;
            double sinValue = (largePulleyDiameter - smallPulleyDiameter) / (2.0 * centerDistance);
            return Math.PI - 2.0 * Math.Asin(sinValue);
        }
        //
        //  Initial tension (lbf): Ti = (T1 + T2) / 2
        public double CalculateInitialTension(double tightSideTension, double slackSideTension) =>
            (tightSideTension + slackSideTension) / 2.0;
        //
        //  Effective tension (lbf): Te = T1 - T2
        public double CalculateEffectiveTension(double tightSideTension, double slackSideTension) =>
            tightSideTension - slackSideTension;
        //
        public Boolean CheckBeltSpeed(double operatingSpeed, double maxSpeed) => operatingSpeed <= maxSpeed;
    }
}
