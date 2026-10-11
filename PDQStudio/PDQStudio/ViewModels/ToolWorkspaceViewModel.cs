// ToolWorkspaceViewModel.cs
// Backs the one workspace window, for whichever tool it was opened on.
//
// ONE WINDOW, NOT SIX. The verbs are the same everywhere -- Create, Edit, Run, plus the run
// history -- so six windows would be six XAML files kept in sync by hand, and adding FEMAP
// would have made it seven. The tool-specific part is data (ToolWorkspaceModel) and the
// window renders whatever it is handed.

using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DWM.Shared.Matlab;
using DWM.Shared.Tooling;
using DWM.Shared.Tooling.Fea;

namespace PDQStudio.ViewModels
{
    public sealed partial class ToolWorkspaceViewModel : ObservableObject
    {
        public ToolWorkspaceModel Model { get; }

        [ObservableProperty] private string _statusMessage = string.Empty;
        [ObservableProperty] private bool _isBusy;

        public ObservableCollection<ToolRun> Runs { get; } = new();

        public string Title => Model.Title;
        public string RunLabel => IsMatlab ? "Open Selected in MATLAB" : Model.RunLabel;
        public string Subtitle => Model.Subtitle;
        public string AccentColor => Model.AccentColor;
        public string? KnownLimitation => IsMatlab ? "R2011a remains the default. Choose and save a release for this project. Test model compatibility before saving older models in R2025b." : Model.KnownLimitation;
        public bool HasLimitation => !IsFusion && !string.IsNullOrWhiteSpace(KnownLimitation);

        public string ArtifactLabel => (IsUModel ? UModelProjectPath : IsFemap ? SelectedFemapModel?.Path ?? Model.ArtifactPath : Model.ArtifactPath) ?? "No artifact configured for this stage";

        public string AvailabilityLabel => Model.Availability switch
        {
            ToolAvailability.NotFound  => "Not found on this machine",
            ToolAvailability.Found     => Model.Kind == ToolKind.BatchExecutable
                                          ? "Found on disk (a batch tool can report no more than this)"
                                          : "Installed",
            ToolAvailability.Running   => "Running",
            ToolAvailability.Connected => "Connected",
            _                          => "Not checked"
        };

        // Tooltips carry the reason a button is disabled. A greyed-out control that will not
        // say why is the same defect as a button that silently does nothing.
        public string? CreateTooltip => IsFemap ? "Create a FEMAP model record and make it the current file." : Model.WhyNot(ToolAction.Create);
        public string? EditTooltip => IsFemap
            ? SelectedFemapModel is { Exists: true } model ? $"Open {model.Name} in FEMAP" : "The current FEMAP file is not on disk yet."
            : IsFusion
            ? SelectedFusionProject is { } project ? $"Open {project.Name} in Fusion" : "Select a Fusion project in Contents."
            :
            SelectedNode is { Exists: true, Path: not null } n
                ? $"Open {System.IO.Path.GetFileName(n.Path)}"
                : SelectedNode is { IsMissing: true } m
                    ? $"{System.IO.Path.GetFileName(m.Path)} is not on disk."
                    : Model.WhyNot(ToolAction.Edit);
        public string? RunTooltip => IsMatlab ? "Select a model in Contents to open it in the chosen MATLAB release." : Model.WhyNot(ToolAction.Run);

        /// <summary>
        /// This stage's contents: the artifact it works on, the results beside it, and this
        /// session's runs. One root, because TreeView binds to a sequence.
        /// </summary>
        public ObservableCollection<WorldTreeNode> Tree { get; } = new();

        /// <summary>
        /// The tree row the verbs act on. Set from the view, because TreeView.SelectedItem is
        /// read-only in WPF and cannot be bound.
        ///
        /// Null is the ordinary state, not an error -- nothing selected means Edit falls back
        /// to the stage's configured artifact, which is what it did before the tree existed.
        /// </summary>
        [ObservableProperty] private WorldTreeNode? _selectedNode;

        /// <summary>
        /// The file Edit will open: the selected row when it names one, otherwise the stage's
        /// own artifact. Notes and Run rows name no file and therefore fall through.
        /// </summary>
        public string? EditTarget => IsFemap ? SelectedFemapModel?.Path ?? Model.ArtifactPath :
            SelectedNode?.Path is { Length: > 0 } p ? p : Model.ArtifactPath;

        partial void OnSelectedNodeChanged(WorldTreeNode? value)
        {
            OnPropertyChanged(nameof(UModelProjectPath));
            OnPropertyChanged(nameof(ArtifactLabel));
            CreateSysmlDiagramCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(EditTarget));
            OnPropertyChanged(nameof(EditTooltip));
            EditCommand.NotifyCanExecuteChanged();
            AddUModelToProjectCommand.NotifyCanExecuteChanged();
        }

