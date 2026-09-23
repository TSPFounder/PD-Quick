# FrameDeck.py
# Parametric Nastran bulk data for a beaded frame web, a SOL 105 buckling run through
# MYSTRAN, and an optimiser loop around the pair.
#
# WHY THE DECK IS WRITTEN DIRECTLY RATHER THAN THROUGH FEMAP
#
# For a parametric sweep the deck is the design variable, so generating the text gives full
# control, a diffable artifact per iteration, and no COM layer. FEMAP stays useful for the
# awkward geometry and for looking at a result that surprises you -- but it is also the tool
# that returns 0 without throwing, and a sweep is exactly where that goes unnoticed.
#
# WHAT GOVERNS, AND WHAT DOES NOT
#
# A frame web buckles at roughly a quarter of its shear yield, so the objective is the
# BUCKLING EIGENVALUE and stress is only a constraint. The cheap lever is not thickness --
# tau_cr goes as (t/b)^2, so subdividing the panel with beads buys about twice the capacity
# per unit mass that thickening does. Beads are modelled here as line stiffeners that split
# the panel, which is what makes that effect appear in the eigenvalue at all.
#
# THE SOLVER LIES BY OMISSION. MYSTRAN exits 0 after a FATAL. Every result therefore goes
# through parse_f06(), which looks for the FATAL before it looks for the answer, and raises
# rather than returning a number that was never computed. Do not bypass it.
#
# The deck writer, the mesh, the closed-form model, the parser and the optimiser all run
# with ordinary Python. verify_frame_deck.py exercises them without MYSTRAN present.

import math
import os
import re
import subprocess

CONFIG = {
    # ---- panel geometry (mm) ----
    'panel_depth_mm':   100.0,   # b -- between the caps
    'bay_length_mm':    150.0,   # a -- between adjacent frames
    'web_thickness_mm': 1.0,
    'n_beads':          0,       # vertical line stiffeners subdividing the panel
    'cap_area_mm2':     40.0,
    'bead_area_mm2':    12.0,

    # ---- mesh ----
    'elems_along_a':    12,
    'elems_along_b':    8,

    # ---- material: 2024-T3 ----
    'E_mpa':            71000.0,
    'nu':               0.33,
    'rho_kgmm3':        2.78e-6,
    'fty_mpa':          345.0,

    # ---- loading ----
    'shear_flow_npmm':  40.0,    # N/mm applied around the panel edge

    # ---- margins ----
    'sf_buckling':      1.5,
    'sf_stress':        1.5,

    # ---- solver ----
    'mystran_exe':      'mystran',
    'work_dir':         './fea_runs',
    'n_eigenvalues':    5,
}


# ---------------------------------------------------------------------------
# Nastran small-field formatting. Ten fields of exactly eight characters.
# Column drift is the classic way a deck becomes silently wrong rather than
# rejected, so every field goes through here.
# ---------------------------------------------------------------------------

REAL_TOL = 1e-6


def nas_to_float(s):
    """Parse a Nastran real. '2.78-6' means 2.78e-6; the leading sign is not an exponent."""
    s = s.strip()
    if not s:
        raise ValueError('empty real field')
    sign = ''
    if s[0] in '+-':
        sign, s = s[0], s[1:]
    s = s.replace('+', 'E+').replace('-', 'E-')
    return float(sign + s)


def nas_real(x):
    """A real that fits in eight columns, in a form Nastran accepts.

    EVERY CANDIDATE RENDERING IS PARSED BACK AND COMPARED. Fixed point is preferred for
    readability, but only when it is accurate: 2.78e-6 rendered as '0.000003' fits the
    field, looks like a number, and is 8% wrong. That is the density, so it would have put
    an 8% error into every mass this module reports, silently. Fitting the column is not
    the test -- surviving the round trip is.
    """
    if x == 0:
        return '     0.0'

    def acceptable(s):
        if len(s) > 8:
            return False
        try:
            return abs(nas_to_float(s) - x) <= REAL_TOL * abs(x)
        except ValueError:
            return False

    for dec in range(7, -1, -1):
        s = f'{x:.{dec}f}'
        if '.' in s and acceptable(s):
            return s.rjust(8)

    mant, exp = f'{x:e}'.split('e')
    e = int(exp)
    for dec in range(6, -1, -1):
        s = f'{float(mant):.{dec}f}{"+" if e >= 0 else "-"}{abs(e)}'
        if acceptable(s):
            return s.rjust(8)

    raise ValueError(
        f'cannot represent {x!r} in eight columns to {REAL_TOL:g} relative accuracy')


