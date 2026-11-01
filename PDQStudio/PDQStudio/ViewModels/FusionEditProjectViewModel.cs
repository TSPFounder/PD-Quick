using CAD;
using CommunityToolkit.Mvvm.ComponentModel;
using DWM.Shared.Tooling.Cad;
using PDQStudio.Services;
using SE_Library;

namespace PDQStudio.ViewModels;

public sealed partial class FusionEditProjectViewModel : ObservableObject
{
    private readonly SavedFusionProject _project;
    private readonly ProjectDesign? _design;
    private readonly FusionCadObjectStore _objectStore;
    private readonly DesignsStore _designsStore;
    private FusionCadObject? _savedObject;
    private FusionProjectFile? _fusionModel;
    private bool _changingType;
    private CAD_Model? _geometryDraft;

    public string Title=>"Edit Design";
    public string DesignName=>_design?.Model.Name??_project.Name;
    public string? DesignId=>_design?.Id;
    public string ProjectId=>_project.ProjectId;
    public string FusionProjectId=>_project.FusionId;
    public string FusionProjectName=>_project.Name;
    public IReadOnlyList<CAD_Station> SavedStations => _design?.Model.MyStations.ToArray() ?? [];
    public bool CanEditGeometry => _design is not null;
    public CAD_Model CreateGeometryDraft()
    {
        var source=_geometryDraft ?? _design?.Model ?? throw new InvalidOperationException("Select a saved project design first.");
        return (CAD_Model)ObjectPropertyColumns.DeserializeObject(ObjectPropertyColumns.SerializeObject(source),typeof(CAD_Model));
    }
    public void SetGeometryDraft(CAD_Model draft) => _geometryDraft=draft ?? throw new ArgumentNullException(nameof(draft));
    public IReadOnlyList<string> DesignTypes { get; }=["CAD_Part","CAD_Assembly","CAD_Drawing","CAD_Library"];
    [ObservableProperty] private string _designType="CAD_Part";
    [ObservableProperty] private object _model=new CAD_Part();
    [ObservableProperty] private string _status="";
    [ObservableProperty] private bool _isBusy;

    public event EventHandler? ModelChanged;

    public FusionEditProjectViewModel(SavedFusionProject project,ProjectDesign? design=null,string? databasePath=null)
    {
        _project=project;_design=design;
        _objectStore=new(databasePath);_designsStore=new(databasePath);
        _savedObject=design is null
            ? _objectStore.Load(project).FirstOrDefault()
            : _objectStore.LoadForDesign(project,design.Id);
        _changingType=true;
        DesignType=_savedObject is null?TypeFor(design?.Model.ModelType):ClassNameFor(_savedObject.Kind);
        Model=BuildModel(DesignType);
        _changingType=false;
    }

    partial void OnDesignTypeChanged(string value)
    {
        if(_changingType)return;
        Model=BuildModel(value);
        ModelChanged?.Invoke(this,EventArgs.Empty);
        OnPropertyChanged(nameof(CanAddToCad));
    }

    private object BuildModel(string className)
    {
        var kind=KindFor(className);var type=FusionCadObjectStore.ObjectTypes[kind];
        if(_savedObject is not null && _savedObject.Kind==kind)
            return ObjectPropertyColumns.DeserializeObject(ObjectPropertyColumns.SerializeObject(_savedObject.Model),type);
        var model=Activator.CreateInstance(type)!;
        Seed(model,_design?.Model);
        return model;
    }

    private static void Seed(object target,CAD_Model? source)
    {
        if(source is null)return;
        Set(target,"Name",source.Name);Set(target,"Title",source.Name);Set(target,"Description",source.Description);Set(target,"Version",source.Version);
        if(target is CAD_Assembly assembly)assembly.MyModel=source;
        if(target is CAD_Drawing drawing)drawing.MyModel=source;
        if(target is CAD_Part part)part.CurrentModel=source;
    }

    private static void Set(object target,string property,object? value)
    {
        var info=target.GetType().GetProperty(property);
        if(info?.CanWrite==true && (value is null || info.PropertyType.IsInstanceOfType(value)))info.SetValue(target,value);
    }

    public async Task InitializeAsync()
    {
        if(_project.FusionId.StartsWith("local-design:",StringComparison.Ordinal))
        {
            Status="This design is not linked to a Fusion project. Its properties can be edited and saved; create a Fusion project to enable Add to CAD.";
            OnPropertyChanged(nameof(CanAddToCad));return;
        }
        IsBusy=true;Status="Checking the linked Fusion project for a saved model...";
        try
        {
            using var runner=new global::Fusion.Scripting.FusionPythonHttpRunner();
            var contents=await new FusionProjectContentsService(runner).ListAsync(_project.FusionId);
            _fusionModel=contents.Files.FirstOrDefault(x=>x.Type is "Part" or "Assembly" or "Hybrid");
            Status=Model is CAD_Drawing && _fusionModel is null
                ? "Save a Part, Assembly, or Hybrid model in the linked Fusion project before adding this drawing."
                : $"Ready to add this {FusionTypeFor(Model)} to Fusion project {_project.Name}.";
        }
        catch(Exception ex){Status="Properties are available, but Fusion could not be inspected: "+ex.Message;}
        finally{IsBusy=false;OnPropertyChanged(nameof(CanAddToCad));}
    }

