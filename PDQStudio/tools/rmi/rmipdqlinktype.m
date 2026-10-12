function linkType = rmipdqlinktype
%RMIPDQLINKTYPE  RMI custom link type: Simulink objects -> PD Quick requirements.
%   Register once per MATLAB installation (the registration persists):
%       rmi register rmipdqlinktype
%   Unregister with:
%       rmi unregister rmipdqlinktype
%
%   The "document" of a pdq link is a requirements catalog (*.pdqreq) that
%   PD Quick exports. The link location is '@' followed by the PD Quick
%   RequirementID, so links survive renaming a requirement title and the
%   R2011a -> R2025b model migration.
%
%   Written for R2011a (Simulink Verification and Validation 3.1) and later.
%   It uses only R2011a-era syntax: no string type, strsplit, contains or
%   isfile. In R2017b and later the same file works with Simulink
%   Requirements / Requirements Toolbox, which keep 'rmi register'.

linkType = ReqMgr.LinkType;
linkType.Registration = mfilename;
linkType.Label = 'PD Quick requirement';
linkType.IsFile = 1;
linkType.Extensions = {'.pdqreq'};
linkType.LocDelimiters = '@';
linkType.Version = '';
linkType.NavigateFcn = @navigate;
linkType.ContentsFcn = @contents;

% Optional callbacks. Their names differ between releases, so a missing
% property is skipped instead of breaking registration.
setOptional(linkType, 'IsValidDocFcn', @isValidDoc);
setOptional(linkType, 'IsValidIdFcn', @isValidId);
setOptional(linkType, 'DetailsFcn', @details);
end

function setOptional(linkType, name, value)
try
    linkType.(name) = value;
catch %#ok<CTCH>
end
end

function navigate(filename, locationStr)
% Called when a user follows a link from the model (right-click > Requirements).
id = stripDelimiter(locationStr);
catalogPath = resolveCatalog(filename);
title = '';
kind = '';
if ~isempty(catalogPath)
    catalog = pdq_catalog_read(catalogPath);
    k = find(strcmp(catalog.ids, id), 1);
    if ~isempty(k)
        title = catalog.titles{k};
        kind = catalog.kinds{k};
    end
end
if pdqHandlerRegistered()
    % PD Quick registers the pdq: URI scheme and selects the requirement.
    dos(['start "" "pdq://requirement/' uriEscape(id) '"']);
    return;
end
if isempty(title)
    msg = sprintf('Requirement %s was not found in\n%s\n\nRe-export the catalog from PD Quick.', id, filename);
    warndlg(msg, 'PD Quick requirement');
else
    msg = sprintf('%s\n\nKind: %s\nID: %s\nCatalog: %s', title, kind, id, catalogPath);
    helpdlg(msg, 'PD Quick requirement');
end
end

function [labels, depths, locations] = contents(filePath)
% Fills the "Document index" tab of the link editor.
catalog = pdq_catalog_read(resolveCatalog(filePath));
n = numel(catalog.ids);
labels = cell(n, 1);
depths = zeros(n, 1);
locations = cell(n, 1);
for k = 1:n
    labels{k} = sprintf('%s  [%s]', catalog.titles{k}, shortKind(catalog.kinds{k}));
    locations{k} = ['@' catalog.ids{k}];
end
end

function ok = isValidDoc(filename)
ok = ~isempty(resolveCatalog(filename));
end

function ok = isValidId(filename, locationStr)
ok = false;
catalogPath = resolveCatalog(filename);
if isempty(catalogPath)
    return;
end
catalog = pdq_catalog_read(catalogPath);
ok = any(strcmp(catalog.ids, stripDelimiter(locationStr)));
end

function [depths, items] = details(filename, locationStr, level) %#ok<INUSD>
% Text for 'rmi report': the requirement title and kind.
depths = [];
items = {};
catalogPath = resolveCatalog(filename);
if isempty(catalogPath)
    return;
end
catalog = pdq_catalog_read(catalogPath);
k = find(strcmp(catalog.ids, stripDelimiter(locationStr)), 1);
if ~isempty(k)
    depths = [0; 1];
    items = {catalog.titles{k}; ['Kind: ' catalog.kinds{k}]};
end
end

function id = stripDelimiter(locationStr)
id = locationStr;
if ~isempty(id) && id(1) == '@'
    id = id(2:end);
end
end

function path = resolveCatalog(filename)
% Link documents may be stored relative to the model or the current folder.
path = '';
if isempty(filename)
    return;
end
candidates = {filename, fullfile(pwd, filename)};
model = '';
try
    model = bdroot;
catch %#ok<CTCH>
end
if ~isempty(model)
    candidates{end + 1} = fullfile(fileparts(get_param(model, 'FileName')), filename);
end
for k = 1:numel(candidates)
    if exist(candidates{k}, 'file') == 2
        path = candidates{k};
        return;
    end
end
end

function ok = pdqHandlerRegistered()
ok = false;
if ~ispc
    return;
end
roots = {'HKEY_CURRENT_USER', 'Software\Classes\pdq\shell\open\command'; ...
         'HKEY_CLASSES_ROOT', 'pdq\shell\open\command'};
for k = 1:size(roots, 1)
    try
        command = winqueryreg(roots{k, 1}, roots{k, 2});
        if ~isempty(command)
            ok = true;
            return;
        end
    catch %#ok<CTCH>
    end
end
end

function out = uriEscape(value)
% Percent-encode everything outside the RFC 3986 unreserved set (UTF-8).
bytes = double(unicode2native(value, 'UTF-8'));
out = '';
for b = bytes
    c = char(b);
    if (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || any(c == '-._~')
        out = [out c]; %#ok<AGROW>
    else
        out = [out sprintf('%%%02X', b)]; %#ok<AGROW>
    end
end
end

function s = shortKind(kind)
switch kind
    case 'MissionRequirement'
        s = 'mission';
    case 'SystemRequirement'
        s = 'system';
    otherwise
        s = kind;
end
end
