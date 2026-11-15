using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DWM.Shared.Integrations;
using DWM.Shared.Matlab;
using DWM.Shared.Reporting;
using PDQStudio.Services;

namespace PDQStudio.Tests;

public sealed class AnalysisReportingTests
{
    [Fact] public void OldSettingsGetEmptyReportAssociation()
    {var settings=JsonSerializer.Deserialize<AnalysisSettings>("{}")!;Assert.Equal("",settings.Reports.LiveScriptPath);Assert.False(settings.Reports.RunLiveScript);}
    [Fact] public void AssociationsRoundTripWithAnalysis()
    {using var f=new Fixture();var store=new AnalysesStore(f.Database);var record=store.Create("project","Review","",AnalysisModelType.Simulink);store.Update(record with{Settings=record.Settings with{Reports=f.Settings with{Assumptions="Small deflection",Conclusions="Review required"}}});var loaded=Assert.Single(store.Load("project"));Assert.Equal(f.Settings.LiveScriptPath,loaded.Settings.Reports.LiveScriptPath);Assert.Equal("Small deflection",loaded.Settings.Reports.Assumptions);}
    [Theory][InlineData("relative.mlx")][InlineData("C:\\notebook.txt")][InlineData("C:\\bad\nnotebook.mlx")]
    public void InvalidNotebookPathsAreRejected(string path)=>Assert.Throws<ArgumentException>(()=>new AnalysisReportSettings{LiveScriptPath=path}.Validate());
    [Fact] public void UnknownTemplateIsRejected()=>Assert.Throws<ArgumentException>(()=>new AnalysisReportSettings{Template=(AnalysisReportTemplate)20}.Validate());
    [Fact] public void LongReportSectionIsRejected()=>Assert.Throws<ArgumentException>(()=>new AnalysisReportSettings{Assumptions=new string('x',16001)}.Validate());
    [Fact] public async Task R2011IsRejectedBeforeMatlabStarts()
    {using var f=new Fixture();var calls=0;var service=new AnalysisReportService(_=>{calls++;return f.Session;});await Assert.ThrowsAsync<ArgumentException>(()=>service.GenerateAsync(f.Request,new("R2011a","unused"),f.Root,f.Reports));Assert.Equal(0,calls);}
    [Fact] public async Task SavedOutputExportHasDurableManifestAndHash()
    {using var f=new Fixture();var run=await f.Generate();Assert.Equal("Complete",run.State);Assert.Contains("not executed",run.Message);Assert.Equal(ReportFiles.Hash(run.PdfPath),run.PdfSha256);Assert.Contains(f.Session.Commands,c=>c.Contains("try,")&&c.Contains("pdqGenerateReport"));Assert.DoesNotContain(f.Session.Commands,c=>c.Contains("cd("));Assert.True(File.Exists(Path.Combine(run.Directory,"request.json")));Assert.True(File.Exists(Path.Combine(run.Directory,"result.json")));Assert.Equal(run.Id,Assert.Single(f.Reports.Load(f.Object)).Id);}
    [Fact] public async Task ExplicitRunOptionIsRecorded()
    {using var f=new Fixture();var run=await f.Generate(f.Request with{Settings=f.Settings with{RunLiveScript=true}});Assert.Contains("executed during export",run.Message);Assert.True(run.Request.Settings.RunLiveScript);}
    [Fact] public async Task EachReportHasASeparateOutputDirectory()
    {using var f=new Fixture();var first=await f.Generate();var second=await f.Generate();Assert.NotEqual(first.Directory,second.Directory);Assert.Equal(2,f.Reports.Load(f.Object).Count);}
    [Fact] public async Task MissingOutputIsAnErrorNotAReport()
    {using var f=new Fixture();f.Session.CreatePdf=false;await Assert.ThrowsAsync<IOException>(()=>f.Generate());Assert.Equal("Error",Assert.Single(f.Reports.Load(f.Object)).State);}
    [Fact] public async Task MatlabSentinelPreventsPublishingPartialPdf()
    {using var f=new Fixture();f.Session.Error="No report licence";await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Generate());Assert.Equal("Error",Assert.Single(f.Reports.Load(f.Object)).State);}
    [Fact] public async Task StalePdfIsRejected()
    {using var f=new Fixture();f.Session.Stale=true;await Assert.ThrowsAsync<IOException>(()=>f.Generate());}
    [Fact] public async Task ChangedSourceIsRejected()
    {using var f=new Fixture();f.Session.AfterGenerate=()=>File.AppendAllText(f.Script,"changed");await Assert.ThrowsAsync<IOException>(()=>f.Generate());Assert.Equal("Error",Assert.Single(f.Reports.Load(f.Object)).State);}
    [Fact] public async Task CancelledGenerationIsRecorded()
    {using var f=new Fixture();using var ct=new CancellationTokenSource();ct.Cancel();await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>new AnalysisReportService(_=>f.Session).GenerateAsync(f.Request,new("R2025b","unused"),f.Root,f.Reports,ct.Token));Assert.Equal("Cancelled",Assert.Single(f.Reports.Load(f.Object)).State);}
    [Fact] public async Task AnotherAppCannotReadReportHistory()
    {using var f=new Fixture();await f.Generate();var other=new AnalysisReportStore(f.Database,"RocketSim");Assert.Empty(other.Load(f.Object with{AppId="RocketSim"}));Assert.Throws<ArgumentException>(()=>other.Load(f.Object));}
    [Fact] public async Task SimulinkReportRequiresSavedModel()
    {using var f=new Fixture();await Assert.ThrowsAsync<ArgumentException>(()=>f.Generate(f.Request with{Kind=AnalysisReportKind.SimulinkReport}));}
    [Fact] public async Task FormalReportDoesNotRequireANotebook()
    {using var f=new Fixture();var run=await f.Generate(f.Request with{Kind=AnalysisReportKind.FormalReport,Settings=f.Settings with{LiveScriptPath=""}});Assert.Equal("Complete",run.State);Assert.DoesNotContain(run.Sources,x=>x.Path==f.Script);}
    [Fact] public async Task UnknownPdfTemplateFailsBeforeExecution()
    {using var f=new Fixture();await Assert.ThrowsAsync<FileNotFoundException>(()=>f.Generate(f.Request with{Settings=f.Settings with{PdfTemplatePath=Path.Combine(f.Root,"missing.pdftx")}}));Assert.Empty(f.Session.Commands);}
    [Fact] public void PdfSignatureIsChecked()
    {using var f=new Fixture();var file=Path.Combine(f.Root,"not.pdf");File.WriteAllText(file,"<html>error</html>");Assert.Throws<InvalidDataException>(()=>ReportFiles.ValidatePdf(file));}
    [Fact] public void ChangedPdfCannotBePublished()
    {using var f=new Fixture();var file=Path.Combine(f.Root,"report.pdf");File.WriteAllText(file,"%PDF-1.4\noriginal");var hash=ReportFiles.Hash(file);File.AppendAllText(file,"changed");Assert.Throws<IOException>(()=>ReportFiles.ValidatePdf(file,hash));}
    [Fact] public async Task ImportedPdfPreservesBytesAndDoesNotClaimExecution()
    {using var f=new Fixture();var file=Path.Combine(f.Root,"manual.pdf");File.WriteAllText(file,"%PDF-1.4\nmanual export");var run=await AnalysisReportService.ImportPdfAsync(f.Request,file,f.Reports);Assert.Equal(ReportFiles.Hash(file),run.PdfSha256);Assert.Equal("Complete",run.State);Assert.Contains("not verified",run.Message);Assert.Empty(f.Session.Commands);}
    [Theory][InlineData("http://bucket.s3.amazonaws.com/file")][InlineData("https://localhost/file")][InlineData("https://evernote.com.evil.example/file")][InlineData("https://user@bucket.s3.amazonaws.com/file")]
    public void UntrustedUploadHostsAreRejected(string url)=>Assert.Throws<ProviderException>(()=>SignedPdfUploadTransport.ValidateUrl(new(url)));
    [Fact] public async Task PdfPublicationCreatesOneNoteAndOneAttachment()
    {using var f=new Fixture();var run=await f.Generate();await f.Publish(run);await f.Publish(run);Assert.Equal(1,f.Cloud.Creates);Assert.Equal(1,f.Upload.Sends);var result=f.Integrations.ReportPublication(run.Id)!;Assert.Equal("Complete",result.AttachmentState);Assert.Equal("attachment-1",result.AttachmentId);Assert.Contains(run.PdfSha256,f.Cloud.CreatedBody);}
    [Fact] public async Task MissingAttachmentCapabilityPreventsNoteCreation()
    {using var f=new Fixture();var run=await f.Generate();f.Cloud.SupportUpload=false;await Assert.ThrowsAsync<ProviderException>(()=>f.Publish(run));Assert.Equal(0,f.Cloud.Creates);}
    [Fact] public async Task UnsupportedRequiredUploadFieldPreventsNoteCreation()
    {using var f=new Fixture();var run=await f.Generate();f.Cloud.ExtraRequired=true;await Assert.ThrowsAsync<ProviderException>(()=>f.Publish(run));Assert.Equal(0,f.Cloud.Creates);}
    [Fact] public async Task LostNoteResponseDoesNotCreateAnotherNote()
    {using var f=new Fixture();var run=await f.Generate();f.Cloud.LoseCreate=true;await Assert.ThrowsAsync<HttpRequestException>(()=>f.Publish(run));await Assert.ThrowsAsync<ProviderException>(()=>f.Publish(run));Assert.Equal(1,f.Cloud.Creates);Assert.Equal("Needs review",f.Integrations.ReportPublication(run.Id)!.Operation.State);}
    [Fact] public async Task ReconciledNoteCanFinishItsPdfUpload()
    {using var f=new Fixture();var run=await f.Generate();f.Cloud.LoseCreate=true;await Assert.ThrowsAsync<HttpRequestException>(()=>f.Publish(run));var pub=f.Integrations.ReportPublication(run.Id)!;f.Integrations.Complete(pub.Operation,new("note-1","notebook","Recovered","https://www.evernote.com/note","Note"));await f.Publish(run);Assert.Equal(1,f.Cloud.Creates);Assert.Equal(1,f.Upload.Sends);}
    [Fact] public async Task LostFinalizationResponseCanBeVerifiedWithoutReupload()
    {using var f=new Fixture();var run=await f.Generate();f.Cloud.LoseFinalize=true;await Assert.ThrowsAsync<HttpRequestException>(()=>f.Publish(run));Assert.Equal("NeedsReview",f.Integrations.ReportPublication(run.Id)!.AttachmentState);await f.Publish(run);Assert.Equal(1,f.Cloud.Creates);Assert.Equal(1,f.Upload.Sends);Assert.Equal("Complete",f.Integrations.ReportPublication(run.Id)!.AttachmentState);}
    [Fact] public async Task UnverifiedUploadIsNotAutomaticallyRepeated()
    {using var f=new Fixture();var run=await f.Generate();f.Upload.Fail=true;await Assert.ThrowsAsync<HttpRequestException>(()=>f.Publish(run));await Assert.ThrowsAsync<ProviderException>(()=>f.Publish(run));Assert.Equal(1,f.Upload.Sends);Assert.Equal(1,f.Cloud.Creates);}
    [Fact] public async Task ChangingPublicationTargetIsRejected()
    {using var f=new Fixture();var run=await f.Generate();await f.Publish(run);await using var provider=f.Provider();await Assert.ThrowsAsync<InvalidOperationException>(()=>new ReportPublicationService(f.Integrations).PublishAsync(run,f.Account,new("another","Another"),"Report","summary",provider,default,f.Upload));Assert.Equal(1,f.Cloud.Creates);}
    [Fact] public async Task PublicationPersistsAcrossRestart()
    {using var f=new Fixture();var run=await f.Generate();await f.Publish(run);var store=new IntegrationStore(f.Database,"PDQuick");await using var provider=f.Provider();await new ReportPublicationService(store).PublishAsync(run,f.Account,f.Destination,"Report","summary",provider,default,f.Upload);Assert.Equal(1,f.Cloud.Creates);Assert.Equal(1,f.Upload.Sends);}
    [Fact] public async Task ErrorRunCannotBePublished()
    {using var f=new Fixture();var run=await f.Generate();await Assert.ThrowsAsync<InvalidOperationException>(()=>f.Publish(run with{State="Error"}));Assert.Equal(0,f.Cloud.Creates);}
    [Fact] public async Task WrongAppCannotPublishRun()
    {using var f=new Fixture();var run=await f.Generate();await Assert.ThrowsAsync<ArgumentException>(()=>f.Publish(run with{Object=run.Object with{AppId="RocketSim"}}));Assert.Equal(0,f.Cloud.Creates);}

    [Fact]
    public async Task WordAndPdfEvidenceArePersistedAndPackagedWithTheirHashes()
    {
        using var f = new Fixture();
        var artifact = new ReportArtifact("MATLAB", f.Script, "input review", "Method", "REQ-1", "A",
            ReportFiles.Hash(f.Script), "diagram-1", "Review");
        var request = f.Request with
        {
            Kind = AnalysisReportKind.FormalReport,
            IncludeWord = true,
            Artifacts = [artifact]
        };
        var run = await f.Generate(request);
        var stored = Assert.Single(f.Reports.Load(f.Object));
        Assert.Equal(artifact, Assert.Single(stored.Request.Artifacts!));
        Assert.Equal(ReportFiles.Hash(run.WordPath), stored.WordSha256);
        var packagePath = Path.Combine(f.Root, "evidence.zip");
        AnalysisEvidencePackage.Export(stored, packagePath);
        using (var archive = ZipFile.OpenRead(packagePath))
        {
            Assert.Equal(new[] { "manifest.json", "report.docx", "report.pdf" },
                archive.Entries.Select(entry => entry.FullName).OrderBy(name => name));
            using var manifest = JsonDocument.Parse(archive.GetEntry("manifest.json")!.Open());
            Assert.Equal(run.Id, manifest.RootElement.GetProperty("RunId").GetString());
            Assert.Equal("diagram-1", manifest.RootElement.GetProperty("ArtifactLinks")[0].GetProperty("DiagramId").GetString());
        }
        File.AppendAllText(run.WordPath, "changed");
        Assert.Throws<IOException>(() => AnalysisEvidencePackage.Export(stored, Path.Combine(f.Root, "changed.zip")));
    }

    [Fact]
    public async Task SimulinkReportRetainsItsStructuredSnapshot()
    {
        using var f = new Fixture();
        var model = Path.Combine(f.Root, "fixture.slx");
        File.WriteAllText(model, "mock Simulink model");
        var run = await f.Generate(f.Request with { Kind = AnalysisReportKind.SimulinkReport, SimulinkModelPath = model });
        var stored = Assert.Single(f.Reports.Load(f.Object));
        Assert.Equal(ReportFiles.Hash(run.ModelSnapshotPath), stored.ModelSnapshotSha256);

        var archivePath = Path.Combine(f.Root, "simulink.zip");
        AnalysisEvidencePackage.Export(stored, archivePath);
        using var archive = ZipFile.OpenRead(archivePath);
        Assert.NotNull(archive.GetEntry("model-snapshot.json"));
    }

    [Fact]
    public async Task MissingWordOutputMarksTheRunAsAnError()
    {
        using var f = new Fixture();
        f.Session.CreateWord = false;
        await Assert.ThrowsAsync<IOException>(() => f.Generate(f.Request with
            { Kind = AnalysisReportKind.FormalReport, IncludeWord = true }));
        Assert.Equal("Error", Assert.Single(f.Reports.Load(f.Object)).State);
    }

    [Fact]
    public void ArtifactLinksAreScopedToTheProjectAndRemovedWithTheDocument()
    {
        using var f = new Fixture();
        var documents = new ProjectDocumentsStore(f.Database);
        var documentPath = Path.Combine(f.Root, "description.docx");
        documents.AddTemplated(f.Object.ProjectId, documentPath, "System Design");
        documents.AddTemplated("other-project", documentPath, "System Design");
        documents.AddArtifact(f.Object.ProjectId, documentPath, "MATLAB", f.Script,
            "function", "Method", "REQ-1", "A", null, "");
        var link = Assert.Single(new ProjectDocumentsStore(f.Database).ListArtifacts(f.Object.ProjectId, documentPath));
        Assert.Equal(ReportFiles.Hash(f.Script), link.SourceHash);
        Assert.Empty(documents.ListArtifacts("other-project", documentPath));

        documents.RemoveFromProject(f.Object.ProjectId, documentPath);
        Assert.Empty(documents.ListArtifacts(f.Object.ProjectId, documentPath));
        Assert.Throws<InvalidOperationException>(() => documents.AddArtifact(f.Object.ProjectId,
            documentPath, "MATLAB", f.Script, "", "", "", "", null, ""));
        Assert.Single(documents.ListProject("other-project"));
    }

    [Theory]
    [InlineData("SysMLStateMachineDiagram", ModelPairingKind.StateMachine)]
    [InlineData("Internal Block", ModelPairingKind.InternalBlock)]
    [InlineData("ClassDiagram", ModelPairingKind.Class)]
    [InlineData("Sequence", ModelPairingKind.Sequence)]
    public void PairingKindAcceptsStoredAndNativeNames(string nativeName, ModelPairingKind expected) =>
        Assert.Equal(expected, ModelPairingInspector.Classify(nativeName));

    [Fact]
    public void PairingTargetResolvesAnExactIdAndRejectsAmbiguousPaths()
    {
        ModelPairingTarget[] targets = [new("first", "model:1", "model/State"), new("second", "model:2", "model/State")];
        Assert.Equal(targets[0], ModelPairingInspector.Resolve(targets, "model:1"));
        Assert.Null(ModelPairingInspector.Resolve(targets, "model/State"));
        Assert.Null(ModelPairingInspector.Resolve(targets, "model:3"));
    }

    [Fact]
    public void NativeDiagramRegistrationPreservesItsIdentityAndProjectScope()
    {
        using var f = new Fixture();
        var documents = new ProjectDocumentsStore(f.Database);
        var document = Path.Combine(f.Root, "design.docx");
        var uModel = Path.Combine(f.Root, "design.ump");
        documents.AddTemplated(f.Object.ProjectId, document, "Software Design");
        var id = documents.RegisterPairingDiagram(f.Object.ProjectId, uModel, "native-diagram", "Classes", "ClassDiagram");
        Assert.Equal(id, documents.RegisterPairingDiagram(f.Object.ProjectId, uModel, "native-diagram", "Updated", "ClassDiagram"));
        var diagram = Assert.Single(documents.ListDiagramChoices(f.Object.ProjectId));
        Assert.Equal("Updated", diagram.Title);
        Assert.Equal("native-diagram", diagram.NativeId);
        documents.AddArtifact(f.Object.ProjectId, document, "Simulink", f.Script,
            "software/Monitor", "Design", "", "", diagram, "native-element");
        var saved = Assert.Single(documents.ListArtifacts(f.Object.ProjectId, document));
        Assert.Equal(id, saved.DiagramId);
        Assert.Equal("native-element", saved.DiagramElement);
        using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
            { DataSource = f.Database, Pooling = false }.ToString()))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE OOSEMCreatedDiagrams
                (Id TEXT, Title TEXT, NativeType TEXT, UModelProjectPath TEXT, ProjectId TEXT, Status TEXT);
                INSERT INTO OOSEMCreatedDiagrams VALUES ('oosem', 'State Model', 'State Machine', 'state.ump', 'project', 'Created');
                """;
            command.ExecuteNonQuery();
        }
        Assert.Contains(documents.ListDiagramChoices(f.Object.ProjectId), choice => choice.Id == "oosem");
        Assert.Contains(documents.ListDiagramChoices(f.Object.ProjectId), choice => choice.Id == id);
        Assert.Empty(documents.ListDiagramChoices("another-project"));
        documents.AddTemplated("another-project", document, "Software Design");
        Assert.Throws<InvalidOperationException>(() => documents.AddArtifact("another-project", document, "Simulink",
            f.Script, "software/Monitor", "Design", "", "", diagram, "native-element"));
        Assert.Empty(documents.ListArtifacts("another-project", document));
    }

    [Theory]
    [InlineData("Analysis Notebook", "Analysis")]
    [InlineData("Analysis Report", "Analysis")]
    [InlineData("Mission Needs Analysis", "Missions")]
    [InlineData("System Requirements Specification", "Requirements")]
    [InlineData("As-Is System Analysis", "Systems")]
    [InlineData("Software Design Description", "Designs")]
    [InlineData("Verification & Validation Report", "Simulations")]
    [InlineData("Production Report", "Make")]
    [InlineData("Communications Plan", null)]
    public void DocumentsCreatedFromTemplatesAppearOnTheAssociatedTab(string template, string? section)
    {
        using var f = new Fixture();
        var store = new ProjectDocumentsStore(f.Database);
        var path = Path.Combine(f.Root, "Custom document name.docx");
        store.AddTemplated("project", path, template);
        Assert.Equal(template, Assert.Single(store.ListProject("project")).TemplateName);
        if (section is null)
            Assert.Empty(store.List("project", "Analysis"));
        else
        {
            Assert.Equal(path, Assert.Single(store.List("project", section)).FilePath);
            store.Add("project", section, [path]);
            Assert.Single(store.List("project", section));
            Assert.Empty(store.List("other-project", section));
            store.Remove("project", section, path);
            Assert.Empty(store.List("project", section));
            Assert.Single(store.ListProject("project"));
        }
    }

    [Fact]
    public void ExistingAnalysisNotebooksAreBackfilledOnceWithoutOverridingTabRemoval()
    {
        using var f = new Fixture();
        var path = Path.Combine(f.Root, "Existing notebook.docx");
        using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
            { DataSource = f.Database, Pooling = false }.ToString()))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE ProjectDocuments (ProjectId TEXT NOT NULL, Section TEXT NOT NULL,
                    FilePath TEXT NOT NULL COLLATE NOCASE, PRIMARY KEY (ProjectId, Section, FilePath));
                CREATE TABLE ProjectDocumentTypes (ProjectId TEXT NOT NULL, FilePath TEXT NOT NULL COLLATE NOCASE,
                    TemplateName TEXT NOT NULL, PRIMARY KEY (ProjectId, FilePath));
                INSERT INTO ProjectDocuments VALUES ('project', 'Documents', $path), ('project', 'Missions', $path);
                INSERT INTO ProjectDocumentTypes VALUES ('project', $path, 'analysis notebook');
                """;
            command.Parameters.AddWithValue("$path", path);
            command.ExecuteNonQuery();
        }

        var store = new ProjectDocumentsStore(f.Database);
        Assert.Equal(path, Assert.Single(store.List("project", "Analysis")).FilePath);
        Assert.Single(store.List("project", "Missions"));
        Assert.Single(store.ListProject("project"));
        store.Remove("project", "Analysis", path);
        Assert.Empty(new ProjectDocumentsStore(f.Database).List("project", "Analysis"));
        Assert.Single(store.ListProject("project"));
    }

    [Fact]
    public void WordEvidenceIsLinkedToAnalysisAndNotifiesAfterSaving()
    {
        using var f = new Fixture();
        var store = new ProjectDocumentsStore(f.Database);
        var path = Path.Combine(f.Root, "report.docx");
        var notifications = 0;
        ProjectDocumentsStore.LinksChanged += Observe;
        try { store.AddAnalysisEvidence("project", path); }
        finally { ProjectDocumentsStore.LinksChanged -= Observe; }

        Assert.Equal(1, notifications);
        Assert.Equal(path, Assert.Single(store.ListProject("project")).FilePath);

        void Observe(string database, string project)
        {
            if (database != f.Database || project != "project") return;
            notifications++;
            Assert.Equal(path, Assert.Single(new ProjectDocumentsStore(database).List(project, "Analysis")).FilePath);
        }
    }

    private sealed class Fixture:IDisposable
    {
        public string Root=Path.Combine(Path.GetTempPath(),"pdq-report-"+Guid.NewGuid().ToString("N"));
        public string Script=>Path.Combine(Root,"calculation's.mlx");public string Database=>Path.Combine(Root,"app.db");
        public ObjectReference Object=new("PDQuick","project","Analysis","analysis","Wing review");
        public AnalysisReportSettings Settings=>new(){LiveScriptPath=Script,OutputDirectory=Root};
        public AnalysisReportRequest Request=>new(Object,"Example",AnalysisReportKind.LiveScriptPdf,Settings);
        public AnalysisReportStore Reports;public IntegrationStore Integrations;public FakeMatlab Session=new();public FakeCloud Cloud=new();public FakeUpload Upload=new();
        public IntegrationAccount Account;public Destination Destination=new("notebook","Engineering");
        public Fixture(){Directory.CreateDirectory(Root);File.WriteAllText(Script,"saved live script");File.WriteAllText(Path.Combine(Root,"pdqGenerateReport.m"),"% helper fixture");Reports=new(Database,"PDQuick");Integrations=new(Database,"PDQuick");Account=Integrations.SaveAccount(IntegrationProvider.Evernote,new("evernote","Evernote"));}
        public Task<AnalysisReportRun> Generate(AnalysisReportRequest? request=null)=>new AnalysisReportService(_=>Session).GenerateAsync(request??Request,new("R2025b","unused"),Root,Reports);
        public EvernoteWorkProvider Provider()=>new(new SecretStore(),"key","test",session:Cloud);
        public async Task<ReportPublication> Publish(AnalysisReportRun run){await using var provider=Provider();Cloud.ExpectedHash=run.PdfSha256;return await new ReportPublicationService(Integrations).PublishAsync(run,Account,Destination,"Report","Review",provider,default,Upload);}
        public void Dispose()=>Directory.Delete(Root,true);
    }
    private sealed class FakeMatlab:IMatlabSession
    {
        public List<string> Commands=[];public bool CreatePdf=true,CreateWord=true,Stale;public string Error="";public Action? AfterGenerate;
        public bool IsAttachedToExistingInstance=>false;
        public string Execute(string command)
        {
            Commands.Add(command);var match=Regex.Match(command,"pdqGenerateReport\\('((?:''|[^'])*)'\\)");
            if(match.Success){var run=IntegrationJson.Read<AnalysisReportRun>(File.ReadAllText(match.Groups[1].Value.Replace("''","'")));if(CreatePdf){File.WriteAllText(run.PdfPath,"%PDF-1.4\nreport fixture\n%%EOF");if(Stale)File.SetLastWriteTimeUtc(run.PdfPath,DateTime.UtcNow.AddDays(-1));}
                if (CreateWord && !string.IsNullOrEmpty(run.WordPath))
                {
                    using var archive = ZipFile.Open(run.WordPath, ZipArchiveMode.Create);
                    archive.CreateEntry("[Content_Types].xml");
                    archive.CreateEntry("word/document.xml");
                }
                if (!string.IsNullOrEmpty(run.ModelSnapshotPath))
                    File.WriteAllText(run.ModelSnapshotPath, """{"Solver":"FixedStepDiscrete","Blocks":[]}""");
                AfterGenerate?.Invoke();
            }
            return "";
        }
        public string GetCharArray(string variableName)=>variableName==MatlabStageService.ErrorSentinel?Error:"2025b";
        public void Dispose(){}
    }
    private sealed class SecretStore:ISecretStore{public string? Read(string key)=>null;public void Write(string key,string value){}public void Delete(string key){}}
    private sealed class FakeUpload:IPdfUploadTransport
    {public int Sends;public bool Fail;public Task PutAsync(Uri url,IReadOnlyDictionary<string,string> headers,byte[] pdf,CancellationToken ct){Sends++;Assert.StartsWith("%PDF-",Encoding.ASCII.GetString(pdf));return Fail?Task.FromException(new HttpRequestException("Lost upload")):Task.CompletedTask;}}
    private sealed class FakeCloud:IEvernoteToolSession
    {
        public int Creates;public bool SupportUpload=true,ExtraRequired,LoseCreate,LoseFinalize,Attached;public string CreatedBody="",ExpectedHash="";
        private static JsonElement Json(object data)=>JsonSerializer.SerializeToElement(data);
        public Task<IReadOnlyDictionary<string,JsonElement>> SchemasAsync(CancellationToken ct)
        {
            var fields=new Dictionary<string,object>{{"note_id",new{type="string"}},{"filename",new{type="string"}},{"mime_type",new{type="string"}},{"size",new{type="integer"}},{"md5",new{type="string"}},{"upload_id",new{type="string"}}};
            var tools=new Dictionary<string,JsonElement>{{"create_note",Json(new{properties=new{title=new{},content=new{},notebook_id=new{}},required=new[]{"title","content","notebook_id"}})},{"get_note",Json(new{properties=new{note_id=new{}},required=new[]{"note_id"}})}};
            if(SupportUpload){tools["start_attachment_upload"]=Json(new{properties=fields,required=ExtraRequired?new[]{"filename","unsupported"}:new[]{"filename"}});tools["finalize_attachment"]=Json(new{properties=fields,required=new[]{"note_id","upload_id"}});}return Task.FromResult<IReadOnlyDictionary<string,JsonElement>>(tools);
        }
        public Task<JsonElement> CallAsync(string name,IReadOnlyDictionary<string,object?> args,CancellationToken ct)
        {
            if(name=="create_note"){Creates++;CreatedBody=(string)args["content"]!;if(LoseCreate)throw new HttpRequestException("Lost response");return Task.FromResult(Json(new{id="note-1",title="Report",notebook_id="notebook"}));}
            if(name=="start_attachment_upload")return Task.FromResult(Json(new{upload_id="upload-1",upload_url="https://bucket.s3.amazonaws.com/report?signature=sample",method="PUT"}));
            if(name=="finalize_attachment"){Attached=true;if(LoseFinalize)throw new HttpRequestException("Lost response");return Task.FromResult(Json(new{attachment_id="attachment-1"}));}
            if(name=="get_note")return Task.FromResult(Json(new{id="note-1",attachments=Attached?new[]{new{attachment_id="attachment-1",sha256=ExpectedHash}}:Array.Empty<object>()}));
            throw new InvalidOperationException(name);
        }
        public ValueTask DisposeAsync()=>ValueTask.CompletedTask;
    }
}
