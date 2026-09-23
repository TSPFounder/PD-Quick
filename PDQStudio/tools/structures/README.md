# Structural sizing tools

Parametric sizing for airframe structure, in the pattern established by
`DWM_Dev/Models/Fusion/MVP_WindTurbine/WindTurbineBlade.py`: a `CONFIG` dict at the top, an
analysis half that imports and runs without the external tool present, and a verifier that
exercises it with ordinary Python.

Two independent tools. Neither needs a licence to run its analysis half.

| File | What it does | Needs |
|---|---|---|
| `BoomSizing.py` | Tail-sitter boom tube sweep — mass, stress, local buckling, first bending mode against prop passing frequency. Optionally builds the chosen tube in Fusion. | Fusion only to build geometry |
| `verify_boom_sizing.py` | 25 checks over the analysis half | nothing |
| `FrameDeck.py` | Parametric Nastran bulk data for a beaded frame web, SOL 105 through MYSTRAN, `.F06` parsing, optimiser loop | MYSTRAN only to solve |
| `verify_frame_deck.py` | 34 checks over the deck writer, mesh, closed form, parser and optimiser | nothing |

## Running

```
python verify_boom_sizing.py     # 25 checks
python BoomSizing.py             # sweep table and pick

python verify_frame_deck.py      # 34 checks
python FrameDeck.py              # optimiser grid and pick
```

`BoomSizing.py` also runs inside Fusion as a script (Utilities → Add-Ins → Scripts), keeping
Fusion's folder-matches-filename convention. Its `adsk` imports are guarded, which is what lets
the same file import standalone.

## Why these size on stiffness rather than strength

Both tools exist because the obvious analysis is not the governing one.

**Booms.** At representative loads a carbon tube runs 30–85 MPa against ~600 MPa allowable — an
order of magnitude of margin. Size on stress and you arrive at a wall thin enough to resonate
with the props and dent under a boom clamp. What governs is the first bending mode against blade
passing frequency. Since `I ∝ r³t` while mass `∝ rt`, the lever is diameter, not wall: 25 × 0.4 mm
is 35% lighter *and* 35% stiffer than 16 × 1.0 mm.

**Frames.** A 1.0 mm web buckles at about 23% of its shear yield, so the objective is the buckling
eigenvalue and stress is only a constraint. Since `τ_cr ∝ (t/b)²`, subdividing the panel beats
thickening it by roughly 2× per unit mass — which is why real frames are beaded and why beads are
modelled here as line stiffeners that split the panel rather than as a thickness fudge.

## Two bugs the verifiers caught, both silent

Recorded because they are the shape of failure this codebase keeps meeting: output that is
well-formed, plausible, and wrong.

**The `.F06` parser found nothing in valid output.** Nastran letter-spaces its page headings —
`R E A L   E I G E N V A L U E S` — so a substring match on `EIGENVALUE` never fires against real
solver output. Caught only because the test fixture copied genuine `.F06` formatting instead of
inventing something convenient.

**`nas_real(2.78e-6)` emitted `0.000003`.** It fits the eight-column field, it looks like a number,
and it is 8% wrong. That value is the material density, so every reported mass would have been
quietly wrong. Every candidate rendering is now parsed back and rejected unless it round-trips;
the field emits `2.7800-6`.

## What is not verified

**Every Fusion API call, and everything MYSTRAN does.** The checks cover the arithmetic and the
text, not the tools.

Before trusting an optimised frame, run one flat unstiffened panel through MYSTRAN and compare the
first eigenvalue against `analytic_tau_cr()`. If they disagree by more than a few percent the
boundary conditions or element formulation are wrong, and that is far cheaper to discover on a
panel you can hand-check. The SOL 105 case control is written to standard Nastran form and has not
been run — confirm MYSTRAN accepts it.

For the boom script, `build_boom` selects the annulus profile by smallest area. That is correct
reasoning and untested against a real sketch; selecting by index is how it would silently build a
solid rod.

MYSTRAN exits 0 after a FATAL, so `parse_f06` checks for the FATAL before it looks for an answer
and raises rather than returning a number that was never computed. Do not bypass it.

## Notes

`FrameDeck.py` writes Nastran bulk data directly rather than driving FEMAP. For a parametric sweep
the deck *is* the design variable, so generating the text gives full control, a diffable artifact
per iteration, and no COM layer — and it avoids FEMAP's habit of returning 0 without throwing,
which a sweep is exactly the place not to notice. FEMAP remains useful for awkward geometry and for
looking at a result that surprises you.

The optimiser is exhaustive over a small grid and needs no purchased toolbox. With more variables
it should become a pattern search or a DOE plus local refinement — not a gradient method, since
each evaluation is an FE run with no derivative available. `optimise(solve=...)` takes an injected
solver, which is how MYSTRAN is swapped in without touching the loop.
