function pdq_rmi_selftest
%PDQ_RMI_SELFTEST  End-to-end check of the pdq link type in this MATLAB release.
%   Run in R2011a and again in R2025b from this folder:
%       cd <PD-Quick>\PDQStudio\tools\rmi
%       pdq_rmi_selftest
%   It registers rmipdqlinktype, writes a two-requirement catalog, builds a
%   throwaway model, links a block both ways (pdq and Excel), collects the
%   links and checks the round trip. The last line is
%   PDQ_RMI_SELFTEST_PASS release=<release>.

fprintf('PDQ_RELEASE=%s\n', version('-release'));
rmi('register', 'rmipdqlinktype');

folder = tempname;
mkdir(folder);
cleanFolder = onCleanup(@() rmdir(folder, 's'));
catalogPath = fullfile(folder, 'selftest.pdqreq');
fid = fopen(catalogPath, 'w', 'n', 'UTF-8');
fprintf(fid, '#pdq-requirements\t1\n');
fprintf(fid, '#project\tP-1\tSelf-test project\n');
fprintf(fid, '#mission\tM-1\tHover\n');
fprintf(fid, 'RequirementID\tKind\tTitle\n');
fprintf(fid, 'MR-001\tMissionRequirement\tHover for 10 min\n');
fprintf(fid, 'SR-007\tSystemRequirement\tThrust/weight >= 1.5\\twith tab\n');
fclose(fid);

catalog = pdq_catalog_read(catalogPath);
assert(numel(catalog.ids) == 2, 'catalog rows');
assert(strcmp(catalog.missionName, 'Hover'), 'mission metadata');
assert(strcmp(catalog.titles{2}, ['Thrust/weight >= 1.5' char(9) 'with tab']), 'unescape');

linkType = rmipdqlinktype;
contentsFcn = linkType.ContentsFcn; % call through a variable, not obj.Prop(args)
[labels, depths, locations] = contentsFcn(catalogPath); %#ok<ASGLU>
assert(numel(labels) == 2 && strcmp(locations{2}, '@SR-007'), 'ContentsFcn');

[~, name] = fileparts(tempname);
model = ['pdq_rmi_' name];
new_system(model);
closeModel = onCleanup(@() close_system(model, 0));
add_block('simulink/Sources/Constant', [model '/Thrust']);
block = [model '/Thrust'];

assert(pdq_link(block, catalogPath, 'SR-007'), 'first link added');
assert(~pdq_link(block, catalogPath, 'SR-007'), 'duplicate link refused');
try
    pdq_link(block, catalogPath, 'NOPE');
    error('pdq:selftest', 'unknown requirement was accepted');
catch err
    assert(strcmp(err.identifier, 'pdq:link:unknown'), err.message);
end

% Excel route: same requirement, built-in Excel link type, search-text location.
workbook = fullfile(folder, 'selftest.xlsx');
try
    xlswrite(workbook, {'ID', 'Title'; 'MR-001', 'Hover for 10 min'; 'SR-007', 'Thrust/weight'}); % needs Excel
catch %#ok<CTCH>
    fclose(fopen(workbook, 'w')); % placeholder: linking does not open the file
end
assert(pdq_link(block, catalogPath, 'SR-007', 'excel', workbook), 'excel link added');
assert(~pdq_link(block, catalogPath, 'SR-007', 'excel', workbook), 'duplicate excel link refused');
try
    pdq_link(block, catalogPath, 'SR-007', 'excel', fullfile(folder, 'selftest.pdqreq'));
    error('pdq:selftest', 'a non-Excel workbook was accepted');
catch err
    assert(strcmp(err.identifier, 'pdq:link:workbook'), err.message);
end

outPath = fullfile(folder, 'links.tsv');
count = pdq_collect_links(model, outPath);
assert(count == 2, 'pdq and excel links collected');
text = fileread(outPath);
assert(~isempty(strfind(text, sprintf('\trmipdqlinktype\t'))), 'link type column');
assert(~isempty(strfind(text, sprintf('\t@SR-007\t'))), 'location column');
assert(~isempty(strfind(text, 'Thrust/weight >= 1.5\twith tab')), 'description escaped');
assert(~isempty(strfind(text, sprintf('\tlinktype_rmi_excel\t'))), 'excel link type column');
assert(~isempty(strfind(text, sprintf('\t?SR-007\t'))), 'excel search-text location');

clear closeModel cleanFolder;
fprintf('PDQ_RMI_SELFTEST_PASS release=%s\n', version('-release'));
end
