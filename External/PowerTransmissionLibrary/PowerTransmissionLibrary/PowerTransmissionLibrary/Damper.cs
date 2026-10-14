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
    public class Damper : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private DamperTypeEnum _DamperType;
        private DamperMotionEnum _DamperMotion;
        //
        //  Parameters
        private CAD_Parameter _DampingCoefficient;       //  lb-s/in (linear) or lb-ft-s/rad (rotary)
        private CAD_Parameter _SpringRate;               //  lb/in (linear) or lb-ft/rad (rotary)
        private CAD_Parameter _NaturalFrequency;         //  Hz
        private CAD_Parameter _DampingRatio;             //  zeta (dimensionless)
        private CAD_Parameter _CriticalDampingCoefficient;
        private CAD_Parameter _Inertia;                  //  lb-in-s² (rotary) or slugs (linear)
        private CAD_Parameter _Viscosity;                //  cSt (for viscous dampers)
        private CAD_Parameter _Weight;                   //  lbs
        //
        //  Limits
        private CAD_Parameter _MaxForce;                 //  lbf (linear)
        private CAD_Parameter _MaxTorque;                //  lb-ft (rotary)
        private CAD_Parameter _MaxVelocity;              //  in/s (linear) or rad/s (rotary)
        private CAD_Parameter _MaxDisplacement;          //  in (linear) or rad (rotary)
        //
        //  Dimensions
        private CAD_Dimension _Length;
        private CAD_Dimension _OuterDiameter;
        private CAD_Dimension _InnerDiameter;
        private CAD_Dimension _Stroke;
        private CAD_Dimension _ShaftDiameter;
        //
        //  Booleans
        private Boolean _IsAdjustable;
        private Boolean _IsLinear;
        //
        //  Material
        private Material _MyMaterial;
        //
        //  Fastener
        private Fastener _MyFastener;
        //
        //  Mounting Hole
        private CAD_Hole _MountingHole;
        //
        //  Connected Shaft (rotary dampers)
        private Shaft _MyShaft;
        //
        //  Cross Section
        private CAD_Sketch _MyCrossSection;


        //  ENUMERATIONS
        public enum DamperTypeEnum
        {
            Viscous = 0, Elastomeric, Friction, TunedMass,
            MagnetoRheological, Pneumatic, Other
        }
        public enum DamperMotionEnum
        {
            Linear = 0, Rotary
        }


        //  CONSTRUCTOR
        public Damper()
        {
            _IsAdjustable = false;
            _IsLinear = true;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public DamperTypeEnum DamperType { get => _DamperType; set => _DamperType = value; }
        public DamperMotionEnum DamperMotion { get => _DamperMotion; set => _DamperMotion = value; }
        //
        //  Parameters
        public CAD_Parameter DampingCoefficient { get => _DampingCoefficient; set => _DampingCoefficient = value; }
        public CAD_Parameter SpringRate { get => _SpringRate; set => _SpringRate = value; }
        public CAD_Parameter NaturalFrequency { get => _NaturalFrequency; set => _NaturalFrequency = value; }
        public CAD_Parameter DampingRatio { get => _DampingRatio; set => _DampingRatio = value; }
        public CAD_Parameter CriticalDampingCoefficient { get => _CriticalDampingCoefficient; set => _CriticalDampingCoefficient = value; }
        public CAD_Parameter Inertia { get => _Inertia; set => _Inertia = value; }
        public CAD_Parameter Viscosity { get => _Viscosity; set => _Viscosity = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        //
        //  Limits
        public CAD_Parameter MaxForce { get => _MaxForce; set => _MaxForce = value; }
        public CAD_Parameter MaxTorque { get => _MaxTorque; set => _MaxTorque = value; }
        public CAD_Parameter MaxVelocity { get => _MaxVelocity; set => _MaxVelocity = value; }
        public CAD_Parameter MaxDisplacement { get => _MaxDisplacement; set => _MaxDisplacement = value; }
        //
        //  Dimensions
        public CAD_Dimension Length { get => _Length; set => _Length = value; }
        public CAD_Dimension OuterDiameter { get => _OuterDiameter; set => _OuterDiameter = value; }
        public CAD_Dimension InnerDiameter { get => _InnerDiameter; set => _InnerDiameter = value; }
        public CAD_Dimension Stroke { get => _Stroke; set => _Stroke = value; }
        public CAD_Dimension ShaftDiameter { get => _ShaftDiameter; set => _ShaftDiameter = value; }
        //
        //  Booleans
        public Boolean IsAdjustable { get => _IsAdjustable; set => _IsAdjustable = value; }
        public Boolean IsLinear { get => _IsLinear; set => _IsLinear = value; }
        //
        //  Material
        public Material MyMaterial { get => _MyMaterial; set => _MyMaterial = value; }
        //
        //  Fastener
        public Fastener MyFastener { get => _MyFastener; set => _MyFastener = value; }
        //
        //  Mounting Hole
        public CAD_Hole MountingHole { get => _MountingHole; set => _MountingHole = value; }
        //
        //  Connected Shaft
        public Shaft MyShaft { get => _MyShaft; set => _MyShaft = value; }
        //
        //  Cross Section
        public CAD_Sketch MyCrossSection { get => _MyCrossSection; set => _MyCrossSection = value; }


        //  METHODS
        //
        //  Damping force (lbf): F = c * v
        public double CalculateDampingForce(double dampingCoefficient, double velocity) =>
            dampingCoefficient * velocity;
        //
        //  Damping torque (lb-ft): T = c * omega
        public double CalculateDampingTorque(double dampingCoefficient, double angularVelocity) =>
            dampingCoefficient * angularVelocity;
        //
        //  Undamped natural frequency (Hz): fn = sqrt(k/m) / (2pi)
        public double CalculateNaturalFrequency(double springRate, double mass) =>
            mass <= 0 ? 0 : Math.Sqrt(springRate / mass) / (2.0 * Math.PI);
        //
        //  Damped natural frequency (Hz): fd = fn * sqrt(1 - zeta²)
        public double CalculateDampedNaturalFrequency(double naturalFrequency, double dampingRatio) =>
            dampingRatio >= 1.0 ? 0 : naturalFrequency * Math.Sqrt(1.0 - dampingRatio * dampingRatio);
        //
        //  Critical damping coefficient: c_cr = 2 * sqrt(k * m)
        public double CalculateCriticalDampingCoefficient(double springRate, double mass) =>
            (springRate < 0 || mass <= 0) ? 0 : 2.0 * Math.Sqrt(springRate * mass);
        //
        //  Damping ratio: zeta = c / c_cr
        public double CalculateDampingRatio(double dampingCoefficient, double springRate,
            double mass)
        {
            double criticalDamping = CalculateCriticalDampingCoefficient(springRate, mass);
            if (criticalDamping == 0) return 0;
            return dampingCoefficient / criticalDamping;
        }
        //
        //  Transmissibility: T = sqrt((1+(2zr)²) / ((1-r²)²+(2zr)²))
        public double CalculateTransmissibility(double frequencyRatio, double dampingRatio)
        {
            double r = frequencyRatio;
            double z = dampingRatio;
            double numerator = 1.0 + Math.Pow(2.0 * z * r, 2);
            double denominator = Math.Pow(1.0 - r * r, 2) + Math.Pow(2.0 * z * r, 2);
            if (denominator == 0) return 0;
            return Math.Sqrt(numerator / denominator);
        }
        //
        //  Energy dissipated per cycle: E = pi * c * omega * X²
        public double CalculateEnergyDissipatedPerCycle(double dampingCoefficient,
            double excitationFrequency, double amplitude) =>
            Math.PI * dampingCoefficient * excitationFrequency * amplitude * amplitude;
        //
        //  Power dissipated: P = c * v²
        public double CalculatePowerDissipated(double dampingCoefficient, double velocity) =>
            dampingCoefficient * velocity * velocity;
        //
        //  Logarithmic decrement: delta = (2pi * zeta) / sqrt(1 - zeta²)
        public double CalculateLogarithmicDecrement(double dampingRatio) =>
            dampingRatio >= 1.0 ? 0 :
            (2.0 * Math.PI * dampingRatio) / Math.Sqrt(1.0 - dampingRatio * dampingRatio);
        //
        public Boolean IsUnderDamped(double dampingRatio) => dampingRatio < 1.0;
        public Boolean IsCriticallyDamped(double dampingRatio, double tolerance) => Math.Abs(dampingRatio - 1.0) <= tolerance;
        public Boolean IsOverDamped(double dampingRatio) => dampingRatio > 1.0;
    }
}