        public bool ShowWorkspaceDetails => !IsFusion;
        public bool ShowFileTree => !IsFusion && !IsMatlab && !IsUModel && !IsFemap;
        public bool ShowRunButton => ShowWorkspaceDetails && !IsUModel;
        public int ContentsColumnSpan => IsFusion ? 3 : 1;
        private readonly Services.FusionProjectStore _fusionProjectStore;
        private Services.SavedFusionProject? _pendingFusionProject;
        public ObservableCollection<Services.SavedFusionProject> FusionProjects { get; } = new();
        [ObservableProperty] private bool _hasPendingFusionSave;
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(EditCommand))]
        [NotifyPropertyChangedFor(nameof(EditTooltip))]
        private Services.SavedFusionProject? _selectedFusionProject;

        partial void OnSelectedFusionProjectChanged(Services.SavedFusionProject? value)
        {
            if (!IsFusion || value is null || value.ProjectId != _matlabProjectId) return;
            try { _fusionProjectStore.SetCurrent(value); }
            catch (Exception ex) { FusionProjectStatus = "Could not remember the current Fusion project: " + ex.Message; }
        }

        [RelayCommand]
        private void RetryFusionSave()
        {
            if (_pendingFusionProject is null) return;
            try
            {
                _fusionProjectStore.Save(_pendingFusionProject);
                SelectedFusionProject = _pendingFusionProject;
                FusionProjectStatus = $"Created {_pendingFusionProject.Name} in {_pendingFusionProject.Hub} and saved to PD Quick.";
                _pendingFusionProject = null;
                HasPendingFusionSave = false;
                RefreshTree();
            }
            catch (Exception ex)
            {
                FusionProjectStatus = $"The project exists in Fusion, but saving to PD Quick failed: {ex.Message} Use Retry Save before closing this window.";
            }
            CreateFusionProjectCommand.NotifyCanExecuteChanged();
        }

        public bool IsFusion => Model.ToolId == ToolRegistry.Fusion;
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(CreateFusionProjectCommand))]
        private string _fusionProjectName = string.Empty;
        [ObservableProperty] private string _fusionProjectDescription = string.Empty;
        [ObservableProperty] private string _fusionProjectStatus = string.Empty;
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(CreateFusionProjectCommand))]
        private bool _isCreatingFusionProject;

        private bool CanCreateFusionProject() =>
            IsFusion && !HasPendingFusionSave && !IsBusy && !IsCreatingFusionProject && !string.IsNullOrWhiteSpace(FusionProjectName);

        [RelayCommand(CanExecute = nameof(CanCreateFusionProject))]
        private async Task CreateFusionProjectAsync()
        {
            if (!CanCreateFusionProject()) return;
            IsCreatingFusionProject = true;
            IsBusy = true;
            FusionProjectStatus = "Creating project in Fusion...";
            try
            {
                using var runner = new global::Fusion.Scripting.FusionPythonHttpRunner();
                var service = new DWM.Shared.Tooling.Cad.FusionProjectService(runner);
                var description = FusionProjectDescription;
                var project = await service.CreateAsync(FusionProjectName, description);
                _pendingFusionProject = new(_matlabProjectId, project.Id, project.Name,
                    description, project.Hub, DateTimeOffset.UtcNow.ToString("O"));
                HasPendingFusionSave = true;
                RetryFusionSave();
                FusionProjectName = string.Empty;
                FusionProjectDescription = string.Empty;
            }
            catch (Exception ex) { FusionProjectStatus = ex.Message; }
            finally { IsCreatingFusionProject = false; IsBusy = false; }
        }

        public bool IsUModel => Model.ToolId == ToolRegistry.UModel;
        public bool IsFemap => Model.ToolId == ToolRegistry.Femap;
        private SysML.SysmlDiagramCreator _diagramCreator = new();
        private string? _diagramProjectPath;
        public IReadOnlyList<SysML.SysmlDiagramKind> SysmlDiagramTypes => SysML.SysmlDiagramCreator.Kinds;
        public string? UModelProjectPath => IsUModel && SelectedNode?.Path is { } path &&
            Path.GetExtension(path).Equals(".ump", StringComparison.OrdinalIgnoreCase)
                ? path : _createdUModelProjectPath ?? Model.ArtifactPath;
        [ObservableProperty] private string _diagramTitle = string.Empty;

        private bool CanCreateSysmlDiagram() => IsUModel && !IsBusy && !string.IsNullOrWhiteSpace(UModelProjectPath);

        [RelayCommand(CanExecute = nameof(CanCreateSysmlDiagram))]
        private async Task CreateSysmlDiagramAsync(SysML.SysmlDiagramKind? kind)
        {
            if (kind is null || !CanCreateSysmlDiagram()) return;
            IsBusy = true;
            CreateSysmlDiagramCommand.NotifyCanExecuteChanged();
            StatusMessage = $"Creating {kind.Label} diagram in UModel...";
            // Allow the busy state to render, then retain the WPF STA for UModel's COM calls.
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            try
            {
                var target = UModelProjectPath!;
                if (!string.Equals(_diagramProjectPath, target, StringComparison.OrdinalIgnoreCase))
                {
                    _diagramCreator.Dispose();
                    _diagramCreator = new SysML.SysmlDiagramCreator();
                    _diagramProjectPath = target;
                }
                var name = _diagramCreator.Create(target, kind, DiagramTitle);
                StatusMessage = $"Created {name}. Saved to {UModelProjectPath}. Edit the diagram in UModel.";
                RefreshTree();
            }
            catch (Exception ex) { StatusMessage = "Could not create diagram: " + ex.Message; }
            finally { IsBusy = false; CreateSysmlDiagramCommand.NotifyCanExecuteChanged(); }
        }

        private readonly Services.SimulinkModelStore _simulinkStore = new();
        public ObservableCollection<Services.SimulinkModelEntry> SimulinkModels { get; } = new();
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(RunCommand))]
        private Services.SimulinkModelEntry? _selectedSimulinkModel;

        [RelayCommand]
        private void AddSimulinkModel()
        {
            var dialog = new Views.AddSimulinkModelWindow(_simulinkStore, _matlabProjectId);
            dialog.Owner = System.Windows.Application.Current.Windows.OfType<System.Windows.Window>()
                .FirstOrDefault(w => ReferenceEquals(w.DataContext, this));
            if (dialog.ShowDialog() != true) return;
            RefreshTree();
            SelectedSimulinkModel = SimulinkModels.FirstOrDefault(m =>
                string.Equals(m.FilePath, dialog.AddedFilePath, StringComparison.OrdinalIgnoreCase));
            StatusMessage = $"Added {Path.GetFileNameWithoutExtension(dialog.AddedFilePath)} to the database.";
        }
        private void RefreshSimulinkModels()
        {
            try
            {
                var selected = SelectedSimulinkModel?.FilePath;
                var folder = Model.ProjectRoot;
                var localGui = Path.Combine(folder, "wtGui.m");
                var gui = File.Exists(localGui) ? localGui :
                    @"C:\DreamWorldMaker\Repos\DWM_Dev\Models\Simulink\MVP_WindTurbine\wtGui.m";
                _simulinkStore.Register(_matlabProjectId, gui);
                if (Directory.Exists(folder))
                    foreach (var path in Directory.EnumerateFiles(folder))
                        if (Path.GetExtension(path).ToLowerInvariant() is ".mdl" or ".slx")
                            _simulinkStore.Register(_matlabProjectId, path);
                if (Model.ArtifactPath is { } artifact && File.Exists(artifact)
                    && Path.GetExtension(artifact).ToLowerInvariant() is ".mdl" or ".slx")
                    _simulinkStore.Register(_matlabProjectId, artifact);
                var rows = _simulinkStore.Load(_matlabProjectId);
                SimulinkModels.Clear();
                foreach (var row in rows) SimulinkModels.Add(row);
                SelectedSimulinkModel = rows.FirstOrDefault(m => m.FilePath == selected);
            }
            catch (Exception ex) { StatusMessage = "Could not load Simulink models: " + ex.Message; }
        }

        public bool IsMatlab => Model.ToolId == ToolRegistry.Matlab;
        public IReadOnlyList<string> MatlabReleases => MatlabInstallation.Releases;
        private readonly MatlabSelectionStore _matlabStore = new();
        private readonly string _matlabProjectId;
        [ObservableProperty] private string _matlabRelease = "R2011a";
        [ObservableProperty] private string _matlabExecutablePath = MatlabInstallation.ForRelease("R2011a").ExecutablePath;
        [ObservableProperty] private bool _isCheckingMatlab;
        public bool MatlabControlsEnabled => !IsBusy && !IsCheckingMatlab;
        partial void OnIsBusyChanged(bool value)
        {
            ImportGeometryCommand.NotifyCanExecuteChanged();
            CreateUModelProjectCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(MatlabControlsEnabled));
            CreateFusionProjectCommand.NotifyCanExecuteChanged();
            CreateSysmlDiagramCommand.NotifyCanExecuteChanged();
            CreateCommand.NotifyCanExecuteChanged();
            EditCommand.NotifyCanExecuteChanged();
            AddUModelToProjectCommand.NotifyCanExecuteChanged();
            RunCommand.NotifyCanExecuteChanged();
        }
        partial void OnIsCheckingMatlabChanged(bool value)
        {
            CreateUModelProjectCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(MatlabControlsEnabled));
            RunCommand.NotifyCanExecuteChanged();
        }
        partial void OnMatlabReleaseChanged(string value) => MatlabExecutablePath = MatlabInstallation.ForRelease(value).ExecutablePath;
        private MatlabInstallation SaveMatlabSelection()
        {
            var selected = new MatlabInstallation(MatlabRelease, MatlabExecutablePath.Trim());
            _matlabStore.Save(_matlabProjectId, selected);
            return selected;
        }
        [RelayCommand]
        private void SaveMatlabSettings()
        {
            try { SaveMatlabSelection(); StatusMessage = $"Saved MATLAB {MatlabRelease} for this project."; }
            catch (Exception ex) { StatusMessage = ex.Message; }
        }
        [RelayCommand]
        private async Task CheckMatlabAsync()
        {
            IsCheckingMatlab = true;
            StatusMessage = $"Connecting to MATLAB {MatlabRelease}...";
            try
            {
                var selected = SaveMatlabSelection();
                StatusMessage = await Task.Run(() =>
                {
                    using var session = new MatlabComSession(allowLaunch: true, progId: selected.ProgId);
                    selected.VerifySession(session);
                    session.Execute("pdq_toolbox_check = ''; pdq_toolbox_check = sprintf('Simulink installed=%d, license test=%d; Simscape installed=%d, license test=%d; UAV Toolbox installed=%d, license test=%d; Mapping Toolbox installed=%d, license test=%d', ~isempty(ver('simulink')), license('test','SIMULINK'), ~isempty(ver('simscape')), license('test','Simscape'), ~isempty(ver('uav')), license('test','UAV_Toolbox'), ~isempty(ver('map')), license('test','MAP_Toolbox'));");
                    var report = session.GetCharArray("pdq_toolbox_check");
                    if (string.IsNullOrWhiteSpace(report)) throw new MatlabStageException("MATLAB did not return a toolbox report.");
                    return $"Connected to {selected.Release}. " + report
                        + " (1=yes, 0=no). License tests do not guarantee checkout availability.";
                });
            }
            catch (Exception ex) { StatusMessage = "MATLAB check failed: " + ex.Message; }
            finally { IsCheckingMatlab = false; }
        }
        private readonly ToolRegistry _registry = new();

        public ToolWorkspaceViewModel(ToolWorkspaceModel model, string? projectId = null, Services.FusionProjectStore? fusionProjectStore = null, Services.SysMlStore? sysMlStore = null, string? projectName = null, Action<string>? createUModelProject = null, Action<string>? openUModelProject = null)
        {
            Model = model ?? throw new ArgumentNullException(nameof(model));
            _fusionProjectStore = fusionProjectStore ?? new();
            _workspaceSysMlStore = sysMlStore ?? new();
            _umodelParentProjectId = projectId;
            _umodelParentProjectName = projectName;
            _createUModelProject = createUModelProject;
            _openUModelProject = openUModelProject;
            _matlabProjectId = projectId ?? model.ProjectRoot;
            if (IsMatlab)
            {
                try
                {
                    var selected = _matlabStore.Load(_matlabProjectId);
                    _matlabRelease = selected.Release;
                    _matlabExecutablePath = selected.ExecutablePath;
                }
                catch (Exception ex) { StatusMessage = "Could not load MATLAB settings: " + ex.Message; }
            }
            foreach (var run in model.Runs) Runs.Add(run);
            RefreshTree();
        }

        /// <summary>
        /// Re-read this stage's files from disk.
        ///
        /// CALLED AFTER EVERY RUN, which is the point of having it here rather than only on
        /// the world view: a MYSTRAN solve writes .f06, .ERR and .op2 beside the deck, and the
        /// window that just ran it is exactly where someone looks for them. A tree that still
        /// showed the pre-run state would be the FEMAP Model Info problem rebuilt in our own
        /// UI -- the work succeeded, the view kept the old picture, and the gap between them
        /// read as failure.
        /// </summary>
        [RelayCommand]
        public void RefreshTree()
        {
            if (IsMatlab) { RefreshSimulinkModels(); return; }
            if (IsFemap) { RefreshFemapModels(); return; }
            if (IsFusion)
            {
                try
                {
                    var selected = SelectedFusionProject;
                    var projects = _fusionProjectStore.Load(_matlabProjectId);
                    var current = _fusionProjectStore.LoadCurrent(_matlabProjectId);
                    FusionProjects.Clear();
                    foreach (var project in projects) FusionProjects.Add(project);
                    SelectedFusionProject = projects.FirstOrDefault(p => p.FusionId == selected?.FusionId)
                        ?? projects.FirstOrDefault(p => p.FusionId == current?.FusionId)
                        ?? projects.FirstOrDefault();
                    StatusMessage = projects.Count == 0 ? "No Fusion projects saved in PD Quick yet." : string.Empty;
                }
                catch (Exception ex) { StatusMessage = "Could not load saved Fusion projects: " + ex.Message; }
                return;
            }
            var selectedUModelPath = IsUModel ? SelectedNode?.Path : null;
            Tree.Clear();
            Tree.Add(WorldTreeBuilder.BuildForWorkspace(Model, _registry, Runs));
            AddSavedUModelProjectsToContents();
            if (IsUModel)
            {
                UModelContents.Clear();
                foreach (var node in Tree.SelectMany(n => n.Descendants())
                    .Where(n => n.Path is { } path && Path.GetExtension(path).Equals(".ump", StringComparison.OrdinalIgnoreCase))
                    .DistinctBy(n => n.Path, StringComparer.OrdinalIgnoreCase))
                    UModelContents.Add(node);
                SelectedNode = UModelContents.FirstOrDefault(n =>
                    string.Equals(n.Path, selectedUModelPath, StringComparison.OrdinalIgnoreCase));
            }
        }

        /// <summary>
        /// Whether the stage's artifact is on disk RIGHT NOW.
        ///
        /// Deliberately not <c>Model.ArtifactExists</c>, which was captured when the tile was
        /// built. That was accurate enough for a static tile and became wrong the moment this
        /// window could create the file itself: Create would write the deck and then stay
        /// enabled, because the snapshot still said the file was absent.
        /// </summary>
        private bool ArtifactOnDisk =>
            Model.ArtifactPath is { Length: > 0 } p && File.Exists(p);

        private bool CanCreate() => IsFemap ? !IsBusy :
            !IsUModel && !IsBusy && Model.ArtifactPath is { Length: > 0 } && !ArtifactOnDisk;

        /// <summary>
        /// Enabled when a SELECTED FILE EXISTS, or when the stage's own artifact does.
        ///
        /// The selection widens this deliberately: without the first clause a solve's .f06
        /// could be selected, sit there plainly present, and the button would stay greyed out
        /// -- a control refusing to do the thing the row in front of it obviously means.
        /// </summary>
        private bool CanEdit() => IsFemap ? !IsBusy && SelectedFemapModel?.Exists == true : IsUModel ? CanEditUModelProject() : IsFusion ? !IsBusy && SelectedFusionProject is not null :
            !IsBusy &&
            (SelectedNode?.Exists == true
             || (Model.Kind != ToolKind.FileOnly
                 && Model.Availability != ToolAvailability.NotFound
                 && ArtifactOnDisk));

        private bool CanRun() => !IsBusy && !IsCheckingMatlab && (IsMatlab ? SelectedSimulinkModel is not null : Model.CanRun);

        [RelayCommand(CanExecute = nameof(CanCreate))]
        private void Create()
        {
            if (IsFemap) { ShowCreateFemapModel(); return; }
            var target = Model.ArtifactPath;
            if (string.IsNullOrWhiteSpace(target))
            {
                StatusMessage = "This stage has no artifact path configured, so there is nothing to create.";
                return;
            }

            // CHECKED AGAIN HERE, not trusted from CanCreate. That gate is UI state evaluated
            // whenever WPF felt like it; the file could have arrived since. Overwriting
            // somebody's deck with a template would be the single most destructive thing this
            // application could do, so it is refused on the evidence rather than on a flag.
            if (File.Exists(target))
            {
                StatusMessage = $"{Path.GetFileName(target)} already exists. Use Edit, or delete it first.";
                RefreshTree();
                return;
            }

            var template = ArtifactTemplates.For(target);
            if (template is null)
            {
                // NO TEMPLATE IS A DECISION, NOT A GAP, and the message says which. A .slx is a
                // zip archive and a .f3d is a proprietary binary -- writing an invalid one and
                // calling it a template would produce a file that exists, opens as corrupt, and
                // sends someone hunting for the fault in their tool.
                var ext = Path.GetExtension(target);
                var owner = ArtifactTemplates.ToolsWithoutTemplates.TryGetValue(ext, out var o)
                    ? o
                    : Model.Title.Split('/')[^1].Trim();

                StatusMessage =
                    $"No template exists for {ext}, and that is deliberate: only {owner} can write " +
                    $"a valid one, and an invalid file dressed up as a template would be worse " +
                    $"than none.\n\nCreate it there and save it to:\n{target}";
                return;
            }

            try
            {
                var folder = Path.GetDirectoryName(Path.GetFullPath(target));
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);

                File.WriteAllText(target, template.Render(Path.GetFileNameWithoutExtension(target)));

                StatusMessage =
                    $"Created {Path.GetFileName(target)}.\n{template.Description}";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                StatusMessage = $"Could not create {target}: {ex.Message}";
            }
            finally
            {
                // The new node appears here, and the buttons re-evaluate around it: Create
                // becomes unavailable because the file now exists, Edit becomes available
                // because it does.
                RefreshTree();
                CreateCommand.NotifyCanExecuteChanged();
                EditCommand.NotifyCanExecuteChanged();
            AddUModelToProjectCommand.NotifyCanExecuteChanged();
            }
        }

        [RelayCommand(CanExecute = nameof(CanEdit))]
        private async Task EditAsync()
        {
            if (!CanEdit()) return;
            if (IsUModel) { EditSelectedUModelProject(); return; }
            if (IsFusion)
            {
                var selected = SelectedFusionProject!;
                IsBusy = true;
                StatusMessage = $"Opening {selected.Name} in Fusion...";
                try
                {
                    using var runner = new global::Fusion.Scripting.FusionPythonHttpRunner();
                    var service = new DWM.Shared.Tooling.Cad.FusionProjectService(runner);
                    await service.OpenAsync(selected.FusionId);
                    var popup = new Views.FusionEditProjectWindow(new FusionEditProjectViewModel(selected));
                    popup.Owner = System.Windows.Application.Current.Windows.OfType<System.Windows.Window>()
                        .FirstOrDefault(w => ReferenceEquals(w.DataContext, this));
                    popup.Show();
                    StatusMessage = $"Opened {selected.Name} in Fusion's Data Panel.";
                }
                catch (Exception ex) { StatusMessage = ex.Message; }
                finally { IsBusy = false; }
                return;
            }
            // EDIT MEANS LAUNCH THE OWNING APPLICATION. PDQStudio does not edit these formats
            // and should not try to -- the shell association is what knows which app owns a
            // .bdf, a .slx or an .f3d.
            //
            // OPENS WHATEVER IS SELECTED, falling back to the stage's artifact when nothing
            // is. That is the point of the tree being here: a MYSTRAN run leaves a .f06 and an
            // .ERR beside the deck, and reading those is the normal next step after a solve --
            // being able to open only the deck would make the tree a display case.
            var target = EditTarget;

            if (string.IsNullOrWhiteSpace(target))
            {
                StatusMessage = "Nothing to open. Select a file in Contents, or configure this stage's artifact.";
                return;
            }

            if (IsFemap && IsNastranDeck(target))
            {
                IsBusy = true;
                EditCommand.NotifyCanExecuteChanged();
                StatusMessage = $"Opening {Path.GetFileName(target)} in FEMAP...";
                try
                {
                    // Keep the interactive COM handoff on WPF's STA thread.
                    var call = new FemapModelEditor(
                        () => new FemapComSession(allowLaunch: true)).Open(target);
                    StatusMessage = $"Opened {Path.GetFileName(target)} in FEMAP for editing.";
                }
                catch (Exception ex)
                {
                    StatusMessage = $"Could not open {target} in FEMAP: {ex.Message}";
                }
                finally
                {
                    IsBusy = false;
                    EditCommand.NotifyCanExecuteChanged();
                }
                return;
            }

            try
            {
                if (IsMatlab)
                {
                    var selected = SaveMatlabSelection();
                    var start = new ProcessStartInfo(selected.ExecutablePath) { UseShellExecute = false };
                    start.ArgumentList.Add("-r");
                    start.ArgumentList.Add($"assert(strcmp(version('-release'),'{selected.Release[1..]}'),'Wrong MATLAB release'); open({MatlabStageService.MatlabLiteral(target)});");
                    Process.Start(start);
                }

                else Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                StatusMessage = $"Opened {Path.GetFileName(target)} in its associated application.";
            }
            catch (Exception ex)
            {
                StatusMessage =
                    $"Could not open {target}: {ex.Message}\n" +
                    "If Windows has no association for this extension, open it from the tool itself.";
            }
        }

        private static bool IsNastranDeck(string path)
        {
            var extension = Path.GetExtension(path);
            return extension.Equals(".dat", StringComparison.OrdinalIgnoreCase) ||
                   extension.Equals(".bdf", StringComparison.OrdinalIgnoreCase) ||
                   extension.Equals(".nas", StringComparison.OrdinalIgnoreCase);
        }

        [RelayCommand(CanExecute = nameof(CanRun))]
        private async Task RunAsync()
        {
            IsBusy = true;
            RunCommand.NotifyCanExecuteChanged();
            StatusMessage = $"Running {Model.Title}…";

            try
            {
                switch (Model.ToolId)
                {
                    case ToolRegistry.Mystran:
                        await RunMystranAsync();
                        break;

                    case ToolRegistry.Matlab:
                        await OpenMatlabGuiAsync();
                        break;

                    case ToolRegistry.Femap:
                        OpenInFemap();
                        break;

                    case ToolRegistry.Unreal:
                        await LaunchUnrealBuildAsync();
                        break;

                    default:
                        // Say so plainly rather than showing a spinner over nothing. Only
                        // MATLAB, MYSTRAN, FEMAP and Unreal have runners; the rest are
                        // TOOLING.md steps 3-5.
                        StatusMessage =
                            $"No runner is wired for {Model.ToolId} yet. MYSTRAN runs from here; " +
                            "MATLAB runs through the WorldPackageCli 'turbine' command.";
                        break;
                }
            }
            finally
            {
                IsBusy = false;
                RunCommand.NotifyCanExecuteChanged();

                // IN THE FINALLY, NOT AFTER A SUCCESSFUL RUN. A failed solve still writes
                // files -- MYSTRAN leaves a .f06 and an .ERR after a FATAL, and those are the
                // two anyone needs to read to find out what went wrong. Refreshing only on
                // success would hide the evidence exactly when it matters.
                RefreshTree();
            }
        }

        /// <summary>
        /// Load the solved deck and its results into FEMAP.
        ///
        /// Two imports, in order, because MYSTRAN's .op2 for this deck carries eigenvectors
        /// and NO geometry -- results with nowhere to land until the model exists. That is
        /// what produced FEMAP's "Your model does not currently contain Nodes and Elements"
        /// when the .op2 was tried on its own.
        ///
        /// FEMAP is left open, which is the whole point: the user ends up looking at mode
        /// shapes rather than at a status line saying some did once exist.
        /// </summary>
        private void OpenInFemap()
        {
            if (Model.ArtifactPath is null)
            {
                StatusMessage = "This stage has no deck configured, so there is nothing to post-process.";
                return;
            }

            var deck = Model.ArtifactPath;

            // startNewModel: true, and this call site is the reason the library defaults it off.
            //
            // The library cannot know what is open in FEMAP, so it declines to replace it. THIS
            // BUTTON CAN: it says "load results", it will be pressed repeatedly while someone
            // iterates on a deck, and a repeat load into a populated FEMAP does not replace --
            // it collides. The 2026-08-05 second run produced "Overwriting existing Property
            // 101..110" and twelve output sets where six belong.
            //
            // Opening the deck as a fresh model makes the button IDEMPOTENT: press it any number of times and
            // FEMAP shows this run, once. That is what someone pressing it expects, and it is
            // what makes a re-press after an apparently-empty first attempt safe rather than
            // the thing that doubles everything.
            // Keep the interactive model/results COM sequence on WPF's STA thread.
            var result = new FemapPostProcessor(
                    () => new FemapComSession(allowLaunch: true),
                    startNewModel: true)
                .Load(deck);

            Runs.Add(result.Run);

            if (result.Succeeded)
            {
                // The accepted call signatures go in the STATUS LINE as well as the run
                // history. They are the one fact that turns three candidate shapes into one
                // known-good one, and a fact that exists only somewhere nobody reads is not
                // much better than not having it -- the run history collected these warnings
                // for two builds before anyone noticed the template never rendered them.
                StatusMessage =
                    $"Loaded into FEMAP: model from {Path.GetFileName(result.DeckPath)}, results " +
                    $"from {Path.GetFileName(result.ResultsPath)}. Opened the deck as a fresh model " +
                    "first, so this is one clean copy however many times you press it. Switch " +
                    "to FEMAP's PostProcessing tab for the deformed shapes.\n\n" +
                    // THE TREE LIES, AND SAYING SO IS PART OF THE RESULT. FEMAP's Model Info
                    // does not repaint for entities that arrive over the API, so a load that
                    // worked can leave the Results node looking empty -- which on 2026-08-05
                    // read exactly like a failed import and sent three runs chasing a bug that
                    // was not there. FemapApiNames.RefreshUi tries to fix it over the API, but
                    // those three call names are guesses and may all be wrong. This click is not.
                    "If the Results node looks empty, press Reload from Model (second button " +
                    "on the Model Info toolbar). FEMAP's tree does not repaint for entities " +
                    "that arrive over the API -- the results are loaded either way." +
                    (result.Run.Warnings.Count == 0
                        ? string.Empty
                        : "\n\n" + string.Join("\n", result.Run.Warnings));
            }
            else
            {
                StatusMessage = result.Run.FailureMessage ?? "FEMAP failed for an unrecorded reason.";
            }
        }

        /// <summary>
        /// Hand MATLAB/Simulink work to MATLAB.
        ///
        /// wtGui already does this job: scenario picker with ramp as default, the six result
        /// plots, the post-run pass/fail panel, and the channel CSV export. Rebuilding any of
        /// it in WPF would be a worse copy of a tool the project already owns.
        ///
        /// WHY THIS DOES NOT LAUNCH MATLAB THROUGH COM
        ///
        /// A MATLAB started as a COM automation server IS OWNED BY ITS CLIENT. When the last
        /// reference is released it shuts down -- no Quit() involved, that is simply how an
        /// out-of-process COM server's lifetime works. So the first version of this launched
        /// R2011a, opened wtGui, reported success, and then took MATLAB down with it the
        /// moment the session was disposed. Suppressing the explicit Quit did not help,
        /// because the Quit was never the mechanism.
        ///
        /// So there are two paths, and which one runs depends on what is already open:
        ///
        ///   ATTACH  A MATLAB the user started is theirs, not ours. Releasing our reference
        ///           cannot close it, so COM is safe here and lands wtGui in the session they
        ///           are already watching.
        ///   LAUNCH  Start matlab.exe as an ORDINARY PROCESS with -r. It belongs to the user
        ///           from the first instant, outlives PDQStudio, and is never ours to close.
        /// </summary>
        private async Task OpenMatlabGuiAsync()
        {
            var model = SelectedSimulinkModel;
            if (model is null) { StatusMessage = "Select a model in Contents."; return; }
            if (!model.Exists) { StatusMessage = model.Detail; return; }
            var codeDirectory = Path.GetDirectoryName(model.FilePath)!;
            var openCommand = model.OpenCommand();
            if (string.IsNullOrWhiteSpace(codeDirectory) || !Directory.Exists(codeDirectory))
            {
                StatusMessage =
                    $"No MATLAB code folder for this project ({codeDirectory}). Set the project's " +
                    "Simulink model path to the folder holding wtRunSimulation.m and wtGui.m.";
                return;
            }

            var startedUtc = DateTime.UtcNow;
            string? failure = null;

            try
            {
                var selected = SaveMatlabSelection();
                var attached = await Task.Run(() => TryOpenInRunningMatlab(codeDirectory, selected, openCommand));

                if (attached)
                {
                    StatusMessage =
                        $"{model.Name} is open in the MATLAB you already had running ({MatlabProgId}). " +
                        "Continue working in MATLAB.";
                }
                else
                {
                    LaunchMatlabWithGui(codeDirectory, selected, openCommand);
                    StatusMessage =
                        $"Starting MATLAB {MatlabRelease} with {model.Name}. Startup can take a little while, and " +
                        "this session is yours -- closing PDQStudio will not close it.";
                }
            }
            catch (Exception ex)
            {
                failure = ex.Message;
                StatusMessage = ex.Message;
            }
            finally
            {
                Runs.Add(ToolRun.Complete(
                    Model.StageId, ToolRegistry.Matlab, startedUtc,
                    expectedOutputs: Array.Empty<string>(),
                    failureMessage: failure,
                    resolvedVia: MatlabProgId));
            }
        }

        /// <summary>
        /// Run wtGui in an ALREADY-RUNNING MATLAB. Returns false when there is none, which is
        /// not a failure -- it is the signal to launch one instead.
        /// </summary>
        [RelayCommand]
        private async Task OpenStlPdeExampleAsync()
        {
            try
            {
                var directory = Path.Combine(AppContext.BaseDirectory, "tools", "pde");
                var example = Path.Combine(directory, "exampleStlSection.m");
                if (!File.Exists(example)) throw new FileNotFoundException("The STL/PDE example is missing. Rebuild the app.", example);
                var selected = SaveMatlabSelection();
                var command = $"edit({MatlabStageService.MatlabLiteral(example)});";
                var attached = await Task.Run(() => TryOpenInRunningMatlab(directory, selected, command));
                if (!attached) LaunchMatlabWithGui(directory, selected, command);
                StatusMessage = "Opening the STL/PDE example in MATLAB. Edit the STL path, plane point and normal, then run the script. PDE Toolbox is required.";
            }
            catch (Exception ex) { StatusMessage = "Could not open STL/PDE example: " + ex.Message; }
        }

        private static string MatlabModelPathsCommand(string codeDirectory)
        {
            var helpers = Path.Combine(AppContext.BaseDirectory, "tools", "pde");
            var command = $"addpath({MatlabStageService.MatlabLiteral(codeDirectory)},'-begin');";
            if (Directory.Exists(helpers))
                command += $"addpath({MatlabStageService.MatlabLiteral(helpers)},'-end');";
            return command;
        }

        private static bool TryOpenInRunningMatlab(string codeDirectory, MatlabInstallation selected, string openCommand)
        {
            MatlabComSession session;
            try
            {
                // allowLaunch: false is the whole point. Letting this launch would recreate
                // the bug: a COM-launched MATLAB dies with our reference.
                session = new MatlabComSession(allowLaunch: false, progId: selected.ProgId);
            }
            catch (MatlabStageException)
            {
                return false;
            }

            using (session)
            {
                session.Detach();   // The existing session belongs to the user.
                selected.VerifySession(session);

                session.Execute(MatlabStageService.BuildGuardedCommand(
                    MatlabModelPathsCommand(codeDirectory)));

                var pathError = session.GetCharArray(MatlabStageService.ErrorSentinel);
                if (!string.IsNullOrWhiteSpace(pathError))
                    throw new MatlabStageException($"MATLAB could not add the path: {pathError}");

                session.Execute(MatlabStageService.BuildGuardedCommand(openCommand));

                var guiError = session.GetCharArray(MatlabStageService.ErrorSentinel);
                if (!string.IsNullOrWhiteSpace(guiError))
                    throw new MatlabStageException(
                        $"The selected model did not open.\n\n  MATLAB said: {guiError}\n\n" +
                        $"  Path added: {codeDirectory}\n\n" +
                        "Check the selected file and its compatibility with the chosen MATLAB release.");
            }

            return true;
        }

        /// <summary>
        /// Start matlab.exe with -r, so the session is an ordinary user process rather than an
        /// automation server we own.
        /// </summary>
        private void LaunchMatlabWithGui(string codeDirectory, MatlabInstallation selected, string openCommand)
        {
            selected.Validate();
            var command = $"assert(strcmp(version('-release'),'{selected.Release[1..]}'),'Wrong MATLAB release'); {MatlabModelPathsCommand(codeDirectory)} {openCommand}";
            var start = new ProcessStartInfo(selected.ExecutablePath)
            {
                WorkingDirectory = codeDirectory,
                UseShellExecute = false
            };
            start.ArgumentList.Add("-r");
            start.ArgumentList.Add(command);
            Process.Start(start);
        }
        /// <summary>
        /// R2011a. Verified present on this machine 2026-08-03 via
        /// `reg query HKCR /f "matlab.application" /k`, alongside 25.2.
        /// </summary>
        private string MatlabProgId => MatlabInstallation.ForRelease(MatlabRelease).ProgId;

        /// <summary>
        /// Where the packaged game might be, nearest first.
        ///
        /// INSTALLED LAYOUT BEFORE THE DEVELOPER ONE. The combined installer puts the two
        /// side by side -- Studio\ and Game\ under one install root -- so a path relative
        /// to this executable is the only one that works on someone else's machine. The
        /// absolute path is the developer fallback: it is the -archivedirectory DWM_Dev's
        /// BuildCookRun writes to, and it is where this runs from in this repo.
        /// </summary>
        private static IEnumerable<string> PackagedBuildCandidates()
        {
            var here = Path.GetDirectoryName(Environment.ProcessPath ?? "") ?? "";

            if (here.Length > 0)
            {
                // Installed: <root>\Studio\PDQStudio.exe -> <root>\Game\DWM_Dev.exe
                var parent = Path.GetDirectoryName(here);
                if (parent is not null)
                {
                    yield return Path.Combine(parent, "Game", "DWM_Dev.exe");
                }

                // Or simply beside the Studio, if someone flattens the layout.
                yield return Path.Combine(here, "DWM_Dev.exe");
            }

            yield return @"C:\DreamWorldMaker\Builds\Windows\DWM_Dev.exe";
        }

        /// <summary>
        /// Start the packaged build.
        ///
        /// THE EXE, NOT THE EDITOR. The tool entry names UnrealEditor.exe because that is
        /// what the availability check can find on disk, but launching the editor would open
        /// a project for authoring -- a different thing from watching the simulation run.
        /// The packaged build needs no editor, starts in seconds, and is what everyone else
        /// will see.
        ///
        /// Fire and forget by design: this returns as soon as the process starts. The game
        /// runs for as long as someone plays it, and a stage that sat busy until they quit
        /// would lock the workspace for the whole session. The run is recorded as started,
        /// which is the honest limit of what a launch can report -- the same ceiling the
        /// tool's KnownLimitation describes.
        /// </summary>
        private async Task LaunchUnrealBuildAsync()
        {
            var exe = PackagedBuildCandidates().FirstOrDefault(File.Exists);
            var startedUtc = DateTime.UtcNow;

            if (exe is null)
            {
                StatusMessage =
                    $"No packaged build found. Looked in: {string.Join(", ", PackagedBuildCandidates())}. " +
                    "Cook one first (RunUAT BuildCookRun -archivedirectory=...).";

                Runs.Add(new ToolRun
                {
                    StageId = Model.StageId,
                    ToolId = Model.ToolId,
                    StartedUtc = startedUtc,
                    Duration = DateTime.UtcNow - startedUtc,
                    Status = ToolRunStatus.Failed,
                    FailureMessage = StatusMessage
                });
                return;
            }

            try
            {
                await Task.Run(() =>
                {
                    var info = new ProcessStartInfo
                    {
                        FileName = exe,
                        // The build reads and writes beside itself -- Saved\Logs, and the
                        // economy database it seeds on first run. Starting elsewhere leaves
                        // those relative to whatever directory the Studio happened to be in.
                        WorkingDirectory = Path.GetDirectoryName(exe)!,
                        UseShellExecute = true
                    };
                    Process.Start(info);
                });

                StatusMessage = $"Launched {Path.GetFileName(exe)}. The Studio cannot see inside it from here.";

                Runs.Add(new ToolRun
                {
                    StageId = Model.StageId,
                    ToolId = Model.ToolId,
                    ResolvedVia = exe,
                    StartedUtc = startedUtc,
                    Duration = DateTime.UtcNow - startedUtc,
                    Status = ToolRunStatus.Succeeded,
                    Outputs = new[] { Path.Combine(Path.GetDirectoryName(exe)!, @"DWM_Dev\Saved\Logs\DWM_Dev.log") }
                });
            }
            catch (Exception ex)
            {
                StatusMessage = $"Could not start {exe}: {ex.Message}";

                Runs.Add(new ToolRun
                {
                    StageId = Model.StageId,
                    ToolId = Model.ToolId,
                    ResolvedVia = exe,
                    StartedUtc = startedUtc,
                    Duration = DateTime.UtcNow - startedUtc,
                    Status = ToolRunStatus.Failed,
                    FailureMessage = ex.Message
                });
            }
        }

        private async Task RunMystranAsync()
        {
            if (Model.ArtifactPath is null || !File.Exists(Model.ArtifactPath))
            {
                StatusMessage = $"No deck to solve at {Model.ArtifactPath ?? "(no path configured)"}.";
                return;
            }

            var deck = Model.ArtifactPath;
            var stageId = Model.StageId;

            // Off the UI thread: a solve is seconds to minutes and the window must stay alive.
            var result = await Task.Run(() => new MystranRunner().Run(deck, stageId));

            Runs.Add(result.Run);

            if (result.Succeeded && result.Modal is not null)
            {
                var first = result.Modal.FirstFrequencyHz;
                StatusMessage =
                    $"Solved in {result.Run.Duration.TotalSeconds:F1} s. " +
                    $"{result.Modal.Modes.Count} modes" +
                    (first is null ? "." : $", first at {first:F4} Hz.");
            }
            else
            {
                StatusMessage = result.Run.FailureMessage ?? "MYSTRAN failed for an unrecorded reason.";
            }
        }
    }
}
