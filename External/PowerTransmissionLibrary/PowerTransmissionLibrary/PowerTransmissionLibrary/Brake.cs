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

namespace PowerTransmission
{
    public class Brake : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private BrakeTypeEnum _BrakeType;
        //
        //  Parameters
        private CAD_Parameter _MaxBrakingTorque;       //  lb-ft
        private CAD_Parameter _MaxSpeed;               //  RPM
        private CAD_Parameter _CoefficientOfFriction;
        private CAD_Parameter _BrakingForce;           //  lbf
        private CAD_Parameter _HydraulicPressure;      //  psi
        private CAD_Parameter _PadArea;                //  in²
        private CAD_Parameter _Weight;                 //  lbs
        //
        //  Pad Wear
        private double _PadWearPercentage;             //  0.0 - 100.0
        private double _PadWearLimit;                  //  percentage threshold
        //
        //  Dimensions
        private CAD_Dimension _Length;
        private CAD_Dimension _Width;
        private CAD_Dimension _RotorDiameter;
        private CAD_Dimension _InnerDiameter;
        private CAD_Dimension _PadThickness;
        //
        //  Booleans
        private Boolean _IsApplied;
        private Boolean _IsOverheated;
        //
        //  Material
        private Material _MyMaterial;
        private Material _FrictionMaterial;
        //
        //  Fastener
        private Fastener _MyFastener;
        //
        //  Mounting Hole
        private CAD_Hole _MountingHole;
        //
        //  Connected Shaft
        private Shaft _MyShaft;


        //  ENUMERATIONS
        public enum BrakeTypeEnum
        {
            Disc = 0, Drum, Band, Caliper, Electromagnetic, Other
        }


        //  CONSTRUCTOR
        public Brake()
        {
            _IsApplied = false;
            _IsOverheated = false;
            _PadWearPercentage = 0.0;
            _PadWearLimit = 80.0;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public BrakeTypeEnum BrakeType { get => _BrakeType; set => _BrakeType = value; }
        //
        //  Parameters
        public CAD_Parameter MaxBrakingTorque { get => _MaxBrakingTorque; set => _MaxBrakingTorque = value; }
        public CAD_Parameter MaxSpeed { get => _MaxSpeed; set => _MaxSpeed = value; }
        public CAD_Parameter CoefficientOfFriction { get => _CoefficientOfFriction; set => _CoefficientOfFriction = value; }
        public CAD_Parameter BrakingForce { get => _BrakingForce; set => _BrakingForce = value; }
        public CAD_Parameter HydraulicPressure { get => _HydraulicPressure; set => _HydraulicPressure = value; }
        public CAD_Parameter PadArea { get => _PadArea; set => _PadArea = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        //
        //  Pad Wear
        public double PadWearPercentage { get => _PadWearPercentage; set => _PadWearPercentage = value; }
        public double PadWearLimit { get => _PadWearLimit; set => _PadWearLimit = value; }
        //
        //  Dimensions
        public CAD_Dimension Length { get => _Length; set => _Length = value; }
        public CAD_Dimension Width { get => _Width; set => _Width = value; }
        public CAD_Dimension RotorDiameter { get => _RotorDiameter; set => _RotorDiameter = value; }
        public CAD_Dimension InnerDiameter { get => _InnerDiameter; set => _InnerDiameter = value; }
        public CAD_Dimension PadThickness { get => _PadThickness; set => _PadThickness = value; }
        //
        //  Booleans
        public Boolean IsApplied { get => _IsApplied; set => _IsApplied = value; }
        public Boolean IsOverheated { get => _IsOverheated; set => _IsOverheated = value; }
        //
        //  Material
        public Material MyMaterial { get => _MyMaterial; set => _MyMaterial = value; }
        public Material FrictionMaterial { get => _FrictionMaterial; set => _FrictionMaterial = value; }
        //
        //  Fastener
        public Fastener MyFastener { get => _MyFastener; set => _MyFastener = value; }
        //
        //  Mounting Hole
        public CAD_Hole MountingHole { get => _MountingHole; set => _MountingHole = value; }
        //
        //  Connected Shaft
        public Shaft MyShaft { get => _MyShaft; set => _MyShaft = value; }


        //  METHODS
        //
        public void Apply() => _IsApplied = true;
        public void Release() => _IsApplied = false;
        //
        //  Braking torque: T = mu * F * r
        public double CalculateBrakingTorque(double frictionCoefficient, double normalForce,
            double effectiveRadius) =>
            frictionCoefficient * normalForce * effectiveRadius;
        //
        //  Braking force (lbf): F = P * A
        public double CalculateBrakingForce(double hydraulicPressure, double padArea) =>
            hydraulicPressure * padArea;
        //
        //  Effective radius (in): r = (Ro + Ri) / 2
        public double CalculateEffectiveRadius(double outerRadius, double innerRadius) =>
            (outerRadius + innerRadius) / 2.0;
        //
        //  Heat generation (BTU/s): Q = mu * F * v
        public double CalculateHeatGeneration(double frictionCoefficient, double normalForce,
            double surfaceVelocity) =>
            frictionCoefficient * normalForce * surfaceVelocity;
        //
        //  Stopping time (s): t = (I * omega) / T
        public double CalculateStoppingTime(double momentOfInertia, double angularVelocity,
            double brakingTorque) =>
            brakingTorque == 0 ? 0 : (momentOfInertia * angularVelocity) / brakingTorque;
        //
        //  Absorbed power (HP): P = T * n / 5252
        public double CalculateAbsorbedPower(double brakingTorque, double rpm) =>
            (brakingTorque * rpm) / 5252.0;
        //
        public Boolean CheckPadWear() => _PadWearPercentage >= _PadWearLimit;
    }
}
