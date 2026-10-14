using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using CommunityMaker.Simscape;
using Simulation;

namespace SimscapeLibrary
{
    /// <summary>
    /// Imports a Simscape Multibody XML file (MathWorks schema v2.0,
    /// <c>urn:mathworks:SimscapeMultibody:import</c>) into a populated
    /// <see cref="MultibodyAddin"/> and <see cref="SimscapeModel"/>.
    /// </summary>
    /// <remarks>
    /// <para><b>Schema overview (v2.0)</b></para>
    /// <list type="bullet">
    ///   <item><c>&lt;SimscapeMultibodyImportXML&gt;</c> — root, carries the default XML namespace.</item>
    ///   <item><c>&lt;DataUnits&gt;</c> — declares the physical units used for all numeric data.</item>
    ///   <item><c>&lt;RootAssembly&gt;</c> — top-level assembly containing:
    ///     <list type="bullet">
    ///       <item><c>&lt;AssemblyFile&gt;</c> — source-file metadata (name/type), not the assembly data.</item>
    ///       <item><c>&lt;InstanceTree&gt;&lt;Instance&gt;</c> — world-frame placement of each body.</item>
    ///       <item><c>&lt;Joints&gt;</c> — joint elements whose <b>tag name</b> is the joint type
    ///             (e.g. <c>&lt;Revolute&gt;</c>, <c>&lt;Prismatic&gt;</c>).</item>
    ///     </list>
    ///   </item>
    ///   <item><c>&lt;Parts&gt;&lt;Part&gt;</c> — mass properties and geometry for each unique part
    ///         definition.  Parts are linked to instances via matching <c>uid</c> / <c>entityUid</c>.</item>
    ///   <item><c>&lt;Assemblies&gt;</c> — optional nested sub-assemblies.</item>
    /// </list>
    /// <para><b>Body creation strategy</b>: each <c>&lt;Instance&gt;</c> becomes one
    /// <see cref="RigidBody"/>.  Mass / inertia / geometry are sourced from the matching
    /// <c>&lt;Part&gt;</c>; world position and orientation from the instance's
    /// <c>&lt;Transform&gt;</c>.  Instances marked <c>grounded="true"</c> receive an implicit
    /// <see cref="JointType.Weld"/> joint to the world frame.</para>
    /// </remarks>
    public class MultiBodyModelImporter
    {
        #region Properties

        /// <summary>Full path to the Simscape Multibody Import XML file.</summary>
        public string XmlFilePath { get; set; } = string.Empty;

        /// <summary>
        /// Base directory used to resolve relative geometry file paths.
        /// Defaults to the directory that contains the XML file.
        /// </summary>
        public string GeometryBasePath { get; set; } = string.Empty;

        #endregion

        #region Constructors

        public MultiBodyModelImporter() { }

        /// <param name="xmlFilePath">Path to the Simscape Multibody Import XML file.</param>
        /// <param name="geometryBasePath">
        /// Optional override for the geometry search directory.
        /// When <see langword="null"/>, defaults to the XML file's own directory.
        /// </param>
        public MultiBodyModelImporter(string xmlFilePath, string? geometryBasePath = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(xmlFilePath);
            XmlFilePath      = xmlFilePath;
            GeometryBasePath = geometryBasePath
                ?? Path.GetDirectoryName(xmlFilePath)
                ?? string.Empty;
        }

        #endregion

        #region Public API

        /// <summary>
        /// Reads and parses <see cref="XmlFilePath"/>, returning a fully populated
        /// <see cref="MultiBodyImportResult"/>.
        /// </summary>
        public MultiBodyImportResult Import()
        {
            if (string.IsNullOrWhiteSpace(XmlFilePath))
                return MultiBodyImportResult.Failure("XmlFilePath is not set.");

            if (!File.Exists(XmlFilePath))
                return MultiBodyImportResult.Failure($"XML file not found: {XmlFilePath}");

            try
            {
                return ParseDocument(XDocument.Load(XmlFilePath));
            }
            catch (Exception ex)
            {
                return MultiBodyImportResult.Failure($"Failed to parse XML: {ex.Message}");
            }
        }

