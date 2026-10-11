function testStlSectionToPde
% Check actual PDE Toolbox meshing of solid, holed and disjoint sections.
folder = tempname; mkdir(folder);
cleanup = onCleanup(@() rmdir(folder,'s'));
file = fullfile(folder,'section.stl');
outer = boxTriangles([-2 -2 -1],[2 2 1]);
writeStl(file,outer);
[dl,loops,frame,r] = stlSectionToPde(file,[0 0 0],[0 0 2]);
assert(r.isClosed && r.isOriented && numel(loops) == 1);
assert(isequal(size(dl),[7 4]) && abs(loopArea(loops{1})-16) < 1e-10);
assert(norm(cross(frame.u,frame.v)-[0 0 1]) < 1e-12);
assert(abs(dot(frame.u,frame.v)) < 1e-12);
[p,e,t] = initmesh(dl,'Hmax',0.6);
assert(~isempty(e) && abs(meshArea(p,t)-16) < 1e-8);
% A closed inner shell represents a cavity. Its winding is inward.
inner = boxTriangles([-1 -1 -0.5],[1 1 0.5]);
inner = reshape(inner',3,3,[]); inner = inner(:,[1 3 2],:);
inner = reshape(inner,3,[])';
writeStl(file,[outer;inner]);
[dl,loops] = stlSectionToPde(file,[0 0 0],[0 0 1]);
areas = cellfun(@loopArea,loops);
assert(numel(loops) == 2 && any(areas < 0) && abs(sum(areas)-12) < 1e-10);
[p,e,t] = initmesh(dl,'Hmax',0.5);
assert(abs(meshArea(p,t)-12) < 1e-8);
centres = (p(:,t(1,:))+p(:,t(2,:))+p(:,t(3,:)))/3;
assert(~any(abs(centres(1,:)) < 1 & abs(centres(2,:)) < 1));
% Separate solids must have separate region labels.
writeStl(file,[boxTriangles([0 0 -1],[1 1 1]);boxTriangles([3 0 -1],[4 1 1])]);
[dl,loops] = stlSectionToPde(file,[0 0 0],[0 0 1]);
assert(numel(loops) == 2 && numel(unique(dl(6,:))) == 2);
[p,e,t] = initmesh(dl,'Hmax',0.3);
assert(abs(meshArea(p,t)-2) < 1e-8);
% Oblique frame must reconstruct points on the requested plane.
writeStl(file,outer);
[dl,loops,frame] = stlSectionToPde(file,[0 0 0],[1 1 1]);
xy = loops{1}; xyz = bsxfun(@plus,xy(:,1)*frame.u+xy(:,2)*frame.v,frame.origin);
assert(max(abs(xyz*[1;1;1])) < 1e-10);
[p,e,t] = initmesh(dl,'Hmax',0.5); assert(~isempty(t));
expectError(@() stlSectionToPde(file,[0 0 5],[0 0 1]),'stlSection:noCut');
expectError(@() stlSectionToPde(file,[0 0 0],[0 0 0]),'stlSection:badPlane');
expectError(@() stlSectionToPde(file,[NaN 0 0],[0 0 1]),'stlSection:badPlane');
expectError(@() stlSectionToPde(file,[0 0 0],[0 0 1],0),'stlCheck:badTolerance');
fprintf('STL_SECTION_PASS: solid, cavity, disjoint and oblique PDE meshes (%s)\n',version('-release'));
end
function V = boxTriangles(lo,hi)
P = [lo;hi(1) lo(2) lo(3);hi(1) hi(2) lo(3);lo(1) hi(2) lo(3); ...
     lo(1) lo(2) hi(3);hi(1) lo(2) hi(3);hi;lo(1) hi(2) hi(3)];
F = [1 3 2;1 4 3;5 6 7;5 7 8;1 2 6;1 6 5;2 3 7;2 7 6;3 4 8;3 8 7;4 1 5;4 5 8];
V = P(reshape(F',[],1),:);
end
function writeStl(file,V)
fid = fopen(file,'w'); cleanup = onCleanup(@() fclose(fid));
fprintf(fid,'solid test\n');
for k = 1:3:size(V,1)
    fprintf(fid,'facet normal 0 0 0\nouter loop\n');
    fprintf(fid,'vertex %.17g %.17g %.17g\n',V(k:k+2,:)');
    fprintf(fid,'endloop\nendfacet\n');
end
fprintf(fid,'endsolid test\n');
end
function A = loopArea(xy)
x = xy(:,1); y = xy(:,2); A = sum(x.*y([2:end 1])-x([2:end 1]).*y)/2;
end
function A = meshArea(p,t)
a = p(:,t(2,:))-p(:,t(1,:)); b = p(:,t(3,:))-p(:,t(1,:));
A = sum(abs(a(1,:).*b(2,:)-a(2,:).*b(1,:)))/2;
end
function expectError(action,identifier)
try
    action();
catch ex
    assert(strcmp(ex.identifier,identifier)); return
end
error('stlTest:missingError','Expected %s.',identifier);
end
