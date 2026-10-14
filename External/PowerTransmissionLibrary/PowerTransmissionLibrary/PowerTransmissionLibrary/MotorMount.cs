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
    public class MotorMount : StructuralElement
    {
        //  DECLARATIONS
        //
        //  Features
        private CAD_Feature _WireGuide;
        //
        //  Holes
        private CAD_Hole _CurrentMountingHole;
        private List<CAD_Hole> _MyMountingHoles;
        //
        //  Motors
        private ElectricMotor _CurrentMotor;
        private List<ElectricMotor> _MyElectricMotors;
        //
        //  Fasteners
        private List<Fastener> _MyFasteners;


        //  CONSTRUCTOR
        public MotorMount()
        {
            this.MyCAD_Models = new List<CAD_Model>();
            this.MyElectricMotors = new List<ElectricMotor>();
            this.MyFasteners = new List<Fastener>();
            this.MyMountingHoles = new List<CAD_Hole>();
        }


        //  PROPERTIES
        //
        //  Features
        public CAD_Feature WireGuide { get => _WireGuide; set => _WireGuide = value; }
        //
        //  Holes
        public CAD_Hole CurrentMountingHole { get => _CurrentMountingHole; set => _CurrentMountingHole = value; }
        public List<CAD_Hole> MyMountingHoles { get => _MyMountingHoles; set => _MyMountingHoles = value; }
        //
        //  Motors
        public ElectricMotor CurrentMotor { get => _CurrentMotor; set => _CurrentMotor = value; }
        public List<CAD_Model> MyCAD_Models { get; private set; }
        public List<ElectricMotor> MyElectricMotors { get => _MyElectricMotors; set => _MyElectricMotors = value; }
        //
        //  Fasteners
        public List<Fastener> MyFasteners { get => _MyFasteners; set => _MyFasteners = value; }
    }
}
