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
    rpt = slreportgen.report.Report(run.PdfPath,'pdf');
    rpt.CompileModelBeforeReporting = false;
else
    rpt = mlreportgen.report.Report(run.PdfPath,'pdf');
end
if ~isempty(s.PdfTemplatePath), rpt.TemplatePath = s.PdfTemplatePath; end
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
