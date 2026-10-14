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
    public class ShockAbsorber : StructuralElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private ShockAbsorberTypeEnum _ShockAbsorberType;
        private MountTypeEnum _MountType;
        //
        //  Damping Parameters
        private CAD_Parameter _CompressionDampingRate;   //  lb-s/in
        private CAD_Parameter _ReboundDampingRate;       //  lb-s/in
        private CAD_Parameter _SpringRate;               //  lb/in (if integrated spring)
        private CAD_Parameter _GasChargePressure;        //  psi
        private CAD_Parameter _FluidViscosity;           //  cSt
        private CAD_Parameter _Weight;                   //  lbs
        //
        //  Energy
        private CAD_Parameter _MaxEnergyPerCycle;        //  in-lb
        private CAD_Parameter _MaxEnergyPerHour;         //  in-lb/hr
        //
        //  Impact
        private CAD_Parameter _MaxEffectiveWeight;       //  lbs
        private CAD_Parameter _MaxImpactVelocity;        //  in/s
        //
        //  Force Limits
        private CAD_Parameter _MaxCompressionForce;      //  lbf
        private CAD_Parameter _MaxReboundForce;          //  lbf
        private CAD_Parameter _MaxStaticLoad;            //  lbf
        //
        //  Dimensions
        private CAD_Dimension _ExtendedLength;
        private CAD_Dimension _CompressedLength;
        private CAD_Dimension _Stroke;
        private CAD_Dimension _BodyOuterDiameter;
        private CAD_Dimension _PistonDiameter;
        private CAD_Dimension _RodDiameter;
        //
        //  Operating Conditions
        private double _MinOperatingTemp;                //  °F
        private double _MaxOperatingTemp;                //  °F
        private int _MaxCyclesPerMinute;
        //
        //  Fatigue
        private long _RatedCycleLife;
        private long _CurrentCycleCount;
        //
        //  Booleans
        private Boolean _IsAdjustable;
        private Boolean _IsGasCharged;
        private Boolean _HasIntegratedSpring;
        private Boolean _IsSelfCompensating;
        //
        //  Material
        private Material _BodyMaterial;
        private Material _RodMaterial;
        //
        //  Fastener
        private Fastener _MyFastener;
        //
        //  Mounting Holes
        private CAD_Hole _TopMountHole;
        private CAD_Hole _BottomMountHole;
        //
        //  Cross Section
        private CAD_Sketch _MyCrossSection;


        //  ENUMERATIONS
        public enum ShockAbsorberTypeEnum
        {
            Hydraulic = 0, Pneumatic, GasChargedMonotube, GasChargedTwinTube,
            Industrial, SelfCompensating, Other
        }
        public enum MountTypeEnum
        {
            EyeMount = 0, StudMount, FlangeMount, ClevisMount, BarPin, Other
        }


        //  CONSTRUCTOR
        public ShockAbsorber()
        {
            _IsAdjustable = false;
            _IsGasCharged = false;
            _HasIntegratedSpring = false;
            _IsSelfCompensating = false;
            _MinOperatingTemp = -40.0;
            _MaxOperatingTemp = 250.0;
            _MaxCyclesPerMinute = 0;
            _RatedCycleLife = 0;
            _CurrentCycleCount = 0;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public ShockAbsorberTypeEnum ShockAbsorberType { get => _ShockAbsorberType; set => _ShockAbsorberType = value; }
        public MountTypeEnum MountType { get => _MountType; set => _MountType = value; }
        //
        //  Damping Parameters
        public CAD_Parameter CompressionDampingRate { get => _CompressionDampingRate; set => _CompressionDampingRate = value; }
        public CAD_Parameter ReboundDampingRate { get => _ReboundDampingRate; set => _ReboundDampingRate = value; }
        public CAD_Parameter SpringRate { get => _SpringRate; set => _SpringRate = value; }
        public CAD_Parameter GasChargePressure { get => _GasChargePressure; set => _GasChargePressure = value; }
        public CAD_Parameter FluidViscosity { get => _FluidViscosity; set => _FluidViscosity = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        //
        //  Energy
        public CAD_Parameter MaxEnergyPerCycle { get => _MaxEnergyPerCycle; set => _MaxEnergyPerCycle = value; }
        public CAD_Parameter MaxEnergyPerHour { get => _MaxEnergyPerHour; set => _MaxEnergyPerHour = value; }
        //
        //  Impact
        public CAD_Parameter MaxEffectiveWeight { get => _MaxEffectiveWeight; set => _MaxEffectiveWeight = value; }
        public CAD_Parameter MaxImpactVelocity { get => _MaxImpactVelocity; set => _MaxImpactVelocity = value; }
        //
        //  Force Limits
        public CAD_Parameter MaxCompressionForce { get => _MaxCompressionForce; set => _MaxCompressionForce = value; }
        public CAD_Parameter MaxReboundForce { get => _MaxReboundForce; set => _MaxReboundForce = value; }
        public CAD_Parameter MaxStaticLoad { get => _MaxStaticLoad; set => _MaxStaticLoad = value; }
        //
        //  Dimensions
        public CAD_Dimension ExtendedLength { get => _ExtendedLength; set => _ExtendedLength = value; }
        public CAD_Dimension CompressedLength { get => _CompressedLength; set => _CompressedLength = value; }
        public CAD_Dimension Stroke { get => _Stroke; set => _Stroke = value; }
        public CAD_Dimension BodyOuterDiameter { get => _BodyOuterDiameter; set => _BodyOuterDiameter = value; }
        public CAD_Dimension PistonDiameter { get => _PistonDiameter; set => _PistonDiameter = value; }
        public CAD_Dimension RodDiameter { get => _RodDiameter; set => _RodDiameter = value; }
        //
        //  Operating Conditions
        public double MinOperatingTemp { get => _MinOperatingTemp; set => _MinOperatingTemp = value; }
        public double MaxOperatingTemp { get => _MaxOperatingTemp; set => _MaxOperatingTemp = value; }
        public int MaxCyclesPerMinute { get => _MaxCyclesPerMinute; set => _MaxCyclesPerMinute = value; }
        //
        //  Fatigue
        public long RatedCycleLife { get => _RatedCycleLife; set => _RatedCycleLife = value; }
        public long CurrentCycleCount { get => _CurrentCycleCount; set => _CurrentCycleCount = value; }
        //
        //  Booleans
        public Boolean IsAdjustable { get => _IsAdjustable; set => _IsAdjustable = value; }
        public Boolean IsGasCharged { get => _IsGasCharged; set => _IsGasCharged = value; }
        public Boolean HasIntegratedSpring { get => _HasIntegratedSpring; set => _HasIntegratedSpring = value; }
        public Boolean IsSelfCompensating { get => _IsSelfCompensating; set => _IsSelfCompensating = value; }
        //
        //  Material
        public Material BodyMaterial { get => _BodyMaterial; set => _BodyMaterial = value; }
        public Material RodMaterial { get => _RodMaterial; set => _RodMaterial = value; }
        //
        //  Fastener
        public Fastener MyFastener { get => _MyFastener; set => _MyFastener = value; }
        //
        //  Mounting Holes
        public CAD_Hole TopMountHole { get => _TopMountHole; set => _TopMountHole = value; }
        public CAD_Hole BottomMountHole { get => _BottomMountHole; set => _BottomMountHole = value; }
        //
        //  Cross Section
        public CAD_Sketch MyCrossSection { get => _MyCrossSection; set => _MyCrossSection = value; }


        //  METHODS
        //
        //  Kinetic energy to absorb (in-lb): E = (W * v²) / (2g)
        public double CalculateKineticEnergy(double effectiveWeight, double impactVelocity) =>
            (effectiveWeight * impactVelocity * impactVelocity) / (2.0 * 386.09);
        //
        //  Effective weight on incline (lbs): W_eff = W * sin(angle)
        public double CalculateEffectiveWeight(double weight, double inclineAngleRad) =>
            weight * Math.Sin(inclineAngleRad);
        //
        //  Average deceleration force (lbf): F_avg = E / s
        public double CalculateAverageDecelerationForce(double kineticEnergy, double stroke) =>
            stroke == 0 ? 0 : kineticEnergy / stroke;
        //
        //  Peak deceleration force (lbf): F_peak = F_avg * efficiency_factor
        public double CalculatePeakDecelerationForce(double averageForce, double efficiencyFactor) =>
            averageForce * efficiencyFactor;
        //
        //  Compression damping force (lbf): F = c_comp * |v|
        public double CalculateCompressionForce(double compressionDampingRate, double velocity) =>
            compressionDampingRate * Math.Abs(velocity);
        //
        //  Rebound damping force (lbf): F = c_reb * |v|
        public double CalculateReboundForce(double reboundDampingRate, double velocity) =>
            reboundDampingRate * Math.Abs(velocity);
        //
        //  Stopping distance (in): s = E / F
        public double CalculateStoppingDistance(double kineticEnergy, double allowableForce) =>
            allowableForce == 0 ? 0 : kineticEnergy / allowableForce;
        //
        //  Stopping time (s): t = 2s / v
        public double CalculateStoppingTime(double stroke, double impactVelocity) =>
            impactVelocity == 0 ? 0 : (2.0 * stroke) / impactVelocity;
        //
        //  Deceleration rate (in/s²): a = v² / (2s)
        public double CalculateDeceleration(double impactVelocity, double stroke) =>
            stroke == 0 ? 0 : (impactVelocity * impactVelocity) / (2.0 * stroke);
        //
        //  Deceleration in g's: a / 386.09
        public double CalculateDecelerationInGs(double deceleration) => deceleration / 386.09;
        //
        //  Energy per hour (in-lb/hr): E_cycle * cpm * 60
        public double CalculateEnergyPerHour(double energyPerCycle, int cyclesPerMinute) =>
            energyPerCycle * cyclesPerMinute * 60.0;
        //
        //  Heat generation (BTU/hr): E_hr / 9336
        public double CalculateHeatGenerationPerHour(double energyPerHour) => energyPerHour / 9336.0;
        //
        //  Required stroke (in): s = E / F_max
        public double CalculateRequiredStroke(double kineticEnergy, double maxAllowableForce) =>
            maxAllowableForce == 0 ? 0 : kineticEnergy / maxAllowableForce;
        //
        //  Gas spring force (lbf): F = P * pi * d² / 4
        public double CalculateGasSpringForce(double gasPressure, double pistonDiameter) =>
            gasPressure * Math.PI * pistonDiameter * pistonDiameter / 4.0;
        //
        public void RecordCycle() => _CurrentCycleCount++;
        //
        public Boolean CheckEnergyCapacity(double energyPerCycle, double maxEnergyPerCycle) => energyPerCycle <= maxEnergyPerCycle;
        public Boolean CheckHourlyEnergyCapacity(double energyPerHour, double maxEnergyPerHour) => energyPerHour <= maxEnergyPerHour;
        public Boolean CheckCycleRate(int cyclesPerMinute, int maxCyclesPerMinute) => cyclesPerMinute <= maxCyclesPerMinute;
        public Boolean CheckCycleLife() => _CurrentCycleCount >= _RatedCycleLife && _RatedCycleLife > 0;
        public Boolean CheckTemperatureRange(double operatingTemp) => operatingTemp >= _MinOperatingTemp && operatingTemp <= _MaxOperatingTemp;
    }
}
