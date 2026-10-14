using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using CommunityMaker.Simscape;

namespace SimscapeLibrary
{
    /// <summary>
    /// Exports a <see cref="MultibodyAddin"/> to a MathWorks Simscape Multibody Import XML
    /// file (schema v2.0, namespace <c>urn:mathworks:SimscapeMultibody:import</c>).
    /// </summary>
    /// <remarks>
    /// This is the inverse of <see cref="MultiBodyModelImporter"/>.  It reconstructs the
    /// two-stage Part / Instance separation that the schema requires:
    /// <list type="bullet">
    ///   <item>Each <see cref="RigidBody"/> produces one <c>&lt;Instance&gt;</c> (world transform)
    ///         and one <c>&lt;Part&gt;</c> (mass properties + geometry).</item>
    ///   <item>Instance uid = body name; Part uid = <c>"{name}*:*Default"</c>
    ///         (the Fusion 360 export convention).</item>
    ///   <item>Joints whose <c>BaseBodyName</c> is <c>"World"</c> and whose type is
    ///         <see cref="JointType.Weld"/> are treated as grounding constraints and set
    ///         <c>grounded="true"</c> on the corresponding instance rather than emitting a
    ///         joint element.</item>
    /// </list>
    /// </remarks>
    public class MultiBodyXmlExporter
    {
        #region Constants

        private static readonly XNamespace Ns =
            "urn:mathworks:SimscapeMultibody:import";

        private static readonly XNamespace Xsi =
            "http://www.w3.org/2001/XMLSchema-instance";

        #endregion

        #region Properties

        /// <summary>Name written to the <c>name</c> attribute of <c>&lt;RootAssembly&gt;</c>.</summary>
        public string AssemblyName { get; set; } = "Assembly";

        /// <summary>Length unit written to <c>&lt;DataUnits&gt;</c> and <c>&lt;ModelUnits&gt;</c>.</summary>
        public string LengthUnit { get; set; } = "meter";

        /// <summary>Mass unit written to <c>&lt;DataUnits&gt;</c> and <c>&lt;ModelUnits&gt;</c>.</summary>
        public string MassUnit { get; set; } = "kilogram";

        /// <summary>Value written to the <c>by</c> attribute of <c>&lt;Created&gt;</c>.</summary>
        public string CreatedBy { get; set; } = string.Empty;

        /// <summary>Value written to the <c>using</c> attribute of <c>&lt;Created&gt;</c>.</summary>
        public string CreatedUsing { get; set; } = "SimscapeLibrary";

        public const string ExtractorMessageToClaude = "Run the Fusion extractor on my open design and save to C:\\Temp\\myassembly.xml";

        #endregion

        #region Constructors

        public MultiBodyXmlExporter() { }

        public MultiBodyXmlExporter(string assemblyName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(assemblyName);
            AssemblyName = assemblyName;
        }

        #endregion

        #region Public API

        /// <summary>
        /// Serializes <paramref name="addin"/> and saves the result to <paramref name="outputPath"/>.
        /// The output directory is created if it does not already exist.
        /// </summary>
        public void Export(MultibodyAddin addin, string outputPath)
        {
            ArgumentNullException.ThrowIfNull(addin);
            ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

            var dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);

            BuildDocument(addin).Save(outputPath);
        }

        /// <summary>
        /// Serializes <paramref name="addin"/> and returns the XML as a string.
        /// Useful for in-memory pipelines and unit tests.
        /// </summary>
        public string ExportToString(MultibodyAddin addin)
        {
            ArgumentNullException.ThrowIfNull(addin);

            using var writer = new StringWriter();
            BuildDocument(addin).Save(writer);
            return writer.ToString();
        }

        #endregion

        #region Document Construction

        private XDocument BuildDocument(MultibodyAddin addin)
        {
            // Identify grounded bodies: any Weld joint whose base is "World"
            var groundedNames = addin.Joints
                .Where(j => j.Type == JointType.Weld &&
                            string.Equals(j.BaseBodyName, "World",
                                          StringComparison.OrdinalIgnoreCase))
                .Select(j => j.FollowerBodyName)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            // These grounding constraints are expressed via grounded="true" on the
            // Instance element, not as explicit joint elements.
            var exportJoints = addin.Joints
                .Where(j => !(j.Type == JointType.Weld &&
                              string.Equals(j.BaseBodyName, "World",
                                            StringComparison.OrdinalIgnoreCase)))
                .ToList();

            var root = new XElement(Ns + "SimscapeMultibodyImportXML",
                new XAttribute("version", "2.0"),
                new XAttribute(XNamespace.Xmlns + "xsi", Xsi.NamespaceName),
                BuildCreated(),
                BuildModelUnits(),
                BuildDataUnits(),
                BuildRootAssembly(addin.Bodies, exportJoints, groundedNames),
                new XElement(Ns + "Assemblies"),
                BuildParts(addin.Bodies));

            return new XDocument(
                new XDeclaration("1.0", "UTF-8", "no"),
                root);
        }

