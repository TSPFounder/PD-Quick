"""
FusionMultibodyExtractor.py
============================
Queries the active Autodesk Fusion 360 design and writes a MathWorks
Simscape Multibody Import XML file (schema v2.0).

Usage (via Fusion MCP):
    Pass the entire script to fusion_mcp_execute with featureType="script".
    Set OUTPUT_PATH before running.

Units
-----
Fusion stores lengths internally in centimetres.
  - Translations  : cm  → m  (× 0.01)
  - CenterOfMass  : cm  → m  (× 0.01)
  - Inertia       : kg·cm² → kg·m²  (× 1e-4)
  - Mass          : kg  (no conversion needed)
"""

import adsk.core
import adsk.fusion
import xml.etree.ElementTree as ET
from xml.dom import minidom
import math
import os

# ── Configuration ─────────────────────────────────────────────────────────────
OUTPUT_PATH = r"C:\Temp\fusion_export.xml"   # Change to your desired output path
GEOMETRY_TYPE = "STEP"                        # STEP | STL
# ──────────────────────────────────────────────────────────────────────────────

NS = "urn:mathworks:SimscapeMultibody:import"
NS_PREFIX = f"{{{NS}}}"


def run(_context: str):
    app    = adsk.core.Application.get()
    design = adsk.fusion.Design.cast(app.activeProduct)

    if design is None:
        raise RuntimeError("No active Fusion design found.")

    root_comp = design.rootComponent
    assembly_name = root_comp.name

    # ── Collect occurrences ────────────────────────────────────────────────────
    # allOccurrences returns every occurrence at every level of the assembly tree.
    instances  = {}   # uid → instance dict
    part_defs  = {}   # part_uid → part dict

    for occ in root_comp.allOccurrences:
        inst_name  = occ.name                        # e.g. "Bar1-1"
        inst_uid   = inst_name
        comp       = occ.component
        part_uid   = f"{comp.name}*:*Default"        # Fusion export convention
        grounded   = occ.isGrounded

        # ── World transform ────────────────────────────────────────────────────
        # occ.transform is a Matrix3D; getAsArray() returns 16 values column-major.
        m = list(occ.transform.getAsArray())
        # Column-major layout → extract rotation (3×3) and translation
        # Row-major rotation matrix for XML:
        rot = [
            m[0],  m[4],  m[8],
            m[1],  m[5],  m[9],
            m[2],  m[6],  m[10],
        ]
        # Translation in Fusion is in cm → convert to m
        tx = m[12] * 0.01
        ty = m[13] * 0.01
        tz = m[14] * 0.01

        instances[inst_uid] = {
            "name":       inst_name,
            "uid":        inst_uid,
            "entity_uid": part_uid,
            "grounded":   grounded,
            "rotation":   rot,
            "translation": [tx, ty, tz],
        }

        # ── Part definition (de-duplicate by part_uid) ─────────────────────────
        if part_uid not in part_defs:
            mass, inertia, com = _get_mass_properties(comp)
            geometry_file = f"{comp.name}_Default_sldprt.{GEOMETRY_TYPE}"

            part_defs[part_uid] = {
                "name":          comp.name,
                "uid":           part_uid,
                "mass":          mass,
                "inertia":       inertia,
                "center_of_mass": com,
                "geometry_file": geometry_file,
            }

    # ── Collect joints ─────────────────────────────────────────────────────────
    joints = []
    for joint in root_comp.allJoints:
        j_type    = _fusion_joint_type_name(joint.jointMotion.jointType)
        j_name    = joint.name
        base_uid  = joint.occurrenceOne.name  if joint.occurrenceOne  else ""
        foll_uid  = joint.occurrenceTwo.name  if joint.occurrenceTwo  else ""

        # Per-frame offsets (local transform relative to instance)
        base_rot, base_trans   = _joint_geometry_transform(joint.geometryOrOriginOne)
        foll_rot, foll_trans   = _joint_geometry_transform(joint.geometryOrOriginTwo)

        joints.append({
            "name":           j_name,
            "type":           j_type,
            "base_uid":       base_uid,
            "follower_uid":   foll_uid,
            "base_rot":       base_rot,
            "base_trans":     base_trans,
            "follower_rot":   foll_rot,
            "follower_trans": foll_trans,
        })

    # ── Build XML ──────────────────────────────────────────────────────────────
    doc = _build_xml(assembly_name, instances, part_defs, joints)
    xml_string = _pretty_print(doc)

    os.makedirs(os.path.dirname(OUTPUT_PATH) or ".", exist_ok=True)
    with open(OUTPUT_PATH, "w", encoding="utf-8") as f:
        f.write(xml_string)

    print(f"Exported {len(instances)} instances, {len(part_defs)} parts, "
          f"{len(joints)} joints to:\n{OUTPUT_PATH}")


