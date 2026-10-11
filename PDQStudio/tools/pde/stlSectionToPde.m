function [dl, loops, frame, report] = stlSectionToPde(stlFile, planePoint, planeNormal, tol)
%STLSECTIONTOPDE Cut an STL surface into 2-D PDE Toolbox geometry.
% [dl,loops,frame,report] = stlSectionToPde(file, point, normal, tol)
% dl is the decomposed geometry for PDEGPLOT and INITMESH.
% loops are N-by-2 outlines: material counterclockwise, holes clockwise.
% frame.origin + x*frame.u + y*frame.v maps section coordinates to 3-D.
% report is the whole-surface STLCHECKCLOSED report.
% Compatible with MATLAB R2011a. Needs readStl and stlCheckClosed.
% tol defaults to 1e-6 times the largest model dimension. Endpoint welding
% uses rounded coordinate bins, an approximate distance tolerance.
% On-plane vertices count as above the plane; coplanar/tangent cuts may
% need a slightly offset plane. This creates a 2-D section, not a 3-D mesh.
%
% [dl,loops] = stlSectionToPde('part.stl',[0 0 10],[0 0 1]);
% pdegplot(dl); axis equal
% [p,e,t] = initmesh(dl,'Hmax',2); pdemesh(p,e,t); axis equal
if nargin < 3
    error('stlSection:args', 'Usage: stlSectionToPde(stlFile, planePoint, planeNormal, tol)');
end
if ~isnumeric(planePoint) || ~isreal(planePoint) || numel(planePoint) ~= 3 || any(~isfinite(planePoint(:)))
    error('stlSection:badPlane', 'Plane point must contain three finite real coordinates.');
end
if ~isnumeric(planeNormal) || ~isreal(planeNormal) || numel(planeNormal) ~= 3 || ...
        any(~isfinite(planeNormal(:))) || max(abs(planeNormal(:))) == 0
    error('stlSection:badPlane', 'Plane normal must contain three finite real coordinates and be nonzero.');