def field(v):
    if v is None or v == '':
        return ' ' * 8
    s = nas_real(v) if isinstance(v, float) else str(v)
    if len(s) > 8:
        raise ValueError(f'field {s!r} exceeds eight columns')
    return s.rjust(8)


def card(name, *values):
    if len(name) > 8:
        raise ValueError(f'card name {name!r} too long')
    line = name.ljust(8) + ''.join(field(v) for v in values)
    return line.rstrip()


# ---------------------------------------------------------------------------
# Mesh and deck
# ---------------------------------------------------------------------------

def mesh(cfg):
    """Structured grid over the panel. Returns (nodes, quads, cap/bead bar lines)."""
    na, nb = cfg['elems_along_a'], cfg['elems_along_b']
    a, b = cfg['bay_length_mm'], cfg['panel_depth_mm']

    nodes = {}
    nid = lambda i, j: j * (na + 1) + i + 1
    for j in range(nb + 1):
        for i in range(na + 1):
            nodes[nid(i, j)] = (a * i / na, b * j / nb, 0.0)

    quads = []
    for j in range(nb):
        for i in range(na):
            # counter-clockwise in the x-y plane, so the element normal is +z
            quads.append((len(quads) + 1,
                          nid(i, j), nid(i + 1, j), nid(i + 1, j + 1), nid(i, j + 1)))

    caps = []
    for j in (0, nb):
        for i in range(na):
            caps.append((nid(i, j), nid(i + 1, j)))

    # Beads: vertical stiffener lines at equal spacing, which is what subdivides b.
    beads = []
    for k in range(1, cfg['n_beads'] + 1):
        i = round(na * k / (cfg['n_beads'] + 1))
        for j in range(nb):
            beads.append((nid(i, j), nid(i, j + 1)))

    return nodes, quads, caps, beads


def effective_panel_mm(cfg):
    """Panel dimension the buckling actually sees once beads subdivide it."""
    return cfg['bay_length_mm'] / (cfg['n_beads'] + 1), cfg['panel_depth_mm']


def build_deck(cfg, title='FRAME WEB'):
    """The whole bulk data file as text."""
    nodes, quads, caps, beads = mesh(cfg)
    L = []
    L.append('SOL 105')
    L.append('CEND')
    L.append(f'TITLE = {title}')
    L.append('SPC = 1')
    L.append('SUBCASE 1')
    L.append('  LOAD = 1')
    L.append('SUBCASE 2')
    L.append('  METHOD = 100')
    L.append('BEGIN BULK')
    L.append(card('EIGRL', 100, None, None, cfg['n_eigenvalues']))
    L.append(card('MAT1', 1, float(cfg['E_mpa']), None, float(cfg['nu']),
                  float(cfg['rho_kgmm3'])))
    L.append(card('PSHELL', 1, 1, float(cfg['web_thickness_mm']), 1, None, 1))
    L.append(card('PBAR', 2, 1, float(cfg['cap_area_mm2']),
                  float(cfg['cap_area_mm2'] ** 2 / 12.0),
                  float(cfg['cap_area_mm2'] ** 2 / 12.0)))
    if beads:
        L.append(card('PBAR', 3, 1, float(cfg['bead_area_mm2']),
                      float(cfg['bead_area_mm2'] ** 2 / 12.0),
                      float(cfg['bead_area_mm2'] ** 2 / 12.0)))

    for n, (x, y, z) in sorted(nodes.items()):
        L.append(card('GRID', n, None, float(x), float(y), float(z)))

    for eid, g1, g2, g3, g4 in quads:
        L.append(card('CQUAD4', eid, 1, g1, g2, g3, g4))

    eid = len(quads)
    for ga, gb in caps:
        eid += 1
        L.append(card('CBAR', eid, 2, ga, gb, 0.0, 0.0, 1.0))
    for ga, gb in beads:
        eid += 1
        L.append(card('CBAR', eid, 3, ga, gb, 0.0, 0.0, 1.0))

    # Out-of-plane restraint everywhere (this is a plane problem), plus a minimal
    # in-plane restraint to remove the three rigid body modes.
    all_ids = sorted(nodes)
    for chunk in (all_ids[i:i + 6] for i in range(0, len(all_ids), 6)):
        L.append(card('SPC1', 1, 345, *chunk))
    na, nb = cfg['elems_along_a'], cfg['elems_along_b']
    corner = 1
    opposite = na + 1
    L.append(card('SPC1', 1, 12, corner))
    L.append(card('SPC1', 1, 2, opposite))

    L.extend(_shear_forces(cfg, nodes))
    L.append('ENDDATA')
    return '\n'.join(L) + '\n'


