using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DWM.Shared.Integrations;
using DWM.Shared.Matlab;
using DWM.Shared.Reporting;
using Microsoft.Win32;
using PDQStudio.Services;

namespace PDQStudio.Views;

public sealed class AnalysisReportsWindow : Window
{
    public AnalysisModel Record {get;private set;}
    private readonly AnalysesStore analyses;
    private readonly IntegrationContext context;
    private readonly AnalysisReportStore reports;
    private readonly Dictionary<string,TextBox> fields=new();
    private readonly ComboBox template=new(){ItemsSource=Enum.GetValues<AnalysisReportTemplate>()};
    private readonly CheckBox execute=new(){Content=new TextBlock{Text="Run live script during export (executes its code; otherwise exports saved outputs)",Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap},Margin=new Thickness(0,6,0,6)};
    private readonly ComboBox evidenceDocument = new() { DisplayMemberPath = "Name" };
    private readonly CheckBox includeWord = new() { Content = new TextBlock
        { Text = "Also generate Word evidence (.docx)", Foreground = Brushes.White }, IsChecked = true };
    private readonly ListBox history=new(){Height=170};
    private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Foreground=Brushes.Salmon};
    private readonly StackPanel form=new();
    private readonly Button cancelOperation=new(){Content="Cancel operation",Visibility=Visibility.Collapsed};
    private CancellationTokenSource? operation;
    private ObjectReference Reference=>new(context.Store.AppId,Record.ProjectId,"Analysis",Record.Id,Record.Name);
    public AnalysisReportsWindow(AnalysisModel model,AnalysesStore store)
    {
        Record=model;analyses=store;context=new(store.DatabasePath);reports=new(store.DatabasePath,context.Store.AppId);
        Title="Calculation Notebook / Reports";Width=1000;Height=850;MinWidth=760;MinHeight=530;MaxHeight=SystemParameters.WorkArea.Height;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=new SolidColorBrush(Color.FromRgb(25,29,33));Foreground=Brushes.White;FontSize=15;
        var root=new DockPanel{Margin=new Thickness(24),Background=Background};Content=root;
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);footer.Children.Add(status);
        var bottom=new WrapPanel();footer.Children.Add(bottom);bottom.Children.Add(cancelOperation);cancelOperation.Click+=(_,_)=>{operation?.Cancel();status.Text="Cancellation requested. A MATLAB COM call must return before it can stop.";};
        var close=new Button{Content="Close",Margin=new Thickness(6),Padding=new Thickness(14,7,14,7)};bottom.Children.Add(close);close.Click+=(_,_)=>Close();
        root.Children.Add(new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        form.Children.Add(new TextBlock{Text="Calculation Notebook / Reports",FontSize=25});
        Help(model.Name+" — Save associations before reporting. Generation requires the project's MATLAB R2025b selection. Formal/model reports document inputs; they do not run a simulation or approve verification.");
        var s=model.Settings.Reports;
        PathField("LiveScriptPath","Calculation notebook (.mlx)",s.LiveScriptPath,"Live scripts|*.mlx");
        form.Children.Add(execute);execute.IsChecked=s.RunLiveScript;
        PathField("OutputDirectory","Report output folder",s.OutputDirectory.Length>0?s.OutputDirectory:Path.Combine(Path.GetDirectoryName(store.DatabasePath)!,"Reports"),null);
        Label("Formal report template");template.SelectedItem=s.Template;form.Children.Add(template);
        PathField("PdfTemplatePath","Optional custom PDF style template (.pdftx)",s.PdfTemplatePath,"PDF report templates|*.pdftx");
        PathField("ResultsCsvPath","Optional results table (.csv, maximum 1000 rows / 20 columns)",s.ResultsCsvPath,"CSV files|*.csv");
        PathField("FigurePath","Optional report figure (.png)",s.FigurePath,"PNG images|*.png");
        TextField("Assumptions","Assumptions and method",s.Assumptions,true);TextField("ResultsSummary","Results summary",s.ResultsSummary,true);TextField("Conclusions","Conclusions / review disposition and open actions",s.Conclusions,true);
        Label("Project document with linked evidence (optional)");
        evidenceDocument.ItemsSource = new[] { new EvidenceDocumentChoice("None", null) }
            .Concat(new ProjectDocumentsStore(store.DatabasePath).ListProject(model.ProjectId)
                .Select(document => new EvidenceDocumentChoice(document.Name, document.FilePath))).ToArray();
        evidenceDocument.SelectedIndex = 0;
        form.Children.Add(evidenceDocument);
        form.Children.Add(includeWord);
        var actions=new WrapPanel();form.Children.Add(actions);
        Action(actions,"Save associations",Save);Action(actions,"Open in Live Editor",async()=>{await Save();AnalysisReportService.OpenNotebook(Settings().LiveScriptPath,new MatlabSelectionStore().Load(Record.ProjectId));});
        Action(actions,"Export live script to PDF",()=>Generate(AnalysisReportKind.LiveScriptPdf));Action(actions,"Generate Evidence",()=>Generate(AnalysisReportKind.FormalReport));
        Action(actions,"Import exported PDF…",async()=>
        {
            var picker=new OpenFileDialog{Title="Select the PDF exported in MATLAB",Filter="PDF files|*.pdf"};if(picker.ShowDialog(this)!=true)return;
            await Save();var request=new AnalysisReportRequest(Reference,Record.Description,AnalysisReportKind.LiveScriptPdf,Record.Settings.Reports);
            var run=await AnalysisReportService.ImportPdfAsync(request,picker.FileName,reports,operation!.Token);status.Text=run.Message;
        });
        if(model.ModelType==AnalysisModelType.Simulink)Action(actions,"Generate Simulink model report",()=>Generate(AnalysisReportKind.SimulinkReport));
        Help("Opening Live Editor starts MATLAB as an ordinary desktop process. Formal reports include the supplied sections, CSV, figure and provenance. Model reports add the saved model's diagram, solver settings and a bounded block inventory. Loading a model may execute its callbacks.");
        Label("Report history");ScrollViewer.SetVerticalScrollBarVisibility(history,ScrollBarVisibility.Visible);form.Children.Add(history);
        var reportActions=new WrapPanel();form.Children.Add(reportActions);Action(reportActions,"Preview PDF",()=>{var run=Selected();ReportFiles.ValidatePdf(run.PdfPath,run.PdfSha256);Process.Start(new ProcessStartInfo(run.PdfPath){UseShellExecute=true});return Task.CompletedTask;});
        Action(reportActions,"Open Word evidence",()=>
        {
            var run = SelectedWord();
            using var process = Process.Start(new ProcessStartInfo(run.WordPath) { UseShellExecute = true });
            return Task.CompletedTask;
        });
        Action(reportActions,"HTML Preview…",()=>
        {
            var run = SelectedWord();
            new ProjectHtmlPreviewWindow(new ProjectDocumentsStore(analyses.DatabasePath), Record.ProjectId, run.WordPath, Record.Name + " Evidence")
                { Owner = this }.ShowDialog();
            return Task.CompletedTask;
        });
        Action(reportActions,"Add Word evidence to Documents",()=>
        {
            var run = SelectedWord();
            new ProjectDocumentsStore(analyses.DatabasePath).AddAnalysisEvidence(Record.ProjectId, run.WordPath);
            return Task.CompletedTask;
        });
        Action(reportActions,"Export evidence package…",async()=>
        {
            var run = Selected();
            var picker = new SaveFileDialog
            {
                Filter = "Evidence archives (*.zip)|*.zip", DefaultExt = ".zip",
                AddExtension = true, OverwritePrompt = false, FileName = "Evidence-" + run.Id
            };
            if (picker.ShowDialog(this) != true) return;
            await Task.Run(() => AnalysisEvidencePackage.Export(run, picker.FileName));
            status.Text = "Saved " + picker.FileName;
        });
        Action(reportActions,"Compare Report Runs…",()=>
        {
            var run = Selected();
            var candidates = reports.Load(Reference).Where(candidate => candidate.State == "Complete" &&
                candidate.Kind == run.Kind && candidate.Id != run.Id).ToArray();
            if (run.State != "Complete" || candidates.Length == 0)
                throw new InvalidOperationException("Select a completed run with another completed run of the same report type.");
            new ReportEvidenceComparisonWindow(run, candidates) { Owner = this }.ShowDialog();
            return Task.CompletedTask;
        });
        Action(reportActions,"Publish to Evernote…",()=>{var dialog=new ReportEvernoteWindow(Selected(),context){Owner=this};dialog.ShowDialog();return Task.CompletedTask;});
        Action(reportActions,"Refresh history",()=>{Reload();return Task.CompletedTask;});
        Closing+=(_,e)=>{if(operation!=null){operation.Cancel();e.Cancel=true;status.Text="Wait for the current operation to stop before closing.";}};
        Reload();
    }
    private void Label(string text)=>form.Children.Add(new TextBlock{Text=text,Margin=new Thickness(0,12,0,5)});
    private void Help(string text)=>form.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Opacity=.85,Margin=new Thickness(0,10,0,10)});
    private void TextField(string key,string label,string value,bool multiline=false)
    {Label(label);var box=new TextBox{Text=value,AcceptsReturn=multiline,TextWrapping=multiline?TextWrapping.Wrap:TextWrapping.NoWrap,MinHeight=multiline?65:24,MaxHeight=180,VerticalScrollBarVisibility=multiline?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden};fields[key]=box;form.Children.Add(box);}
    private void PathField(string key,string label,string value,string? filter)
    {
        Label(label);var row=new DockPanel();form.Children.Add(row);var browse=new Button{Content="Browse",Margin=new Thickness(8,0,0,0),Padding=new Thickness(12,3,12,3)};DockPanel.SetDock(browse,Dock.Right);row.Children.Add(browse);
        var box=new TextBox{Text=value};fields[key]=box;row.Children.Add(box);
        browse.Click+=(_,_)=>{if(filter==null){var picker=new OpenFolderDialog();if(picker.ShowDialog(this)==true)box.Text=picker.FolderName;}else{var picker=new OpenFileDialog{Filter=filter};if(picker.ShowDialog(this)==true)box.Text=picker.FileName;}};
    }
    private void Action(Panel parent,string label,Func<Task> action)
    {
        var button=new Button{Content=label,Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,8,8,4)};parent.Children.Add(button);
        button.Click+=async(_,_)=>
        {
            if(operation!=null)return;operation=new();form.IsEnabled=false;cancelOperation.Visibility=Visibility.Visible;status.Text="Working…";
            try{await action();if(status.Text=="Working…")status.Text="Done.";}
            catch(Exception ex){status.Text=ex is OperationCanceledException?"Operation cancelled. Inspect report history or the publication before retrying.":ex.Message;}
            finally{operation.Dispose();operation=null;form.IsEnabled=true;cancelOperation.Visibility=Visibility.Collapsed;Reload();}
        };
    }
    private AnalysisReportSettings Settings()=>new(){LiveScriptPath=fields["LiveScriptPath"].Text.Trim(),OutputDirectory=fields["OutputDirectory"].Text.Trim(),PdfTemplatePath=fields["PdfTemplatePath"].Text.Trim(),ResultsCsvPath=fields["ResultsCsvPath"].Text.Trim(),FigurePath=fields["FigurePath"].Text.Trim(),Assumptions=fields["Assumptions"].Text,ResultsSummary=fields["ResultsSummary"].Text,Conclusions=fields["Conclusions"].Text,Template=(AnalysisReportTemplate)template.SelectedItem,RunLiveScript=execute.IsChecked==true};
    private async Task Save()
    {var settings=Settings();settings.Validate();Record=await Task.Run(()=>analyses.Update(Record with{Settings=Record.Settings with{Reports=settings}}));status.Text="Report associations and settings saved.";}
    private async Task Generate(AnalysisReportKind kind)
    {
        await Save();status.Text="Generating with MATLAB R2025b. Startup and PDF rendering can take a moment…";
        var documentPath = (evidenceDocument.SelectedItem as EvidenceDocumentChoice)?.FilePath;
        var artifacts = kind != AnalysisReportKind.LiveScriptPdf && documentPath is not null
            ? new ProjectDocumentsStore(analyses.DatabasePath).ListArtifacts(Record.ProjectId, documentPath)
                .Select(link => new ReportArtifact(link.Kind, link.SourcePath, link.Target, link.SectionAnchor,
                    link.RequirementId, link.Revision, link.SourceHash, link.DiagramId, link.DiagramElement, link.Id)).ToArray()
            : [];
        var request=new AnalysisReportRequest(Reference,Record.Description,kind,Record.Settings.Reports,Record.Settings.Simulink.ModelPath,
            kind != AnalysisReportKind.LiveScriptPdf && includeWord.IsChecked == true, artifacts);
        var run=await new AnalysisReportService().GenerateAsync(request,new MatlabSelectionStore().Load(Record.ProjectId),Path.Combine(AppContext.BaseDirectory,"tools","reports"),reports,operation!.Token);
        status.Text="Created "+run.PdfPath+(string.IsNullOrEmpty(run.WordPath) ? "" : " and "+run.WordPath)+". "+run.Message;
    }
    private sealed record EvidenceDocumentChoice(string Name, string? FilePath);

    private AnalysisReportRun SelectedWord()
    {
        var run = Selected();
        if (run.State != "Complete" || string.IsNullOrEmpty(run.WordPath) || string.IsNullOrEmpty(run.WordSha256))
            throw new InvalidOperationException("Select a completed report run with Word evidence.");
        ReportFiles.ValidateWord(run.WordPath, run.WordSha256);
        return run;
    }

    private sealed record Row(AnalysisReportRun Run){public override string ToString()=>Run.StartedUtc.ToLocalTime().ToString("g")+" | "+Run.Kind+" | "+Run.State+" | "+Run.Message;}
    private void Reload(){var id=(history.SelectedItem as Row)?.Run.Id;var rows=reports.Load(Reference).Select(x=>new Row(x)).ToArray();history.ItemsSource=rows;history.SelectedItem=rows.FirstOrDefault(x=>x.Run.Id==id)??rows.FirstOrDefault();}
    private AnalysisReportRun Selected()=>(history.SelectedItem as Row)?.Run??throw new InvalidOperationException("Select a report run.");
}

