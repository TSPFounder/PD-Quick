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
    public class Transmission : SE_System
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private TransmissionTypeEnum _TransmissionType;
        //
        //  Parameters
        private CAD_Parameter _InputSpeed;               //  RPM
        private CAD_Parameter _OutputSpeed;              //  RPM
        private CAD_Parameter _InputTorque;              //  lb-ft
        private CAD_Parameter _OutputTorque;             //  lb-ft
        private CAD_Parameter _GearRatio;
        private CAD_Parameter _Efficiency;               //  percentage
        private CAD_Parameter _Weight;                   //  lbs
        //
        //  Speeds
        private int _NumberOfSpeeds;
        private int _CurrentSpeedIndex;
        private List<CAD_Parameter> _GearRatios;
        //
        //  Dimensions
        private CAD_Dimension _Length;
        private CAD_Dimension _Width;
        private CAD_Dimension _Height;
        //
        //  Booleans
        private Boolean _IsReversible;
        private Boolean _IsLocked;
        private Boolean _IsEngaged;
        //
        //  Shafts
        private Shaft _CurrentShaft;
        private List<Shaft> _MyShafts;
        //
        //  Bearings
        private Bearing _CurrentBearing;
        private List<Bearing> _MyBearings;
        //
        //  Gear Sets
        private GearSet _CurrentGearSet;
        private List<GearSet> _MyGearSets;
        //
        //  Brakes
        private Brake _CurrentBrake;
        private List<Brake> _MyBrakes;
        //
        //  Sprockets & Chains
        private Sprocket _CurrentSprocket;
        private List<Sprocket> _MySprockets;
        private RollerChain _CurrentChain;
        private List<RollerChain> _MyChains;
        //
        //  Belts
        private MechanicalBelt _CurrentBelt;
        private List<MechanicalBelt> _MyBelts;
        //
        //  Case
        private StructuralCase _MyCase;
        //
        //  Material
        private Material _MyMaterial;


        //  ENUMERATIONS
        public enum TransmissionTypeEnum
        {
            Manual = 0, Automatic, CVT, DualClutch, Planetary,
            Lepelletier, Ravigneaux, Other
        }


        //  CONSTRUCTOR
        public Transmission()
        {
            _MyShafts = new List<Shaft>();
            _MyBearings = new List<Bearing>();
            _MyGearSets = new List<GearSet>();
            _MyBrakes = new List<Brake>();
            _MySprockets = new List<Sprocket>();
            _MyChains = new List<RollerChain>();
            _MyBelts = new List<MechanicalBelt>();
            _GearRatios = new List<CAD_Parameter>();
            _CurrentSpeedIndex = 0;
            _IsEngaged = false;
            _IsLocked = false;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public TransmissionTypeEnum TransmissionType { get => _TransmissionType; set => _TransmissionType = value; }
        //
        //  Parameters
        public CAD_Parameter InputSpeed { get => _InputSpeed; set => _InputSpeed = value; }
        public CAD_Parameter OutputSpeed { get => _OutputSpeed; set => _OutputSpeed = value; }
        public CAD_Parameter InputTorque { get => _InputTorque; set => _InputTorque = value; }
        public CAD_Parameter OutputTorque { get => _OutputTorque; set => _OutputTorque = value; }
        public CAD_Parameter GearRatio { get => _GearRatio; set => _GearRatio = value; }
        public CAD_Parameter Efficiency { get => _Efficiency; set => _Efficiency = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        //
        //  Speeds
        public int NumberOfSpeeds { get => _NumberOfSpeeds; set => _NumberOfSpeeds = value; }
        public int CurrentSpeedIndex { get => _CurrentSpeedIndex; set => _CurrentSpeedIndex = value; }
        public List<CAD_Parameter> GearRatios { get => _GearRatios; set => _GearRatios = value; }
        //
        //  Dimensions
        public CAD_Dimension Length { get => _Length; set => _Length = value; }
        public CAD_Dimension Width { get => _Width; set => _Width = value; }
        public CAD_Dimension Height { get => _Height; set => _Height = value; }
        //
        //  Booleans
        public Boolean IsReversible { get => _IsReversible; set => _IsReversible = value; }
        public Boolean IsLocked { get => _IsLocked; set => _IsLocked = value; }
        public Boolean IsEngaged { get => _IsEngaged; set => _IsEngaged = value; }
        //
        //  Shafts
        public Shaft CurrentShaft { get => _CurrentShaft; set => _CurrentShaft = value; }
        public List<Shaft> MyShafts { get => _MyShafts; set => _MyShafts = value; }
        //
        //  Bearings
        public Bearing CurrentBearing { get => _CurrentBearing; set => _CurrentBearing = value; }
        public List<Bearing> MyBearings { get => _MyBearings; set => _MyBearings = value; }
        //
        //  Gear Sets
        public GearSet CurrentGearSet { get => _CurrentGearSet; set => _CurrentGearSet = value; }
        public List<GearSet> MyGearSets { get => _MyGearSets; set => _MyGearSets = value; }
        //
        //  Brakes
        public Brake CurrentBrake { get => _CurrentBrake; set => _CurrentBrake = value; }
        public List<Brake> MyBrakes { get => _MyBrakes; set => _MyBrakes = value; }
        //
        //  Sprockets & Chains
        public Sprocket CurrentSprocket { get => _CurrentSprocket; set => _CurrentSprocket = value; }
        public List<Sprocket> MySprockets { get => _MySprockets; set => _MySprockets = value; }
        public RollerChain CurrentChain { get => _CurrentChain; set => _CurrentChain = value; }
        public List<RollerChain> MyChains { get => _MyChains; set => _MyChains = value; }
        //
        //  Belts
        public MechanicalBelt CurrentBelt { get => _CurrentBelt; set => _CurrentBelt = value; }
        public List<MechanicalBelt> MyBelts { get => _MyBelts; set => _MyBelts = value; }
        //
        //  Case
        public StructuralCase MyCase { get => _MyCase; set => _MyCase = value; }
        //
        //  Material
        public Material MyMaterial { get => _MyMaterial; set => _MyMaterial = value; }


        //  METHODS
        //
        //  Overall gear ratio: i = n_in / n_out
        public double CalculateGearRatio(double inputSpeed, double outputSpeed) =>
            outputSpeed == 0 ? 0 : inputSpeed / outputSpeed;
        //
        //  Output speed (RPM): n_out = n_in / i
        public double CalculateOutputSpeed(double inputSpeed, double gearRatio) =>
            gearRatio == 0 ? 0 : inputSpeed / gearRatio;
        //
        //  Output torque: T_out = T_in * i * eta
        public double CalculateOutputTorque(double inputTorque, double gearRatio, double efficiency) =>
            inputTorque * gearRatio * efficiency;
        //
        //  Transmitted power (HP): P = T * n / 5252
        public double CalculatePower(double torque, double rpm) => (torque * rpm) / 5252.0;
        //
        //  Shift up
        public Boolean ShiftUp()
        {
            if (_CurrentSpeedIndex < _GearRatios.Count - 1)
            {
                _CurrentSpeedIndex++;
                _GearRatio = _GearRatios[_CurrentSpeedIndex];
                return true;
            }
            return false;
        }
        //
        //  Shift down
        public Boolean ShiftDown()
        {
            if (_CurrentSpeedIndex > 0)
            {
                _CurrentSpeedIndex--;
                _GearRatio = _GearRatios[_CurrentSpeedIndex];
                return true;
            }
            return false;
        }
        //
        public void Engage()
        {
            _IsEngaged = true;
            _IsLocked = false;
        }
        //
        public void Disengage() => _IsEngaged = false;
        //
        public void Lock()
        {
            _IsLocked = true;
            _IsEngaged = false;
        }
        //
        public void AddShaft(Shaft shaft)
        {
            _MyShafts.Add(shaft);
            _CurrentShaft = shaft;
        }
        public void AddBearing(Bearing bearing)
        {
            _MyBearings.Add(bearing);
            _CurrentBearing = bearing;
        }
        public void AddGearSet(GearSet gearSet)
        {
            _MyGearSets.Add(gearSet);
            _CurrentGearSet = gearSet;
        }
        public void AddBrake(Brake brake)
        {
            _MyBrakes.Add(brake);
            _CurrentBrake = brake;
        }
        public void AddGearRatio(CAD_Parameter ratio)
        {
            _GearRatios.Add(ratio);
            _NumberOfSpeeds = _GearRatios.Count;
        }
    }
}