def _shear_forces(cfg, nodes):
    """Edge shear as a self-equilibrating set of nodal forces."""
    na, nb = cfg['elems_along_a'], cfg['elems_along_b']
    a, b = cfg['bay_length_mm'], cfg['panel_depth_mm']
    q = cfg['shear_flow_npmm']
    nid = lambda i, j: j * (na + 1) + i + 1

    out = []
    fx = q * a / na
    fy = q * b / nb
    for i in range(na + 1):
        w = 0.5 if i in (0, na) else 1.0
        out.append(card('FORCE', 1, nid(i, nb), None, float(fx * w), 1.0, 0.0, 0.0))
        out.append(card('FORCE', 1, nid(i, 0), None, float(-fx * w), 1.0, 0.0, 0.0))
    for j in range(nb + 1):
        w = 0.5 if j in (0, nb) else 1.0
        out.append(card('FORCE', 1, nid(na, j), None, float(fy * w), 0.0, 1.0, 0.0))
        out.append(card('FORCE', 1, nid(0, j), None, float(-fy * w), 0.0, 1.0, 0.0))
    return out


# ---------------------------------------------------------------------------
# Closed form -- the check that says whether the FE model is set up correctly
# ---------------------------------------------------------------------------

def shear_buckling_k(a_mm, b_mm):
    """Classical shear buckling coefficient for a simply supported plate."""
    lo, hi = min(a_mm, b_mm), max(a_mm, b_mm)
    ar = hi / lo
    return 5.35 + 4.0 / ar ** 2


def analytic_tau_cr(cfg):
    a_eff, b = effective_panel_mm(cfg)
    k = shear_buckling_k(a_eff, b)
    t = cfg['web_thickness_mm']
    short = min(a_eff, b)
    return k * math.pi ** 2 * cfg['E_mpa'] / (12 * (1 - cfg['nu'] ** 2)) * (t / short) ** 2


def applied_tau(cfg):
    return cfg['shear_flow_npmm'] / cfg['web_thickness_mm']


def panel_mass_kg(cfg):
    nodes, quads, caps, beads = mesh(cfg)
    a, b = cfg['bay_length_mm'], cfg['panel_depth_mm']
    web = a * b * cfg['web_thickness_mm']
    cap = 2 * a * cfg['cap_area_mm2']
    bead = cfg['n_beads'] * b * cfg['bead_area_mm2']
    return (web + cap + bead) * cfg['rho_kgmm3']


# ---------------------------------------------------------------------------
# Running MYSTRAN, and refusing to believe it
# ---------------------------------------------------------------------------

class SolverError(RuntimeError):
    pass


def parse_f06(text):
    """Eigenvalues from an .F06, or an exception.

    MYSTRAN EXITS 0 AFTER A FATAL, so the exit code proves nothing and the FATAL is
    checked before anything else. An .F06 with no eigenvalue table is also an error:
    silence is not a result.
    """
    for line in text.splitlines():
        if 'FATAL' in line.upper():
            raise SolverError(f'solver reported FATAL: {line.strip()}')

    vals = []
    in_table = False
    for line in text.splitlines():
        # Nastran letter-spaces its page headings -- "R E A L   E I G E N V A L U E S" --
        # so a substring match on the plain word never fires against real output. Strip
        # the whitespace before matching. (Found by the verifier, on a fixture copied
        # from genuine .F06 formatting rather than invented.)
        squashed = ''.join(line.upper().split())
        if 'REALEIGENVALUES' in squashed:
            in_table = True
            continue
        if in_table:
            m = re.match(r'\s*(\d+)\s+(\d+)\s+([-+0-9.eED]+)', line)
            if m:
                vals.append(float(m.group(3).replace('D', 'E').replace('d', 'e')))
            elif vals and not line.strip():
                break
    if not vals:
        raise SolverError('no eigenvalues found in .F06 -- the run produced no result')
    return vals