end
V = readStl(stlFile);
planePoint = double(planePoint(:)');
planeNormal = double(planeNormal(:)');
planeNormal = planeNormal / max(abs(planeNormal));
planeNormal = planeNormal / norm(planeNormal);
extent = max(max(V, [], 1) - min(V, [], 1));
if nargin < 4 || isempty(tol)
    tol = max(1e-6 * extent, eps);
end
report = stlCheckClosed(V, tol); % Also validates the tolerance.
if ~report.isClosed
    warning('stlSection:notClosed', '%s\nThe section may be incomplete or fail. See report.openEdgeMidpoints.', report.message);
elseif ~report.isOriented
    warning('stlSection:notOriented', '%s', report.message);
end
d = bsxfun(@minus, V, planePoint) * planeNormal';
d(abs(d) < tol/10) = tol/10;
V1 = V(1:3:end,:); V2 = V(2:3:end,:); V3 = V(3:3:end,:);
d1 = d(1:3:end); d2 = d(2:3:end); d3 = d(3:3:end);
[P12,c12] = edgeCut(V1,V2,d1,d2);
[P23,c23] = edgeCut(V2,V3,d2,d3);
[P31,c31] = edgeCut(V3,V1,d3,d1);
hit = find((c12 + c23 + c31) == 2);
if isempty(hit)
    error('stlSection:noCut', 'The plane does not cut the model.');
end
nS = numel(hit); A = zeros(nS,3); B = zeros(nS,3);
for k = 1:nS
    i = hit(k);
    if c12(i) && c23(i)
        A(k,:) = P12(i,:); B(k,:) = P23(i,:);
    elseif c23(i) && c31(i)
        A(k,:) = P23(i,:); B(k,:) = P31(i,:);
    else
        A(k,:) = P31(i,:); B(k,:) = P12(i,:);
    end
end
a = [1 0 0];
if abs(planeNormal(1)) > 0.9, a = [0 1 0]; end
u = cross(planeNormal,a); u = u / norm(u);
v = cross(planeNormal,u);
frame = struct('origin',planePoint,'u',u,'v',v);
rel = bsxfun(@minus,[A;B],planePoint);
pts = [rel*u',rel*v'];
[unused,unused,id] = unique(round(pts/tol),'rows');
id = id(:); nN = max(id);
cnt = accumarray(id,1,[nN 1]);
X = accumarray(id,pts(:,1),[nN 1]) ./ cnt;
Y = accumarray(id,pts(:,2),[nN 1]) ./ cnt;
E = [id(1:nS),id(nS+1:end)];
E = E(E(:,1) ~= E(:,2),:);
E = unique(sort(E,2),'rows');
if isempty(E)
    error('stlSection:noLoops', 'No nonzero section edges remain at this tolerance.');
end
deg = accumarray(E(:),1,[nN 1]);
if any(deg ~= 0 & deg ~= 2)
    error('stlSection:openSection', ...
        'The section has %d bad points. STL check: %s Try a different tolerance or offset plane.', ...
        nnz(deg ~= 0 & deg ~= 2),report.message);
end
adj = zeros(nN,2); filled = zeros(nN,1);
for k = 1:size(E,1)
    for s = 1:2
        n1 = E(k,s); n2 = E(k,3-s);
        filled(n1) = filled(n1)+1;
        adj(n1,filled(n1)) = n2;
    end
end
visited = deg == 0; loops = {};
for s = 1:nN
    if visited(s), continue, end
    list = zeros(1,0); prev = 0; cur = s;
    while ~visited(cur)
        visited(cur) = true; list(end+1) = cur;
        nxt = adj(cur,1);
        if nxt == prev, nxt = adj(cur,2); end
        prev = cur; cur = nxt;
    end
    xy = simplifyLoop([X(list(:)),Y(list(:))],1e-6);
    if size(xy,1) >= 3 && abs(signedArea(xy)) > tol^2
        loops{end+1} = xy;
    end
end
nL = numel(loops);
if nL == 0
    error('stlSection:noLoops', 'No nonzero closed outline was found in the section.');
end
area = zeros(nL,1);
for i = 1:nL, area(i) = signedArea(loops{i}); end
depth = zeros(nL,1); parent = zeros(nL,1);
for i = 1:nL
    pt = loops{i}(1,:); best = inf;
    for j = 1:nL
        if j == i, continue, end
        [inside,on] = inpolygon(pt(1),pt(2),loops{j}(:,1),loops{j}(:,2));
        if on
            error('stlSection:touchingLoops', 'Section outlines touch; use a different plane or tolerance.');
        end
        if inside
            depth(i) = depth(i)+1;
            if abs(area(j)) < best
                best = abs(area(j)); parent(i) = j;
            end
        end
    end
end
[unused,order] = sort(depth);
region = zeros(nL,1); nextRegion = 0; dl = zeros(7,0);
for i = order(:)'
    xy = loops{i}; isOutline = mod(depth(i),2) == 0;
    if isOutline
        nextRegion = nextRegion+1; region(i) = nextRegion;
    else
        region(i) = region(parent(i));
    end
    if (area(i) > 0) ~= isOutline, xy = flipud(xy); end
    loops{i} = xy;
    x1 = xy(:,1)'; y1 = xy(:,2)';
    x2 = x1([2:end 1]); y2 = y1([2:end 1]); m = numel(x1);
    dl = [dl,[2*ones(1,m);x1;x2;y1;y2;region(i)*ones(1,m);zeros(1,m)]];
end
end

function [P,c] = edgeCut(Va,Vb,da,db)
c = (da < 0 & db > 0) | (da > 0 & db < 0);
t = zeros(size(da)); t(c) = da(c) ./ (da(c)-db(c));
P = Va + bsxfun(@times,t,Vb-Va);
end

function xy = simplifyLoop(xy,sinTol)
p = xy([end,1:end-1],:); n = xy([2:end,1],:);
a = xy-p; b = n-xy;
cr = abs(a(:,1).*b(:,2)-a(:,2).*b(:,1));
dt = a(:,1).*b(:,1)+a(:,2).*b(:,2);
len = sqrt(sum(a.^2,2)).*sqrt(sum(b.^2,2));
xy = xy(~((cr <= sinTol*len) & (dt > 0)),:);
end

function A = signedArea(xy)
x = xy(:,1); y = xy(:,2);
A = 0.5*sum(x.*y([2:end,1])-x([2:end,1]).*y);
end
