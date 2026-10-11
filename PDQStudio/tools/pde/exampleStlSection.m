% Cut an STL with a plane, mesh its 2-D cross-section, and solve a test PDE.
% MATLAB R2011a with PDE Toolbox. Edit these three lines for your model.
stlFile = fullfile(fileparts(mfilename('fullpath')), 'part.stl');
planePoint = [0 0 10];
planeNormal = [0 0 1];

stlCheckClosed(stlFile);
[dl, loops, frame, report] = stlSectionToPde(stlFile, planePoint, planeNormal);
fprintf('%d outline(s), %d boundary segments.\n', numel(loops), size(dl, 2));
figure; pdegplot(dl); axis equal; title('Cross-section geometry');

% Hmax is the largest element edge in the STL's coordinate units.
width = max([dl(2,:) dl(3,:)]) - min([dl(2,:) dl(3,:)]);
[p, e, t] = initmesh(dl, 'Hmax', width / 30);
figure; pdemesh(p, e, t); axis equal; title('Mesh');

% Demonstration only: -div(grad(u)) = 1, with u = 0 on ALL boundaries.
u = assempde('pdeboundZero', p, e, t, 1, 0, 1);
figure; pdesurf(p, t, u); title('Test solution');

% To draw outlines in pdetool instead:
% pdetool
% for i = 1:numel(loops)
%     pdepoly(loops{i}(:,1)', loops{i}(:,2)', sprintf('P%d', i));
% end
% Set the formula manually, e.g. P1-P2 for an outer outline and its hole.
% Loop indices need not be in containment order; inspect loops first.
