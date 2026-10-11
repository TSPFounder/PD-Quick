function V = readStl(file)
%READSTL Read binary or ASCII STL, returning three rows per triangle.
% Compatible with MATLAB R2011a. Binary STL is always little-endian.
info = dir(file);
if isempty(info) || info(1).isdir
    error('stlSection:noFile', 'Cannot find %s.', file);
end
fid = fopen(file, 'rb', 'ieee-le');
if fid < 0
    error('stlSection:noFile', 'Cannot open %s.', file);
end
cleanup = onCleanup(@() fclose(fid));
fread(fid, 80, 'uint8');
nTri = fread(fid, 1, 'uint32');
isBinary = ~isempty(nTri) && (info(1).bytes == 84 + 50 * nTri);
if isBinary
    raw = fread(fid, [50, nTri], 'uint8=>uint8');
    if numel(raw) ~= 50 * nTri
        error('stlSection:badFile', '%s contains truncated binary triangles.', file);
    end
    f = typecast(reshape(raw(1:48, :), [], 1), 'single');
    [unused, unused, endian] = computer;
    if endian == 'B'
        f = swapbytes(f);
    end
    f = reshape(f, 12, nTri);
    V = double(reshape(f(4:12, :), 3, [])');
else
    frewind(fid);
    txt = fread(fid, inf, '*char')';
    rows = regexp(txt, '(?im)^\s*vertex\s+([^\r\n]+)', 'tokens');
    if isempty(rows)
        error('stlSection:badFile', '%s is not a readable STL file.', file);
    end
    V = zeros(numel(rows), 3);
    for k = 1:numel(rows)
        nums = sscanf(rows{k}{1}, '%f');
        if numel(nums) ~= 3
            error('stlSection:badFile', '%s contains an invalid vertex.', file);
        end
        V(k, :) = nums';
    end
end
if isempty(V) || mod(size(V, 1), 3) ~= 0 || any(~isfinite(V(:)))
    error('stlSection:badFile', '%s does not contain finite whole triangles.', file);
end
end