        /// <summary>
        /// Parses a Simscape Multibody Import XML string directly (useful for unit tests
        /// or in-memory pipelines).
        /// </summary>
        public MultiBodyImportResult ImportFromString(string xmlContent)
        {
            if (string.IsNullOrWhiteSpace(xmlContent))
                return MultiBodyImportResult.Failure("XML content is empty.");

            try
            {
                return ParseDocument(XDocument.Parse(xmlContent));
            }
            catch (Exception ex)
            {
                return MultiBodyImportResult.Failure($"Failed to parse XML string: {ex.Message}");
            }
        }

        #endregion

        #region Document Parsing

        private MultiBodyImportResult ParseDocument(XDocument doc)
        {
            var warnings = new List<string>();

            var root = doc.Root;
            if (root is null)
                return MultiBodyImportResult.Failure("XML document has no root element.");

            // Capture the document's default namespace so every element lookup
            // automatically resolves correctly, regardless of namespace presence.
            XNamespace ns = root.Name.Namespace;

            // ── Global data units ─────────────────────────────────────────────
            var dataUnitsEl  = root.Element(ns + "DataUnits");
            string lenUnit   = dataUnitsEl?.Attribute("length")?.Value ?? "meter";
            string massUnit  = dataUnitsEl?.Attribute("mass")?.Value   ?? "kilogram";
            double lenScale  = GetLengthScale(lenUnit);
            double massScale = GetMassScale(massUnit);

            // ── Part definitions (uid → PartDefinition) ───────────────────────
            var partDefs = ParsePartDefinitions(root, ns, lenScale, massScale, warnings);

            // ── Root assembly ─────────────────────────────────────────────────
            var rootAssemblyEl = root.Element(ns + "RootAssembly");
            if (rootAssemblyEl is null)
                return MultiBodyImportResult.Failure("No <RootAssembly> element found.");

            string assemblyName = rootAssemblyEl.Attribute("name")?.Value
                ?? Path.GetFileNameWithoutExtension(XmlFilePath)
                ?? "ImportedAssembly";

            // ── Instance tree (uid → InstanceDefinition) ──────────────────────
            var instances = ParseInstanceTree(rootAssemblyEl, ns, lenScale, warnings);

            // ── Merge instances + part defs into RigidBody list ───────────────
            var addin = new MultibodyAddin();

            foreach (var inst in instances.Values)
            {
                partDefs.TryGetValue(inst.EntityUid, out var part);
                addin.Bodies.Add(BuildRigidBody(inst, part, warnings));
            }

            // Grounded instances get an implicit Weld to the world frame
            foreach (var inst in instances.Values.Where(i => i.Grounded))
            {
                addin.Joints.Add(new MultibodyJoint
                {
                    Name             = $"Ground_{inst.Name}",
                    Type             = JointType.Weld,
                    BaseBodyName     = "World",
                    FollowerBodyName = inst.Name
                });
            }

            // ── Joints ────────────────────────────────────────────────────────
            ParseJoints(rootAssemblyEl, ns, instances, addin, warnings);

            // ── Sub-assemblies ────────────────────────────────────────────────
            var assembliesEl = root.Element(ns + "Assemblies");
            if (assembliesEl is not null)
            {
                foreach (var subEl in assembliesEl.Elements(ns + "Assembly"))
                    ParseSubAssembly(subEl, ns, partDefs, lenScale, massScale, addin, warnings);
            }

            var model = new SimscapeModel(assemblyName, SimscapeModel.LibraryTypeEnum.Multibody);

            return new MultiBodyImportResult(
                success:      true,
                errorMessage: null,
                addin:        addin,
                model:        model,
                assemblyName: assemblyName,
                warnings:     warnings);
        }

