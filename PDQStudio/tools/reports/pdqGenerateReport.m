function pdqGenerateReport(requestFile)
%PDQGENERATEREPORT Trusted R2025b entry point. Inputs are data, never eval strings.
run = jsondecode(fileread(requestFile));
req = run.Request; s = req.Settings;
if ~strcmp(version('-release'),'2025b')
    error('pdqReport:release','Select MATLAB R2025b for reporting.');
end
if req.Kind == 0
    % Run is explicit. Exporting saved outputs does not claim a new calculation.
    document = matlab.desktop.editor.findOpenDocument(s.LiveScriptPath);
    if ~isempty(document) && document.Modified
        error('pdqReport:unsaved','Save the live script in MATLAB before exporting it.');
    end
    export(s.LiveScriptPath,run.PdfPath,Run=s.RunLiveScript,CatchError=false);
    return
end
writeReport(run,run.PdfPath,'pdf');
if isfield(run,'WordPath') && ~isempty(run.WordPath)
    writeReport(run,run.WordPath,'docx');
end
end

function writeReport(run,outputPath,format)
req = run.Request; s = req.Settings;
if isempty(ver('rptgen'))
    error('pdqReport:toolbox','MATLAB Report Generator is not installed.');
end
isSimulink = req.Kind == 2;
modelCleanup = [];
if isSimulink
    if isempty(ver('simulink')) || isempty(ver('rptgenext'))
        error('pdqReport:toolbox','Simulink and Simulink Report Generator are required.');
    end
    [~,model] = fileparts(req.SimulinkModelPath);
    wasLoaded = bdIsLoaded(model);
    if wasLoaded
        actual = get_param(model,'FileName');
        if ~strcmpi(char(java.io.File(actual).getCanonicalPath()),char(java.io.File(req.SimulinkModelPath).getCanonicalPath())) || strcmp(get_param(model,'Dirty'),'on')
            error('pdqReport:dirty','Close the other model or save the loaded model before reporting.');
        end
    else
        load_system(req.SimulinkModelPath);
        modelCleanup = onCleanup(@() close_system(model,0)); %#ok<NASGU>
    end
    rpt = slreportgen.report.Report(outputPath,format);
    rpt.CompileModelBeforeReporting = false;
else
    rpt = mlreportgen.report.Report(outputPath,format);
end
if strcmp(format,'pdf') && ~isempty(s.PdfTemplatePath), rpt.TemplatePath = s.PdfTemplatePath; end
try
    title = mlreportgen.report.TitlePage();
    title.Title = req.Object.Name;
    title.Subtitle = 'Engineering analysis documentation';
    add(rpt,title); add(rpt,mlreportgen.report.TableOfContents());
    chapter = mlreportgen.report.Chapter('Title','Scope and provenance');
    add(chapter,mlreportgen.dom.Paragraph(req.Description));
    rows = {'Application',req.Object.AppId;'Project ID',req.Object.ProjectId; ...
        'Analysis ID',req.Object.ObjectId;'Report run',run.Id;'MATLAB',run.MatlabRelease; ...
        'Started UTC',run.StartedUtc;'Report template',templateName(s.Template)};
    add(chapter,reportTable(rows));
    add(chapter,mlreportgen.dom.Paragraph('This report documents saved inputs and user-supplied conclusions. It does not run a simulation or approve engineering verification.'));
    for i=1:numel(run.Sources)
        paragraph=mlreportgen.dom.Paragraph([run.Sources(i).Path ' | SHA256 ' run.Sources(i).Sha256]);
        paragraph.Style={mlreportgen.dom.FontSize('9pt')};add(chapter,paragraph);
    end
    if ~isempty(s.LiveScriptPath)
        add(chapter,mlreportgen.dom.Paragraph('The associated notebook is recorded as a source reference. Its code and outputs are not embedded or executed by this formal/model report. Export the notebook separately to preserve its full calculation narrative.'));
    end
    add(rpt,chapter);
    if isfield(req,'Artifacts') && ~isempty(req.Artifacts)
        addArtifacts(rpt,req.Artifacts,run.Sources);
    end
    addTextChapter(rpt,'Assumptions and method',s.Assumptions);
    chapter = mlreportgen.report.Chapter('Title','Results');
    add(chapter,mlreportgen.dom.Paragraph(nonempty(s.ResultsSummary)));
    if ~isempty(s.ResultsCsvPath)
        data = readtable(s.ResultsCsvPath,'VariableNamingRule','preserve');
        if height(data)>1000 || width(data)>20
            error('pdqReport:table','Report CSV must have at most 1000 rows and 20 columns.');
        end
        add(chapter,mlreportgen.dom.MATLABTable(data));
    end
    if ~isempty(s.FigurePath)
        image = mlreportgen.dom.Image(s.FigurePath);image.Width='6in';
        add(chapter,image);
    end
    add(rpt,chapter);
    if isSimulink
        chapter=mlreportgen.report.Chapter('Title','Saved Simulink model');
        add(chapter,slreportgen.report.Diagram(model));
        add(chapter,reportTable({'Model file',req.SimulinkModelPath; ...
            'Solver',get_param(model,'Solver');'Start time',get_param(model,'StartTime'); ...
            'Stop time',get_param(model,'StopTime')}));
        blocks=find_system(model,'SearchDepth',2,'Type','Block');
        limit=min(numel(blocks),250); rows=cell(limit+1,2); rows(1,:)={'Block','Type'};
        if strcmp(format,'pdf') && isfield(run,'ModelSnapshotPath') && ~isempty(run.ModelSnapshotPath)
            writeModelSnapshot(run.ModelSnapshotPath,model,blocks(1:limit),numel(blocks));
        end
        for i=1:limit, rows(i+1,:)={erase(blocks{i},[model '/']),get_param(blocks{i},'BlockType')}; end
        add(chapter,reportTable(rows));
        add(chapter,mlreportgen.dom.Paragraph(sprintf('Inventory covers two hierarchy levels, showing %d of %d discovered blocks. Model callbacks may run when the model is loaded; no simulation is requested.',limit,numel(blocks))));
        add(rpt,chapter);
    end
    if s.Template == 1
        addTextChapter(rpt,'Design review: disposition and open actions',s.Conclusions);
    else
        addTextChapter(rpt,'Conclusions',s.Conclusions);
    end
    close(rpt);
