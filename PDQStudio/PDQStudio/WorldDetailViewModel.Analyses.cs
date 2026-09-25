using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PDQStudio.Services;

namespace PDQStudio.ViewModels;
public sealed partial class WorldDetailViewModel
{
    private readonly AnalysesStore _analysesStore = new();
    public ObservableCollection<AnalysisModel> Analyses { get; } = new();
    public IReadOnlyList<AnalysisModelType> AnalysisTypes { get; } = Enum.GetValues<AnalysisModelType>();
    [ObservableProperty] private AnalysisModelType _selectedAnalysisType = AnalysisModelType.Simulink;
    [ObservableProperty] private string _analysisName = "";
    [ObservableProperty] private string _analysisDescription = "";
    [ObservableProperty] private string _analysesStatus = "";
    [ObservableProperty] private AnalysisModel? _selectedAnalysis;

    [RelayCommand]
    public void RefreshAnalyses()
    {
        try
        {
            var id = SelectedAnalysis?.Id;
            var models = _analysesStore.Load(World.WorldId);
            Analyses.Clear();
            foreach (var model in models) Analyses.Add(model);
            SelectedAnalysis = models.FirstOrDefault(m => m.Id == id);
            AnalysesStatus = models.Count == 0 ? "No analysis models have been created for this project."
                : $"{models.Count} analysis models in this project.";
        }
        catch (Exception ex) { AnalysesStatus = "Could not load analysis models: " + ex.Message; }
    }

    [RelayCommand]
    private void CreateAnalysis()
    {
        try
        {
            var name = string.IsNullOrWhiteSpace(AnalysisName)
                ? $"{World.Name} - {SelectedAnalysisType}" : AnalysisName.Trim();
            var model = _analysesStore.Create(World.WorldId, name, AnalysisDescription, SelectedAnalysisType);
            // Update only after the database insert succeeds.
            Analyses.Add(model);
            SelectedAnalysis = model;
            AnalysisName = "";
            AnalysisDescription = "";
            AnalysesStatus = $"Created {model.Name}.";
        }
        catch (Exception ex) { AnalysesStatus = "Could not create analysis model: " + ex.Message; }
    }
}
