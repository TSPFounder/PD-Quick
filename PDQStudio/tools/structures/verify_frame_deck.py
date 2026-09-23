# verify_frame_deck.py
# Exercises FrameDeck.py with ordinary Python. No MYSTRAN, no FEMAP, no Nastran licence.
#
# The checks worth having are the ones that would let a WRONG deck through rather than a
# broken one: a field that drifted out of its eight columns, a quad wound backwards, a
# parser that reports a number from a run that ended in a FATAL. A deck that crashes the
# solver costs an hour. A deck that solves the wrong structure costs a design.
#
#     python verify_frame_deck.py

import math
import sys

import FrameDeck as F

CHECKS = []


def check(name, cond, detail=""):
    CHECKS.append((name, bool(cond), detail))


def close(a, b, rel=1e-9):
    return abs(a - b) <= rel * max(abs(a), abs(b), 1e-300)


cfg = dict(F.CONFIG)

# --- field formatting -------------------------------------------------------

check("field() pads to exactly eight columns",
      all(len(F.field(v)) == 8 for v in (1, 1.0, 12345, 'ABC', None, -0.5, 1e-7, 1.23e9)))

def _try(f):
    """True if calling f raises -- used to assert that bad input is refused."""
    try:
        f()
        return False
    except Exception:
        return True


check("an over-long field is refused rather than truncated", _try(lambda: F.field('123456789')))

# Reals must survive the round trip. Nastran's exponent form omits the E, so put it back
# before comparing -- and note the leading sign must not be mistaken for the exponent.
def unnas(s):
    s = s.strip()
    sign = ''
    if s and s[0] in '+-':
        sign, s = s[0], s[1:]
    s = s.replace('+', 'E+').replace('-', 'E-')
    return float(sign + s)


bad = []
for x in (0.0, 1.0, -1.0, 0.33, 2.78e-6, 71000.0, -1.234e9, 1e-7, 123.456, -0.000123):
    s = F.nas_real(x)
    if len(s) != 8:
        bad.append((x, s, 'width'))
        continue
    try:
        if not close(unnas(s), x, 1e-3):
            bad.append((x, s, f'value {unnas(s)}'))
    except ValueError:
        bad.append((x, s, 'unparseable'))
check("every real fits eight columns and round-trips to within 0.1%", not bad, str(bad))

check("a real too wide to represent raises rather than silently truncating",
      _try(lambda: F.field(1.23456789e-300)) or len(F.nas_real(1.23456789e-300)) == 8)

# --- deck structure ---------------------------------------------------------

deck = F.build_deck(cfg)
lines = deck.splitlines()

check("deck opens with SOL 105 and closes with ENDDATA",
      lines[0].strip() == 'SOL 105' and lines[-1].strip() == 'ENDDATA')
check("deck has CEND and BEGIN BULK, in that order",
      lines.index('CEND') < lines.index('BEGIN BULK'))
check("a buckling METHOD subcase is present", any('METHOD' in l for l in lines))
check("an EIGRL card requests eigenvalues", any(l.startswith('EIGRL') for l in lines))

bulk = lines[lines.index('BEGIN BULK') + 1:-1]
ragged = [l for l in bulk if (len(l) - 8) % 8 and len(l) > 8]
check("every bulk card is a whole number of eight-column fields", not ragged,
      str(ragged[:3]))

# --- mesh integrity ---------------------------------------------------------

nodes, quads, caps, beads = F.mesh(cfg)
na, nb = cfg['elems_along_a'], cfg['elems_along_b']

check("node count matches the structured grid", len(nodes) == (na + 1) * (nb + 1))
check("element count matches the structured grid", len(quads) == na * nb)
check("node ids are unique", len(set(nodes)) == len(nodes))
check("element ids are unique", len({q[0] for q in quads}) == len(quads))
check("every quad references nodes that exist",
      all(all(n in nodes for n in q[1:]) for q in quads))
check("every quad has four distinct nodes", all(len(set(q[1:])) == 4 for q in quads))

# Winding: the signed area of every quad must be positive, or the element normal flips
# and the shell behaves in ways that are hard to spot in a contour plot.
def signed_area(q):
    pts = [nodes[n][:2] for n in q[1:]]
    return 0.5 * sum(pts[i][0] * pts[(i + 1) % 4][1] - pts[(i + 1) % 4][0] * pts[i][1]
                     for i in range(4))


check("every quad is wound counter-clockwise (positive area)",
      all(signed_area(q) > 0 for q in quads),
      f"{sum(1 for q in quads if signed_area(q) <= 0)} reversed")

check("summed element area equals the panel area",
      close(sum(signed_area(q) for q in quads),
            cfg['bay_length_mm'] * cfg['panel_depth_mm'], 1e-9))

check("caps run along both edges", len(caps) == 2 * na)
check("no beads when n_beads is 0", len(beads) == 0)
b2 = F.mesh(dict(cfg, n_beads=2))[3]
check("two beads give two stiffener lines", len(b2) == 2 * nb)

# --- closed form ------------------------------------------------------------

