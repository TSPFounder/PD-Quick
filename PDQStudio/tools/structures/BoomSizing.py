# BoomSizing.py
# Tail-sitter boom sizing sweep, in the WindTurbineBlade.py pattern.
#
# WHAT THIS IS FOR
#
# Picking a boom tube. Static stress does not pick it -- at these loads a CF tube has an order
# of magnitude of margin, so a stress-driven choice walks straight into a wall thickness that
# resonates with the props and dents under a boom clamp. What picks it is FIRST BENDING MODE
# against prop passing frequency, with stress and local buckling as constraints rather than
# objectives.
#
# TWO THINGS TO KNOW BEFORE RUNNING, both learned the hard way on this project.
#
# 1. FUSION'S INTERNAL UNIT IS THE CENTIMETRE, regardless of document display units. Every
#    CONFIG value here is SI (metres, kg, Pa) and converted ONCE via M2CM at the Fusion
#    boundary. Getting this wrong does not error -- it silently builds a boom 100x too small.
#
# 2. THE SWEEP BUILDS EVERY CANDIDATE IN ONE DOCUMENT. Fusion's free tier allows ten ACTIVE
#    documents; past that, components drop to Inactive (Read-Only) where physicalProperties
#    returns 0 WITHOUT raising. A sweep that called documents.add() per candidate would
#    manufacture exactly that after ten iterations and then report plausible zeros. So it
#    does not.
#
# THE ANALYSIS HALF NEEDS NO FUSION. The adsk imports are guarded, so this file imports
# standalone and verify_boom_sizing.py exercises the whole of it with ordinary Python.

import math

CONFIG = {
    # ---- aircraft ----
    'mtow_kg':          5.0,
    'n_motors':         4,
    'boom_length_m':    0.30,    # motor mount face to the frame attachment
    'thrust_ratio':     2.0,     # peak thrust per arm / hover thrust; control authority

    # ---- boom material (filament-wound carbon tube) ----
    'E_pa':             70.0e9,
    'density_kgm3':     1600.0,
    'sigma_allow_pa':   600.0e6,

    # ---- tip mass at the boom end ----
    'motor_mass_kg':    0.060,

    # ---- propeller ----
    'blades':           2,
    'rpm_hover':        3200.0,
    'rpm_min':          1500.0,
    'rpm_max':          6000.0,

    # ---- margins ----
    'sf_stress':        2.0,
    'sf_buckling':      2.0,
    'buckling_knockdown': 0.30,  # classical 0.6*E*t/r is optimistic for real tubes
    'modal_margin':     0.15,    # keep f1 this far from the HOVER passing frequency

    # ---- candidates: (outer diameter mm, wall mm) ----
    'candidates': [
        (12.0, 1.00), (14.0, 1.00), (16.0, 1.00), (16.0, 0.75),
        (18.0, 0.75), (20.0, 0.60), (22.0, 0.60), (25.0, 0.50),
        (25.0, 0.40), (28.0, 0.40),
    ],

    # ---- which candidate to build geometry for; None = the sweep's pick ----
    'build_choice': None,
}

M2CM = 100.0

try:
    import adsk.core
    import adsk.fusion
    import traceback
    FUSION_AVAILABLE = True
except ImportError:
    FUSION_AVAILABLE = False


# ---------------------------------------------------------------------------
# Section properties. Exact annulus, not the thin-wall approximation -- the
# approximation is kept only as a cross-check in the verifier.
# ---------------------------------------------------------------------------

def tube_section(od_m, wall_m):
    """Area (m^2), second moment (m^4) and outer radius for a round tube."""
    ro = od_m / 2.0
    ri = ro - wall_m
    if ri <= 0:
        raise ValueError(f"wall {wall_m*1000:.2f} mm >= radius {ro*1000:.2f} mm -- solid or invalid")
    area = math.pi * (ro**2 - ri**2)
    inertia = math.pi / 4.0 * (ro**4 - ri**4)
    return area, inertia, ro


def hover_thrust_n(cfg):
    return cfg['mtow_kg'] * 9.81 / cfg['n_motors']


def peak_thrust_n(cfg):
    return hover_thrust_n(cfg) * cfg['thrust_ratio']


def passing_hz(rpm, blades):
    """Blade passing frequency. This is the excitation that matters."""
    return rpm / 60.0 * blades


def resonant_rpm(f_hz, blades):
    """RPM at which blade passing coincides with f_hz."""
    return f_hz * 60.0 / blades


