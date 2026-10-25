function count = pdq_collect_links(model, outPath)
%PDQ_COLLECT_LINKS  Write every requirement link in a model to a file PD Quick reads.
%   COUNT = PDQ_COLLECT_LINKS(MODEL, OUTPATH) loads MODEL (a model name or
%   a full .mdl/.slx path) if needed, closing it again afterwards, walks
%   the block diagram, its blocks and its Stateflow states, transitions and
%   boxes, and writes each RMI link to OUTPATH (UTF-8, tab-separated):
%       #pdq-rmi-links<TAB>1
%       #model<TAB><name><TAB><file>
%       #release<TAB><version('-release')>
%       SID<TAB>ObjectPath<TAB>ObjectType<TAB>LinkType<TAB>Document<TAB>Location<TAB>Description
%   pdq links have LinkType 'rmipdqlinktype' and Location '@<RequirementID>';
%   Excel-route links (pdq_link ... 'excel') have 'linktype_rmi_excel' and
%   '?<RequirementID>'. Other links (Word, DOORS, Excel by cell) are reported
%   too, so PD Quick can show what is not yet traced to its own requirements.
%
%   SID is Simulink.ID.getSID, which survives block renames and moves;
%   PD Quick keys traces on it.
%
%   PD Quick calls this through COM Execute and then reads OUTPATH, so it
%   never has to parse Execute's text output. The last line printed is
%   PDQ_RMI_LINKS=<count>.

% MODEL may be a name on the path or a full .mdl/.slx path (PD Quick passes
% the path). bdroot cannot take a file path, so the name comes from fileparts.
[~, name] = fileparts(model);
wasLoaded = ~isempty(find_system('SearchDepth', 0, 'Type', 'block_diagram', 'Name', name));
load_system(model);
model = name;
if ~wasLoaded
    closeModel = onCleanup(@() close_system(model, 0)); %#ok<NASGU> leave the user's open models alone
end
objects = {get_param(model, 'Handle')};
blocks = find_system(model, 'LookUnderMasks', 'all', 'FollowLinks', 'off', 'Type', 'block');
for k = 1:numel(blocks)
    objects{end + 1} = get_param(blocks{k}, 'Handle'); %#ok<AGROW>
end
objects = [objects, stateflowObjects(model)];

fid = fopen(outPath, 'w', 'n', 'UTF-8');
if fid < 0
    error('pdq:links:open', 'Cannot write "%s".', outPath);
end
closer = onCleanup(@() fclose(fid));
fprintf(fid, '#pdq-rmi-links\t1\n');
fprintf(fid, '#model\t%s\t%s\n', escape(model), escape(get_param(model, 'FileName')));
fprintf(fid, '#release\t%s\n', version('-release'));
fprintf(fid, 'SID\tObjectPath\tObjectType\tLinkType\tDocument\tLocation\tDescription\n');
count = 0;
for k = 1:numel(objects)
    obj = objects{k};
    try
        reqs = rmi('get', obj);
    catch %#ok<CTCH>
        continue;
    end
    if isempty(reqs)
        continue;
    end
    [sid, path, type] = describe(obj);
    for j = 1:numel(reqs)
        fprintf(fid, '%s\t%s\t%s\t%s\t%s\t%s\t%s\n', escape(sid), escape(path), type, ...
            escape(reqs(j).reqsys), escape(reqs(j).doc), escape(reqs(j).id), escape(reqs(j).description));
        count = count + 1;
    end
end
clear closer;
fprintf('PDQ_RMI_LINKS=%d\n', count);
end

function objects = stateflowObjects(model)
objects = {};
try
    root = sfroot; % R2011a cannot index a call result, so no sfroot().find
    machine = root.find('-isa', 'Stateflow.Machine', 'Name', model);
catch %#ok<CTCH>
    return; % no Stateflow license or no charts
end
if isempty(machine)
    return;
end
classes = {'Stateflow.State', 'Stateflow.Transition', 'Stateflow.Box'};
for c = 1:numel(classes)
    found = machine.find('-isa', classes{c});
    for k = 1:numel(found)
        objects{end + 1} = found(k); %#ok<AGROW>
    end
end
end

function [sid, path, type] = describe(obj)
sid = '';
try
    sid = Simulink.ID.getSID(obj);
catch %#ok<CTCH>
end
if isnumeric(obj)
    path = getfullname(obj);
    type = get_param(obj, 'Type');
    if strcmp(type, 'block')
        type = get_param(obj, 'BlockType');
    end
else
    type = class(obj);
    try
        path = [obj.Path '/' obj.Name];
    catch %#ok<CTCH>
        path = obj.Path; % transitions have no Name
    end
end
end

function out = escape(value)
if isempty(value)
    out = '';
    return;
end
if ~ischar(value)
    value = num2str(value);
end
out = strrep(value, '\', '\\');
out = strrep(out, char(9), '\t');
out = strrep(out, char(13), '\r');
out = strrep(out, char(10), '\n');
end