        #endregion

        #region Part Definitions

        /// <summary>
        /// Parses all <c>&lt;Part&gt;</c> elements under <c>&lt;Parts&gt;</c> into a dictionary
        /// keyed by the part's <c>uid</c> attribute.
        /// </summary>
        private static Dictionary<string, PartDefinition> ParsePartDefinitions(
            XElement root, XNamespace ns,
            double globalLenScale, double globalMassScale,
            List<string> warnings)
        {
            var dict     = new Dictionary<string, PartDefinition>(StringComparer.Ordinal);
            var partsEl  = root.Element(ns + "Parts");
            if (partsEl is null) return dict;

            foreach (var partEl in partsEl.Elements(ns + "Part"))
            {
                string uid  = partEl.Attribute("uid")?.Value  ?? string.Empty;
                string name = partEl.Attribute("name")?.Value ?? string.Empty;

                if (string.IsNullOrWhiteSpace(uid))
                {
                    warnings.Add($"Part '{name}': missing uid attribute; skipped.");
                    continue;
                }

                // Per-part ModelUnits override global scales only for this part's data.
                // DataUnits at root level takes precedence for the actual numeric data;
                // ModelUnits is informational (the CAD source units).
                // We use the global scales throughout — no per-part conversion needed.
                double lenScale  = globalLenScale;
                double massScale = globalMassScale;

                var massPropsEl = partEl.Element(ns + "MassProperties");

                double mass = 0.0;
                double[] inertia   = [0, 0, 0, 0, 0, 0];
                double[] centerOfMass = [0, 0, 0];

                if (massPropsEl is not null)
                {
                    // <Mass>value</Mass>
                    var massEl = massPropsEl.Element(ns + "Mass");
                    if (massEl is not null)
                        mass = ParseDouble(massEl.Value, 0.0, warnings, name, "Mass") * massScale;

                    // <CenterOfMass>x y z</CenterOfMass>
                    var comEl = massPropsEl.Element(ns + "CenterOfMass");
                    if (comEl is not null)
                    {
                        double[] v = ParseSpaceSeparatedDoubles(comEl.Value, 3, warnings, name, "CenterOfMass");
                        centerOfMass = [v[0] * lenScale, v[1] * lenScale, v[2] * lenScale];
                    }

                    // <Inertia>Ixx Iyy Izz Ixy Ixz Iyz</Inertia>
                    // Units follow DataUnits (mass * length²); already in SI if DataUnits = kg/m.
                    var inertiaEl = massPropsEl.Element(ns + "Inertia");
                    if (inertiaEl is not null)
                        inertia = ParseSpaceSeparatedDoubles(inertiaEl.Value, 6, warnings, name, "Inertia");
                }
                else
                {
                    warnings.Add($"Part '{name}' (uid={uid}): no <MassProperties> element found.");
                }

                // <GeometryFile name="..." type="..."/>
                string geometryFileName = partEl.Element(ns + "GeometryFile")
                                              ?.Attribute("name")?.Value
                                          ?? string.Empty;

                dict[uid] = new PartDefinition(name, uid, mass, inertia, centerOfMass, geometryFileName);
            }

            return dict;
        }

        #endregion

        #region Instance Tree

