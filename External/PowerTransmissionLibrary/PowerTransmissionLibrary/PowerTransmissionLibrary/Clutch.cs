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
    public class Clutch : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private ClutchTypeEnum _ClutchType;
        //
        //  Parameters
        private CAD_Parameter _MaxTorqueCapacity;    //  lb-ft
        private CAD_Parameter _MaxRPM;               //  RPM
        private CAD_Parameter _CoefficientOfFriction;
        private CAD_Parameter _ClampingForce;        //  lbf
        private CAD_Parameter _SpringForce;          //  lbf
        private CAD_Parameter _EngagementForce;      //  lbf
        private CAD_Parameter _Weight;               //  lbs
        //
        //  Friction Surfaces
        private int _NumberOfFrictionSurfaces;
        //
        //  Dimensions
        private CAD_Dimension _InnerDiameter;
        private CAD_Dimension _OuterDiameter;
        private CAD_Dimension _Thickness;
        private CAD_Dimension _FrictionDiscThickness;
        //
        //  Booleans
        private Boolean _IsEngaged;
        private Boolean _IsSlipping;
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
        //  Connected Shafts
        private Shaft _InputShaft;
        private Shaft _OutputShaft;
        //
        //  FlyWheel
        private FlyWheel _MyFlyWheel;


        //  ENUMERATIONS
        public enum ClutchTypeEnum
        {
            FrictionDisc = 0,
            Centrifugal,
            Cone,
            Dog,
            Electromagnetic,
            Hydraulic,
            MultiPlate,
            Other
        }


        //  CONSTRUCTOR
        public Clutch()
        {
            _IsEngaged = false;
            _IsSlipping = false;
            _NumberOfFrictionSurfaces = 2;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public ClutchTypeEnum ClutchType { get => _ClutchType; set => _ClutchType = value; }
        //
        //  Parameters
        public CAD_Parameter MaxTorqueCapacity { get => _MaxTorqueCapacity; set => _MaxTorqueCapacity = value; }
        public CAD_Parameter MaxRPM { get => _MaxRPM; set => _MaxRPM = value; }
        public CAD_Parameter CoefficientOfFriction { get => _CoefficientOfFriction; set => _CoefficientOfFriction = value; }
        public CAD_Parameter ClampingForce { get => _ClampingForce; set => _ClampingForce = value; }
        public CAD_Parameter SpringForce { get => _SpringForce; set => _SpringForce = value; }
        public CAD_Parameter EngagementForce { get => _EngagementForce; set => _EngagementForce = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        //
        //  Friction Surfaces
        public int NumberOfFrictionSurfaces { get => _NumberOfFrictionSurfaces; set => _NumberOfFrictionSurfaces = value; }
        //
        //  Dimensions
        public CAD_Dimension InnerDiameter { get => _InnerDiameter; set => _InnerDiameter = value; }
        public CAD_Dimension OuterDiameter { get => _OuterDiameter; set => _OuterDiameter = value; }
        public CAD_Dimension Thickness { get => _Thickness; set => _Thickness = value; }
        public CAD_Dimension FrictionDiscThickness { get => _FrictionDiscThickness; set => _FrictionDiscThickness = value; }
        //
        //  Booleans
        public Boolean IsEngaged { get => _IsEngaged; set => _IsEngaged = value; }
        public Boolean IsSlipping { get => _IsSlipping; set => _IsSlipping = value; }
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
        //  Connected Shafts
        public Shaft InputShaft { get => _InputShaft; set => _InputShaft = value; }
        public Shaft OutputShaft { get => _OutputShaft; set => _OutputShaft = value; }
        //
        //  FlyWheel
        public FlyWheel MyFlyWheel { get => _MyFlyWheel; set => _MyFlyWheel = value; }


        //  METHODS
        //
        public void Engage()
        {
            _IsEngaged = true;
            _IsSlipping = false;
        }
        //
        public void Disengage()
        {
            _IsEngaged = false;
            _IsSlipping = false;
        }
        //
        //  Torque capacity: T = n * mu * F * Rm, where Rm = (Ro + Ri) / 2
        public double CalculateTorqueCapacity(double frictionCoefficient, double clampingForce,
            double outerRadius, double innerRadius)
        {
            double meanRadius = (outerRadius + innerRadius) / 2.0;
            return _NumberOfFrictionSurfaces * frictionCoefficient * clampingForce * meanRadius;
        }
        //
        //  Required clamping force: F = T / (n * mu * Rm)
        public double CalculateClampingForce(double requiredTorque, double frictionCoefficient,
            double outerRadius, double innerRadius)
        {
            double meanRadius = (outerRadius + innerRadius) / 2.0;
            double denominator = _NumberOfFrictionSurfaces * frictionCoefficient * meanRadius;
            if (denominator == 0)
                return 0;
            return requiredTorque / denominator;
        }
        //
        //  Check torque limit and set slipping state
        public Boolean IsWithinTorqueLimit(double appliedTorque, double torqueCapacity)
        {
            if (appliedTorque > torqueCapacity)
            {
                _IsSlipping = true;
                return false;
            }
            _IsSlipping = false;
            return true;
        }
        //
        //  Transmitted power (HP): P = T * n / 5252
        public double CalculatePower(double torque, double rpm) => (torque * rpm) / 5252.0;
        //
        //  Mean friction radius: Rm = (Ro + Ri) / 2
        public double CalculateMeanFrictionRadius(double outerRadius, double innerRadius) =>
            (outerRadius + innerRadius) / 2.0;
    }
}