    public void Save(object model)
    {
        if(model is CAD_Assembly parent)
            foreach(var child in parent.MySubassemblies)
            {
                child.IsSubAssembly=true;
                child.MyParentAssembly=new CAD_Assembly {AssemblyId=parent.AssemblyId,Name=parent.Name,Version=parent.Version,Description=parent.Description};
            }
        var kind=KindFor(DesignType);
        var existingId=_savedObject?.Kind==kind?_savedObject.Id:null;
        _savedObject=_objectStore.Save(_project,kind,model,existingId,_design?.Id);
        Model=model;
        if(_design is not null)
        {
            var designModel=_geometryDraft ?? _design.Model;
            var name=(string?)(model.GetType().GetProperty("Name")??model.GetType().GetProperty("Title"))?.GetValue(model);
            var description=(string?)model.GetType().GetProperty("Description")?.GetValue(model);
            if(!string.IsNullOrWhiteSpace(name))designModel.Name=name.Trim();
            designModel.Description=description;
            designModel.ModelType=DesignType switch
            {
                "CAD_Assembly"=>CAD_Model.CAD_ModelTypeEnum.Assembly,
                "CAD_Drawing"=>CAD_Model.CAD_ModelTypeEnum.Drawing,
                "CAD_Part"=>CAD_Model.CAD_ModelTypeEnum.Component,
                _=>CAD_Model.CAD_ModelTypeEnum.Other
            };
            designModel.CAD_AppName=CAD_Model.CAD_AppEnum.Fusion360;
            designModel.FileType=DesignType=="CAD_Assembly"?CAD_Model.CAD_FileTypeEnum.f3z:
                DesignType=="CAD_Part"?CAD_Model.CAD_FileTypeEnum.f3d:CAD_Model.CAD_FileTypeEnum.other;
            _designsStore.Update(_project.ProjectId,_design.Id,designModel);
            if(SystemFor(model) is { ID: { Length: > 0 } systemId })
                _designsStore.LinkToSystem(_project.ProjectId,systemId,_design.Id,DesignType,_savedObject.Id);
        }
        Status=$"Saved {_savedObject.Name} to the {model.GetType().Name} table and updated {_savedObject.JsonPath}.";
    }

    public bool CanAddToCad=>!IsBusy && !_project.FusionId.StartsWith("local-design:",StringComparison.Ordinal)
        && Model is CAD_Part or CAD_Assembly or CAD_Drawing
        && (Model is not CAD_Drawing || _fusionModel is not null);

    public async Task AddToCadAsync(object model)
    {
        var type=FusionTypeFor(model);
        if(_project.FusionId.StartsWith("local-design:",StringComparison.Ordinal))
            throw new InvalidOperationException("Create and link a Fusion project before adding this design to CAD.");
        if(type=="Drawing" && _fusionModel is null)
            throw new InvalidOperationException("Save a Part, Assembly, or Hybrid model in this Fusion project to use as the drawing source.");
        IsBusy=true;Status=$"Starting a new Fusion {type} in {_project.Name}...";
        try
        {
            using var runner=new global::Fusion.Scripting.FusionPythonHttpRunner();
            await new FusionProjectContentsService(runner).NewAsync(
                _project.FusionId,type,type=="Drawing"?_fusionModel!.Id:null);
            Status=$"Started a new {type} in Fusion project {_project.Name}. Complete the Fusion workflow and save it to keep the design.";
        }
        finally{IsBusy=false;OnPropertyChanged(nameof(CanAddToCad));}
    }

    private static string FusionTypeFor(object model)=>model switch
    {
        CAD_Drawing=>"Drawing",
        CAD_Assembly=>"Assembly",
        CAD_Part=>"Part",
        _=>throw new InvalidOperationException("Add to CAD supports CAD_Part, CAD_Assembly, and CAD_Drawing designs.")
    };

    private static string TypeFor(CAD_Model.CAD_ModelTypeEnum? type)=>type switch
    {
        CAD_Model.CAD_ModelTypeEnum.Assembly=>"CAD_Assembly",
        CAD_Model.CAD_ModelTypeEnum.Drawing=>"CAD_Drawing",
        CAD_Model.CAD_ModelTypeEnum.Other=>"CAD_Library",
        _=>"CAD_Part"
    };
    private static string ClassNameFor(string kind)=>kind=="Electronics Library"?"CAD_Library":"CAD_"+kind;
    private static SE_System? SystemFor(object model)=>model switch
    {
        CAD_Part part=>part.CurrentModel?.MySystem,
        CAD_Assembly assembly=>assembly.MyModel?.MySystem,
        CAD_Drawing drawing=>drawing.MyModel?.MySystem,
        _=>null
    };
    private static string KindFor(string className)=>className switch
    {
        "CAD_Part"=>"Part","CAD_Assembly"=>"Assembly","CAD_Drawing"=>"Drawing","CAD_Library"=>"Electronics Library",
        _=>throw new ArgumentException("Choose a supported design type.")
    };
}
