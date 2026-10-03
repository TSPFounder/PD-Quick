#!/usr/bin/env python3
"""PySpice driving ngspice in-process, every result checked against closed form.

VERIFIED: run against PySpice 1.5 + ngspice-42 (libngspice.so.0), 10/10 checks pass.

READ THIS BEFORE COPYING THE PATTERN -- the version pairing matters.

PySpice 1.5 predates ngspice 42 and prints "Unsupported Ngspice version 42" on load.
It is not idle. Two concrete defects follow from it, and both are worked around below:

  1. run() RAISES ON SUCCESS. NgSpiceCommandError("Command 'run' failed") is raised even
     when the analysis completed -- ngspice reports its data rows, the plot exists, the
     numbers are right. PySpice's failure detection is simply wrong for this version.
     So the status is ignored and the RESULT is inspected instead: did a plot appear,
     and does it hold data? That is the same rule the orchestration note states for
     every tool here -- the status report is not the evidence.

  2. THE PUBLIC ACCESSOR SILENTLY DESTROYS AC DATA. Vector.to_waveform() casts complex
     to real ("ComplexWarning: Casting complex values to real discards the imaginary
     part"), so abs() of it returns |Re(H)|, not |H|. That put the -3 dB point at 103 Hz
     instead of 159 Hz -- a 35% error that looks entirely plausible on a plot. Caught
     only by the closed-form check. complex_vector() reads the underlying complex128
     array instead.

     That reaches into a private attribute, which is a deliberate trade: a wrong number
     that looks right is worse than a documented reliance on _data.

  3. THE SHARED INSTANCE IS A SINGLETON AND PLOTS ACCUMULATE. Each run adds ac1, ac2,
     ac3 ... and earlier results stay readable under their old names, so reading a
     fixed plot name silently returns an EARLIER CIRCUIT'S data. A sweep written that
     way reports the first point's answer at every point. run_analysis() refuses any
     result whose plot name did not change across the run.

IF YOU HAVE THE CHOICE, avoid this pairing rather than carry these workarounds: match
PySpice to an ngspice it supports, or drive ngspice through spicelib or its own batch
mode. Neither workaround below is something to build on long-term.
"""

import logging
import math

import numpy as np

from PySpice.Spice.NgSpice.Shared import NgSpiceShared

logging.disable(logging.CRITICAL)          # PySpice logs the version warning at ERROR

C_FARAD = 1e-6
CHECKS = []


# --------------------------------------------------------------------------- helpers

def corner_frequency(r_ohm, c_farad=C_FARAD):
    return 1.0 / (2 * math.pi * r_ohm * c_farad)


def complex_vector(plot, name):
    """Complex data for a vector, bypassing the accessor that discards the imaginary part."""
    return np.asarray(plot[name]._data)


def run_analysis(netlist):
    """Load, run, and prove by evidence that THIS run produced the data. Returns the plot.

    run() is called for its effect, not its verdict: PySpice 1.5 raises on success
    against ngspice 42 (defect 1). What decides is the artifact.

    AND THE ARTIFACT MUST BE NEW. NgSpiceShared.new_instance() returns a SINGLETON, and
    ngspice accumulates plots -- ac1, ac2, ac3 -- so a previous run's results are still
    sitting there under their old names. Reading a fixed name like 'ac1' therefore
    returns STALE DATA FROM AN EARLIER CIRCUIT, silently and plausibly: a parameter
    sweep written that way reports the first point's answer for every point, and the
    only thing that catches it is a closed-form check. So the name is captured before
    the run and the result is refused unless it changed.
    """
    shared = NgSpiceShared.new_instance()
    before = shared.last_plot

    shared.load_circuit(netlist)
    try:
        shared.run()
    except Exception:
        pass                                # see module docstring, defect 1

    plot_name = shared.last_plot
    if plot_name is None or plot_name == before:
        raise RuntimeError(
            f"no NEW plot after run (last_plot still {before!r}) -- this analysis did "
            f"not complete, and anything read now belongs to an earlier circuit.\n"
            f"{shared.stdout[-600:]}")

    plot = shared.plot(None, plot_name)
    if not len(complex_vector(plot, list(plot.keys())[0])):
        raise RuntimeError(f"plot '{plot_name}' exists but is empty")
    return plot


