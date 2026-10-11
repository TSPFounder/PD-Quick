function testExampleStlSection
% Run the shipped example including plots and the scalar Poisson solve.
visibility = get(0,'DefaultFigureVisible');
cleanup = onCleanup(@() set(0,'DefaultFigureVisible',visibility));
set(0,'DefaultFigureVisible','off');
exampleStlSection;
assert(report.isClosed && report.isOriented);
assert(numel(loops) == 1 && ~isempty(t));
assert(numel(u) == size(p,2) && all(isfinite(u)) && max(u) > 0);
boundary = unique(e(1:2,:));
assert(max(abs(u(boundary))) < 1e-9);
[q,g,h,r] = pdeboundZero(p,e);
assert(isequal(size(h),[1 2*size(e,2)]) && all(h == 1));
assert(all(q == 0) && all(g == 0) && all(r == 0));
fprintf('STL_EXAMPLE_PASS: plots, mesh, finite positive solution and zero boundary (%s)\n',version('-release'));
close all;
end
