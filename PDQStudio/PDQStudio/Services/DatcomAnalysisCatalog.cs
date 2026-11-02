using DATCOM;
namespace PDQStudio.Services;

/// <summary>Exposes project DATCOM models in the Analysis list without duplicating their records.</summary>
public sealed class DatcomAnalysisCatalog
{
    private readonly DatcomModelsStore store;
    public DatcomAnalysisCatalog(DatcomModelsStore? store=null) => this.store=store??new DatcomModelsStore();
    public IReadOnlyList<AnalysisModel> Load(string projectId) => store.Load(projectId).Select(m=>ToAnalysis(projectId,m)).ToArray();
    public static AnalysisModel ToAnalysis(string projectId,DATCOM_Model m) => new(m.ID,projectId,m.Name,m.Description,AnalysisModelType.Datcom);
    public DATCOM_Model? Find(string projectId,string id) => store.Load(projectId).SingleOrDefault(m=>m.ID==id);
    public DATCOM_Model Create(string projectId,string name,string? description)
    {
        var model=new DATCOM_Model {ID=Guid.NewGuid().ToString(),Name=name,Description=description??""};store.Save(projectId,model);return model;
    }
    public void Save(string projectId,DATCOM_Model model) => store.Save(projectId,model);
    public void Remove(string projectId,string id) => store.Remove(projectId,id);
}
