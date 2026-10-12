function catalog = pdq_catalog_read(path)
%PDQ_CATALOG_READ  Read a PD Quick requirements catalog (*.pdqreq).
%   CATALOG = PDQ_CATALOG_READ(PATH) returns a struct with fields
%   format, projectId, projectName, missionId, missionName, and the column
%   cell arrays ids, kinds and titles.
%
%   File format (UTF-8, tab-separated, written by PD Quick):
%       #pdq-requirements<TAB>1
%       #project<TAB><ProjectId><TAB><project name>
%       #mission<TAB><MissionID><TAB><mission name>
%       RequirementID<TAB>Kind<TAB>Title
%       <id><TAB>MissionRequirement|SystemRequirement<TAB><title>
%   Fields escape backslash, tab, CR and LF as \\ \t \r \n.
%   Lines starting with '#' are metadata, so comments may be added freely.

catalog = struct('format', '', 'projectId', '', 'projectName', '', ...
    'missionId', '', 'missionName', '', 'ids', {cell(0, 1)}, ...
    'kinds', {cell(0, 1)}, 'titles', {cell(0, 1)});
fid = fopen(path, 'r', 'n', 'UTF-8');
if fid < 0
    error('pdq:catalog:open', 'Cannot open PD Quick catalog "%s".', path);
end
closer = onCleanup(@() fclose(fid));
sawHeader = false;
lineNumber = 0;
while true
    line = fgetl(fid);
    if ~ischar(line)
        break;
    end
    lineNumber = lineNumber + 1;
    if lineNumber == 1 && ~isempty(line) && double(line(1)) == 65279
        line = line(2:end); % byte-order mark
    end
    if isempty(line) || isempty(strtrim(line))
        continue;
    end
    if line(end) == char(13)
        line = line(1:end - 1);
    end
    fields = regexp(line, '\t', 'split');
    for k = 1:numel(fields)
        fields{k} = unescape(fields{k});
    end
    if line(1) == '#'
        catalog = readMetadata(catalog, fields);
        continue;
    end
    if ~sawHeader
        sawHeader = true;
        if numel(fields) < 3 || ~strcmp(fields{1}, 'RequirementID')
            error('pdq:catalog:header', '%s:%d: expected the RequirementID/Kind/Title header.', path, lineNumber);
        end
        continue;
    end
    if numel(fields) ~= 3 || isempty(fields{1})
        error('pdq:catalog:row', '%s:%d: expected 3 tab-separated fields.', path, lineNumber);
    end
    catalog.ids{end + 1, 1} = fields{1};
    catalog.kinds{end + 1, 1} = fields{2};
    catalog.titles{end + 1, 1} = fields{3};
end
if ~strcmp(catalog.format, '1')
    error('pdq:catalog:format', '%s is not a version 1 PD Quick catalog.', path);
end
clear closer;
end

function catalog = readMetadata(catalog, fields)
switch fields{1}
    case '#pdq-requirements'
        if numel(fields) >= 2
            catalog.format = fields{2};
        end
    case '#project'
        if numel(fields) >= 3
            catalog.projectId = fields{2};
            catalog.projectName = fields{3};
        end
    case '#mission'
        if numel(fields) >= 3
            catalog.missionId = fields{2};
            catalog.missionName = fields{3};
        end
end
end

function out = unescape(value)
if isempty(strfind(value, '\'))
    out = value;
    return;
end
out = blanks(0);
k = 1;
while k <= numel(value)
    c = value(k);
    if c == '\' && k < numel(value)
        k = k + 1;
        switch value(k)
            case 't'
                c = char(9);
            case 'n'
                c = char(10);
            case 'r'
                c = char(13);
            otherwise
                c = value(k);
        end
    end
    out(end + 1) = c; %#ok<AGROW>
    k = k + 1;
end
end