def boom_response(od_mm, wall_mm, cfg):
    """Everything needed to judge one candidate. Pure arithmetic, no Fusion."""
    od = od_mm / 1000.0
    wall = wall_mm / 1000.0
    area, inertia, ro = tube_section(od, wall)
    r_mid = ro - wall / 2.0
    L = cfg['boom_length_m']

    mass_boom = area * L * cfg['density_kgm3']

    # Root bending from peak thrust at the tip. Torsion from prop torque is a second
    # load path and is deliberately NOT folded in here -- it wants its own case.
    moment = peak_thrust_n(cfg) * L
    sigma = moment * ro / inertia

    # Local buckling of a thin-walled cylinder in bending, with an imperfection knockdown.
    sigma_crit = cfg['buckling_knockdown'] * 2.0 * cfg['E_pa'] * wall / r_mid

    # First bending mode: cantilever, tip mass, Rayleigh effective mass 0.2427 of the beam.
    # With zero tip mass this reduces exactly to the analytical 3.516 coefficient -- the
    # verifier asserts that, which is what makes this line trustworthy.
    k = 3.0 * cfg['E_pa'] * inertia / L**3
    m_eff = cfg['motor_mass_kg'] + 0.2427 * mass_boom
    f1 = math.sqrt(k / m_eff) / (2.0 * math.pi)

    return {
        'od_mm': od_mm, 'wall_mm': wall_mm,
        'mass_g': mass_boom * 1000.0,
        'inertia_m4': inertia,
        'sigma_mpa': sigma / 1e6,
        'sigma_crit_mpa': sigma_crit / 1e6,
        'f1_hz': f1,
        'resonant_rpm': resonant_rpm(f1, cfg['blades']),
        'slenderness': r_mid / wall,
    }


def evaluate(r, cfg):
    """Apply the constraints. Returns (ok, list of reasons it failed)."""
    fails = []
    if r['sigma_mpa'] * cfg['sf_stress'] > cfg['sigma_allow_pa'] / 1e6:
        fails.append(f"stress {r['sigma_mpa']:.0f} MPa x SF{cfg['sf_stress']:g} exceeds allowable")
    if r['sigma_mpa'] * cfg['sf_buckling'] > r['sigma_crit_mpa']:
        fails.append(f"local buckling {r['sigma_crit_mpa']:.0f} MPa with SF{cfg['sf_buckling']:g}")

    # Modal separation is judged against the HOVER passing frequency, because that is where
    # the aircraft spends its time. Transient crossings while spooling through the range are
    # normal and unavoidable on a boom this size -- claiming otherwise would be dishonest.
    f_hover = passing_hz(cfg['rpm_hover'], cfg['blades'])
    if abs(r['f1_hz'] - f_hover) < cfg['modal_margin'] * f_hover:
        fails.append(f"f1 {r['f1_hz']:.0f} Hz within {cfg['modal_margin']*100:.0f}% "
                     f"of hover passing {f_hover:.0f} Hz")

    if r['slenderness'] > 40.0:
        fails.append(f"r/t {r['slenderness']:.0f} -- thin enough to dent under a boom clamp")

    return (len(fails) == 0), fails


def sweep(cfg=None):
    """Evaluate every candidate. Returns (all results, feasible sorted by mass)."""
    cfg = cfg or CONFIG
    out = []
    for od, wall in cfg['candidates']:
        try:
            r = boom_response(od, wall, cfg)
        except ValueError as exc:
            out.append({'od_mm': od, 'wall_mm': wall, 'invalid': str(exc)})
            continue
        r['ok'], r['fails'] = evaluate(r, cfg)
        out.append(r)
    feasible = sorted((r for r in out if r.get('ok')), key=lambda r: r['mass_g'])
    return out, feasible


def report(cfg=None):
    cfg = cfg or CONFIG
    results, feasible = sweep(cfg)
    f_hover = passing_hz(cfg['rpm_hover'], cfg['blades'])

    print(f"Tail-sitter boom sweep -- {cfg['mtow_kg']} kg, {cfg['n_motors']} motors, "
          f"{cfg['boom_length_m']*1000:.0f} mm booms")
    print(f"  hover thrust/arm {hover_thrust_n(cfg):.1f} N, peak {peak_thrust_n(cfg):.1f} N, "
          f"root moment {peak_thrust_n(cfg)*cfg['boom_length_m']:.2f} N.m")
    print(f"  passing: {passing_hz(cfg['rpm_min'], cfg['blades']):.0f} Hz at {cfg['rpm_min']:.0f} RPM "
          f"-> {f_hover:.0f} Hz at hover -> "
          f"{passing_hz(cfg['rpm_max'], cfg['blades']):.0f} Hz at {cfg['rpm_max']:.0f} RPM\n")

    print(f"  {'OD':>6}{'wall':>7}{'mass':>8}{'sigma':>9}{'buckl':>9}{'f1':>8}"
          f"{'res@RPM':>10}  verdict")
    for r in results:
        if 'invalid' in r:
            print(f"  {r['od_mm']:>5.0f}{r['wall_mm']:>7.2f}   {r['invalid']}")
            continue
        verdict = "ok" if r['ok'] else "; ".join(r['fails'])
        print(f"  {r['od_mm']:>5.0f}{r['wall_mm']:>7.2f}{r['mass_g']:>7.0f}g"
              f"{r['sigma_mpa']:>8.0f}{r['sigma_crit_mpa']:>9.0f}{r['f1_hz']:>7.0f}"
              f"{r['resonant_rpm']:>10.0f}  {verdict}")

    print()
    if feasible:
        p = feasible[0]
        print(f"  PICK: {p['od_mm']:.0f} x {p['wall_mm']:.2f} mm -- {p['mass_g']:.0f} g, "
              f"f1 {p['f1_hz']:.0f} Hz, resonates at {p['resonant_rpm']:.0f} RPM")
        print(f"        lightest of {len(feasible)} feasible. Resonant RPM is "
              f"{'INSIDE' if cfg['rpm_min'] <= p['resonant_rpm'] <= cfg['rpm_max'] else 'outside'}"
              f" the operating range -- if inside, that is a transient crossing, not a"
              f" steady-state condition.")
    else:
        print("  NOTHING FEASIBLE. Widen the candidate list or revisit the constraints;"
              " do not relax a safety factor to make a number pass.")
    return results, feasible