public sealed class ReportEvernoteWindow : Window
{
    public ReportEvernoteWindow(AnalysisReportRun run,IntegrationContext context)
    {
        Title="Publish report to Evernote";Width=790;Height=670;MaxHeight=SystemParameters.WorkArea.Height;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=new SolidColorBrush(Color.FromRgb(25,29,33));Foreground=Brushes.White;FontSize=15;
        var panel=new StackPanel{Margin=new Thickness(24),Background=Background};Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        void Label(string text)=>panel.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,5)});
        Label("PDF: "+run.PdfPath+"\nSHA256: "+run.PdfSha256+"\nChoose the account and notebook, review the note, then publish. Existing publications resume without creating another note.");
        var existing=context.Store.ReportPublication(run.Id);
        var accounts=new ComboBox{ItemsSource=context.Store.Accounts().Where(x=>x.Provider==IntegrationProvider.Evernote&&x.Connected).ToArray(),DisplayMemberPath="Name"};panel.Children.Add(accounts);
        accounts.SelectedItem=(accounts.ItemsSource as IntegrationAccount[])!.FirstOrDefault(x=>x.Id==existing?.AccountId);if(accounts.SelectedItem==null)accounts.SelectedIndex=0;
        var destinations=new ComboBox{DisplayMemberPath="Name",Margin=new Thickness(0,8,0,0)};panel.Children.Add(destinations);
        var load=new Button{Content="Load notebooks",Margin=new Thickness(0,8,0,0),Padding=new Thickness(12,6,12,6)};panel.Children.Add(load);
        Label("Note title");var title=new TextBox{Text=existing?.Operation.Work.Title??run.Object.Name+" — "+run.Kind+" — "+run.StartedUtc.ToLocalTime().ToString("g"),IsReadOnly=existing!=null};panel.Children.Add(title);
        Label(existing==null?"Summary (the engineering reference and PDF checksum are also included)":"Previously reviewed note content (retained while resuming publication)");var summary=new TextBox{Text=existing?.Operation.Work.Description??run.Request.Settings.ResultsSummary+"\n"+run.Request.Settings.Conclusions,IsReadOnly=existing!=null,Height=130,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};panel.Children.Add(summary);
        Label("The selected PDF is uploaded as an attachment. Reporting does not change requirement verification or test results. Configure Evernote in Integrations first if no account is listed.");
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=Brushes.Salmon};panel.Children.Add(status);
        var publish=new Button{Content="Publish / verify existing publication",Margin=new Thickness(0,12,0,0),Padding=new Thickness(12,8,12,8)};panel.Children.Add(publish);
        CancellationTokenSource? current=null;
        accounts.SelectionChanged+=(_,_)=>destinations.ItemsSource=null;
        async Task Perform(Func<Task> action)
        {
            if(current!=null)return;current=new();panel.IsEnabled=false;status.Text="Working…";
            try{await action();}catch(Exception ex){status.Text=ex.Message;}finally{current.Dispose();current=null;panel.IsEnabled=true;}
        }
        load.Click+=async(_,_)=>await Perform(async()=>
        {
            var account=accounts.SelectedItem as IntegrationAccount??throw new InvalidOperationException("Connect Evernote in Integrations first.");
            await using var provider=context.Provider(account);var list=await provider.DestinationsAsync(current!.Token);destinations.ItemsSource=list;
            var saved=context.Store.LoadDestination(run.Object.ProjectId,account.Id);destinations.SelectedItem=list.FirstOrDefault(x=>x.Id==(existing?.DestinationId??saved?.Id))??list.FirstOrDefault();status.Text="Review the notebook and content before publishing.";
        });
        publish.Click+=async(_,_)=>await Perform(async()=>
        {
            var account=accounts.SelectedItem as IntegrationAccount??throw new InvalidOperationException("Select an Evernote account.");
            var destination=destinations.SelectedItem as Destination??throw new InvalidOperationException("Load and select a notebook.");
            await using var provider=context.Provider(account);
            var result=await new ReportPublicationService(context.Store).PublishAsync(run,account,destination,title.Text,summary.Text,(EvernoteWorkProvider)provider,current!.Token);
            status.Text="Published PDF to Evernote. Note: "+result.Note!.Id+". Attachment: "+result.AttachmentId;
        });
        Closing+=(_,e)=>{if(current!=null){current.Cancel();e.Cancel=true;status.Text="Cancellation requested. Wait for the current request before closing.";}};
    }
}
