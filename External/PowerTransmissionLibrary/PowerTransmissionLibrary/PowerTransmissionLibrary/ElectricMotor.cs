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
    public class ElectricMotor : SE_System
    {
        //  DECLARATIONS
        //
        //  Type
        private ElectricMotorTypeEnum _ElectricMotorType;
        //
        //  Dimensions
        private CAD_Dimension _Length, _Width, _Height;
        private CAD_Dimension _DefaultFilletRadius;
        private List<CAD_Dimension> _MyDimensions;
        //
        //  Parameters
        private CAD_Parameter _MaxCurrent;
        private CAD_Parameter _PeakTorque;
        private CAD_Parameter _MaxRPM;
        private CAD_Parameter _InputVoltage;
        private CAD_Parameter _Horsepower;
        //
        //  Winding
        private int _NumPhases;
        private int _NumTurns;
        //
        //  Booleans
        private Boolean _IsOutrunner;
        private Boolean _IsBrushed;
        private Boolean _IsAC;
        //
        //  Structural Elements
        private StructuralCase _MyCase;
        private Shaft _MyRotorShaft;
        private Bearing _CurrentBearing;
        private List<Bearing> _MyBearings;
        //
        //  Magnetic Elements
        private ElectricalWire _CurrentCoil;
        private List<ElectricalWire> _MyCoils;
        private Magnet _CurrentMagnet;
        private List<Magnet> _MyMagnets;
        //
        //  Electric Elements
        private ElectricCable _CurrentElectricCable;
        private List<ElectricCable> _MyElectricCables;


        //  ENUMERATIONS
        public enum ElectricMotorTypeEnum
        {
            BLDC = 0, Stepper, PMLSM, PMSM, Brushed, Other
        }


        //  CONSTRUCTOR
        public ElectricMotor()
        {
        }


        //  PROPERTIES
        //
        //  Type
        public ElectricMotorTypeEnum ElectricMotorType { get => _ElectricMotorType; set => _ElectricMotorType = value; }
        //
        //  Parameters
        public CAD_Parameter MaxCurrent { get => _MaxCurrent; set => _MaxCurrent = value; }
        public CAD_Parameter PeakTorque { get => _PeakTorque; set => _PeakTorque = value; }
        public CAD_Parameter MaxRPM { get => _MaxRPM; set => _MaxRPM = value; }
        public CAD_Parameter InputVoltage { get => _InputVoltage; set => _InputVoltage = value; }
        public CAD_Parameter Horsepower { get => _Horsepower; set => _Horsepower = value; }
        //
        //  Dimensions
        public CAD_Dimension Length
        {
            get => _Length;
            set { _Length = value; MyDimensions.Add(_Length); }
        }
        public CAD_Dimension Width
        {
            get => _Width;
            set { _Width = value; MyDimensions.Add(_Width); }
        }
        public CAD_Dimension Height
        {
            get => _Height;
            set { _Height = value; MyDimensions.Add(_Height); }
        }
        public CAD_Dimension DefaultFilletRadius
        {
            get => _DefaultFilletRadius;
            set { _DefaultFilletRadius = value; MyDimensions.Add(_DefaultFilletRadius); }
        }
        public List<CAD_Dimension> MyDimensions { get => _MyDimensions; set => _MyDimensions = value; }
        //
        //  Winding
        public int NumPhases { get => _NumPhases; set => _NumPhases = value; }
        public int NumTurns { get => _NumTurns; set => _NumTurns = value; }
        //
        //  Booleans
        public Boolean IsOutrunner { get => _IsOutrunner; set => _IsOutrunner = value; }
        public Boolean IsBrushed { get => _IsBrushed; set => _IsBrushed = value; }
        public Boolean IsAC { get => _IsAC; set => _IsAC = value; }
        //
        //  Structural Elements
        public StructuralCase MyCase { get => _MyCase; set => _MyCase = value; }
        public Shaft MyRotorShaft { get => _MyRotorShaft; set => _MyRotorShaft = value; }
        public Bearing CurrentBearing { get => _CurrentBearing; set => _CurrentBearing = value; }
        public List<Bearing> MyBearings { get => _MyBearings; set => _MyBearings = value; }
        //
        //  Magnetic Elements
        public ElectricalWire CurrentCoil { get => _CurrentCoil; set => _CurrentCoil = value; }
        public List<ElectricalWire> MyCoils { get => _MyCoils; set => _MyCoils = value; }
        public Magnet CurrentMagnet { get => _CurrentMagnet; set => _CurrentMagnet = value; }
        public List<Magnet> MyMagnets { get => _MyMagnets; set => _MyMagnets = value; }
    }
}
