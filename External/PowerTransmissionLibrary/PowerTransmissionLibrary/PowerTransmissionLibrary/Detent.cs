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
    public class Detent : PowerTransmissionElement
    {
        //  DECLARATIONS
        //
        //  Identification
        private String _Name;
        private String _Version;
        //
        //  Type
        private DetentTypeEnum _DetentType;
        private DetentMotionEnum _DetentMotion;
        //
        //  Parameters
        private CAD_Parameter _SpringRate;               //  lb/in
        private CAD_Parameter _SpringPreload;            //  lbf
        private CAD_Parameter _HoldingForce;             //  lbf
        private CAD_Parameter _BreakawayForce;           //  lbf
        private CAD_Parameter _MaxPlungerTravel;         //  in
        private CAD_Parameter _Weight;                   //  lbs
        //
        //  Positions
        private int _NumberOfPositions;
        private int _CurrentPositionIndex;
        private CAD_Dimension _AngularSpacing;           //  degrees (rotary detents)
        private CAD_Dimension _LinearSpacing;            //  in (linear detents)
        //
        //  Plunger / Ball
        private CAD_Dimension _PlungerDiameter;
        private CAD_Dimension _PlungerLength;
        //
        //  Groove / Notch
        private CAD_Dimension _GrooveDepth;
        private CAD_Dimension _GrooveWidth;
        private CAD_Dimension _GrooveAngle;              //  degrees (V-groove half angle)
        //
        //  Dimensions
        private CAD_Dimension _BodyOuterDiameter;
        private CAD_Dimension _BodyLength;
        private CAD_Dimension _BoreDiameter;
        //
        //  Booleans
        private Boolean _IsIndexed;
        private Boolean _IsSpringLoaded;
        private Boolean _IsAdjustable;
        //
        //  Material
        private Material _BodyMaterial;
        private Material _PlungerMaterial;
        private Material _SpringMaterial;
        //
        //  Fastener
        private Fastener _MyFastener;
        //
        //  Mounting Hole
        private CAD_Hole _MountingHole;
        //
        //  Cross Section
        private CAD_Sketch _MyCrossSection;


        //  ENUMERATIONS
        public enum DetentTypeEnum
        {
            BallAndSpring = 0,
            Roller,
            Pin,
            Toggle,
            OverCenter,
            LeafSpring,
            Other
        }
        public enum DetentMotionEnum
        {
            Linear = 0,
            Rotary
        }


        //  CONSTRUCTOR
        public Detent()
        {
            _NumberOfPositions = 1;
            _CurrentPositionIndex = 0;
            _IsIndexed = false;
            _IsSpringLoaded = true;
            _IsAdjustable = false;
        }


        //  PROPERTIES
        //
        //  Identification
        public String Name { get => _Name; set => _Name = value; }
        public String Version { get => _Version; set => _Version = value; }
        //
        //  Type
        public DetentTypeEnum DetentType { get => _DetentType; set => _DetentType = value; }
        public DetentMotionEnum DetentMotion { get => _DetentMotion; set => _DetentMotion = value; }
        //
        //  Parameters
        public CAD_Parameter SpringRate { get => _SpringRate; set => _SpringRate = value; }
        public CAD_Parameter SpringPreload { get => _SpringPreload; set => _SpringPreload = value; }
        public CAD_Parameter HoldingForce { get => _HoldingForce; set => _HoldingForce = value; }
        public CAD_Parameter BreakawayForce { get => _BreakawayForce; set => _BreakawayForce = value; }
        public CAD_Parameter MaxPlungerTravel { get => _MaxPlungerTravel; set => _MaxPlungerTravel = value; }
        public CAD_Parameter Weight { get => _Weight; set => _Weight = value; }
        //
        //  Positions
        public int NumberOfPositions { get => _NumberOfPositions; set => _NumberOfPositions = value; }
        public int CurrentPositionIndex { get => _CurrentPositionIndex; set => _CurrentPositionIndex = value; }
        public CAD_Dimension AngularSpacing { get => _AngularSpacing; set => _AngularSpacing = value; }
        public CAD_Dimension LinearSpacing { get => _LinearSpacing; set => _LinearSpacing = value; }
        //
        //  Plunger / Ball
        public CAD_Dimension PlungerDiameter { get => _PlungerDiameter; set => _PlungerDiameter = value; }
        public CAD_Dimension PlungerLength { get => _PlungerLength; set => _PlungerLength = value; }
        //
        //  Groove / Notch
        public CAD_Dimension GrooveDepth { get => _GrooveDepth; set => _GrooveDepth = value; }
        public CAD_Dimension GrooveWidth { get => _GrooveWidth; set => _GrooveWidth = value; }
        public CAD_Dimension GrooveAngle { get => _GrooveAngle; set => _GrooveAngle = value; }
        //
        //  Dimensions
        public CAD_Dimension BodyOuterDiameter { get => _BodyOuterDiameter; set => _BodyOuterDiameter = value; }
        public CAD_Dimension BodyLength { get => _BodyLength; set => _BodyLength = value; }
        public CAD_Dimension BoreDiameter { get => _BoreDiameter; set => _BoreDiameter = value; }
        //
        //  Booleans
        public Boolean IsIndexed { get => _IsIndexed; set => _IsIndexed = value; }
        public Boolean IsSpringLoaded { get => _IsSpringLoaded; set => _IsSpringLoaded = value; }
        public Boolean IsAdjustable { get => _IsAdjustable; set => _IsAdjustable = value; }
        //
        //  Material
        public Material BodyMaterial { get => _BodyMaterial; set => _BodyMaterial = value; }
        public Material PlungerMaterial { get => _PlungerMaterial; set => _PlungerMaterial = value; }
        public Material SpringMaterial { get => _SpringMaterial; set => _SpringMaterial = value; }
        //
        //  Fastener
        public Fastener MyFastener { get => _MyFastener; set => _MyFastener = value; }
        //
        //  Mounting Hole
        public CAD_Hole MountingHole { get => _MountingHole; set => _MountingHole = value; }
        //
        //  Cross Section
        public CAD_Sketch MyCrossSection { get => _MyCrossSection; set => _MyCrossSection = value; }


        //  METHODS
        //
        //  Holding force (lbf): F_hold = k * delta + F_preload
        public double CalculateHoldingForce(double springRate, double plungerDeflection,
            double springPreload) =>
            (springRate * plungerDeflection) + springPreload;
        //
        //  Breakaway force for V-groove: F_break = F_spring * tan(alpha)
        public double CalculateBreakawayForce(double springForce, double grooveHalfAngleRad) =>
            springForce * Math.Tan(grooveHalfAngleRad);
        //
        //  Spring force at position: F = F_preload + k * x
        public double CalculateSpringForce(double springPreload, double springRate,
            double compressionDistance) =>
            springPreload + (springRate * compressionDistance);
        //
        //  Plunger deflection for ball-in-V-groove: delta = d_groove - (d_ball/2) * (1 - sin(alpha))
        public double CalculatePlungerDeflection(double grooveDepth, double ballDiameter,
            double grooveHalfAngleRad)
        {
            double sinAlpha = Math.Sin(grooveHalfAngleRad);
            return grooveDepth - (ballDiameter / 2.0) * (1.0 - sinAlpha);
        }
        //
        //  Energy to escape groove (in-lb): E = F_avg * delta
        public double CalculateDetentEnergy(double seatedSpringForce, double preloadForce,
            double plungerDeflection)
        {
            double averageForce = (seatedSpringForce + preloadForce) / 2.0;
            return averageForce * plungerDeflection;
        }
        //
        //  Angular spacing (degrees): 360 / N
        public double CalculateAngularSpacing(int numberOfPositions) =>
            numberOfPositions == 0 ? 0 : 360.0 / numberOfPositions;
        //
        //  Linear spacing (in): total_travel / (N - 1)
        public double CalculateLinearSpacing(double totalTravel, int numberOfPositions) =>
            numberOfPositions <= 1 ? 0 : totalTravel / (numberOfPositions - 1);
        //
        //  Normal force on V-groove surface (lbf): Fn = F_spring / sin(alpha)
        public double CalculateNormalForceOnGroove(double springForce, double grooveHalfAngleRad)
        {
            double sinAlpha = Math.Sin(grooveHalfAngleRad);
            if (sinAlpha == 0) return 0;
            return springForce / sinAlpha;
        }
        //
        //  Hertz contact stress (psi): sigma = 0.918 * (F * E² / R²)^(1/3)
        public double CalculateContactStress(double normalForce, double equivalentModulus,
            double ballRadius)
        {
            if (ballRadius == 0) return 0;
            return 0.918 * Math.Pow(
                (normalForce * equivalentModulus * equivalentModulus) /
                (ballRadius * ballRadius), 1.0 / 3.0);
        }
        //
        //  Advance to next position
        public Boolean AdvancePosition()
        {
            if (_CurrentPositionIndex < _NumberOfPositions - 1)
            {
                _CurrentPositionIndex++;
                _IsIndexed = true;
                return true;
            }
            return false;
        }
        //
        //  Return to previous position
        public Boolean RetractPosition()
        {
            if (_CurrentPositionIndex > 0)
            {
                _CurrentPositionIndex--;
                _IsIndexed = true;
                return true;
            }
            return false;
        }
        //
        //  Set to specific position index
        public Boolean SetPosition(int positionIndex)
        {
            if (positionIndex >= 0 && positionIndex < _NumberOfPositions)
            {
                _CurrentPositionIndex = positionIndex;
                _IsIndexed = true;
                return true;
            }
            return false;
        }
        //
        public Boolean CheckPositionValid(int positionIndex) =>
            positionIndex >= 0 && positionIndex < _NumberOfPositions;
        //
        //  Angular position (degrees): index * spacing
        public double CalculateAngularPosition(int positionIndex, double angularSpacing) =>
            positionIndex * angularSpacing;
        //
        //  Linear position (in): index * spacing
        public double CalculateLinearPosition(int positionIndex, double linearSpacing) =>
            positionIndex * linearSpacing;
    }
}
