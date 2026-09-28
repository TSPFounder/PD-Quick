using System.Runtime.InteropServices;

namespace SysML;

public sealed record SysmlDiagramKind(string Label, string ApiKind, string StoredKind);

/// <summary>Creates native SysML diagrams through UModel's IDispatch API on an STA thread.</summary>
public sealed class SysmlDiagramCreator : IDisposable
{
    public static IReadOnlyList<SysmlDiagramKind> Kinds { get; } = new[]
    {
        new SysmlDiagramKind("Requirements", "SysML Requirement Diagram", "SysMLRequirementDiagram"),
        new SysmlDiagramKind("Block Definition", "SysML Block Definition Diagram", "SysMLBlockDefinitionDiagram"),
        new SysmlDiagramKind("Internal Block", "SysML Internal Block Diagram", "SysMLInternalBlockDiagram"),
        new SysmlDiagramKind("Parametric", "SysML Parametric Diagram", "SysMLParametricDiagram"),
        new SysmlDiagramKind("Package", "SysML Package Diagram", "SysMLPackageDiagram"),
        new SysmlDiagramKind("Use Case", "SysML Use Case Diagram", "SysMLUseCaseDiagram"),
        new SysmlDiagramKind("Activity", "SysML Activity Diagram", "SysMLActivityDiagram"),
        new SysmlDiagramKind("Sequence", "SysML Sequence Diagram", "SysMLSequenceDiagram"),
        new SysmlDiagramKind("State Machine", "SysML State Machine Diagram", "SysMLStateMachineDiagram")
    };
    private dynamic? application;
    private dynamic? document;
    private string? openedPath;
    private readonly bool visible;
    private readonly bool leaveOpen;
    public SysmlDiagramCreator(bool visible = true, bool leaveOpen = true)
    {
        this.visible = visible;
        this.leaveOpen = leaveOpen;
    }

    public string Create(string projectPath, SysmlDiagramKind kind, string? title = null)
    {
        if (!Kinds.Contains(kind)) throw new ArgumentException("Unknown SysML diagram type.", nameof(kind));
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            throw new InvalidOperationException("UModel diagram creation requires an STA thread.");
        projectPath = Path.GetFullPath(projectPath);
        if (!projectPath.EndsWith(".ump", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a UModel .ump project.", nameof(projectPath));
        EnsureProject(projectPath);
        dynamic doc = document!;
        // Detect a user changing projects in this UModel window; never overwrite that project.
        if (!string.Equals((string)application!.ActiveDocument.FullName, projectPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The UModel window has another project open. Reopen " + projectPath + " before creating a diagram.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        dynamic diagrams = doc.GuiRoot.OwnedDiagrams;
        for (int i = 1; i <= (int)diagrams.Count; i++) names.Add((string)diagrams.Item(i).Name);
        var baseTitle = string.IsNullOrWhiteSpace(title) ? kind.Label : title.Trim();
        var uniqueTitle = baseTitle;
        for (int suffix = 2; names.Contains(uniqueTitle); suffix++) uniqueTitle = $"{baseTitle} {suffix}";
        dynamic diagram = doc.GuiRoot.InsertOwnedDiagramAt(0, doc.RootPackage, kind.ApiKind);
        if ((string)diagram.KindName != kind.StoredKind)
            throw new InvalidOperationException("UModel returned an unexpected diagram type; the project was not saved.");
        diagram.Name = uniqueTitle;
        if (visible) doc.OpenDiagram(diagram);
        doc.Save(); // A save error must reach the user, rather than reporting success.
        return uniqueTitle;
    }

    /// <summary>Creates a new native UModel project with the SysML profile included.</summary>
    public void CreateProject(string projectPath)
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            throw new InvalidOperationException("UModel project creation requires an STA thread.");
        projectPath = Path.GetFullPath(projectPath);
        if (!projectPath.EndsWith(".ump", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a UModel .ump project.", nameof(projectPath));
        if (document is not null || File.Exists(projectPath))
            throw new InvalidOperationException("Use a new session and a new file path to create a UModel project.");
        EnsureProject(projectPath);
        if (!File.Exists(projectPath) || new FileInfo(projectPath).Length == 0)
            throw new IOException("UModel did not save the new project.");
    }
    public void OpenProject(string projectPath)
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            throw new InvalidOperationException("UModel requires an STA thread.");
        projectPath = Path.GetFullPath(projectPath);
        if (!projectPath.EndsWith(".ump", StringComparison.OrdinalIgnoreCase) || !File.Exists(projectPath))
            throw new FileNotFoundException("Select an existing UModel .ump project.", projectPath);
        EnsureProject(projectPath);
        if (!string.Equals((string)application!.ActiveDocument.FullName, projectPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("UModel did not open the selected project.");
    }
    private void EnsureProject(string projectPath)
    {
        if (document is not null)
        {
            if (openedPath != projectPath) throw new InvalidOperationException("Use a separate session for each UModel project.");
            return;
        }
        var type = Type.GetTypeFromProgID("UModel_x64.Application") ?? Type.GetTypeFromProgID("UModel.Application")
            ?? throw new InvalidOperationException("Altova UModel is not registered. Install and activate UModel before creating diagrams.");
        application = Activator.CreateInstance(type) ?? throw new InvalidOperationException("Could not start UModel.");
        application.Visible = visible;
        Directory.CreateDirectory(Path.GetDirectoryName(projectPath)!);
        if (File.Exists(projectPath))
        {
            application.OpenDocument(projectPath);
            document = application.ActiveDocument;
        }
        else
        {
            dynamic doc = application.NewDocument();
            dynamic include = application.Dialogs.IncludeSubprojectDlg;
            include.ShowDialog = false;
            include.IncludeByReference = false;
            include.ProjectFile = Path.Combine((string)application.InstallationDirectory, "UModelInclude", "SysML Profile.ump");
            if (!(bool)doc.IncludeSubproject(include))
                throw new InvalidOperationException("UModel could not load its SysML profile.");
            doc.SaveAs(projectPath);
            document = doc;
        }
        openedPath = projectPath;
    }

    public void Dispose()
    {
        if (application is not null && !leaveOpen) application.Quit();
        document = null;
        if (application is not null && Marshal.IsComObject(application)) Marshal.ReleaseComObject(application);
        application = null;
    }
}