using UModelLib;
using System.Runtime.InteropServices;

namespace SysML;

public sealed record UModelDiagramReference(string Id, string Title, string Kind);
public sealed record UModelElementReference(string Id, string Label);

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

    public string Create(string projectPath, SysmlDiagramKind kind, string? title = null, OosemDiagramTemplate? template = null)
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
        dynamic owner = doc.RootPackage; dynamic templatePackage = null!;
        if (template is not null)
        {
            dynamic package = doc.RootPackage.InsertPackagedElementAt(-1, "Package");
            package.SetName(NativeName(uniqueTitle)); templatePackage = package;
            dynamic profile = doc.RootPackage.FindPredefinedOwnedElement((int)ENUMUMLPredefinedElement.ePredefined_SysML_Profile, true);
            if (profile is null) throw new InvalidOperationException("The selected UModel project needs the SysML profile.");
            package.InsertProfileApplicationAt(-1, profile);
            var ownerKind = kind.Label switch
            {
                "Internal Block" or "Parametric" => "Class",
                "Activity" => "Activity", "Sequence" => "Interaction", "State Machine" => "StateMachine",
                _ => null
            };
            owner = package;
            if (ownerKind is not null)
            {
                owner = package.InsertPackagedElementAt(-1, ownerKind);
                owner.SetName(NativeName(uniqueTitle + " Context"));
                if (ownerKind == "Class") owner.ApplyPredefinedStereotype((int)ENUMUMLPredefinedElement.ePredefined_SysML_BlockStereotypeOfClass);
            }
        }
        dynamic diagram = doc.GuiRoot.InsertOwnedDiagramAt(0, owner, kind.ApiKind);
        if ((string)diagram.KindName != kind.StoredKind)
            throw new InvalidOperationException("UModel returned an unexpected diagram type; the project was not saved.");
        diagram.Name = uniqueTitle;
        if (template is not null) PopulateTemplate(doc, diagram, templatePackage, template);
        if (visible) doc.OpenDiagram(diagram);
        doc.Save(); // A save error must reach the user, rather than reporting success.
        return uniqueTitle;
    }

    private static string NativeName(string name) => "T_" + System.Text.RegularExpressions.Regex.Replace(name, @"[^\p{L}\p{N}_]", "_");
    private static void PopulateTemplate(dynamic doc, dynamic diagram, dynamic package, OosemDiagramTemplate template)
    {
        // Open the diagram before adding native symbols; all failures propagate to tracking.
        doc.OpenDiagram(diagram);
        var nodes = new Dictionary<string, dynamic>();
        dynamic note = diagram.AddUMLGuiNote(40, 20);
        note.NoteText = template.Step + " — " + template.SourceName + "\n" + template.Guidance;
        note.SetRect(40, 20, 1040, 95);
        foreach (var item in template.Nodes)
        {
            dynamic node;
            try
            {
                if (item.Kind == "ConstraintParameter")
                {
                    dynamic parent = nodes[item.ParentId];
                    dynamic port = parent.Element.Type.InsertOwnedPortAt(-1);
                    port.ApplyPredefinedStereotype((int)ENUMUMLPredefinedElement.ePredefined_SysML_ShowAsConstraintParameterStereotypeOfPort);
                    node = diagram.AddUMLGuiNodeLink(port, item.X, item.Y);
                    parent.AddOwnedGuiNodeLink(node);
                }
                else node = diagram.AddUMLElement(item.Kind == "Requirement" ? "Class" : item.Kind, item.X, item.Y);
            }
            catch (Exception ex) { throw new InvalidOperationException($"OOSEM template {template.Step}: cannot add {item.Kind} '{item.Name}'. " + ex.Message, ex); }
            dynamic element = node.Element;
            element.SetName(NativeName(item.Name));
            element.OwnedDocCommentBody = item.Name + "\n" + item.Description;
            if (item.Kind is not ("InitialNode" or "ActivityFinalNode" or "Initial" or "FinalState" or "Lifeline" or "ConstraintParameter"))
                node.SetRect(item.X, item.Y, item.X + 220, item.Y + 130);
            if (item.Kind == "Requirement")
            {
                dynamic stereotype = element.ApplyPredefinedStereotype((int)ENUMUMLPredefinedElement.ePredefined_SysML_RequirementStereotypeOfClass);
                stereotype.SetPredefinedTaggedValueAt(-1, (int)ENUMUMLPredefinedElement.ePredefined_SysML_RequirementStereotypeOfClass_idProperty, "TEMPLATE-" + item.Id);
                stereotype.SetPredefinedTaggedValueAt(-1, (int)ENUMUMLPredefinedElement.ePredefined_SysML_RequirementStereotypeOfClass_textProperty, item.Description);
            }
            if (item.Kind == "TestCase") element.ApplyPredefinedStereotype((int)ENUMUMLPredefinedElement.ePredefined_SysML_TestCaseStereotypeOfBehavior);
            if (item.Kind is "Part" or "ConstraintProperty")
            {
                dynamic definition = package.InsertPackagedElementAt(-1, "Class");
                definition.SetName(NativeName(item.Name.Contains(':') ? item.Name.Split(':').Last().Trim() : item.Name + " Type"));
                definition.ApplyPredefinedStereotype(item.Kind == "Part" ? (int)ENUMUMLPredefinedElement.ePredefined_SysML_BlockStereotypeOfClass : (int)ENUMUMLPredefinedElement.ePredefined_SysML_ConstraintBlockStereotypeOfClass);
                definition.OwnedDocCommentBody = item.Description;
                element.Type = definition;
                if (item.Kind == "ConstraintProperty")
                {
                    dynamic constraint = definition.InsertOwnedRuleAt(-1);
                    constraint.SetName("TemplateEquation");
                    constraint.SetNewSpecificationLiteralString("output = input");
                }
            }
            nodes.Add(item.Id, node);
        }
        foreach (var item in template.Links)
        {
            string apiKind = item.Kind is "Composition" ? "Association" : item.Kind is "Binding" ? "Connector" : item.Kind is "DeriveReqt" or "Satisfy" or "Verify" ? "Abstraction" : item.Kind;
            dynamic line = diagram.AddUMLLineElement(apiKind, nodes[item.Source], nodes[item.Target]);
            if (!string.IsNullOrWhiteSpace(item.Name)) line.Element.SetName(NativeName(item.Name));
            if (item.Kind == "Composition") line.Element.MemberEnds.Item(2).Aggregation = 2;
            if (item.Kind == "Binding") line.Element.ApplyPredefinedStereotype((int)ENUMUMLPredefinedElement.ePredefined_SysML_BindingConnectorStereotypeOfConnector);
            if (item.Kind is "DeriveReqt" or "Satisfy" or "Verify") line.Element.ApplyPredefinedStereotype(item.Kind == "DeriveReqt" ? (int)ENUMUMLPredefinedElement.ePredefined_SysML_DeriveReqtStereotypeOfAbstraction : item.Kind == "Satisfy" ? (int)ENUMUMLPredefinedElement.ePredefined_SysML_SatisfyStereotypeOfAbstraction : (int)ENUMUMLPredefinedElement.ePredefined_SysML_VerifyStereotypeOfAbstraction);
        }
        diagram.Comment = "OOSEM template: " + template.Category + " / " + template.Step;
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
    public IReadOnlyList<UModelDiagramReference> ListSavedDiagrams(string projectPath)
    {
        OpenProject(projectPath);
        dynamic diagrams = document!.GuiRoot.OwnedDiagrams;
        var results = new List<UModelDiagramReference>();
        for (var i = 1; i <= (int)diagrams.Count; i++)
        {
            dynamic diagram = diagrams.Item(i);
            results.Add(new((string)diagram.UUID, (string)diagram.Name, (string)diagram.KindName));
        }
        return results;
    }

    public IReadOnlyList<UModelElementReference> ListDiagramElements(string projectPath, string title, string nativeId)
    {
        dynamic diagram = FindSavedDiagram(projectPath, title, nativeId);
        dynamic links = diagram.GuiLinks;
        var results = new Dictionary<string, UModelElementReference>(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i <= (int)links.Count; i++)
        {
            dynamic link = links.Item(i);
            if ((object)link is not IUMLGuiLink guiLink || guiLink.Element is not IUMLElement element) continue;
            var label = element is IUMLNamedElement named ? named.Name : "";
            var id = (string)element.UUID;
            if (!string.IsNullOrEmpty(id))
                results.TryAdd(id, new(id, $"{element.KindName} | {label}"));
        }
        return results.Values.ToArray();
    }

    public void OpenSavedDiagram(string projectPath, string title, string nativeId)
    {
        dynamic diagram = FindSavedDiagram(projectPath, title, nativeId);
        document!.OpenDiagram(diagram);
    }

    private dynamic FindSavedDiagram(string projectPath, string title, string nativeId)
    {
        OpenProject(projectPath);
        dynamic diagrams = document!.GuiRoot.OwnedDiagrams;
        object? match = null;
        for (var i = 1; i <= (int)diagrams.Count; i++)
        {
            dynamic diagram = diagrams.Item(i);
            var same = string.IsNullOrEmpty(nativeId)
                ? string.Equals((string)diagram.Name, title, StringComparison.Ordinal)
                : string.Equals((string)diagram.UUID, nativeId, StringComparison.OrdinalIgnoreCase);
            if (!same) continue;
            if (match is not null) throw new InvalidOperationException("More than one native diagram matches the saved link.");
            match = diagram;
        }
        return match ?? throw new InvalidOperationException("The linked diagram could not be found in its UModel project.");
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