        /// <summary>
        /// Parses all <c>&lt;Instance&gt;</c> elements in <c>&lt;InstanceTree&gt;</c> into a
        /// dictionary keyed by instance <c>uid</c>.
        /// </summary>
        private static Dictionary<string, InstanceDefinition> ParseInstanceTree(
            XElement rootAssemblyEl, XNamespace ns,
            double lenScale, List<string> warnings)
        {
            var dict           = new Dictionary<string, InstanceDefinition>(StringComparer.Ordinal);
            var instanceTreeEl = rootAssemblyEl.Element(ns + "InstanceTree");
            if (instanceTreeEl is null) return dict;

            foreach (var instanceEl in instanceTreeEl.Elements(ns + "Instance"))
            {
                string name      = instanceEl.Attribute("name")?.Value      ?? string.Empty;
                string uid       = instanceEl.Attribute("uid")?.Value       ?? string.Empty;
                string entityUid = instanceEl.Attribute("entityUid")?.Value ?? string.Empty;
                bool grounded    = string.Equals(
                    instanceEl.Attribute("grounded")?.Value, "true",
                    StringComparison.OrdinalIgnoreCase);

                if (string.IsNullOrWhiteSpace(uid))
                {
                    warnings.Add($"Instance '{name}': missing uid attribute; skipped.");
                    continue;
                }

                var transformEl  = instanceEl.Element(ns + "Transform");
                double[] rotation    = ParseTransformRotation(transformEl, ns, warnings, name);
                double[] translation = ParseTransformTranslation(transformEl, ns, lenScale, warnings, name);

                dict[uid] = new InstanceDefinition(name, uid, entityUid, grounded, rotation, translation);
            }

            return dict;
        }

        #endregion

        #region RigidBody Construction

        /// <summary>
        /// Combines an instance's world transform with its part's mass properties to produce
        /// a <see cref="RigidBody"/>.
        /// </summary>
        private RigidBody BuildRigidBody(
            InstanceDefinition inst, PartDefinition? part, List<string> warnings)
        {
            if (part is null)
                warnings.Add($"Instance '{inst.Name}': no matching <Part> found for entityUid '{inst.EntityUid}'; mass properties will be zero.");

            return new RigidBody
            {
                Name             = inst.Name,
                Mass             = part?.Mass ?? 0.0,
                Inertia          = part?.Inertia ?? [0, 0, 0, 0, 0, 0],
                Position         = inst.Translation,
                Orientation      = EulerAnglesFromRotationMatrix(inst.Rotation, warnings, inst.Name),
                GeometryFilePath = ResolveGeometryPath(part?.GeometryFileName ?? string.Empty)
            };
        }

        #endregion

        #region Joint Parsing

        /// <summary>
        /// Parses every child element of <c>&lt;Joints&gt;</c>.
        /// The element's local name (e.g. <c>Revolute</c>, <c>Prismatic</c>) is the joint type.
        /// Frames are identified by <c>&lt;InstancePath&gt;&lt;Uid&gt;</c> and resolved to
        /// instance names via <paramref name="instances"/>.
        /// </summary>
        private static void ParseJoints(
            XElement rootAssemblyEl, XNamespace ns,
            IReadOnlyDictionary<string, InstanceDefinition> instances,
            MultibodyAddin addin, List<string> warnings)
        {
            var jointsEl = rootAssemblyEl.Element(ns + "Joints");
            if (jointsEl is null) return;

            foreach (var jointEl in jointsEl.Elements())
            {
                string jointName = jointEl.Attribute("name")?.Value ?? string.Empty;

                // Joint type is the element's local name (namespace-stripped)
                JointType jointType = MapToJointType(jointEl.Name.LocalName, warnings, jointName);

                string baseUid     = jointEl.Element(ns + "BaseFrame")
                                        ?.Element(ns + "InstancePath")
                                        ?.Element(ns + "Uid")?.Value
                                     ?? string.Empty;

                string followerUid = jointEl.Element(ns + "FollowerFrame")
                                        ?.Element(ns + "InstancePath")
                                        ?.Element(ns + "Uid")?.Value
                                     ?? string.Empty;

                // Resolve uid → instance name (fallback to uid if not found)
                string baseName     = instances.TryGetValue(baseUid,     out var bi) ? bi.Name : baseUid;
                string followerName = instances.TryGetValue(followerUid, out var fi) ? fi.Name : followerUid;

                if (string.IsNullOrWhiteSpace(baseName))
                    warnings.Add($"Joint '{jointName}': could not resolve BaseFrame uid '{baseUid}'.");
                if (string.IsNullOrWhiteSpace(followerName))
                    warnings.Add($"Joint '{jointName}': could not resolve FollowerFrame uid '{followerUid}'.");

                addin.Joints.Add(new MultibodyJoint
                {
                    Name             = jointName,
                    Type             = jointType,
                    BaseBodyName     = baseName,
                    FollowerBodyName = followerName
                });
            }
        }

