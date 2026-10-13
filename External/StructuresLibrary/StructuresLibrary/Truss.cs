using System;
using System.Collections.Generic;
using CAD;
using Mathematics;
using SE_Library;

namespace Structures
{
    public class Truss
    {
        public enum TrussTypeEnum
        {
            Roof = 0,
            Floor,
            Bridge,
            Other
        }

        public Truss()
        {
        }

        public Point? Location { get; set; }

        public CAD_Dimension? Length { get; set; }

        public CAD_Dimension? Width { get; set; }

        public CAD_Dimension? Height { get; set; }

        public CAD_Dimension? PanelSpacing { get; set; }

        public CAD_Dimension? SupportSpacing { get; set; }

        public CAD_Dimension? Camber { get; set; }

        public CAD_Dimension? Clearance { get; set; }

        public TrussTypeEnum TrussType { get; set; }

        public Beam? X_Member { get; set; }

        public CAD_Sketch? X_MemberProfile { get; set; }

        public CAD_Model MyCAD_Model { get; set; } = new();

        public IList<CoordinateSystem> MyCoordinateSystems { get; } = new List<CoordinateSystem>();

        public IList<StructuralLoad> MyLoads { get; } = new List<StructuralLoad>();

        public IList<Beam> My_X_Members { get; } = new List<Beam>();

        public IList<Beam> TopChordMembers { get; } = new List<Beam>();

        public IList<Beam> BottomChordMembers { get; } = new List<Beam>();

        public IList<Beam> WebMembers { get; } = new List<Beam>();

        public IList<Panel> GussetPlates { get; } = new List<Panel>();

        public IList<Point> PanelNodes { get; } = new List<Point>();

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public void AddTopChordMember(Beam beam)
        {
            EnsureBeam(beam);
            TopChordMembers.Add(beam!);
        }

        public void AddBottomChordMember(Beam beam)
        {
            EnsureBeam(beam);
            BottomChordMembers.Add(beam!);
        }

        public void AddWebMember(Beam beam)
        {
            EnsureBeam(beam);
            WebMembers.Add(beam!);
        }

        public void AddPanelNode(Point node)
        {
            PanelNodes.Add(node ?? throw new ArgumentNullException(nameof(node)));
        }

        public void AddGussetPlate(Panel panel)
        {
            GussetPlates.Add(panel ?? throw new ArgumentNullException(nameof(panel)));
        }

        public void RegisterFastener(Fastener fastener)
        {
            Fasteners.Add(fastener ?? throw new ArgumentNullException(nameof(fastener)));
        }

        public int EstimatePanelCount()
        {
            var length = GetDimensionValue(Length);
            var spacing = GetDimensionValue(PanelSpacing);

            if (length <= 0 || spacing <= 0)
            {
                return 0;
            }

            return Math.Max(1, (int)Math.Round(length / spacing));
        }

        public double EstimatePanelAxialForce(double distributedLoadPerLength)
        {
            if (distributedLoadPerLength == 0)
            {
                return 0;
            }

            var length = RequireDimensionValue(Length, nameof(Length));
            var panelCount = EstimatePanelCount();
            if (panelCount == 0)
            {
                throw new InvalidOperationException("Panel spacing must be defined to estimate panel forces.");
            }

            var panelLength = length / panelCount;
            return distributedLoadPerLength * panelLength;
        }

        public double EstimateChordAxialStress(double axialForce, double chordArea)
        {
            if (chordArea <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(chordArea), "Chord area must be positive.");
            }

            return axialForce / chordArea;
        }

        private static void EnsureBeam(Beam? beam)
        {
            if (beam == null)
            {
                throw new ArgumentNullException(nameof(beam));
            }
        }

        private static double RequireDimensionValue(CAD_Dimension? dimension, string propertyName)
        {
            if (dimension == null)
            {
                throw new InvalidOperationException($"{propertyName} must be set before performing this calculation.");
            }

            return dimension.DimensionNominalValue;
        }

        private static double GetDimensionValue(CAD_Dimension? dimension)
        {
            return dimension?.DimensionNominalValue ?? 0d;
        }
    }
}