catch ex
    try, close(rpt); catch, end
    rethrow(ex);
end
end
function writeModelSnapshot(path,model,blocks,discoveredCount)
snapshot = struct('Solver',get_param(model,'Solver'),'StartTime',get_param(model,'StartTime'), ...
    'StopTime',get_param(model,'StopTime'),'DiscoveredBlocks',discoveredCount,'Blocks',[]);
snapshot.Blocks = repmat(struct('Path','','Type','','SID','','PortCounts',[]),numel(blocks),1);
for i = 1:numel(blocks)
    block = blocks{i};
    item = struct('Path',block,'Type',get_param(block,'BlockType'),'SID',Simulink.ID.getSID(block), ...
        'PortCounts',get_param(block,'Ports'));
    snapshot.Blocks(i) = item;
end
fid = fopen(path,'w','n','UTF-8');
if fid == -1, error('pdqReport:snapshot','Could not write the model snapshot.'); end
cleanup = onCleanup(@() fclose(fid)); %#ok<NASGU>
fprintf(fid,'%s',jsonencode(snapshot));
end

function addArtifacts(rpt,artifacts,sources)
chapter = mlreportgen.report.Chapter('Title','Linked engineering evidence');
for i = 1:numel(artifacts)
    item = artifacts(i);
    add(chapter,mlreportgen.dom.Heading2([item.Kind ' — ' nonempty(item.Target)]));
    add(chapter,reportTable({'Source',item.SourcePath;'Word section',nonempty(item.SectionAnchor); ...
        'Requirement ID',nonempty(item.RequirementId);'Linked revision',nonempty(item.Revision); ...
        'Linked SHA256',item.LinkedHash}));
    if isfield(item,'DiagramId') && ~isempty(item.DiagramId)
        add(chapter,reportTable({'OOSEM diagram ID',item.DiagramId; ...
            'UModel element',nonempty(item.DiagramElement)}));
    end
    if ~isfile(item.SourcePath)
        add(chapter,mlreportgen.dom.Paragraph('Evidence gap: linked source is missing.'));
    elseif strcmp(item.Kind,'UModel figure')
        match = find(strcmpi({sources.Path},item.SourcePath),1);
        if isempty(match) || ~strcmp(sources(match).Sha256,item.LinkedHash)
            add(chapter,mlreportgen.dom.Paragraph('Evidence gap: the linked image could not be verified against its recorded hash.'));
        else
            image = mlreportgen.dom.Image(item.SourcePath); image.Width = '6in';
            add(chapter,image);
            add(chapter,mlreportgen.dom.Paragraph(sprintf('Figure %d. %s',i,nonempty(item.Target))));
        end
    else
        add(chapter,mlreportgen.dom.Paragraph('Source reference. Review the linked revision in the project.'));
    end
end
add(rpt,chapter);
end

function addTextChapter(rpt,title,text)
chapter=mlreportgen.report.Chapter('Title',title);
add(chapter,mlreportgen.dom.Paragraph(nonempty(text)));add(rpt,chapter);
end
function value=nonempty(value)
if isempty(value),value='Not supplied. Engineering input is required.';end
end
function name=templateName(value)
if value==1,name='Design Review';else,name='Engineering Summary';end
end
function value=reportTable(rows)
value=mlreportgen.dom.Table(rows);
value.Style={mlreportgen.dom.Width('100%'),mlreportgen.dom.Border('solid'), ...
    mlreportgen.dom.RowSep('solid'),mlreportgen.dom.ColSep('solid'),mlreportgen.dom.FontSize('10pt')};
value.TableEntriesStyle={mlreportgen.dom.InnerMargin('5pt','5pt','4pt','4pt'),mlreportgen.dom.VAlign('top')};
end