        #endregion

        #region Sub-assembly Parsing

        /// <summary>
        /// Recursively parses a nested <c>&lt;Assembly&gt;</c> element, merging its instances
        /// and joints into the shared <paramref name="addin"/>.
        /// </summary>
        private void ParseSubAssembly(
            XElement assemblyEl, XNamespace ns,
            IReadOnlyDictionary<string, PartDefinition> partDefs,
            double lenScale, double massScale,
            MultibodyAddin addin, List<string> warnings)
        {
            var instances = ParseInstanceTree(assemblyEl, ns, lenScale, warnings);

            foreach (var inst in instances.Values)
            {
                partDefs.TryGetValue(inst.EntityUid, out var part);
                addin.Bodies.Add(BuildRigidBody(inst, part, warnings));
            }

            foreach (var inst in instances.Values.Where(i => i.Grounded))
            {
                addin.Joints.Add(new MultibodyJoint
                {
                    Name             = $"Ground_{inst.Name}",
                    Type             = JointType.Weld,
                    BaseBodyName     = "World",
                    FollowerBodyName = inst.Name
                });
            }

            ParseJoints(assemblyEl, ns, instances, addin, warnings);

            // Recurse further
            foreach (var childEl in assemblyEl.Elements(ns + "Assembly"))
                ParseSubAssembly(childEl, ns, partDefs, lenScale, massScale, addin, warnings);
        }

        #endregion

        #region Transform Helpers

        /// <summary>
        /// Reads the nine rotation-matrix values from
        /// <c>&lt;Transform&gt;&lt;Rotation&gt;</c> as a flat double[9] (row-major).
        /// </summary>
        private static double[] ParseTransformRotation(
            XElement? transformEl, XNamespace ns, List<string> warnings, string context)
        {
            var text = transformEl?.Element(ns + "Rotation")?.Value;
            return string.IsNullOrWhiteSpace(text)
                ? [1, 0, 0, 0, 1, 0, 0, 0, 1]  // identity
                : ParseSpaceSeparatedDoubles(text, 9, warnings, context, "Rotation");
        }

        /// <summary>
        /// Reads the three translation components from
        /// <c>&lt;Transform&gt;&lt;Translation&gt;</c> and applies the length scale.
        /// </summary>
        private static double[] ParseTransformTranslation(
            XElement? transformEl, XNamespace ns,
            double lenScale, List<string> warnings, string context)
        {
            var text = transformEl?.Element(ns + "Translation")?.Value;
            if (string.IsNullOrWhiteSpace(text)) return [0.0, 0.0, 0.0];

            double[] v = ParseSpaceSeparatedDoubles(text, 3, warnings, context, "Translation");
            return [v[0] * lenScale, v[1] * lenScale, v[2] * lenScale];
        }

        /// <summary>
        /// Converts a row-major 3×3 rotation matrix (9 values) to XYZ Euler angles in degrees.
        /// Handles the gimbal-lock degenerate case.
        /// </summary>
        private static double[] EulerAnglesFromRotationMatrix(
            double[] r, List<string> warnings, string context)
        {
            if (r.Length < 9)
            {
                warnings.Add($"Instance '{context}': rotation matrix has fewer than 9 values.");
                return [0.0, 0.0, 0.0];
            }

            // Row-major: r = [r11 r12 r13 | r21 r22 r23 | r31 r32 r33]
            double pitch = Math.Asin(Math.Clamp(-r[6], -1.0, 1.0));
            double roll, yaw;

            if (Math.Abs(Math.Cos(pitch)) > 1e-9)
            {
                roll = Math.Atan2(r[7], r[8]);
                yaw  = Math.Atan2(r[3], r[0]);
            }
            else
            {
                // Gimbal lock
                roll = Math.Atan2(-r[5], r[4]);
                yaw  = 0.0;
            }

            const double Rad2Deg = 180.0 / Math.PI;
            return [roll * Rad2Deg, pitch * Rad2Deg, yaw * Rad2Deg];
        }

