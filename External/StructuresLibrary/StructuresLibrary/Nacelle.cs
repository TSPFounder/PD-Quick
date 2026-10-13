using System;
using System.Collections.Generic;
using CAD;
using SE_Library;

namespace Structures
{
    public class Nacelle : StructuralElement
    {
        public enum NacelleType
        {
            Podded,
            Embedded,
            TailMounted,
            FuselageMounted,
            WingMounted,
            Custom
        }

        public enum PropulsionType
        {
            Turbofan,
            Turboprop,
            Turbojet,
            Electric,
            Hybrid,
            Other
        }

        public Nacelle()
        {
        }

        public Nacelle(NacelleType type, PropulsionType propulsion, CAD_Dimension length, CAD_Dimension maxDiameter)
        {
            Type = type;
            Propulsion = propulsion;
            Length = length ?? throw new ArgumentNullException(nameof(length));
            MaxDiameter = maxDiameter ?? throw new ArgumentNullException(nameof(maxDiameter));
        }

        public NacelleType Type { get; set; } = NacelleType.Podded;

        public PropulsionType Propulsion { get; set; } = PropulsionType.Turbofan;

        public CAD_Dimension? Length { get; set; }

        public CAD_Dimension? MaxDiameter { get; set; }

        public CAD_Dimension? InletDiameter { get; set; }

        public CAD_Dimension? ExhaustDiameter { get; set; }

        public CAD_Dimension? PylonLength { get; set; }

        public CAD_Dimension? EngineCenterlineOffset { get; set; }

        public CAD_Dimension? FanFaceArea { get; set; }

        public CAD_Dimension? BypassRatio { get; set; }

        public CAD_Dimension? AcousticLinerThickness { get; set; }

        public CAD_Dimension? FirewallThickness { get; set; }

        public bool HasThrustReverser { get; set; }

        public bool HasNoiseTreatment { get; set; }

        public bool HasDeiceSystem { get; set; }

        public bool ContainsFuelSystem { get; set; }

        public bool IntegratesLandingGear { get; set; }

        public IList<Spar> SparAttachments { get; } = new List<Spar>();

        public IList<Stringer> StringerAttachments { get; } = new List<Stringer>();

        public IList<Longeron> LongeronAttachments { get; } = new List<Longeron>();

        public IList<Frame> FrameAttachments { get; } = new List<Frame>();

        public IList<Bulkhead> BulkheadAttachments { get; } = new List<Bulkhead>();

        public IList<Skin> SkinPanels { get; } = new List<Skin>();

        public IList<Panel> AccessPanels { get; } = new List<Panel>();

        public IList<Empennage> EmpennageInterfaces { get; } = new List<Empennage>();

        public IList<Fastener> Fasteners { get; } = new List<Fastener>();

        public double ComputeFrontalArea()
        {
            var diameter = RequireDimensionValue(MaxDiameter, nameof(MaxDiameter));
            var radius = diameter / 2.0;

            return Math.PI * radius * radius;
        }

        public double ComputeApproximateVolume()
        {
            var length = RequireDimensionValue(Length, nameof(Length));
            var diameter = RequireDimensionValue(MaxDiameter, nameof(MaxDiameter));
            var radius = diameter / 2.0;

            return Math.PI * radius * radius * length;
        }

        public double EstimateDragArea(double dragCoefficient)
        {
            if (dragCoefficient <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(dragCoefficient), "Drag coefficient must be positive.");
            }

            var frontalArea = ComputeFrontalArea();
            return dragCoefficient * frontalArea;
        }

        public double EstimateMass(double materialDensity)
        {
            if (materialDensity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(materialDensity), "Material density must be positive.");
            }

            var volume = ComputeApproximateVolume();
            return volume * materialDensity;
        }

        public double EstimateThrustToWeightRatio(double installedThrust)
        {
            if (installedThrust <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(installedThrust), "Installed thrust must be positive.");
            }

            var mass = EstimateMass(1.0); // relative mass proportional to volume
            if (mass <= 0)
            {
                throw new InvalidOperationException("Nacelle mass must be positive.");
            }

            return installedThrust / mass;
        }

        public void AttachSpar(Spar spar) => AttachUnique(SparAttachments, spar);

        public void AttachStringer(Stringer stringer) => AttachUnique(StringerAttachments, stringer);

        public void AttachLongeron(Longeron longeron) => AttachUnique(LongeronAttachments, longeron);

        public void AttachFrame(Frame frame) => AttachUnique(FrameAttachments, frame);

        public void AttachBulkhead(Bulkhead bulkhead) => AttachUnique(BulkheadAttachments, bulkhead);

        public void AttachSkinPanel(Skin skin) => AttachUnique(SkinPanels, skin);

        public void RegisterAccessPanel(Panel panel) => AttachUnique(AccessPanels, panel);

        public void InterfaceWithEmpennage(Empennage empennage) => AttachUnique(EmpennageInterfaces, empennage);

        public void RegisterFastener(Fastener fastener)
        {
            if (fastener == null)
            {
                throw new ArgumentNullException(nameof(fastener));
            }

            Fasteners.Add(fastener);
        }

        public bool UnregisterFastener(Fastener fastener)
        {
            return fastener != null && Fasteners.Remove(fastener);
        }

        public void ClearConnections()
        {
            SparAttachments.Clear();
            StringerAttachments.Clear();
            LongeronAttachments.Clear();
            FrameAttachments.Clear();
            BulkheadAttachments.Clear();
            SkinPanels.Clear();
            AccessPanels.Clear();
            EmpennageInterfaces.Clear();
            Fasteners.Clear();
        }

        private static void AttachUnique<T>(ICollection<T> collection, T item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            if (!collection.Contains(item))
            {
                collection.Add(item);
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
    }
}