def run_mystran(cfg, deck_text, tag):
    os.makedirs(cfg['work_dir'], exist_ok=True)
    base = os.path.join(cfg['work_dir'], tag)
    with open(base + '.bdf', 'w') as fh:
        fh.write(deck_text)
    subprocess.run([cfg['mystran_exe'], base + '.bdf'],
                   capture_output=True, text=True, timeout=600)
    f06 = base + '.F06'
    if not os.path.exists(f06):
        f06 = base + '.f06'
    if not os.path.exists(f06):
        raise SolverError(f'no .F06 produced for {tag} -- the solver did not run')
    with open(f06, errors='replace') as fh:
        return parse_f06(fh.read())


# ---------------------------------------------------------------------------
# Evaluation and optimisation
# ---------------------------------------------------------------------------

def evaluate(cfg, solve=None):
    """Mass and margins for one design. solve=None uses the closed form."""
    if solve is None:
        tau_cr = analytic_tau_cr(cfg)
        lam = tau_cr / applied_tau(cfg)
        source = 'closed-form'
    else:
        lam = min(solve(cfg))
        tau_cr = lam * applied_tau(cfg)
        source = 'mystran'

    tau_allow = 0.577 * cfg['fty_mpa']
    return {
        'mass_kg': panel_mass_kg(cfg),
        'tau_applied_mpa': applied_tau(cfg),
        'tau_cr_mpa': tau_cr,
        'buckling_lambda': lam,
        'stress_margin': tau_allow / applied_tau(cfg),
        'source': source,
        'ok': lam >= cfg['sf_buckling'] and tau_allow / applied_tau(cfg) >= cfg['sf_stress'],
    }


def optimise(cfg=None, thicknesses=None, bead_counts=None, solve=None):
    """Exhaustive over a small grid -- honest for two variables, and no toolbox needed.

    With more variables this becomes a pattern search or a DOE plus local refinement;
    it does not become a gradient method, because each evaluation is an FE run with no
    derivative available.
    """
    cfg = dict(cfg or CONFIG)
    thicknesses = thicknesses or [0.6, 0.8, 1.0, 1.2, 1.6, 2.0]
    bead_counts = bead_counts if bead_counts is not None else [0, 1, 2, 3]

    results = []
    for t in thicknesses:
        for nb in bead_counts:
            trial = dict(cfg, web_thickness_mm=t, n_beads=nb)
            r = evaluate(trial, solve=solve)
            r.update(web_thickness_mm=t, n_beads=nb)
            results.append(r)
    feasible = sorted((r for r in results if r['ok']), key=lambda r: r['mass_kg'])
    return results, feasible


def report(cfg=None, solve=None):
    cfg = cfg or CONFIG
    results, feasible = optimise(cfg, solve=solve)
    print(f"Frame web {cfg['bay_length_mm']:.0f} x {cfg['panel_depth_mm']:.0f} mm, "
          f"shear flow {cfg['shear_flow_npmm']:.0f} N/mm")
    print(f"  applied shear {applied_tau(dict(cfg, web_thickness_mm=1.0)):.0f} MPa at 1.0 mm; "
          f"shear yield {0.577*cfg['fty_mpa']:.0f} MPa; "
          f"buckling SF required {cfg['sf_buckling']:g}\n")
    print(f"  {'t':>5}{'beads':>7}{'mass':>9}{'tau_cr':>10}{'lambda':>9}  verdict")
    for r in results:
        print(f"  {r['web_thickness_mm']:>5.1f}{r['n_beads']:>7d}{r['mass_kg']*1000:>8.1f}g"
              f"{r['tau_cr_mpa']:>9.0f}{r['buckling_lambda']:>9.2f}"
              f"  {'ok' if r['ok'] else 'fails'}")
    if feasible:
        p = feasible[0]
        print(f"\n  PICK: {p['web_thickness_mm']:.1f} mm with {p['n_beads']} bead(s) -- "
              f"{p['mass_kg']*1000:.1f} g, lambda {p['buckling_lambda']:.2f} ({p['source']})")
    else:
        print("\n  Nothing feasible on this grid.")
    return results, feasible


if __name__ == '__main__':
    report()
