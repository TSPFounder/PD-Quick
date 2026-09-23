# verify_boom_sizing.py
# Exercises the analysis half of BoomSizing.py with ordinary Python -- no Fusion.
#
# This works because the adsk imports in BoomSizing.py are guarded, so the analysis half
# imports standalone. That is the whole point of writing it that way: the arithmetic that
# decides the boom can be checked without opening Fusion, and it gets checked every time
# rather than once.
#
# The checks that matter are the ones that would pass a plausible-looking wrong answer:
# a thin-wall approximation silently substituted for the exact annulus, a frequency
# formula with the wrong effective-mass coefficient, a scaling law that is off by a power.
#
#     python verify_boom_sizing.py

import math
import sys

import BoomSizing as B

CHECKS = []


def check(name, condition, detail=""):
    CHECKS.append((name, bool(condition), detail))


def close(a, b, rel=1e-9):
    return abs(a - b) <= rel * max(abs(a), abs(b), 1e-300)


cfg = dict(B.CONFIG)

# --- section properties -----------------------------------------------------

area, inertia, ro = B.tube_section(0.025, 0.0004)
r_mid = ro - 0.0004 / 2.0

# Exact annulus against the thin-wall approximation pi*r^3*t. For r/t ~ 31 these agree
# closely; a large disagreement means one of them is wrong, and the exact one is the
# formula the code must actually be using.
thin = math.pi * r_mid**3 * 0.0004
check("exact annulus I matches thin-wall approximation within 0.5%",
      abs(inertia - thin) / inertia < 0.005,
      f"exact {inertia:.4e} vs thin-wall {thin:.4e}")

check("area matches the thin-wall approximation 2*pi*r*t within 0.5%",
      abs(area - 2 * math.pi * r_mid * 0.0004) / area < 0.005)

# The r^3*t law is ASYMPTOTIC, not exact: the annulus exceeds it at low r/t and
# converges to it as the wall thins. Asserting a tight band round 8.0 would be
# asserting the approximation rather than the formula, so assert the convergence --
# which a wrong exponent or a thin-wall substitution would both fail.
ratios = []
for wall in (0.0005, 0.0002, 0.00005, 0.00001):
    _, i_s, _ = B.tube_section(0.012, wall)
    _, i_b, _ = B.tube_section(0.024, wall)
    ratios.append(i_b / i_s)
check("I ratio for 2x diameter exceeds the thin-wall 8 at every r/t",
      all(r > 8.0 for r in ratios), " ".join(f"{r:.3f}" for r in ratios))
check("I ratio converges monotonically toward 8 as the wall thins",
      all(a > b for a, b in zip(ratios, ratios[1:])) and ratios[-1] < 8.02,
      " -> ".join(f"{r:.4f}" for r in ratios))

# Mass scales as r*t, so at constant mass I scales as r^2 -- the whole sizing argument.
# Solve for the wall that makes the areas EXACTLY equal rather than approximately:
# A = pi*t*(2*ro - t), so t^2 - 2*ro*t + A/pi = 0.
t2_mm = (32.0 - math.sqrt(32.0**2 - 4 * 15.0)) / 2.0     # 32 mm OD matching 16 x 1.00
a1, i1, _ = B.tube_section(0.016, 0.00100)
a2, i2, _ = B.tube_section(0.032, t2_mm / 1000.0)
check("the solved wall gives exactly equal area", abs(a1 - a2) / a1 < 1e-9,
      f"{a1:.6e} vs {a2:.6e}")
check("at exactly constant area, doubling diameter more than quadruples I",
      4.0 < i2 / i1 < 4.5, f"I ratio {i2/i1:.3f} -- 4x is the thin-wall lower bound")

try:
    B.tube_section(0.010, 0.006)
    check("wall thicker than radius is rejected", False, "no exception raised")
except ValueError:
    check("wall thicker than radius is rejected", True)

# --- the frequency formula --------------------------------------------------

# THE LOAD-BEARING CHECK. With zero tip mass, the tip-mass formula must collapse to the
# analytical cantilever result f1 = (3.516/2pi)*sqrt(EI/(rho*A*L^4)). That pins the 0.2427
# effective-mass coefficient: get it wrong and this fails, and every frequency in the
# sweep is wrong with it.
c0 = dict(cfg, motor_mass_kg=0.0)
r0 = B.boom_response(20.0, 0.6, c0)
_, i0, _ = B.tube_section(0.020, 0.0006)
a0, _, _ = B.tube_section(0.020, 0.0006)
L = c0['boom_length_m']
analytic = (3.5160 / (2 * math.pi)) * math.sqrt(
    c0['E_pa'] * i0 / (c0['density_kgm3'] * a0 * L**4))
check("zero tip mass reduces to the analytical cantilever 3.516 coefficient",
      abs(r0['f1_hz'] - analytic) / analytic < 0.002,
      f"code {r0['f1_hz']:.2f} Hz vs analytic {analytic:.2f} Hz")