        #endregion

        #region Joint Type Mapping

        /// <summary>
        /// Maps the XML element local name (or any common alias) to a <see cref="JointType"/>.
        /// In the v2.0 schema the element name IS the joint type (e.g. <c>&lt;Revolute&gt;</c>).
        /// </summary>
        private static JointType MapToJointType(string typeName, List<string> warnings, string context)
        {
            JointType result = typeName.Trim().ToLowerInvariant() switch
            {
                "revolute"    or "rev"                                    => JointType.Revolute,
                "prismatic"   or "pris"    or "slider"                    => JointType.Prismatic,
                "spherical"   or "ball"    or "ballsocket"                => JointType.Spherical,
                "cylindrical" or "cyl"                                    => JointType.Cylindrical,
                "planar"                                                   => JointType.Planar,
                "weld"        or "rigid"   or "fixed" or "rigidjoint"    => JointType.Weld,
                "6dof"        or "free"    or "freejoint" or "sixdof"    => JointType.SixDof,
                "universal"   or "uni"     or "hooke"                    => JointType.Universal,
                "bushing"     or "bushingjoint"                           => JointType.BushingJoint,
                _ => JointType.Weld
            };

            bool knownWeld = typeName.Trim().ToLowerInvariant() is "weld" or "rigid" or "fixed" or "rigidjoint";
            if (result == JointType.Weld && !knownWeld && !string.IsNullOrWhiteSpace(typeName))
                warnings.Add($"Joint '{context}': unrecognised type '{typeName}'; defaulted to Weld.");

            return result;
        }

        #endregion

        #region Geometry Path Resolution

        private string ResolveGeometryPath(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return string.Empty;
            if (Path.IsPathRooted(fileName)) return fileName;

            string baseDir = string.IsNullOrWhiteSpace(GeometryBasePath)
                ? Path.GetDirectoryName(XmlFilePath) ?? string.Empty
                : GeometryBasePath;

            return Path.Combine(baseDir, fileName);
        }

        #endregion

        #region Unit Conversion

        private static double GetLengthScale(string unit) =>
            unit.Trim().ToLowerInvariant() switch
            {
                "millimeter" or "millimeters" or "mm" => 1e-3,
                "centimeter" or "centimeters" or "cm" => 1e-2,
                "inch"       or "inches"      or "in" => 0.0254,
                "foot"       or "feet"        or "ft" => 0.3048,
                _                                     => 1.0    // meter (SI default)
            };

        private static double GetMassScale(string unit) =>
            unit.Trim().ToLowerInvariant() switch
            {
                "gram"  or "grams"  or "g"  => 1e-3,
                "pound" or "pounds" or "lb"
                    or "lbm"                => 0.453592,
                _                           => 1.0     // kilogram (SI default)
            };

        #endregion

        #region Parsing Utilities

        /// <summary>
        /// Splits whitespace-separated text into an array of exactly <paramref name="count"/> doubles.
        /// Missing or un-parseable tokens are filled with 0.0 and a warning is appended.
        /// </summary>
        private static double[] ParseSpaceSeparatedDoubles(
            string text, int count, List<string> warnings, string context, string fieldName)
        {
            var result = new double[count];
            var tokens = text.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < count; i++)
            {
                if (i >= tokens.Length)
                {
                    warnings.Add($"'{context}' {fieldName}: expected {count} values but found {tokens.Length}; remaining set to 0.");
                    break;
                }

                if (!double.TryParse(tokens[i], NumberStyles.Float, CultureInfo.InvariantCulture, out result[i]))
                    warnings.Add($"'{context}' {fieldName}[{i}]: could not parse '{tokens[i]}'; set to 0.");
            }

