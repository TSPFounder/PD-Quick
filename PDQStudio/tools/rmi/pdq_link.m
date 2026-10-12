function added = pdq_link(obj, catalogPath, requirementId)
%PDQ_LINK  Link a Simulink or Stateflow object to a PD Quick requirement.
%   ADDED = PDQ_LINK(OBJ, CATALOGPATH, REQUIREMENTID) adds a 'pdq' link
%   from OBJ (block path, handle or Stateflow object) to the requirement
%   REQUIREMENTID in the catalog CATALOGPATH. It returns false, and adds
%   nothing, when the object already has that link.
%
%   Store CATALOGPATH relative to the model folder (for example
%   'requirements\mission.pdqreq') so links still resolve after the model
%   and catalog move together.
%
%   Requires: rmi register rmipdqlinktype

catalog = pdq_catalog_read(resolveForRead(obj, catalogPath));
k = find(strcmp(catalog.ids, requirementId), 1);
if isempty(k)
    error('pdq:link:unknown', 'Requirement %s is not in %s.', requirementId, catalogPath);
end
location = ['@' requirementId];
existing = rmi('get', obj);
for j = 1:numel(existing)
    if strcmp(existing(j).reqsys, 'rmipdqlinktype') && strcmp(existing(j).id, location)
        added = false;
        return;
    end
end
req = rmi('createempty');
req.reqsys = 'rmipdqlinktype';
req.doc = catalogPath;
req.id = location;
req.description = catalog.titles{k};
req.linked = true;
rmi('cat', obj, req);
added = true;
end

function path = resolveForRead(obj, catalogPath)
path = catalogPath;
if exist(path, 'file') == 2
    return;
end
try
    model = bdroot(obj);
catch %#ok<CTCH>
    % Stateflow objects: walk up to the owning block diagram.
    model = obj.Machine.Name;
end
candidate = fullfile(fileparts(get_param(model, 'FileName')), catalogPath);
if exist(candidate, 'file') == 2
    path = candidate;
end
end