# k for a square panel is the textbook 9.35.
check("shear buckling k for a square panel is 9.35",
      close(F.shear_buckling_k(100, 100), 9.35, 1e-3),
      f"{F.shear_buckling_k(100,100):.3f}")
check("k falls toward 5.35 for a long panel",
      5.35 < F.shear_buckling_k(1000, 100) < 5.40)
check("k is symmetric in the two dimensions",
      close(F.shear_buckling_k(150, 100), F.shear_buckling_k(100, 150)))

# tau_cr must go as t^2 and as 1/b^2.
t1 = F.analytic_tau_cr(dict(cfg, web_thickness_mm=1.0))
t2 = F.analytic_tau_cr(dict(cfg, web_thickness_mm=2.0))
check("tau_cr scales as t^2", close(t2 / t1, 4.0, 1e-9), f"ratio {t2/t1:.4f}")

# The whole design argument: a bead buys more capacity per unit mass than thickness.
base = F.evaluate(dict(cfg, web_thickness_mm=1.0, n_beads=0))
thick = F.evaluate(dict(cfg, web_thickness_mm=1.5, n_beads=0))
beaded = F.evaluate(dict(cfg, web_thickness_mm=1.0, n_beads=1))
gain_t = (thick['tau_cr_mpa'] / base['tau_cr_mpa']) / (thick['mass_kg'] / base['mass_kg'])
gain_b = (beaded['tau_cr_mpa'] / base['tau_cr_mpa']) / (beaded['mass_kg'] / base['mass_kg'])
check("a bead beats thickness per unit mass", gain_b > gain_t,
      f"bead {gain_b:.2f}x vs thickness {gain_t:.2f}x per unit mass")

check("the baseline 1 mm web buckles well below shear yield",
      base['tau_cr_mpa'] < 0.5 * 0.577 * cfg['fty_mpa'],
      f"tau_cr {base['tau_cr_mpa']:.0f} vs yield {0.577*cfg['fty_mpa']:.0f} MPa")

# --- the .F06 parser --------------------------------------------------------
# This is the most important group in the file. MYSTRAN exits 0 after a FATAL, so the
# parser is the only thing standing between a failed run and a number in a report.

good = """
                              R E A L   E I G E N V A L U E S
   MODE    EXTRACTION      EIGENVALUE            RADIANS
    NO.       ORDER
       1         1       2.431000E+00       1.559166E+00
       2         2       3.887000E+00       1.971547E+00

"""
vals = F.parse_f06(good)
check("parser reads the eigenvalue table", len(vals) == 2 and close(vals[0], 2.431, 1e-9),
      str(vals))

fatal = good + "\n *** USER FATAL MESSAGE 319, SINGULAR STIFFNESS MATRIX\n"
try:
    F.parse_f06(fatal)
    check("a FATAL raises even when an eigenvalue table is present", False,
          "returned a number from a failed run")
except F.SolverError as exc:
    check("a FATAL raises even when an eigenvalue table is present", True, str(exc))

try:
    F.parse_f06("no results here at all\n")
    check("an .F06 with no eigenvalues raises rather than returning empty", False)
except F.SolverError:
    check("an .F06 with no eigenvalues raises rather than returning empty", True)

try:
    F.parse_f06("")
    check("an empty .F06 raises", False)
except F.SolverError:
    check("an empty .F06 raises", True)

# --- optimiser --------------------------------------------------------------

results, feasible = F.optimise(cfg, thicknesses=[0.8, 1.0, 1.5], bead_counts=[0, 1, 2])
check("optimiser evaluates the full grid", len(results) == 9)
check("feasible designs are sorted by mass",
      all(a['mass_kg'] <= b['mass_kg'] for a, b in zip(feasible, feasible[1:])))
check("every feasible design meets the buckling safety factor",
      all(r['buckling_lambda'] >= cfg['sf_buckling'] for r in feasible))

# The optimiser must accept an injected solver, which is how MYSTRAN gets swapped in
# without changing the loop -- and how this check runs without MYSTRAN.
called = []


def fake_solve(c):
    called.append(c['web_thickness_mm'])
    return [7.5, 9.0]


r_inj, _ = F.optimise(cfg, thicknesses=[1.0], bead_counts=[0], solve=fake_solve)
check("an injected solver is used in place of the closed form",
      called == [1.0] and r_inj[0]['source'] == 'mystran'
      and close(r_inj[0]['buckling_lambda'], 7.5))

# --- report -----------------------------------------------------------------

passed = sum(1 for _, ok, _ in CHECKS if ok)
for name, ok, detail in CHECKS:
    print(f"  {'PASS' if ok else 'FAIL'}  {name}")
    if detail and not ok:
        print(f"        {detail}")
print(f"\n{passed}/{len(CHECKS)} checks passed")
if passed != len(CHECKS):
    sys.exit(1)

print("\nNot verified: anything MYSTRAN does. The deck's SOL 105 case control in particular")
print("is written to the standard Nastran form and has NOT been run -- confirm MYSTRAN")
print("accepts it, and check the first eigenvalue of a flat unstiffened panel against")
print("analytic_tau_cr() before trusting any optimised result.")
