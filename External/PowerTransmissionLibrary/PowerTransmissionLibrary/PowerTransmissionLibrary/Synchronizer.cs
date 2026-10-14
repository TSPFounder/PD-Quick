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
    public class Synchronizer : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private SynchronizerTypeEnum _SynchronizerType;
        //
        //  Parameters
        private CAD_Parameter _MaxTorqueCapacity;        //  lb-ft
        private CAD_Parameter _MaxSynchronizingSpeed;    //  RPM (max speed difference)
        private CAD_Parameter _CoefficientOfFriction;
        private CAD_Parameter _IndexingForce;            //  lbf
        private CAD_Parameter _ShiftForce;               //  lbf
        private CAD_Parameter _SpringForce;              //  lbf (detent spring)
        private CAD_Parameter _SynchronizedInertia;      //  lb-in-s²
        private CAD_Parameter _Weight;                   //  lbs
        //
        //  Cone Geometry
        private CAD_Dimension _ConeAngle;                //  degrees (half angle, alpha)
        private CAD_Dimension _ConeMeanDiameter;
        private int _NumberOfFrictionCones;
        //
        //  Dog Teeth
        private int _NumberOfDogTeeth;
        private CAD_Dimension _DogToothEngagementDepth;
        private CAD_Dimension _DogToothChamferAngle;     //  degrees
        //
        //  Dimensions
        private CAD_Dimension _OuterDiameter;
        private CAD_Dimension _InnerDiameter;
        private CAD_Dimension _HubLength;
        private CAD_Dimension _SleeveLength;
        private CAD_Dimension _BlockerRingThickness;
        //
        //  State
        private SynchronizerStateEnum _CurrentState;
        private double _InputSpeed;                      //  RPM (gear side)
        private double _OutputSpeed;                     //  RPM (shaft side)
        //
        //  Booleans
        private Boolean _IsSynchronized;
        private Boolean _IsDoubleActing;
        //
        //  Material
        private Material _HubMaterial;
        private Material _SleeveMaterial;
        private Material _BlockerRingMaterial;
        private Material _FrictionMaterial;
        //
        //  Connected Gear
        private Gear _MyGear;
        //
        //  Connected Shaft
        private Shaft _MyShaft;
        //
        //  Cross Section
        private CAD_Sketch _MyCrossSection;


        //  ENUMERATIONS
        public enum SynchronizerTypeEnum
        {
            SingleCone = 0, DoubleCone, TripleCone, PinType, Other
        }
        public enum SynchronizerStateEnum
        {
            Neutral = 0, Synchronizing, Engaged
        }


        //  CONSTRUCTOR
        public Synchronizer()
        {
            _NumberOfFrictionCones = 1;
            _NumberOfDogTeeth = 0;
            _CurrentState = SynchronizerStateEnum.Neutral;
            _IsSynchronized = false;
            _IsDoubleActing = false;
            _InputSpeed = 0;
            _OutputSpeed = 0;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public SynchronizerTypeEnum SynchronizerType { get => _SynchronizerType; set => _SynchronizerType = value; }
        //
        //  Parameters
        public CAD_Parameter MaxTorqueCapacity { get => _MaxTorqueCapacity; set => _MaxTorqueCapacity = value; }
        public CAD_Parameter MaxSynchronizingSpeed { get => _MaxSynchronizingSpeed; set => _MaxSynchronizingSpeed = value; }
        public CAD_Parameter CoefficientOfFriction { get => _CoefficientOfFriction; set => _CoefficientOfFriction = value; }
        public CAD_Parameter IndexingForce { get => _IndexingForce; set => _IndexingForce = value; }
        public CAD_Parameter ShiftForce { get => _ShiftForce; set => _ShiftForce = value; }
        public CAD_Parameter SpringForce { get => _SpringForce; set => _SpringForce = value; }
        public CAD_Parameter SynchronizedInertia { get => _SynchronizedInertia; set => _SynchronizedInertia = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        //
        //  Cone Geometry
        public CAD_Dimension ConeAngle { get => _ConeAngle; set => _ConeAngle = value; }
        public CAD_Dimension ConeMeanDiameter { get => _ConeMeanDiameter; set => _ConeMeanDiameter = value; }
        public int NumberOfFrictionCones { get => _NumberOfFrictionCones; set => _NumberOfFrictionCones = value; }
        //
        //  Dog Teeth
        public int NumberOfDogTeeth { get => _NumberOfDogTeeth; set => _NumberOfDogTeeth = value; }
        public CAD_Dimension DogToothEngagementDepth { get => _DogToothEngagementDepth; set => _DogToothEngagementDepth = value; }
        public CAD_Dimension DogToothChamferAngle { get => _DogToothChamferAngle; set => _DogToothChamferAngle = value; }
        //
        //  Dimensions
        public CAD_Dimension OuterDiameter { get => _OuterDiameter; set => _OuterDiameter = value; }
        public CAD_Dimension InnerDiameter { get => _InnerDiameter; set => _InnerDiameter = value; }
        public CAD_Dimension HubLength { get => _HubLength; set => _HubLength = value; }
        public CAD_Dimension SleeveLength { get => _SleeveLength; set => _SleeveLength = value; }
        public CAD_Dimension BlockerRingThickness { get => _BlockerRingThickness; set => _BlockerRingThickness = value; }
        //
        //  State
        public SynchronizerStateEnum CurrentState { get => _CurrentState; set => _CurrentState = value; }
        public double InputSpeed { get => _InputSpeed; set => _InputSpeed = value; }
        public double OutputSpeed { get => _OutputSpeed; set => _OutputSpeed = value; }
        //
        //  Booleans
        public Boolean IsSynchronized { get => _IsSynchronized; set => _IsSynchronized = value; }
        public Boolean IsDoubleActing { get => _IsDoubleActing; set => _IsDoubleActing = value; }
        //
        //  Material
        public Material HubMaterial { get => _HubMaterial; set => _HubMaterial = value; }
        public Material SleeveMaterial { get => _SleeveMaterial; set => _SleeveMaterial = value; }
        public Material BlockerRingMaterial { get => _BlockerRingMaterial; set => _BlockerRingMaterial = value; }
        public Material FrictionMaterial { get => _FrictionMaterial; set => _FrictionMaterial = value; }
        //
        //  Connected Gear
        public Gear MyGear { get => _MyGear; set => _MyGear = value; }
        //
        //  Connected Shaft
        public Shaft MyShaft { get => _MyShaft; set => _MyShaft = value; }
        //
        //  Cross Section
        public CAD_Sketch MyCrossSection { get => _MyCrossSection; set => _MyCrossSection = value; }


        //  METHODS
        //
        //  Synchronizing torque (lb-in): T = (n * mu * F * Rm) / sin(alpha)
        public double CalculateSynchronizingTorque(double frictionCoefficient, double axialForce,
            double coneMeanRadius, double coneHalfAngleRad)
        {
            double sinAlpha = Math.Sin(coneHalfAngleRad);
            if (sinAlpha == 0) return 0;
            return (_NumberOfFrictionCones * frictionCoefficient * axialForce * coneMeanRadius)
                / sinAlpha;
        }
        //
        //  Synchronization time (s): t = (I * delta_omega) / T_sync
        public double CalculateSynchronizationTime(double inertia, double speedDifferenceRadPerSec,
            double synchronizingTorque) =>
            synchronizingTorque == 0 ? 0 : (inertia * Math.Abs(speedDifferenceRadPerSec)) / synchronizingTorque;
        //
        //  RPM difference to rad/s: delta_omega = (delta_RPM * 2pi) / 60
        public double CalculateSpeedDifferenceRadPerSec(double speedDifferenceRPM) =>
            (speedDifferenceRPM * 2.0 * Math.PI) / 60.0;
        //
        //  Synchronization energy (in-lb): E = 0.5 * I * delta_omega²
        public double CalculateSynchronizationEnergy(double inertia,
            double speedDifferenceRadPerSec) =>
            0.5 * inertia * speedDifferenceRadPerSec * speedDifferenceRadPerSec;
        //
        //  Indexing force (lbf): F = (T_sync * sin(alpha)) / (n * mu * Rm)
        public double CalculateIndexingForce(double synchronizingTorque, double coneHalfAngleRad,
            double frictionCoefficient, double coneMeanRadius)
        {
            double denominator = _NumberOfFrictionCones * frictionCoefficient * coneMeanRadius;
            if (denominator == 0) return 0;
            return (synchronizingTorque * Math.Sin(coneHalfAngleRad)) / denominator;
        }
        //
        //  Blocking torque: T_block = F * Rm_dog * tan(theta)
        public double CalculateBlockingTorque(double axialForce, double dogTeethMeanRadius,
            double chamferAngleRad) =>
            axialForce * dogTeethMeanRadius * Math.Tan(chamferAngleRad);
        //
        //  Total shift force (lbf): F_shift = F_sync + F_spring + F_drag
        public double CalculateTotalShiftForce(double synchronizingForce, double springForce,
            double dragForce) =>
            synchronizingForce + springForce + dragForce;
        //
        //  Heat generated (in-lb): Q = E_sync
        public double CalculateHeatGenerated(double inertia, double speedDifferenceRadPerSec) =>
            CalculateSynchronizationEnergy(inertia, speedDifferenceRadPerSec);
        //
        //  Heat flux (in-lb/s/in²): q = E / (A * t)
        public double CalculateHeatFlux(double synchronizationEnergy, double coneContactArea,
            double synchronizationTime) =>
            (coneContactArea == 0 || synchronizationTime == 0) ? 0 :
            synchronizationEnergy / (coneContactArea * synchronizationTime);
        //
        //  Cone contact area (in²): A = pi * Dm * w / sin(alpha)
        public double CalculateConeContactArea(double coneMeanDiameter, double coneFaceWidth,
            double coneHalfAngleRad)
        {
            double sinAlpha = Math.Sin(coneHalfAngleRad);
            if (sinAlpha == 0) return 0;
            return (Math.PI * coneMeanDiameter * coneFaceWidth) / sinAlpha;
        }
        //
        public void Engage()
        {
            _CurrentState = SynchronizerStateEnum.Engaged;
            _IsSynchronized = true;
        }
        //
        public void SetNeutral()
        {
            _CurrentState = SynchronizerStateEnum.Neutral;
            _IsSynchronized = false;
        }
        //
        public void BeginSynchronization()
        {
            _CurrentState = SynchronizerStateEnum.Synchronizing;
            _IsSynchronized = false;
        }
        //
        //  Check speed match within tolerance (RPM)
        public Boolean CheckSynchronized(double inputSpeed, double outputSpeed, double toleranceRPM)
        {
            Boolean synced = Math.Abs(inputSpeed - outputSpeed) <= toleranceRPM;
            _IsSynchronized = synced;
            return synced;
        }
    }
}