# ── Mass property extraction ───────────────────────────────────────────────────

def _get_mass_properties(component):
    """
    Returns (mass_kg, inertia_6, com_m) for a Fusion component.
    inertia_6 = [Ixx, Iyy, Izz, Ixy, Ixz, Iyz] in kg·m²
    com_m     = [x, y, z] in metres
    """
    try:
        props = component.getPhysicalProperties(
            adsk.fusion.CalculationAccuracy.LowCalculationAccuracy)

        mass = props.mass  # kg

        # CenterOfMass: Point3D in cm → m
        com_pt = props.centerOfMass
        com = [com_pt.x * 0.01, com_pt.y * 0.01, com_pt.z * 0.01]

        # Moments of inertia about CoM in kg·cm² → kg·m² (× 1e-4)
        # getXYZMomentsOfInertia returns (ok, ixx, iyy, izz, ixy, ixz, iyz)
        ok, ixx, iyy, izz, ixy, ixz, iyz = props.getXYZMomentsOfInertia()
        scale = 1e-4  # kg·cm² → kg·m²
        inertia = [ixx*scale, iyy*scale, izz*scale,
                   ixy*scale, ixz*scale, iyz*scale]

        return mass, inertia, com

    except Exception:
        return 0.0, [0.0]*6, [0.0]*3


# ── Joint helpers ──────────────────────────────────────────────────────────────

def _fusion_joint_type_name(joint_type_enum) -> str:
    """Maps adsk.fusion.JointTypes to v2.0 XML element names."""
    JT = adsk.fusion.JointTypes
    return {
        JT.RigidJointType:       "Rigid",
        JT.RevoluteJointType:    "Revolute",
        JT.SliderJointType:      "Prismatic",
        JT.CylindricalJointType: "Cylindrical",
        JT.PinSlotJointType:     "PinSlot",
        JT.PlanarJointType:      "Planar",
        JT.BallJointType:        "Spherical",
    }.get(joint_type_enum, "Rigid")


def _joint_geometry_transform(geometry_or_origin):
    """
    Extracts rotation and translation from a JointGeometry or Point3D
    origin object.  Returns (rot_9, trans_3) with lengths in metres.
    """
    identity = [1, 0, 0,  0, 1, 0,  0, 0, 1]
    zero     = [0.0, 0.0, 0.0]

    if geometry_or_origin is None:
        return identity, zero

    try:
        origin = geometry_or_origin.origin   # Point3D, cm
        trans = [origin.x * 0.01, origin.y * 0.01, origin.z * 0.01]
        return identity, trans
    except Exception:
        return identity, zero


# ── XML construction ───────────────────────────────────────────────────────────