# Frequency goes as sqrt(E).
r_e1 = B.boom_response(20.0, 0.6, cfg)
r_e4 = B.boom_response(20.0, 0.6, dict(cfg, E_pa=4 * cfg['E_pa']))
check("f1 scales as sqrt(E) (4x E -> 2x f)",
      close(r_e4['f1_hz'] / r_e1['f1_hz'], 2.0, 1e-6),
      f"ratio {r_e4['f1_hz']/r_e1['f1_hz']:.4f}")

# Heavier tip mass must lower it, monotonically.
freqs = [B.boom_response(20.0, 0.6, dict(cfg, motor_mass_kg=m))['f1_hz']
         for m in (0.02, 0.06, 0.12, 0.25)]
check("f1 falls monotonically with tip mass", all(x > y for x, y in zip(freqs, freqs[1:])),
      " -> ".join(f"{f:.0f}" for f in freqs))

# Longer boom, lower frequency and higher stress. Both must move.
short = B.boom_response(20.0, 0.6, dict(cfg, boom_length_m=0.20))
long_ = B.boom_response(20.0, 0.6, dict(cfg, boom_length_m=0.40))
check("longer boom lowers f1 and raises stress",
      long_['f1_hz'] < short['f1_hz'] and long_['sigma_mpa'] > short['sigma_mpa'])

# --- excitation -------------------------------------------------------------

check("passing frequency is RPM/60*blades",
      close(B.passing_hz(6000, 2), 200.0) and close(B.passing_hz(3000, 3), 150.0))

# resonant_rpm must invert passing_hz exactly, or the resonance column is fiction.
for f in (40.0, 63.5, 200.0):
    check(f"resonant_rpm inverts passing_hz at {f} Hz",
          close(B.passing_hz(B.resonant_rpm(f, 2), 2), f, 1e-9))

# --- loads ------------------------------------------------------------------

check("hover thrust is MTOW*g/n",
      close(B.hover_thrust_n(cfg), 5.0 * 9.81 / 4))
check("peak thrust applies the control-authority ratio",
      close(B.peak_thrust_n(cfg), B.hover_thrust_n(cfg) * cfg['thrust_ratio']))

# Stress must be linear in applied moment.
s1 = B.boom_response(20.0, 0.6, cfg)['sigma_mpa']
s2 = B.boom_response(20.0, 0.6, dict(cfg, mtow_kg=10.0))['sigma_mpa']
check("stress is linear in MTOW", close(s2 / s1, 2.0, 1e-6), f"ratio {s2/s1:.4f}")

# --- constraints ------------------------------------------------------------

# A boom whose f1 lands on the hover passing frequency must be rejected. Build one
# deliberately by moving hover RPM onto it, rather than hunting for a candidate.
probe = B.boom_response(20.0, 0.6, cfg)
onres = dict(cfg, rpm_hover=B.resonant_rpm(probe['f1_hz'], cfg['blades']))
ok, fails = B.evaluate(B.boom_response(20.0, 0.6, onres), onres)
check("a boom sitting on the hover passing frequency is rejected",
      not ok and any("hover passing" in f for f in fails), "; ".join(fails))

# And accepted once hover moves well away from it.
offres = dict(cfg, rpm_hover=B.resonant_rpm(probe['f1_hz'] * 2.2, cfg['blades']))
ok2, fails2 = B.evaluate(B.boom_response(20.0, 0.6, offres), offres)
check("the same boom passes when hover is moved clear", ok2, "; ".join(fails2))

# An absurdly thin wall must be caught by buckling or slenderness, never pass.
ok3, fails3 = B.evaluate(B.boom_response(40.0, 0.15, cfg), cfg)
check("a 40x0.15 mm tube is rejected", not ok3, "; ".join(fails3))

# --- sweep ------------------------------------------------------------------

results, feasible = B.sweep(cfg)
check("sweep returns one result per candidate", len(results) == len(cfg['candidates']))
check("feasible list is sorted by mass",
      all(a['mass_g'] <= b['mass_g'] for a, b in zip(feasible, feasible[1:])))
check("every feasible candidate satisfies every constraint",
      all(B.evaluate(r, cfg)[0] for r in feasible))
check("sweep found at least one feasible candidate", len(feasible) > 0,
      "if this fails the constraints are unsatisfiable, not the booms")

# --- report -----------------------------------------------------------------

passed = sum(1 for _, ok, _ in CHECKS if ok)
for name, ok, detail in CHECKS:
    print(f"  {'PASS' if ok else 'FAIL'}  {name}")
    if detail and not ok:
        print(f"        {detail}")
print(f"\n{passed}/{len(CHECKS)} checks passed")

if passed != len(CHECKS):
    sys.exit(1)

print("\nNot verified: any Fusion API call. Those need Fusion. Expect to iterate on the")
print("profile selection in build_boom -- picking the annulus by smallest area is correct")
print("but untested against a real sketch.")