# ---------------------------------------------------------------------------
# Fusion half. Everything below needs Fusion; nothing above does.
# ---------------------------------------------------------------------------

def build_boom(od_mm, wall_mm, cfg, root=None, name=None):
    """One boom tube as a new component. Metres in, centimetres at the API boundary."""
    if not FUSION_AVAILABLE:
        raise RuntimeError("Fusion API unavailable -- this half needs to run inside Fusion.")

    app = adsk.core.Application.get()
    design = adsk.fusion.Design.cast(app.activeProduct)
    if not design:
        raise RuntimeError("No active Fusion design.")

    root = root or design.rootComponent
    occ = root.occurrences.addNewComponent(adsk.core.Matrix3D.create())
    comp = occ.component
    comp.name = name or f"Boom_{od_mm:.0f}x{wall_mm:.2f}"

    ro_cm = (od_mm / 1000.0 / 2.0) * M2CM
    ri_cm = ro_cm - (wall_mm / 1000.0) * M2CM
    length_cm = cfg['boom_length_m'] * M2CM

    sketch = comp.sketches.add(comp.xYConstructionPlane)
    centre = adsk.core.Point3D.create(0, 0, 0)
    sketch.sketchCurves.sketchCircles.addByCenterRadius(centre, ro_cm)
    sketch.sketchCurves.sketchCircles.addByCenterRadius(centre, ri_cm)

    # The annulus is the profile bounded by both circles -- the one whose area is smaller
    # than the outer disc. Picking by index is how this silently builds a solid rod.
    annulus = min(sketch.profiles, key=lambda p: p.areaProperties().area)

    ext = comp.features.extrudeFeatures.createInput(
        annulus, adsk.fusion.FeatureOperations.NewBodyFeatureOperation)
    ext.setDistanceExtent(False, adsk.core.ValueInput.createByReal(length_cm))
    comp.features.extrudeFeatures.add(ext)
    return comp


def run(context):
    """Fusion entry point. Sweeps, then builds the chosen candidate."""
    ui = None
    try:
        app = adsk.core.Application.get()
        ui = app.userInterface
        cfg = CONFIG

        results, feasible = sweep(cfg)
        choice = cfg['build_choice']
        if choice is None:
            if not feasible:
                ui.messageBox("No candidate satisfied the constraints. Nothing was built.\n\n"
                              "Run the sweep standalone to see why each one failed.")
                return
            pick = feasible[0]
        else:
            pick = next((r for r in results if (r.get('od_mm'), r.get('wall_mm')) == tuple(choice)), None)
            if pick is None:
                ui.messageBox(f"build_choice {choice} is not in the candidate list.")
                return

        build_boom(pick['od_mm'], pick['wall_mm'], cfg)

        lines = [f"Built {pick['od_mm']:.0f} x {pick['wall_mm']:.2f} mm boom.",
                 f"  mass {pick['mass_g']:.0f} g   f1 {pick['f1_hz']:.0f} Hz"
                 f"   resonant at {pick['resonant_rpm']:.0f} RPM",
                 f"  stress {pick['sigma_mpa']:.0f} MPa   buckling {pick['sigma_crit_mpa']:.0f} MPa",
                 "",
                 "Mass properties read back from Fusion are about the DOCUMENT ORIGIN,",
                 "not the centre of mass. Correct before using them in a flight model."]
        if not pick.get('ok'):
            lines.insert(1, "  WARNING -- this candidate FAILED: " + "; ".join(pick['fails']))
        ui.messageBox("\n".join(lines))

    except Exception:
        if ui:
            ui.messageBox('Failed:\n{}'.format(traceback.format_exc()))


if __name__ == '__main__' and not FUSION_AVAILABLE:
    report()