def _build_xml(assembly_name, instances, part_defs, joints):
    ET.register_namespace("", NS)
    ET.register_namespace("xsi", "http://www.w3.org/2001/XMLSchema-instance")

    root = ET.Element(f"{NS_PREFIX}SimscapeMultibodyImportXML")
    root.set("version", "2.0")
    root.set("xmlns", NS)
    root.set("xmlns:xsi", "http://www.w3.org/2001/XMLSchema-instance")

    # <Created>
    created = ET.SubElement(root, f"{NS_PREFIX}Created")
    created.set("by",    "")
    created.set("on",    "")
    created.set("using", "FusionMultibodyExtractor")
    created.set("from",  "")

    # <ModelUnits> / <DataUnits>
    for tag in ("ModelUnits", "DataUnits"):
        el = ET.SubElement(root, f"{NS_PREFIX}{tag}")
        el.set("mass",   "kilogram")
        el.set("length", "meter")

    # <RootAssembly>
    ra = ET.SubElement(root, f"{NS_PREFIX}RootAssembly")
    ra.set("name",    assembly_name)
    ra.set("uid",     assembly_name)
    ra.set("version", "")

    af = ET.SubElement(ra, f"{NS_PREFIX}AssemblyFile")
    af.set("name", "")
    af.set("type", "")

    # <InstanceTree>
    it = ET.SubElement(ra, f"{NS_PREFIX}InstanceTree")
    for inst in instances.values():
        inst_el = ET.SubElement(it, f"{NS_PREFIX}Instance")
        inst_el.set("name",      inst["name"])
        inst_el.set("uid",       inst["uid"])
        inst_el.set("entityUid", inst["entity_uid"])
        if inst["grounded"]:
            inst_el.set("grounded", "true")
        _append_transform(inst_el, inst["rotation"], inst["translation"])

    # <Joints>
    joints_el = ET.SubElement(ra, f"{NS_PREFIX}Joints")
    for j in joints:
        jel = ET.SubElement(joints_el, f"{NS_PREFIX}{j['type']}")
        jel.set("name", j["name"])
        _append_frame(jel, "BaseFrame",     j["base_uid"],
                      j["base_rot"],     j["base_trans"])
        _append_frame(jel, "FollowerFrame", j["follower_uid"],
                      j["follower_rot"],  j["follower_trans"])

    # <Assemblies> (empty — nested sub-assemblies not currently extracted)
    ET.SubElement(root, f"{NS_PREFIX}Assemblies")

    # <Parts>
    parts_el = ET.SubElement(root, f"{NS_PREFIX}Parts")
    for part in part_defs.values():
        pel = ET.SubElement(parts_el, f"{NS_PREFIX}Part")
        pel.set("name",    part["name"])
        pel.set("uid",     part["uid"])
        pel.set("version", "")

        mu = ET.SubElement(pel, f"{NS_PREFIX}ModelUnits")
        mu.set("mass", "kilogram")
        mu.set("length", "meter")

        pf = ET.SubElement(pel, f"{NS_PREFIX}PartFile")
        pf.set("name", "")
        pf.set("type", "")

        mp = ET.SubElement(pel, f"{NS_PREFIX}MassProperties")
        ET.SubElement(mp, f"{NS_PREFIX}Mass").text          = _fmt(part["mass"])
        ET.SubElement(mp, f"{NS_PREFIX}CenterOfMass").text  = _fmt_vec(part["center_of_mass"])
        ET.SubElement(mp, f"{NS_PREFIX}Inertia").text       = _fmt_vec(part["inertia"])

        gf = ET.SubElement(pel, f"{NS_PREFIX}GeometryFile")
        gf.set("name", part["geometry_file"])
        gf.set("type", GEOMETRY_TYPE)

    return root


# ── Transform helpers ──────────────────────────────────────────────────────────

def _append_transform(parent, rotation_9, translation_3):
    tf = ET.SubElement(parent, f"{NS_PREFIX}Transform")
    ET.SubElement(tf, f"{NS_PREFIX}Rotation").text    = _fmt_vec(rotation_9)
    ET.SubElement(tf, f"{NS_PREFIX}Translation").text = _fmt_vec(translation_3)


def _append_frame(parent, frame_tag, instance_uid, rotation_9, translation_3):
    frame = ET.SubElement(parent, f"{NS_PREFIX}{frame_tag}")
    ip    = ET.SubElement(frame, f"{NS_PREFIX}InstancePath")
    ET.SubElement(ip, f"{NS_PREFIX}Uid").text = instance_uid
    _append_transform(frame, rotation_9, translation_3)


# ── Formatting ─────────────────────────────────────────────────────────────────

def _fmt(value) -> str:
    return f"{value:.15g}"


def _fmt_vec(values) -> str:
    return " ".join(_fmt(v) for v in values)


def _pretty_print(element) -> str:
    raw = ET.tostring(element, encoding="unicode", xml_declaration=False)
    reparsed = minidom.parseString(raw)
    pretty = reparsed.toprettyxml(indent="  ", encoding=None)
    # Remove the extra <?xml ...?> line minidom adds
    lines = pretty.split("\n")
    if lines[0].startswith("<?xml"):
        lines[0] = '<?xml version="1.0" encoding="UTF-8" standalone="no" ?>'
    return "\n".join(lines)
