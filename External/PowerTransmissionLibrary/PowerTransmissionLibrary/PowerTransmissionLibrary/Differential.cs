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
    public class Differential : SE_System
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private DifferentialTypeEnum _DifferentialType;
        //
        //  Parameters
        private CAD_Parameter _InputSpeed;               //  RPM
        private CAD_Parameter _LeftOutputSpeed;          //  RPM
        private CAD_Parameter _RightOutputSpeed;         //  RPM
        private CAD_Parameter _InputTorque;              //  lb-ft
        private CAD_Parameter _LeftOutputTorque;         //  lb-ft
        private CAD_Parameter _RightOutputTorque;        //  lb-ft
        private CAD_Parameter _RingPinionRatio;
        private CAD_Parameter _Efficiency;               //  percentage
        private CAD_Parameter _Weight;                   //  lbs
        //
        //  Limited-Slip
        private CAD_Parameter _BiasRatio;                //  torque bias ratio (TBR)
        private CAD_Parameter _PreloadTorque;            //  lb-ft
        private CAD_Parameter _LockingPercentage;        //  0.0 - 100.0
        //
        //  Gear Tooth Counts
        private int _RingGearTeeth;
        private int _PinionGearTeeth;
        private int _NumberOfSpiderGears;
        //
        //  Dimensions
        private CAD_Dimension _RingGearDiameter;
        private CAD_Dimension _PinionGearDiameter;
        private CAD_Dimension _CaseOuterDiameter;
        private CAD_Dimension _CaseLength;
        //
        //  Booleans
        private Boolean _IsLocked;
        private Boolean _IsLimitedSlip;
        //
        //  Gears
        private Gear _RingGear;
        private Gear _PinionGear;
        private List<Gear> _SpiderGears;
        private Gear _LeftSideGear;
        private Gear _RightSideGear;
        //
        //  Shafts
        private Shaft _InputShaft;
        private Shaft _LeftAxleShaft;
        private Shaft _RightAxleShaft;
        private Shaft _CrossPin;
        //
        //  Bearings
        private Bearing _PinionBearing;
        private Bearing _LeftCarrierBearing;
        private Bearing _RightCarrierBearing;
        private List<Bearing> _MyBearings;
        //
        //  Case / Housing
        private StructuralCase _DifferentialCase;
        private StructuralCase _CarrierHousing;
        //
        //  Material
        private Material _GearMaterial;
        private Material _CaseMaterial;
        //
        //  Clutch (limited-slip)
        private Clutch _MyClutch;


        //  ENUMERATIONS
        public enum DifferentialTypeEnum
        {
            Open = 0, LimitedSlipClutch, LimitedSlipViscous, Torsen,
            Locking, Electronic, Spool, Other
        }


        //  CONSTRUCTOR
        public Differential()
        {
            _SpiderGears = new List<Gear>();
            _MyBearings = new List<Bearing>();
            _NumberOfSpiderGears = 2;
            _IsLocked = false;
            _IsLimitedSlip = false;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public DifferentialTypeEnum DifferentialType { get => _DifferentialType; set => _DifferentialType = value; }
        //
        //  Parameters
        public CAD_Parameter InputSpeed { get => _InputSpeed; set => _InputSpeed = value; }
        public CAD_Parameter LeftOutputSpeed { get => _LeftOutputSpeed; set => _LeftOutputSpeed = value; }
        public CAD_Parameter RightOutputSpeed { get => _RightOutputSpeed; set => _RightOutputSpeed = value; }
        public CAD_Parameter InputTorque { get => _InputTorque; set => _InputTorque = value; }
        public CAD_Parameter LeftOutputTorque { get => _LeftOutputTorque; set => _LeftOutputTorque = value; }
        public CAD_Parameter RightOutputTorque { get => _RightOutputTorque; set => _RightOutputTorque = value; }
        public CAD_Parameter RingPinionRatio { get => _RingPinionRatio; set => _RingPinionRatio = value; }
        public CAD_Parameter Efficiency { get => _Efficiency; set => _Efficiency = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        //
        //  Limited-Slip
        public CAD_Parameter BiasRatio { get => _BiasRatio; set => _BiasRatio = value; }
        public CAD_Parameter PreloadTorque { get => _PreloadTorque; set => _PreloadTorque = value; }
        public CAD_Parameter LockingPercentage { get => _LockingPercentage; set => _LockingPercentage = value; }
        //
        //  Gear Tooth Counts
        public int RingGearTeeth { get => _RingGearTeeth; set => _RingGearTeeth = value; }
        public int PinionGearTeeth { get => _PinionGearTeeth; set => _PinionGearTeeth = value; }
        public int NumberOfSpiderGears { get => _NumberOfSpiderGears; set => _NumberOfSpiderGears = value; }
        //
        //  Dimensions
        public CAD_Dimension RingGearDiameter { get => _RingGearDiameter; set => _RingGearDiameter = value; }
        public CAD_Dimension PinionGearDiameter { get => _PinionGearDiameter; set => _PinionGearDiameter = value; }
        public CAD_Dimension CaseOuterDiameter { get => _CaseOuterDiameter; set => _CaseOuterDiameter = value; }
        public CAD_Dimension CaseLength { get => _CaseLength; set => _CaseLength = value; }
        //
        //  Booleans
        public Boolean IsLocked { get => _IsLocked; set => _IsLocked = value; }
        public Boolean IsLimitedSlip { get => _IsLimitedSlip; set => _IsLimitedSlip = value; }
        //
        //  Gears
        public Gear RingGear { get => _RingGear; set => _RingGear = value; }
        public Gear PinionGear { get => _PinionGear; set => _PinionGear = value; }
        public List<Gear> SpiderGears { get => _SpiderGears; set => _SpiderGears = value; }
        public Gear LeftSideGear { get => _LeftSideGear; set => _LeftSideGear = value; }
        public Gear RightSideGear { get => _RightSideGear; set => _RightSideGear = value; }
        //
        //  Shafts
        public Shaft InputShaft { get => _InputShaft; set => _InputShaft = value; }
        public Shaft LeftAxleShaft { get => _LeftAxleShaft; set => _LeftAxleShaft = value; }
        public Shaft RightAxleShaft { get => _RightAxleShaft; set => _RightAxleShaft = value; }
        public Shaft CrossPin { get => _CrossPin; set => _CrossPin = value; }
        //
        //  Bearings
        public Bearing PinionBearing { get => _PinionBearing; set => _PinionBearing = value; }
        public Bearing LeftCarrierBearing { get => _LeftCarrierBearing; set => _LeftCarrierBearing = value; }
        public Bearing RightCarrierBearing { get => _RightCarrierBearing; set => _RightCarrierBearing = value; }
        public List<Bearing> MyBearings { get => _MyBearings; set => _MyBearings = value; }
        //
        //  Case / Housing
        public StructuralCase DifferentialCase { get => _DifferentialCase; set => _DifferentialCase = value; }
        public StructuralCase CarrierHousing { get => _CarrierHousing; set => _CarrierHousing = value; }
        //
        //  Material
        public Material GearMaterial { get => _GearMaterial; set => _GearMaterial = value; }
        public Material CaseMaterial { get => _CaseMaterial; set => _CaseMaterial = value; }
        //
        //  Clutch (limited-slip)
        public Clutch MyClutch { get => _MyClutch; set => _MyClutch = value; }


        //  METHODS
        //
        //  Ring-to-pinion gear ratio: i = N_ring / N_pinion
        public double CalculateRingPinionRatio(int ringTeeth, int pinionTeeth) =>
            pinionTeeth == 0 ? 0 : (double)ringTeeth / pinionTeeth;
        //
        //  Carrier speed (RPM): n_carrier = n_pinion * (N_pinion / N_ring)
        public double CalculateCarrierSpeed(double pinionSpeed, int ringTeeth, int pinionTeeth) =>
            ringTeeth == 0 ? 0 : pinionSpeed * ((double)pinionTeeth / ringTeeth);
        //
        //  Output speeds: n_left + n_right = 2 * n_carrier
        public double CalculateLeftOutputSpeed(double carrierSpeed, double speedDifference) =>
            carrierSpeed + speedDifference;
        public double CalculateRightOutputSpeed(double carrierSpeed, double speedDifference) =>
            carrierSpeed - speedDifference;
        //
        //  Carrier speed from outputs: n_carrier = (n_left + n_right) / 2
        public double CalculateCarrierSpeedFromOutputs(double leftSpeed, double rightSpeed) =>
            (leftSpeed + rightSpeed) / 2.0;
        //
        //  Open diff output torque (equal split): T_side = (T_in * i * eta) / 2
        public double CalculateOpenDiffOutputTorque(double inputTorque, double gearRatio,
            double efficiency) =>
            (inputTorque * gearRatio * efficiency) / 2.0;
        //
        //  Limited-slip high torque side: T_high = T_total * TBR / (TBR + 1)
        public double CalculateLimitedSlipHighTorque(double inputTorque, double gearRatio,
            double efficiency, double biasRatio)
        {
            double totalOutputTorque = inputTorque * gearRatio * efficiency;
            if (biasRatio + 1.0 == 0) return 0;
            return (totalOutputTorque * biasRatio) / (biasRatio + 1.0);
        }
        //
        //  Limited-slip low torque side: T_low = T_total / (TBR + 1)
        public double CalculateLimitedSlipLowTorque(double inputTorque, double gearRatio,
            double efficiency, double biasRatio)
        {
            double totalOutputTorque = inputTorque * gearRatio * efficiency;
            if (biasRatio + 1.0 == 0) return 0;
            return totalOutputTorque / (biasRatio + 1.0);
        }
        //
        //  Turn speed difference: delta = (track * n_carrier) / (2 * turn_radius)
        public double CalculateTurnSpeedDifference(double carrierSpeed, double trackWidth,
            double turnRadius) =>
            turnRadius == 0 ? 0 : (trackWidth * carrierSpeed) / (2.0 * turnRadius);
        //
        //  Transmitted power (HP): P = T * n / 5252
        public double CalculatePower(double torque, double rpm) => (torque * rpm) / 5252.0;
        //
        public void Lock() => _IsLocked = true;
        public void Unlock() => _IsLocked = false;
        //
        public void AddSpiderGear(Gear spiderGear)
        {
            _SpiderGears.Add(spiderGear);
            _NumberOfSpiderGears = _SpiderGears.Count;
        }
        public void AddBearing(Bearing bearing) => _MyBearings.Add(bearing);
        //
        //  Validate: n_left + n_right = 2 * n_carrier (within tolerance)
        public Boolean CheckDifferentialConstraint(double leftSpeed, double rightSpeed,
            double carrierSpeed, double tolerance) =>
            Math.Abs((leftSpeed + rightSpeed) - 2.0 * carrierSpeed) <= tolerance;
    }
}
