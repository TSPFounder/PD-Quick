using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PDQStudio.Services;

namespace PDQStudio.ViewModels;
public sealed partial class WorldDetailViewModel
{
    private readonly AnalysesStore _analysesStore = new();
    private readonly DatcomAnalysisCatalog _datcomAnalyses = new();
    public ObservableCollection<AnalysisModel> Analyses { get; } = new();
    public IReadOnlyList<AnalysisModelType> AnalysisTypes { get; } = Enum.GetValues<AnalysisModelType>();
    [ObservableProperty] private AnalysisModelType _selectedAnalysisType = AnalysisModelType.Simulink;
    [ObservableProperty] private string _analysisName = "";
    [ObservableProperty] private string _analysisDescription = "";
    [ObservableProperty] private string _analysesStatus = "";
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveAnalysisCommand))]
    [NotifyCanExecuteChangedFor(nameof(EditAnalysisCommand))]
    private AnalysisModel? _selectedAnalysis;

    partial void OnSelectedAnalysisChanged(AnalysisModel? value)
    {
        if (value is not null) SelectedAnalysisType = value.ModelType;
    }

    [RelayCommand(CanExecute = nameof(CanRemoveAnalysis))]
    private void EditAnalysis()
    {
        if (SelectedAnalysis is not { } selected) return;
        try
        {
            if (selected.ModelType == AnalysisModelType.Datcom)
            {
                var datcom = _datcomAnalyses.Find(World.WorldId.ToString(), selected.Id) ?? throw new InvalidOperationException("The DATCOM model is no longer in this project.");
                var draft = DatcomModelSerialization.Clone(datcom);
                var editor = new PDQStudio.Views.DatcomModelEditorWindow(draft) { Owner = Application.Current.MainWindow };
                if (editor.ShowDialog() != true) return;
                _datcomAnalyses.Save(World.WorldId.ToString(),draft);
                RefreshAnalyses(); SelectedAnalysis=Analyses.FirstOrDefault(a=>a.Id==draft.ID && a.ModelType==AnalysisModelType.Datcom);
                AnalysesStatus=$"Saved {draft.Name}.";return;
            }
            if (SelectedAnalysisType == AnalysisModelType.Datcom)
                throw new InvalidOperationException("Select a DATCOM model to edit, or choose the selected analysis's model type.");
            var popup = new PDQStudio.Views.EditAnalysisWindow(selected, SelectedAnalysisType, _analysesStore)
                { Owner = Application.Current.MainWindow };
            popup.ShowDialog();
            if (popup.SavedRecord is not { } saved) return;
            RefreshAnalyses();
            SelectedAnalysis = Analyses.FirstOrDefault(a => a.Id == saved.Id);
            AnalysesStatus = $"Saved {saved.Name}.";
        }
        catch (Exception ex) { AnalysesStatus = "Could not edit analysis: " + ex.Message; }
    }

    [RelayCommand]
    public void RefreshAnalyses()
    {
        try
        {
            var id = SelectedAnalysis?.Id;
            var models = _analysesStore.Load(World.WorldId).Concat(_datcomAnalyses.Load(World.WorldId.ToString())).OrderBy(m=>m.Name,StringComparer.OrdinalIgnoreCase).ThenBy(m=>m.Id).ToArray();
            Analyses.Clear();
            foreach (var model in models) Analyses.Add(model);
            SelectedAnalysis = models.FirstOrDefault(m => m.Id == id);
            AnalysesStatus = models.Length == 0 ? "No analysis models have been created for this project."
                : $"{models.Length} analysis models in this project.";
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
            if (SelectedAnalysisType == AnalysisModelType.Datcom)
            {
                var datcom=_datcomAnalyses.Create(World.WorldId.ToString(),name,AnalysisDescription);
                RefreshAnalyses();SelectedAnalysis=Analyses.FirstOrDefault(m=>m.ModelType==AnalysisModelType.Datcom && m.Id==datcom.ID);
                AnalysisName="";AnalysisDescription="";AnalysesStatus=$"Created {datcom.Name}.";return;
            }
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

    private bool CanRemoveAnalysis() => SelectedAnalysis is not null;
    [RelayCommand(CanExecute = nameof(CanRemoveAnalysis))]
    private void RemoveAnalysis()
    {
        if (SelectedAnalysis is not { } analysis) return;
        if (MessageBox.Show($"Remove '{analysis.Name}' from this project and the database?",
            "Remove Analysis", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            if (analysis.ModelType == AnalysisModelType.Datcom)
            {
                _datcomAnalyses.Remove(World.WorldId.ToString(),analysis.Id);
                RefreshAnalyses();AnalysesStatus=$"Removed {analysis.Name}.";return;
            }
            if (!_analysesStore.Remove(World.WorldId.ToString(), analysis.Id))
                throw new InvalidOperationException("The selected analysis is no longer in this project.");
            RefreshAnalyses();
            AnalysesStatus = $"Removed {analysis.Name}.";
        }
        catch (Exception ex) { AnalysesStatus = "Could not remove analysis model: " + ex.Message; }
    }
}
