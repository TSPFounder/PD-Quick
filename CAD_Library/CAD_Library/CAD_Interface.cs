
using System;
using System.Collections.Generic;
using System.Drawing;
using Mathematics;
using SE_Library;
using Newtonsoft.Json;

namespace CAD
{
    public class CAD_Interface
    {
        // -----------------------------
        // Types (unchanged)
        // -----------------------------
        public enum InterfaceType
        {
            Joint = 0,
            ElectricalConnector,
            Other
        }

        // -----------------------------
        // Constructor
        // -----------------------------
        public CAD_Interface()
        {
            MyContactPoints = new List<Mathematics.Point>();
            MyContactSurfaces = new List<CAD_Surface>();
        }

        // -----------------------------
        // Identification
        // -----------------------------
        public string? Name { get; set; }
        public string? ID { get; set; }
        public string? Version { get; set; }

        // Optional: expose the enum as a property (not present in original API)
        public InterfaceType? InterfaceKind { get; set; }

        // -----------------------------
        // Contact geometry
        // -----------------------------
        public Mathematics.Point? CurrentContactPoint { get; set; }
        public List<Mathematics.Point> MyContactPoints { get; set; }

        public CAD_Surface? CurrentContactSurface { get; set; }
        public List<CAD_Surface> MyContactSurfaces { get; set; }

        // -----------------------------
        // Associations
        // -----------------------------
        public CAD_Joint? MyJoint { get; set; }
        public CAD_Component? BaseComponent { get; set; }
        public CAD_Component? MatingComponent { get; set; }

        // Design and station identities also support interfaces between assemblies,
        // which cannot be represented by CAD_Component references alone.
        public string? BaseDesignId { get; set; }
        public string? MatingDesignId { get; set; }
        public string? BaseStationId { get; set; }
        public string? MatingStationId { get; set; }
        /// <summary>Interface frame in the base component's local coordinates, with its origin in millimetres.</summary>
        public CoordinateSystem? BaseInterfaceFrame { get; set; }
        /// <summary>Interface frame in the mating component's local coordinates, with its origin in millimetres.</summary>
        public CoordinateSystem? MatingInterfaceFrame { get; set; }
        public double? PositionToleranceMillimetres { get; set; }
        public double? AngleToleranceDegrees { get; set; }
        public List<CAD_InterfaceAttachment> AttachmentPairs { get; set; } = new();
        /// <summary>Explicit hole parameters; no holes are created while values are unset.</summary>
        public double? BaseHoleDiameterMillimetres { get; set; }
        public double? BaseHoleDepthMillimetres { get; set; }
        public double? MatingHoleDiameterMillimetres { get; set; }
        public double? MatingHoleDepthMillimetres { get; set; }

        // -----------------------------
        // Helpers (optional)
        // -----------------------------
        public void AddContactPoint(Mathematics.Point pt)
        {
            if (pt is null) throw new ArgumentNullException(nameof(pt));
            MyContactPoints.Add(pt);
            CurrentContactPoint ??= pt;
        }

        public void AddContactSurface(CAD_Surface surface)
        {
            if (surface is null) throw new ArgumentNullException(nameof(surface));
            MyContactSurfaces.Add(surface);
            CurrentContactSurface ??= surface;
        }

        public override string ToString()
            => $"CAD_Interface(Name={Name ?? "<null>"}," +
               $" Kind={(InterfaceKind?.ToString() ?? "<unspecified>")}," +
               $" Points={MyContactPoints.Count}, Surfaces={MyContactSurfaces.Count})";

        // JSON Serialization
        public string ToJson() => JsonConvert.SerializeObject(this, Formatting.Indented,
            new JsonSerializerSettings { ReferenceLoopHandling = ReferenceLoopHandling.Ignore });
        public static CAD_Interface? FromJson(string json) => JsonConvert.DeserializeObject<CAD_Interface>(json);
    }

    /// <summary>Paired attachment locations in their respective component-local Cartesian frames, in millimetres.</summary>
    public sealed class CAD_InterfaceAttachment
    {
        public string? Name { get; set; }
        public Mathematics.Point? BasePoint { get; set; }
        public Mathematics.Point? MatingPoint { get; set; }
    }
}
