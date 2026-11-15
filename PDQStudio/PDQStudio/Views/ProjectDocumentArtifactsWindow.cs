using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using DWM.Shared.Matlab;
using DWM.Shared.Reporting;
using Microsoft.Win32;
using PDQStudio.Services;
using SysML;

namespace PDQStudio.Views;

internal sealed class ProjectDocumentArtifactsWindow : Window
{
    public ProjectDocumentArtifactsWindow(ProjectDocumentsStore store, string projectId, ProjectDocument document)
    {
        Title = $"Linked Artifacts — {document.Name}";
        Width = 800;
        Height = 750;
        MaxHeight = SystemParameters.WorkArea.Height;
        MinHeight = 510;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var panel = new DockPanel { Margin = new Thickness(16) };
        Content = panel;
        var form = new StackPanel();
        DockPanel.SetDock(form, Dock.Bottom);
        panel.Children.Add(form);
        var artifacts = new ListBox { DisplayMemberPath = nameof(ProjectDocumentArtifact.Label) };
        panel.Children.Add(artifacts);
        var details = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8) };
        form.Children.Add(details);
        var kinds = new ComboBox { ItemsSource = new[] { "MATLAB", "Simulink", "Simscape", "UModel", "UModel figure" }
            .Concat(NativeDocumentTarget.Kinds).ToArray(), SelectedIndex = 0 };
        form.Children.Add(new TextBlock { Text = "Artifact type" });
        form.Children.Add(kinds);
        var diagrams = store.ListDiagramChoices(projectId);
        string? inspectedPath = null;
        string? inspectedHash = null;
        bool busy = false;
        Closing += (_, args) => args.Cancel = busy;
        var diagramPicker = new ComboBox
        {
            DisplayMemberPath = nameof(ProjectDiagramChoice.Label),
            ItemsSource = new[] { new ProjectDiagramChoice("", "None", "", "") }.Concat(diagrams).ToArray(),
            SelectedIndex = 0
        };
        form.Children.Add(new TextBlock { Text = "UModel diagram to pair with the source", Margin = new Thickness(0, 5, 0, 0) });
        form.Children.Add(diagramPicker);
        var diagramElement = Field("UModel diagram element or native ID");
        var section = Field("Word section or bookmark");
        var target = Field("Model element, function, run ID, or diagram ID");
        var requirement = Field("Requirement ID");
        var revision = Field("Source revision (blank for a live Fusion or Unreal link)");
        var buttons = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        form.Children.Add(buttons);
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        form.Children.Add(status);
        diagramPicker.SelectionChanged += (_, _) =>
        {
            ResetInspectedModel();
            diagramElement.Clear();
        };
        kinds.SelectionChanged += (_, _) => ResetInspectedModel();

        Button("Browse UModel Diagram…", () =>
        {
            var picker = new OpenFileDialog { Filter = "UModel projects|*.ump" };
            if (picker.ShowDialog(this) != true) return;
            using var uModel = new SysmlDiagramCreator(visible: true, leaveOpen: true);
            var choices = uModel.ListSavedDiagrams(picker.FileName)
                .Where(diagram => ModelPairingInspector.Classify(diagram.Kind) is not null)
                .Select(diagram => new ProjectDiagramChoice("", diagram.Title, diagram.Kind, picker.FileName, diagram.Id)).ToArray();
            var choice = Pick("Select a native UModel diagram", choices, nameof(ProjectDiagramChoice.Label));
            if (choice is null) return;
            var id = store.RegisterPairingDiagram(projectId, choice.ProjectPath, choice.NativeId, choice.Title, choice.NativeType);
            diagrams = store.ListDiagramChoices(projectId);
            diagramPicker.ItemsSource = new[] { new ProjectDiagramChoice("", "None", "", "") }.Concat(diagrams).ToArray();
            diagramPicker.SelectedItem = diagrams.First(item => item.Id == id);
        });
        Button("Choose UModel Element…", () =>
        {
            var diagram = RequireDiagram();
            using var uModel = new SysmlDiagramCreator(visible: true, leaveOpen: true);
            var choice = Pick("Select a UModel diagram element",
                uModel.ListDiagramElements(diagram.ProjectPath, diagram.Title, diagram.NativeId), nameof(UModelElementReference.Label));
            if (choice is not null)
            {
                diagramElement.Text = choice.Id;
                status.Text = choice.Label;
            }
        });
        AsyncButton("Choose Model Target…", async () =>
        {
            var diagram = RequireDiagram();
            var pairing = Pairing(diagram);
            var picker = new OpenFileDialog { Filter = "Simulink and System Composer models|*.slx;*.mdl" };
            if (picker.ShowDialog(this) != true || !ApproveInspection()) return;
            var hash = ReportFiles.Hash(picker.FileName);
            var targets = await Inspect(picker.FileName, pairing);
            if (ReportFiles.Hash(picker.FileName) != hash)
                throw new IOException("The model changed while MATLAB inspected it.");
            var choice = Pick("Select a model target", targets, nameof(ModelPairingTarget.Label));
            if (choice is null) return;
            kinds.SelectedItem = "Simulink";
            inspectedPath = picker.FileName;
            inspectedHash = hash;
            target.Text = choice.Locator;
            status.Text = $"{choice.Label} — click Add Link to save the pairing.";
        });
        AsyncButton("Check Pairing", async () =>
        {
            var artifact = Selected();
            var diagram = diagrams.FirstOrDefault(item => item.Id == artifact.DiagramId)
                ?? throw new InvalidOperationException("Select a link paired with a UModel diagram.");
            if (Path.GetExtension(artifact.SourcePath).ToLowerInvariant() is not (".slx" or ".mdl"))
                throw new InvalidOperationException("Select a link to a saved Simulink or System Composer model.");
            var pairing = Pairing(diagram);
            if (!ApproveInspection()) return;
            var hash = ReportFiles.Hash(artifact.SourcePath);
            var targets = await Inspect(artifact.SourcePath, pairing);
            if (ReportFiles.Hash(artifact.SourcePath) != hash)
                throw new IOException("The model changed while MATLAB inspected it.");
            var modelTarget = ModelPairingInspector.Resolve(targets, artifact.Target);
            using var uModel = new SysmlDiagramCreator(visible: true, leaveOpen: true);
            var elements = uModel.ListDiagramElements(diagram.ProjectPath, diagram.Title, diagram.NativeId);
            var diagramStatus = string.IsNullOrWhiteSpace(artifact.DiagramElement) ? "diagram found"
                : elements.Any(item => item.Id.Equals(artifact.DiagramElement, StringComparison.OrdinalIgnoreCase))
                    ? "diagram element found" : "diagram element could not be resolved by native ID";
            status.Text = $"{(modelTarget is null ? "Model target could not be resolved" : modelTarget.Label)} | UModel {diagramStatus}" +
                (hash == artifact.SourceHash ? "" : " | Model file changed since this link was saved.");
        });

        Button("Add Link…", () =>
        {
            var kind = (string)kinds.SelectedItem;
            if (NativeDocumentTarget.Kinds.Contains(kind))
            {
                var nativePicker = new OpenFileDialog { Title = "Select a target exported from the editor", Filter = "Editor target|*.dwm-target.json" };
                if (nativePicker.ShowDialog(this) != true) return;
                var nativeTarget = NativeDocumentTarget.Read(nativePicker.FileName, kind);
                var sourceRevision = revision.Text.Trim();
                if (sourceRevision.Length > 0 && kind == "Fusion Design or Drawing")
                    sourceRevision = nativeTarget.Revision.Length > 0
                        ? nativeTarget.Revision : throw new InvalidOperationException("Save and export a versioned Fusion target first.");
                store.AddNativeArtifact(projectId, document.FilePath, nativeTarget,
                    section.Text.Trim(), requirement.Text.Trim(), sourceRevision);
                Reload();
                return;
            }
            var diagram = diagramPicker.SelectedItem as ProjectDiagramChoice;
            if (diagram?.Id == "") diagram = null;
            var picker = new OpenFileDialog
            {
                Filter = kind switch
                {
                    "MATLAB" => "MATLAB files|*.m;*.mlx",
                    "Simulink" => "Simulink models|*.slx;*.mdl",
                    "Simscape" => "Simscape models, components, or saved data|*.slx;*.mdl;*.ssc;*.mat;*.csv",
                    "UModel" => "UModel projects|*.ump",
                    _ => "PNG figures|*.png"
                }
            };
            var source = kind == "Simulink" ? inspectedPath ?? "" :
                kind == "UModel" && diagram is not null ? diagram.ProjectPath : "";
            if (inspectedPath is not null && kind == "Simulink" && ReportFiles.Hash(source) != inspectedHash)
                throw new IOException("The inspected model changed. Choose the model target again.");
            if (string.IsNullOrEmpty(source))
            {
                if (picker.ShowDialog(this) != true) return;
                source = picker.FileName;
            }
            store.AddArtifact(projectId, document.FilePath, kind, source, target.Text.Trim(), section.Text.Trim(),
                requirement.Text.Trim(), revision.Text.Trim(), diagram, diagramElement.Text.Trim());
            Reload();
        });
        Button("Drawing Views…", () =>
        {
            var artifact = Selected();
            if (!artifact.IsNative || artifact.Kind != "Fusion Design or Drawing")
                throw new InvalidOperationException("Select a Fusion drawing link first.");
            new FusionDrawingViewsWindow(store, projectId, document, artifact) { Owner = this }.ShowDialog();
        });
        Button("Open Source", () =>
        {
            var artifact = Selected();
            if (artifact.IsNative)
            {
                NativeDocumentTarget.Open(artifact.Kind, artifact.SourcePath);
                return;
            }
            if (!File.Exists(artifact.SourcePath))
                throw new FileNotFoundException("The linked source is missing.", artifact.SourcePath);
            using var process = Process.Start(new ProcessStartInfo(artifact.SourcePath) { UseShellExecute = true });
        });
        Button("Open Paired Diagram", () =>
        {
            var artifact = Selected();
            var diagram = store.ListDiagramChoices(projectId).FirstOrDefault(item => item.Id == artifact.DiagramId)
                ?? throw new InvalidOperationException("The link has no available OOSEM diagram record.");
            using var uModel = new SysmlDiagramCreator(visible: true, leaveOpen: true);
            uModel.OpenSavedDiagram(diagram.ProjectPath, diagram.Title, diagram.NativeId);
        });
        Button("Remove Link", () =>
        {
            store.RemoveArtifact(projectId, document.FilePath, Selected().Id);
            Reload();
        });
        artifacts.SelectionChanged += (_, _) => Run(() =>
        {
            if (artifacts.SelectedItem is not ProjectDocumentArtifact artifact)
            {
                details.Text = "";
                return;
            }
            var state = artifact.IsNative ? (artifact.Revision.Length == 0 ? "Live link" : "Recorded revision") :
                !File.Exists(artifact.SourcePath) ? "Missing" :
                ReportFiles.Hash(artifact.SourcePath) == artifact.SourceHash ? "Matches linked version" : "Changed since linked";
            details.Text = $"{state} — {artifact.SourcePath}\n" +
                $"Target {artifact.Target} | Word section {artifact.SectionAnchor} | Requirement {artifact.RequirementId} | Revision {artifact.Revision}\n" +
                $"OOSEM diagram {diagrams.FirstOrDefault(item => item.Id == artifact.DiagramId)?.Label ?? artifact.DiagramId} | Element {artifact.DiagramElement}";
        });
        Reload();

        ProjectDiagramChoice RequireDiagram() => diagramPicker.SelectedItem is ProjectDiagramChoice choice && choice.Id.Length > 0
            ? choice : throw new InvalidOperationException("Choose a UModel diagram first.");
        static ModelPairingKind Pairing(ProjectDiagramChoice diagram) => ModelPairingInspector.Classify(diagram.NativeType)
            ?? throw new InvalidOperationException("Choose a state machine, internal block, class, or sequence diagram.");
        bool ApproveInspection() => MessageBox.Show(this,
            "Inspect the saved model with MATLAB R2025b? Loading a model can run its load callbacks.",
            "Inspect Model", MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK;
        Task<IReadOnlyList<ModelPairingTarget>> Inspect(string path, ModelPairingKind pairing) =>
            ModelPairingInspector.InspectAsync(path, pairing, new MatlabSelectionStore().Load(projectId),
                Path.Combine(AppContext.BaseDirectory, "tools", "reports"));
        void ResetInspectedModel()
        {
            if (inspectedPath is not null) target.Clear();
            inspectedPath = null;
            inspectedHash = null;
        }
        T? Pick<T>(string title, IReadOnlyList<T> choices, string display) where T : class
        {
            if (choices.Count == 0) throw new InvalidOperationException("No matching targets were found.");
            var picker = new Window
            {
                Title = title, Owner = this, Width = 650, Height = 470, WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var layout = new DockPanel { Margin = new Thickness(12) };
            picker.Content = layout;
            var select = new Button { Content = "Select", IsDefault = true, Margin = new Thickness(0, 8, 0, 0) };
            DockPanel.SetDock(select, Dock.Bottom);
            layout.Children.Add(select);
            var list = new ListBox { ItemsSource = choices, DisplayMemberPath = display, SelectedIndex = 0 };
            layout.Children.Add(list);
            select.Click += (_, _) => { if (list.SelectedItem is T) picker.DialogResult = true; };
            return picker.ShowDialog() == true ? list.SelectedItem as T : null;
        }
        void Reload() => artifacts.ItemsSource = store.ListArtifacts(projectId, document.FilePath);
        ProjectDocumentArtifact Selected() => artifacts.SelectedItem as ProjectDocumentArtifact
            ?? throw new InvalidOperationException("Select a linked artifact.");
        TextBox Field(string label)
        {
            form.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 5, 0, 0) });
            var box = new TextBox { MaxLength = 500 };
            form.Children.Add(box);
            return box;
        }
        void Button(string label, Action action)
        {
            var button = new Button { Content = label, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(9, 4, 9, 4) };
            button.Click += (_, _) => Run(action);
            buttons.Children.Add(button);
        }
        void AsyncButton(string label, Func<Task> action)
        {
            var button = new Button { Content = label, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(9, 4, 9, 4) };
            button.Click += async (_, _) =>
            {
                busy = true;
                panel.IsEnabled = false;
                status.Text = "Inspecting…";
                try
                {
                    await action();
                    if (status.Text == "Inspecting…") status.Text = "";
                }
                catch (Exception ex) { status.Text = ex.Message; }
                finally { busy = false; panel.IsEnabled = true; }
            };
            buttons.Children.Add(button);
        }
        void Run(Action action)
        {
            status.Text = "";
            try { action(); }
            catch (Exception ex) { status.Text = ex.Message; }
        }
    }
}
