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
    public class FlyWheel : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private FlyWheelTypeEnum _FlyWheelType;
        //
        //  Parameters
        private CAD_Parameter _MomentOfInertia;          //  lb-in-s² (mass moment of inertia)
        private CAD_Parameter _StoredEnergy;             //  in-lb (kinetic energy at operating speed)
        private CAD_Parameter _MaxSpeed;                 //  RPM
        private CAD_Parameter _OperatingSpeed;           //  RPM (mean operating speed)
        private CAD_Parameter _CoefficientOfFluctuation; //  Cf = (omega_max - omega_min) / omega_avg
        private CAD_Parameter _Weight;                   //  lbs
        private CAD_Parameter _Density;                  //  lb/in³
        //
        //  Ring Gear (starter engagement)
        private int _RingGearTeeth;
        //
        //  Dimensions
        private CAD_Dimension _InnerDiameter;
        private CAD_Dimension _OuterDiameter;
        private CAD_Dimension _Thickness;
        private CAD_Dimension _BoreDiameter;
        private CAD_Dimension _BoltCircleDiameter;
        private CAD_Dimension _HubDiameter;
        private CAD_Dimension _HubLength;
        //
        //  Booleans
        private Boolean _IsDualMass;
        private Boolean _IsBalanced;
        private Boolean _HasRingGear;
        private Boolean _HasKeyway;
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
        //  Connected Shaft
        private Shaft _MyShaft;
        //
        //  Cross Section
        private CAD_Sketch _MyCrossSection;


        //  ENUMERATIONS
        public enum FlyWheelTypeEnum
        {
            SolidDisc = 0, RimType, DualMass, Spoked, Composite, Other
        }


        //  CONSTRUCTOR
        public FlyWheel()
        {
            _IsDualMass = false;
            _IsBalanced = false;
            _HasRingGear = false;
            _HasKeyway = false;
            _RingGearTeeth = 0;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public FlyWheelTypeEnum FlyWheelType { get => _FlyWheelType; set => _FlyWheelType = value; }
        //
        //  Parameters
        public CAD_Parameter MomentOfInertia { get => _MomentOfInertia; set => _MomentOfInertia = value; }
        public CAD_Parameter StoredEnergy { get => _StoredEnergy; set => _StoredEnergy = value; }
        public CAD_Parameter MaxSpeed { get => _MaxSpeed; set => _MaxSpeed = value; }
        public CAD_Parameter OperatingSpeed { get => _OperatingSpeed; set => _OperatingSpeed = value; }
        public CAD_Parameter CoefficientOfFluctuation { get => _CoefficientOfFluctuation; set => _CoefficientOfFluctuation = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        public CAD_Parameter Density { get => _Density; set => _Density = value; }
        //
        //  Ring Gear
        public int RingGearTeeth { get => _RingGearTeeth; set => _RingGearTeeth = value; }
        //
        //  Dimensions
        public CAD_Dimension InnerDiameter { get => _InnerDiameter; set => _InnerDiameter = value; }
        public CAD_Dimension OuterDiameter { get => _OuterDiameter; set => _OuterDiameter = value; }
        public CAD_Dimension Thickness { get => _Thickness; set => _Thickness = value; }
        public CAD_Dimension BoreDiameter { get => _BoreDiameter; set => _BoreDiameter = value; }
        public CAD_Dimension BoltCircleDiameter { get => _BoltCircleDiameter; set => _BoltCircleDiameter = value; }
        public CAD_Dimension HubDiameter { get => _HubDiameter; set => _HubDiameter = value; }
        public CAD_Dimension HubLength { get => _HubLength; set => _HubLength = value; }
        //
        //  Booleans
        public Boolean IsDualMass { get => _IsDualMass; set => _IsDualMass = value; }
        public Boolean IsBalanced { get => _IsBalanced; set => _IsBalanced = value; }
        public Boolean HasRingGear { get => _HasRingGear; set => _HasRingGear = value; }
        public Boolean HasKeyway { get => _HasKeyway; set => _HasKeyway = value; }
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
        //  RPM to angular velocity (rad/s): omega = (2pi * n) / 60
        public double CalculateAngularVelocity(double rpm) =>
            (2.0 * Math.PI * rpm) / 60.0;
        //
        //  Mass moment of inertia for solid disc (lb-in-s²): I = (W / (2g)) * (Ro² + Ri²)
        //  where W = weight (lbs), g = 386.09 in/s²
        public double CalculateMomentOfInertia(double weight, double outerRadius,
            double innerRadius) =>
            (weight / (2.0 * 386.09)) * (outerRadius * outerRadius + innerRadius * innerRadius);
        //
        //  Mass moment of inertia from density (lb-in-s²):
        //  I = (pi * rho * t) / (2g) * (Ro⁴ - Ri⁴)
        public double CalculateMomentOfInertiaFromDensity(double density, double thickness,
            double outerRadius, double innerRadius) =>
            (Math.PI * density * thickness / (2.0 * 386.09)) *
            (Math.Pow(outerRadius, 4) - Math.Pow(innerRadius, 4));
        //
        //  Flywheel weight (lbs): W = pi * rho * t * (Ro² - Ri²)
        public double CalculateWeight(double density, double thickness, double outerRadius,
            double innerRadius) =>
            Math.PI * density * thickness * (outerRadius * outerRadius - innerRadius * innerRadius);
        //
        //  Kinetic energy (in-lb): E = (1/2) * I * omega²
        public double CalculateKineticEnergy(double momentOfInertia, double angularVelocity) =>
            0.5 * momentOfInertia * angularVelocity * angularVelocity;
        //
        //  Energy change between two speeds (in-lb): deltaE = (1/2) * I * (omega1² - omega2²)
        public double CalculateEnergyChange(double momentOfInertia, double angularVelocityHigh,
            double angularVelocityLow) =>
            0.5 * momentOfInertia * (angularVelocityHigh * angularVelocityHigh -
            angularVelocityLow * angularVelocityLow);
        //
        //  Angular momentum (lb-in-s): L = I * omega
        public double CalculateAngularMomentum(double momentOfInertia, double angularVelocity) =>
            momentOfInertia * angularVelocity;
        //
        //  Coefficient of fluctuation: Cf = (omega_max - omega_min) / omega_avg
        public double CalculateCoefficientOfFluctuation(double maxSpeed, double minSpeed)
        {
            double avgSpeed = (maxSpeed + minSpeed) / 2.0;
            if (avgSpeed == 0) return 0;
            return (maxSpeed - minSpeed) / avgSpeed;
        }
        //
        //  Required moment of inertia for a given energy fluctuation and Cf:
        //  I = deltaE / (Cf * omega_avg²)
        public double CalculateRequiredMomentOfInertia(double energyFluctuation,
            double coefficientOfFluctuation, double averageAngularVelocity)
        {
            double denominator = coefficientOfFluctuation * averageAngularVelocity *
                averageAngularVelocity;
            if (denominator == 0) return 0;
            return energyFluctuation / denominator;
        }
        //
        //  Torque to accelerate/decelerate (lb-in): T = I * alpha
        public double CalculateTorque(double momentOfInertia, double angularAcceleration) =>
            momentOfInertia * angularAcceleration;
        //
        //  Time to reach target speed (s): t = (I * delta_omega) / T
        public double CalculateSpinUpTime(double momentOfInertia, double speedChangeRadPerSec,
            double appliedTorque) =>
            appliedTorque == 0 ? 0 : (momentOfInertia * Math.Abs(speedChangeRadPerSec)) / appliedTorque;
        //
        //  Rim hoop stress (psi): sigma = rho * omega² * r²
        //  where rho = density (lb/in³ / g), r = mean rim radius (in)
        public double CalculateRimHoopStress(double density, double angularVelocity,
            double meanRimRadius) =>
            (density / 386.09) * angularVelocity * angularVelocity *
            meanRimRadius * meanRimRadius;
        //
        //  Maximum tangential velocity at outer rim (in/s): v = omega * Ro
        public double CalculateTipSpeed(double angularVelocity, double outerRadius) =>
            angularVelocity * outerRadius;
        //
        //  Power stored/released (HP): P = T * n / 63025
        //  where T = torque (lb-in), n = RPM
        public double CalculatePower(double torque, double rpm) =>
            (torque * rpm) / 63025.0;
        //
        //  Burst speed safety factor: SF = sigma_uts / sigma_hoop
        public double CalculateBurstSafetyFactor(double ultimateTensileStrength,
            double hoopStress) =>
            hoopStress == 0 ? 0 : ultimateTensileStrength / hoopStress;
        //
        public Boolean CheckSpeedLimit(double operatingSpeed, double maxSpeed) =>
            operatingSpeed <= maxSpeed;
        //
        public Boolean CheckBurstSafety(double safetyFactor, double minimumSafetyFactor) =>
            safetyFactor >= minimumSafetyFactor;
    }
}
