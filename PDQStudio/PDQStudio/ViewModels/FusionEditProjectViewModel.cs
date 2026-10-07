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
    private readonly FusionCadObjectStore _objectStore=new();
    private readonly DesignsStore _designsStore=new();
    private FusionCadObject? _savedObject;
    private FusionProjectFile? _fusionModel;
    private bool _changingType;
    private string? _fusionOperationId;

    public string Title=>"Edit Design";
    public string DesignName=>_design?.Model.Name??_project.Name;
    public string? DesignId=>_design?.Id;
    public string ProjectId=>_project.ProjectId;
    public IReadOnlyList<string> DesignTypes { get; }=["CAD_Part","CAD_Assembly","CAD_Drawing","CAD_Library"];
    [ObservableProperty] private string _designType="CAD_Part";
    [ObservableProperty] private object _model=new CAD_Part();
    [ObservableProperty] private string _status="";
    [ObservableProperty] private bool _isBusy;

    public event EventHandler? ModelChanged;

    public FusionEditProjectViewModel(SavedFusionProject project,ProjectDesign? design=null)
    {
        _project=project;_design=design;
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
            Status=_fusionModel is null
                ? "Edit the properties below. Add to CAD becomes available after a Part, Assembly, or Hybrid model is saved in the linked Fusion project."
                : $"Fusion model available: {_fusionModel.Name}.";
        }
        catch(Exception ex){Status="Properties are available, but Fusion could not be inspected: "+ex.Message;}
        finally{IsBusy=false;OnPropertyChanged(nameof(CanAddToCad));}
    }

    public void Save(object model)
    {
        var kind=KindFor(DesignType);
        var existingId=_savedObject?.Kind==kind?_savedObject.Id:null;
        _savedObject=_objectStore.Save(_project,kind,model,existingId,_design?.Id);
        Model=model;
        if(_design is not null)
        {
            var name=(string?)(model.GetType().GetProperty("Name")??model.GetType().GetProperty("Title"))?.GetValue(model);
            var description=(string?)model.GetType().GetProperty("Description")?.GetValue(model);
            if(!string.IsNullOrWhiteSpace(name))_design.Model.Name=name.Trim();
            _design.Model.Description=description;
            _design.Model.ModelType=DesignType switch
            {
                "CAD_Assembly"=>CAD_Model.CAD_ModelTypeEnum.Assembly,
                "CAD_Drawing"=>CAD_Model.CAD_ModelTypeEnum.Drawing,
                "CAD_Part"=>CAD_Model.CAD_ModelTypeEnum.Component,
                _=>CAD_Model.CAD_ModelTypeEnum.Other
            };
            _design.Model.CAD_AppName=CAD_Model.CAD_AppEnum.Fusion360;
            _design.Model.FileType=DesignType=="CAD_Assembly"?CAD_Model.CAD_FileTypeEnum.f3z:
                DesignType=="CAD_Part"?CAD_Model.CAD_FileTypeEnum.f3d:CAD_Model.CAD_FileTypeEnum.other;
            _designsStore.Update(_project.ProjectId,_design.Id,_design.Model);
            if(SystemFor(model) is { ID: { Length: > 0 } systemId })
                _designsStore.LinkToSystem(_project.ProjectId,systemId,_design.Id,DesignType,_savedObject.Id);
        }
        Status=$"Saved {_savedObject.Name} to the {model.GetType().Name} table and updated {_savedObject.JsonPath}.";
    }

    public bool CanAddToCad=>!IsBusy && _fusionModel is not null && Model is CAD_Part or CAD_Assembly;

    public async Task AddToCadAsync(object model)
    {
        if(model is not CAD_Part and not CAD_Assembly)throw new InvalidOperationException("Only CAD_Part and CAD_Assembly designs have an analogous Fusion component.");
        if(_fusionModel is null)throw new InvalidOperationException("No saved Fusion model exists in the linked Fusion project.");
        IsBusy=true;Status="Adding the design to Fusion...";
        try
        {
            using var runner=new global::Fusion.Scripting.FusionPythonHttpRunner();
            var contents=new FusionProjectContentsService(runner);
            await contents.OpenFileAsync(_project.FusionId,_fusionModel.Id);
            _fusionOperationId??=Guid.NewGuid().ToString("N");
            Status=await new FusionObjectCreator(runner).CreateAsync(_project.FusionId,model,_fusionOperationId);
        }
        finally{IsBusy=false;OnPropertyChanged(nameof(CanAddToCad));}
    }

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
