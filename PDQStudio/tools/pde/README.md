MATLAB STL/PDE cross-section workflow
==============================================

These helpers ship with PD Quick and RocketSim under `tools/pde` next to
the executable. Opening a MATLAB model from the app adds that directory
to the selected MATLAB session's path when it exists. They also work
directly from MATLAB R2011a:

    addpath('C:\PDQuick\PDQStudio\tools\pde');
    V = readStl('model.stl');
    report = stlCheckClosed(V);
    disp(report.message);

For RocketSim, replace `C:\PDQuick` with `C:\RocketSim`.
`stlCheckClosed('model.stl')` reads and checks the file in one call.
Coordinates, tolerance and volume use the STL's own units; STL does not
encode a unit convention. Volume is signed; negative means inward winding.

The supplied CC algorithms were retained with guards for invalid tolerance,
nonfinite coordinates, a completely collapsed surface, malformed ASCII
vertices, truncated binary reads, host endianness and automatic file cleanup.
ASCII vertices are parsed individually, avoiding concatenated-token ambiguity.
Vertex welding uses rounded coordinate bins, so it approximates tolerance;
the checker detects edge closure and winding, not self-intersections or all
zero-area faces. These checks do not establish PDE solid validity.

Run `testStlHelpers` after adding this directory to MATLAB's path for closed,
open, miswound, inward, over-shared, collapsed and invalid-input checks and
ASCII/binary reading checks (including a binary header starting with `solid`).

`stlSectionToPde.m` cuts a surface with a plane and returns 2-D PDE geometry:

    [dl, loops, frame, report] = stlSectionToPde('model.stl', [0 0 10], [0 0 1]);
    pdegplot(dl); axis equal
    [p, e, t] = initmesh(dl, 'Hmax', 2);
    pdemesh(p, e, t); axis equal

The plane point, tolerance and Hmax use the STL coordinate units. The normal
need not be unit length. `frame` maps the 2-D outlines back to the cutting
plane in 3-D. Nested loops alternate material and holes, and disjoint outlines
receive separate region labels. This is a 2-D section, not a volume mesh.
An open or inconsistently oriented STL emits a warning; an open section fails.
On-plane vertices count as above the plane, as in CC's supplied algorithm;
tangent or coplanar cuts may require an offset plane. Invalid plane inputs,
zero-length sections and touching outline sample points now fail clearly.

Run `testStlSectionToPde` for actual PDE Toolbox mesh area checks on solid,
holed, disconnected and oblique sections and invalid-input checks.

All four supplied files are integrated. The MATLAB App workspace has an
`Open STL/PDE example` button. Choose R2011a, open the example, edit its three
input lines and run it in MATLAB. The shipped `part.stl` is a watertight
20-unit demonstration cube, so the example also runs without a user STL.

`exampleStlSection.m` shows the geometry, mesh and a scalar Poisson test solve.
`pdeboundZero.m` supplies the missing zero-Dirichlet boundary function required
by the example, including zero conditions on hole boundaries. The solve is
a demonstration; coefficients and boundary conditions must be changed for
an engineering analysis. Run `testExampleStlSection` for plots and solve checks.

None of the four supplied files reads STEP files. Export STEP geometry to
STL in CAD first, then use this workflow for a 2-D cross-section.
