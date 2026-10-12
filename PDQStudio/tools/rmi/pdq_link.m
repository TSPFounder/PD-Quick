function added = pdq_link(obj, catalogPath, requirementId, via, workbookPath)
%PDQ_LINK  Link a Simulink or Stateflow object to a PD Quick requirement.
%   ADDED = PDQ_LINK(OBJ, CATALOGPATH, REQUIREMENTID) adds a 'pdq' link
%   from OBJ (block path, handle or Stateflow object) to the requirement
%   REQUIREMENTID in the catalog CATALOGPATH.
%
%   ADDED = PDQ_LINK(OBJ, CATALOGPATH, REQUIREMENTID, 'excel', WORKBOOK)
%   adds a link of the built-in Excel type instead, pointing into the
%   requirements workbook PD Quick exports (Requirements Documents > Excel).
%   The location is search text, '?<RequirementID>', so the link still finds
%   its row after PD Quick regenerates the workbook in a different order.
%   The catalog is still read to check that the ID exists and to take the
%   link description.
%
%   ADDED is false, and nothing is added, when OBJ already has that link.
%   Use both forms on one object if you want both routes.
%
%   Store CATALOGPATH and WORKBOOK relative to the model folder (for example
%   'requirements\hover.pdqreq') so links still resolve after the model and
%   its documents move together.
%
%   Requires: rmi register rmipdqlinktype (for the 'pdq' form).

if nargin < 4 || isempty(via)
    via = 'pdq';
end
catalog = pdq_catalog_read(resolveForRead(obj, catalogPath));
k = find(strcmp(catalog.ids, requirementId), 1);
if isempty(k)
    error('pdq:link:unknown', 'Requirement %s is not in %s.', requirementId, catalogPath);
end
switch lower(via)
    case 'pdq'
        reqsys = 'rmipdqlinktype';
        doc = catalogPath;
        location = ['@' requirementId];
    case 'excel'
        if nargin < 5 || isempty(workbookPath)
            error('pdq:link:workbook', 'The excel form needs the workbook path.');
        end
        [~, ~, ext] = fileparts(workbookPath);
        if ~any(strcmpi(ext, {'.xls', '.xlsx'}))
            error('pdq:link:workbook', '%s is not an Excel workbook.', workbookPath);
        end
        if exist(resolveForRead(obj, workbookPath), 'file') ~= 2
            error('pdq:link:workbook', 'Workbook %s was not found.', workbookPath);
        end
        reqsys = 'linktype_rmi_excel';
        doc = workbookPath;
        location = ['?' requirementId];
    otherwise
        error('pdq:link:via', 'VIA must be ''pdq'' or ''excel''.');
end
existing = rmi('get', obj);
for j = 1:numel(existing)
    if strcmp(existing(j).reqsys, reqsys) && strcmp(existing(j).id, location) && sameDoc(existing(j).doc, doc)
        added = false;
        return;
    end
end
req = rmi('createempty');
req.reqsys = reqsys;
req.doc = doc;
req.id = location;
req.description = catalog.titles{k};
req.linked = true;
rmi('cat', obj, req);
added = true;
end

function same = sameDoc(a, b)
[~, nameA, extA] = fileparts(a);
[~, nameB, extB] = fileparts(b);
same = strcmpi([nameA extA], [nameB extB]);
end

function path = resolveForRead(obj, relativePath)
path = relativePath;
if exist(path, 'file') == 2
    return;
end
try
    model = bdroot(obj);
catch %#ok<CTCH>
    % Stateflow objects: walk up to the owning block diagram.
    model = obj.Machine.Name;
end
candidate = fullfile(fileparts(get_param(model, 'FileName')), relativePath);
if exist(candidate, 'file') == 2
    path = candidate;
end
end
