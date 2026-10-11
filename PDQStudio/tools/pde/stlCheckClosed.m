function report = stlCheckClosed(stl, tol)
%STLCHECKCLOSED Check STL edge closure, winding and signed volume.
% report = stlCheckClosed(file) or stlCheckClosed(V, tol).
% V contains three consecutive vertex rows per triangle (from readStl).
% MATLAB R2011a compatible. No PDE Toolbox required for this check.
% Vertices are merged by rounded coordinate bins of width tol; this is
% an approximate weld, not an exact Euclidean distance threshold.
% Default tol: 1e-6 times the largest model dimension.
% Degenerate means repeated welded corners. Self-intersections and
% collinear faces are not detected. Closure alone is not solid validity.
% Volume is meaningful only when closed and consistently oriented.
if ischar(stl)
    V = readStl(stl);
else
    V = stl;
end
if ~isnumeric(V) || ~isreal(V) || ndims(V) ~= 2 || isempty(V) || ...
        size(V, 2) ~= 3 || mod(size(V, 1), 3) ~= 0 || any(~isfinite(V(:)))
    error('stlCheck:badInput', 'Expected a file name or finite 3*nTri-by-3 vertex array.');
end
V = double(V);
extent = max(max(V, [], 1) - min(V, [], 1));
if nargin < 2 || isempty(tol)
    tol = max(1e-6 * extent, eps);
end
if ~isnumeric(tol) || ~isreal(tol) || numel(tol) ~= 1 || ~isfinite(tol) || tol <= 0
    error('stlCheck:badTolerance', 'Tolerance must be a finite positive scalar.');
end
nTri = size(V, 1) / 3;
[unused, unused, id] = unique(round(V / tol), 'rows');
id = id(:);
nV = max(id);
cnt = accumarray(id, 1, [nV 1]);
Vw = [accumarray(id, V(:, 1), [nV 1]), ...
      accumarray(id, V(:, 2), [nV 1]), ...
      accumarray(id, V(:, 3), [nV 1])];
Vw = bsxfun(@rdivide, Vw, cnt);
F = reshape(id, 3, nTri)';
degenerate = F(:, 1) == F(:, 2) | F(:, 2) == F(:, 3) | F(:, 3) == F(:, 1);
F = F(~degenerate, :);
D = [F(:, [1 2]); F(:, [2 3]); F(:, [3 1])];
[edges, unused, ei] = unique(sort(D, 2), 'rows');
ei = ei(:);
nE = size(edges, 1);
if nE == 0
    uses = zeros(0, 1);
    net = zeros(0, 1);
else
    uses = accumarray(ei, 1, [nE 1]);
    dirn = ones(size(D, 1), 1);
    dirn(D(:, 1) > D(:, 2)) = -1;
    net = accumarray(ei, dirn, [nE 1]);
end
open = uses == 1;
overShared = uses > 2;
miswound = (uses == 2) & (net ~= 0);
P1 = Vw(F(:, 1), :); P2 = Vw(F(:, 2), :); P3 = Vw(F(:, 3), :);
vol = sum(dot(P1, cross(P2, P3, 2), 2)) / 6;
report.isClosed = ~any(open) && ~any(overShared) && ~isempty(F);
report.isOriented = ~any(miswound);
report.nTriangles = nTri;
report.nVertices = nV;
report.nDegenerate = nnz(degenerate);
report.nOpenEdges = nnz(open);
report.nOverSharedEdges = nnz(overShared);
report.nMiswoundEdges = nnz(miswound);
report.volume = vol;
report.openEdgeMidpoints = (Vw(edges(open, 1), :) + Vw(edges(open, 2), :)) / 2;
if report.isClosed && report.isOriented
    report.message = sprintf('Closed solid: %d triangles, volume %g.', nTri, vol);
    if vol < 0
        report.message = [report.message, ' Normals point inward.'];
    end
elseif report.isClosed
    report.message = sprintf('Closed, but %d shared edges are wound inconsistently (flipped triangles).', report.nMiswoundEdges);
else
    report.message = sprintf('NOT closed: %d open edges, %d edges shared by 3 or more triangles.', report.nOpenEdges, report.nOverSharedEdges);
end
if report.nDegenerate > 0
    report.message = sprintf('%s %d degenerate triangles ignored.', report.message, report.nDegenerate);
end
if nargout == 0
    disp(report.message);
    clear report
end
end
