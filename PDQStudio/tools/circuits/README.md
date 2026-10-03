# Circuit simulation tools

`pyspice_rc.py` — PySpice driving ngspice in-process, with every result checked against
closed form. An RC low-pass filter, three analyses, eleven assertions, none of which is
"the simulation completed".

Same pattern as `../structures`: build the model programmatically, run the external tool,
and verify the answer against something exact rather than reading it off a plot.

## Status

**Run and passing — 11/11 — against PySpice 1.5 and ngspice-42 on Ubuntu 24.04.**
Unlike the Fusion and MYSTRAN tools in `../structures`, whose external calls are
unverified, this one was actually executed. ngspice is open source, headless and
installable without a licence, which is precisely why it could be.

**Not verified on Windows.** See setup below; the shared-library arrangement differs.

## Running it

```sh
python pyspice_rc.py        # expect 11/11
```

Needs `pip install PySpice`, plus ngspice with its **shared library** — PySpice loads
`libngspice` in process rather than shelling out to the `ngspice` binary.

On Debian/Ubuntu:

```sh
apt-get install ngspice libngspice0
# the unversioned symlink ships in the -dev package; without it PySpice cannot dlopen:
ln -s /usr/lib/x86_64-linux-gnu/libngspice.so.0 /usr/lib/x86_64-linux-gnu/libngspice.so
```

On Windows the equivalent is `ngspice.dll` from the shared-library distribution, which
ngspice packages separately from `ngspice.exe`. That path has not been exercised here.

## Read this before copying the pattern: the version pairing matters

PySpice 1.5 predates ngspice 42 and prints **"Unsupported Ngspice version 42"** on load.
That warning is not idle. Three defects follow from it, all worked around in the script,
and **two of them return wrong numbers rather than errors**:

**1. `run()` raises on success.** `NgSpiceCommandError: Command 'run' failed`, while
ngspice reports its data rows and the plot sits there holding correct values. PySpice's
failure detection is wrong for this version. The script therefore ignores the status and
inspects the artifact.

**2. The public accessor silently destroys AC data.** `Vector.to_waveform()` casts
complex to real, so `abs()` of it yields |Re(H)| rather than |H|. That put the −3 dB point
at **103 Hz instead of 159 Hz — 35% out**, and it looks entirely reasonable on a Bode
plot. Caught only by the closed-form check. The script reads the underlying `complex128`
array through a private attribute instead: a deliberate trade, because a wrong number that
looks right is worse than a documented reliance on `_data`.

**3. The shared instance is a singleton, and plots accumulate.** Each run adds `ac1`,
`ac2`, `ac3` …, with earlier results still readable under their old names. Reading a fixed
plot name therefore returns **an earlier circuit's data, silently**. The first draft of the
parameter sweep reported the first point's answer at all three points. `run_analysis()`
captures the plot name before the run and refuses any result whose name did not change.

**Do not build on these workarounds.** Either match PySpice to an ngspice release it
supports, or drive ngspice through `spicelib` or its own batch mode.

## Why every number is checked

An RC filter has exact answers for all three analyses, which is the whole reason it was
chosen as the example:

| Analysis | Closed form |
|---|---|
| AC | \|H(f)\| = 1 / √(1 + (f/f_c)²),  f_c = 1/(2πRC) |
| Transient step | V(t) = 1 − e^(−t/RC) |
| Sweep | f_c ∝ 1/R |

Defects 2 and 3 above were both caught by those checks and by nothing else. SPICE
converges to *an* answer and reports success either way — the same failure shape as MYSTRAN
exiting 0 after a FATAL, and the reason `parse_f06` in `../structures/FrameDeck.py` looks
for the FATAL before it looks for a result.

## If a circuit stage ever joins the pipeline

This is the shape a stage service would wrap: netlist generated from parameters,
`libngspice` in process, results as arrays, and `ProducedUsableOutput` set from the
closed-form check rather than from whether the call returned. See
`../../../MULTI_AGENT_ARCHITECTURE.md` §6 — an agent may propose and interpret, but only a
stage service may declare success, and defect 1 above is exactly why.
