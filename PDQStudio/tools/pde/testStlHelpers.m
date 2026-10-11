function testStlHelpers
% R2011a-compatible regression checks, independent of PDE Toolbox.
P = [0 0 0; 1 0 0; 0 1 0; 0 0 1];
F = [1 3 2; 1 2 4; 1 4 3; 2 3 4];
V = P(reshape(F', [], 1), :);
r = stlCheckClosed(V);
assert(r.isClosed && r.isOriented && abs(r.volume - 1/6) < 1e-12);
r = stlCheckClosed(V(1:9, :));
assert(~r.isClosed && r.nOpenEdges == 3 && size(r.openEdgeMidpoints, 1) == 3);
flipped = V; flipped([2 3], :) = flipped([3 2], :);
r = stlCheckClosed(flipped);
assert(r.isClosed && ~r.isOriented && r.nMiswoundEdges == 3);
r = stlCheckClosed(V(:, [2 1 3]));
assert(r.isClosed && r.isOriented && r.volume < 0);
r = stlCheckClosed([V; V(1:3, :)]);
assert(~r.isClosed && r.nOverSharedEdges == 3);
r = stlCheckClosed(zeros(3, 3));
assert(~r.isClosed && r.nDegenerate == 1 && r.nOpenEdges == 0);
expectError(@() stlCheckClosed(V, 0), 'stlCheck:badTolerance');
expectError(@() stlCheckClosed(V, NaN), 'stlCheck:badTolerance');
expectError(@() stlCheckClosed([NaN 0 0; 0 1 0; 0 0 1]), 'stlCheck:badInput');
folder = tempname; mkdir(folder);
cleanup = onCleanup(@() rmdir(folder, 's'));
ascii = fullfile(folder, 'tetra-ascii.stl');
fid = fopen(ascii, 'w'); fprintf(fid, 'solid tetra\n');
for k = 1:4
    fprintf(fid, ' facet normal 0 0 0\n  outer loop\n');
    fprintf(fid, '   vertex %.12g %.12g %.12g\n', V(3*k-2:3*k, :)');
    fprintf(fid, '  endloop\n endfacet\n');
end
fprintf(fid, 'endsolid tetra\n'); fclose(fid);
assert(isequal(readStl(ascii), V));
r = stlCheckClosed(ascii); assert(r.isClosed && r.isOriented);
binary = fullfile(folder, 'tetra-binary.stl');
fid = fopen(binary, 'wb', 'ieee-le');
header = zeros(80, 1, 'uint8'); header(1:5) = uint8('solid');
fwrite(fid, header, 'uint8'); fwrite(fid, 4, 'uint32');
for k = 1:4
    fwrite(fid, [0; 0; 0; reshape(V(3*k-2:3*k, :)', [], 1)], 'single');
    fwrite(fid, 0, 'uint16');
end
fclose(fid);
assert(isequal(readStl(binary), V));
r = stlCheckClosed(binary); assert(r.isClosed && r.isOriented);
bad = fullfile(folder, 'bad.stl');
fid = fopen(bad, 'w'); fprintf(fid, 'solid bad\nvertex 1 2\nendsolid bad\n'); fclose(fid);
expectError(@() readStl(bad), 'stlSection:badFile');
expectError(@() readStl(fullfile(folder, 'missing.stl')), 'stlSection:noFile');
fprintf('STL_HELPERS_PASS: 15 checks (%s)\n', version('-release'));
end
function expectError(action, identifier)
try
    action();
catch ex
    assert(strcmp(ex.identifier, identifier));
    return
end
error('stlTest:missingError', 'Expected %s.', identifier);
end