        // ── Header elements ───────────────────────────────────────────────────

        private XElement BuildCreated() =>
            new(Ns + "Created",
                new XAttribute("by",    CreatedBy),
                new XAttribute("on",    DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ",
                                            CultureInfo.InvariantCulture)),
                new XAttribute("using", CreatedUsing),
                new XAttribute("from",  string.Empty));

        private XElement BuildModelUnits() =>
            new(Ns + "ModelUnits",
                new XAttribute("mass",   MassUnit),
                new XAttribute("length", LengthUnit));

        private XElement BuildDataUnits() =>
            new(Ns + "DataUnits",
                new XAttribute("mass",   MassUnit),
                new XAttribute("length", LengthUnit));

        // ── RootAssembly ──────────────────────────────────────────────────────

        private XElement BuildRootAssembly(
            List<RigidBody> bodies,
            List<MultibodyJoint> joints,
            HashSet<string> groundedNames)
        {
            return new XElement(Ns + "RootAssembly",
                new XAttribute("name",    AssemblyName),
                new XAttribute("uid",     AssemblyName),
                new XAttribute("version", string.Empty),
                // AssemblyFile is metadata only — name/type left blank
                new XElement(Ns + "AssemblyFile",
                    new XAttribute("name", string.Empty),
                    new XAttribute("type", string.Empty)),
                BuildInstanceTree(bodies, groundedNames),
                BuildJoints(joints));
        }

        // ── InstanceTree ──────────────────────────────────────────────────────

        private XElement BuildInstanceTree(
            List<RigidBody> bodies, HashSet<string> groundedNames)
        {
            var instanceTree = new XElement(Ns + "InstanceTree");

            foreach (var body in bodies)
            {
                var instance = new XElement(Ns + "Instance",
                    new XAttribute("name",      body.Name),
                    new XAttribute("uid",       body.Name),
                    new XAttribute("entityUid", PartUid(body.Name)));

                if (groundedNames.Contains(body.Name))
                    instance.Add(new XAttribute("grounded", "true"));

                instance.Add(BuildTransform(body.Position, body.Orientation));
                instanceTree.Add(instance);
            }

            return instanceTree;
        }

        // ── Joints ────────────────────────────────────────────────────────────

        private XElement BuildJoints(List<MultibodyJoint> joints)
        {
            var jointsEl = new XElement(Ns + "Joints");

            foreach (var joint in joints)
            {
                var jointEl = new XElement(Ns + JointTypeName(joint.Type),
                    new XAttribute("name", joint.Name),
                    BuildFrame("BaseFrame",     joint.BaseBodyName),
                    BuildFrame("FollowerFrame", joint.FollowerBodyName));

                jointsEl.Add(jointEl);
            }

            return jointsEl;
        }

        /// <summary>
        /// Builds a <c>&lt;BaseFrame&gt;</c> or <c>&lt;FollowerFrame&gt;</c> element.
        /// The local frame transform relative to the instance is set to identity / zero
        /// because <see cref="MultibodyJoint"/> does not carry per-frame offset data.
        /// </summary>
        private XElement BuildFrame(string elementName, string instanceName) =>
            new(Ns + elementName,
                new XElement(Ns + "InstancePath",
                    new XElement(Ns + "Uid", instanceName)),
                BuildTransform(position: null, eulerDeg: null));

        // ── Parts ─────────────────────────────────────────────────────────────

        private XElement BuildParts(List<RigidBody> bodies)
        {
            var partsEl = new XElement(Ns + "Parts");

            foreach (var body in bodies)
            {
                partsEl.Add(new XElement(Ns + "Part",
                    new XAttribute("name",    body.Name),
                    new XAttribute("uid",     PartUid(body.Name)),
                    new XAttribute("version", string.Empty),
                    new XElement(Ns + "ModelUnits",
                        new XAttribute("mass",   MassUnit),
                        new XAttribute("length", LengthUnit)),
                    new XElement(Ns + "PartFile",
                        new XAttribute("name", string.Empty),
                        new XAttribute("type", string.Empty)),
                    BuildMassProperties(body),
                    BuildGeometryFile(body)));
            }

            return partsEl;
        }

        private static XElement BuildMassProperties(RigidBody body)
        {
            double[] inertia = body.Inertia is { Length: >= 6 }
                ? body.Inertia
                : [0, 0, 0, 0, 0, 0];

            // CenterOfMass is not stored on RigidBody; emit zeros.
            return new XElement(Ns + "MassProperties",
                new XElement(Ns + "Mass", Fmt(body.Mass)),
                new XElement(Ns + "CenterOfMass", "0 0 0"),
                new XElement(Ns + "Inertia",
                    string.Join(" ", inertia.Take(6).Select(Fmt))));
        }

        private static XElement BuildGeometryFile(RigidBody body)
        {
            string path = body.GeometryFilePath ?? string.Empty;
            string fileName = string.IsNullOrWhiteSpace(path)
                ? $"{body.Name}.STEP"
                : Path.GetFileName(path);

            string ext = Path.GetExtension(fileName).TrimStart('.').ToUpperInvariant();
            string fileType = ext switch
            {
                "STEP" or "STP" => "STEP",
                "STL"           => "STL",
                "OBJ"           => "OBJ",
                _               => "STEP"
            };

            return new XElement(Ns + "GeometryFile",
                new XAttribute("name", fileName),
                new XAttribute("type", fileType));
        }

        #endregion

        #region Transform

        /// <summary>
        /// Builds a <c>&lt;Transform&gt;</c> element from a world position [m] and
        /// XYZ Euler angles [deg].  Null arguments produce identity / zero.
        /// </summary>
        private static XElement BuildTransform(double[]? position, double[]? eulerDeg)
        {
            double[] rot = EulerToRotationMatrix(eulerDeg);
            double[] pos = position is { Length: >= 3 } ? position : [0.0, 0.0, 0.0];

            return new XElement(Ns + "Transform",
                new XElement(Ns + "Rotation",
                    string.Join(" ", rot.Select(Fmt))),
                new XElement(Ns + "Translation",
                    $"{Fmt(pos[0])} {Fmt(pos[1])} {Fmt(pos[2])}"));
        }

        /// <summary>
        /// Converts XYZ Euler angles [roll, pitch, yaw] in degrees to a row-major 3×3
        /// rotation matrix R = Rz(yaw) · Ry(pitch) · Rx(roll), matching the decomposition
        /// used by <see cref="MultiBodyModelImporter"/>.
        /// </summary>
        private static double[] EulerToRotationMatrix(double[]? eulerDeg)
        {
            if (eulerDeg is null || eulerDeg.Length < 3)
                return [1, 0, 0,  0, 1, 0,  0, 0, 1];

            double r = eulerDeg[0] * Math.PI / 180.0;  // roll
            double p = eulerDeg[1] * Math.PI / 180.0;  // pitch
            double y = eulerDeg[2] * Math.PI / 180.0;  // yaw

            double cr = Math.Cos(r), sr = Math.Sin(r);
            double cp = Math.Cos(p), sp = Math.Sin(p);
            double cy = Math.Cos(y), sy = Math.Sin(y);

            return
            [
                cy*cp,               cy*sp*sr - sy*cr,    cy*sp*cr + sy*sr,
                sy*cp,               sy*sp*sr + cy*cr,    sy*sp*cr - cy*sr,
               -sp,                  cp*sr,               cp*cr
            ];
        }

        #endregion

        #region Joint Type Mapping

        /// <summary>
        /// Returns the XML element local name for a given <see cref="JointType"/>.
        /// The v2.0 schema uses the element name as the joint type identifier.
        /// </summary>
        private static string JointTypeName(JointType type) => type switch
        {
            JointType.Revolute     => "Revolute",
            JointType.Prismatic    => "Prismatic",
            JointType.Spherical    => "Spherical",
            JointType.Cylindrical  => "Cylindrical",
            JointType.Planar       => "Planar",
            JointType.SixDof       => "SixDof",
            JointType.Universal    => "Universal",
            JointType.BushingJoint => "Bushing",
            _                      => "Rigid"    // Weld and any unknown type
        };

        #endregion

        #region Utilities

        /// <summary>
        /// Generates the Part uid from a body name using the Fusion 360 export convention
        /// <c>"{name}*:*Default"</c>, which matches the <c>entityUid</c> written on instances.
        /// </summary>
        private static string PartUid(string bodyName) => $"{bodyName}*:*Default";

        private static string Fmt(double v) =>
            v.ToString("G15", CultureInfo.InvariantCulture);

        #endregion
    }
}