            return result;
        }

        private static double ParseDouble(
            string text, double fallback, List<string> warnings, string context, string fieldName)
        {
            if (double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                return d;

            warnings.Add($"'{context}' {fieldName}: could not parse '{text}'; using {fallback}.");
            return fallback;
        }

        #endregion
    }

    // =========================================================================
    // Internal intermediate records
    // =========================================================================

    /// <summary>Mass-properties and geometry data for one unique part definition.</summary>
    internal sealed record PartDefinition(
        string   Name,
        string   Uid,
        double   Mass,
        double[] Inertia,         // [Ixx, Iyy, Izz, Ixy, Ixz, Iyz] in kg·m²
        double[] CenterOfMass,    // [x, y, z] in metres
        string   GeometryFileName);

    /// <summary>World-frame placement for one assembly instance.</summary>
    internal sealed record InstanceDefinition(
        string   Name,
        string   Uid,
        string   EntityUid,       // links back to PartDefinition.Uid
        bool     Grounded,
        double[] Rotation,        // row-major 3×3 flat double[9]
        double[] Translation);    // [x, y, z] in metres

    // =========================================================================
    // Public result type
    // =========================================================================

    /// <summary>
    /// Encapsulates the outcome of a <see cref="MultiBodyModelImporter.Import"/> call.
    /// </summary>
    public sealed class MultiBodyImportResult
    {
        /// <summary>Indicates whether the import completed without a fatal error.</summary>
        public bool Success { get; }

        /// <summary>Fatal error message when <see cref="Success"/> is <see langword="false"/>.</summary>
        public string? ErrorMessage { get; }

        /// <summary>
        /// Populated <see cref="MultibodyAddin"/> containing all imported bodies and joints.
        /// <see langword="null"/> when <see cref="Success"/> is <see langword="false"/>.
        /// </summary>
        public MultibodyAddin? Addin { get; }

        /// <summary>
        /// <see cref="SimscapeModel"/> seeded with the assembly name and the Multibody library type.
        /// <see langword="null"/> when <see cref="Success"/> is <see langword="false"/>.
        /// </summary>
        public SimscapeModel? Model { get; }

        /// <summary>Name of the <c>&lt;RootAssembly&gt;</c> element.</summary>
        public string AssemblyName { get; }

        /// <summary>Non-fatal warnings produced during parsing.</summary>
        public IReadOnlyList<string> Warnings { get; }

        /// <summary>Number of <see cref="RigidBody"/> instances imported.</summary>
        public int BodyCount => Addin?.Bodies.Count ?? 0;

        /// <summary>Number of <see cref="MultibodyJoint"/> instances imported.</summary>
        public int JointCount => Addin?.Joints.Count ?? 0;

        internal MultiBodyImportResult(
            bool success, string? errorMessage,
            MultibodyAddin? addin, SimscapeModel? model,
            string assemblyName, List<string> warnings)
        {
            Success      = success;
            ErrorMessage = errorMessage;
            Addin        = addin;
            Model        = model;
            AssemblyName = assemblyName;
            Warnings     = warnings.AsReadOnly();
        }

        internal static MultiBodyImportResult Failure(string error) =>
            new(false, error, null, null, string.Empty, []);

        public override string ToString() =>
            Success
                ? $"Imported '{AssemblyName}': {BodyCount} bodies, {JointCount} joints" +
                  (Warnings.Count > 0 ? $", {Warnings.Count} warning(s)" : string.Empty)
                : $"Import failed: {ErrorMessage}";
    }
}