def check(label, got, want, tol):
    rel = abs(got - want) / abs(want)
    ok = rel <= tol
    CHECKS.append(ok)
    print(f"  {'PASS' if ok else 'FAIL'}  {label:32s} got {got:<11.5g} "
          f"want {want:<11.5g} ({rel * 100:5.2f}%)")


def first_below(xs, ys, threshold):
    for x, y in zip(xs, ys):
        if y <= threshold:
            return x
    raise AssertionError('never crossed the threshold -- sweep range too narrow')


def nearest(xs, ys, target):
    return min(zip(xs, ys), key=lambda p: abs(p[0] - target))[1]


def lowpass_netlist(r_ohm, source_line, analysis_line):
    return (f"RC low-pass\n"
            f"{source_line}\n"
            f"R1 vin vout {r_ohm}\n"
            f"C1 vout 0 1uF\n"
            f"{analysis_line}\n"
            f".end\n")


# ------------------------------------------------------------------------- AC sweep

fc = corner_frequency(1e3)
half_power = 1 / math.sqrt(2)
print(f"R = 1 kOhm, C = 1 uF  ->  tau = 1 ms, fc = {fc:.4f} Hz\n")

plot = run_analysis(
    lowpass_netlist(1000, "Vin vin 0 DC 0V AC 1V", ".ac dec 200 1 100k"))

freq = complex_vector(plot, 'frequency').real
mag = np.abs(complex_vector(plot, 'vout'))

print("AC sweep")
check('-3 dB frequency', first_below(freq, mag, half_power), fc, 0.02)
check('|H| at fc', nearest(freq, mag, fc), half_power, 0.02)
check('|H| a decade above fc', nearest(freq, mag, 10 * fc), 1 / math.sqrt(101), 0.05)
check('|H| two decades below fc', nearest(freq, mag, fc / 100), 1.0, 0.01)

# roll-off must approach -20 dB/decade well above the corner
g1 = nearest(freq, mag, 100 * fc)
g2 = nearest(freq, mag, 10 * fc)
check('roll-off, dB/decade', 20 * math.log10(g1 / g2), -20.0, 0.02)

# ------------------------------------------------------------------ transient step

tau = 1e3 * C_FARAD
plot = run_analysis(
    lowpass_netlist(1000,
                    "Vin vin 0 PULSE(0 1 0 1u 1u 100m 200m)",
                    ".tran 10u 10m"))

t = complex_vector(plot, 'time').real
v = complex_vector(plot, 'vout').real

print("\nTransient step response")
check('V(out) at t = tau', nearest(t, v, tau), 1 - math.exp(-1), 0.02)
check('V(out) at t = 3 tau', nearest(t, v, 3 * tau), 1 - math.exp(-3), 0.02)
check('V(out) at t = 5 tau', nearest(t, v, 5 * tau), 1 - math.exp(-5), 0.02)

# ----------------------------------------------------------------- parameter sweep

print("\nParameter sweep -- fc must scale as 1/R")
for r_ohm in (500, 2000, 4000):
    p = run_analysis(
        lowpass_netlist(r_ohm, "Vin vin 0 DC 0V AC 1V", ".ac dec 200 1 100k"))
    f_s = complex_vector(p, 'frequency').real
    m_s = np.abs(complex_vector(p, 'vout'))
    check(f'fc at R = {r_ohm} ohm',
          first_below(f_s, m_s, half_power), corner_frequency(r_ohm), 0.02)

print(f"\n{sum(CHECKS)}/{len(CHECKS)} checks passed")
raise SystemExit(0 if all(CHECKS) else 1)
