using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using PDQStudio.Services;

namespace PDQStudio.ViewModels;
public sealed partial class WorldDetailViewModel
{
    private readonly SimulationsStore _simulationsStore = new();
    public ObservableCollection<SimulationRecord> Simulations { get; } = new();
    [ObservableProperty] private string _simulationName = "";
    [ObservableProperty] private string _simulationDescription = "";
    [ObservableProperty] private string _simulationProjectPath = "";
    [ObservableProperty] private string _simulationsStatus = "";
    [ObservableProperty] private SimulationRecord? _selectedSimulation;

    [RelayCommand]
    public void RefreshSimulations()
    {
        try
        {
            var id = SelectedSimulation?.Id;
            var records = _simulationsStore.Load(World.WorldId);
            Simulations.Clear();
            foreach (var record in records) Simulations.Add(record);
            SelectedSimulation = records.FirstOrDefault(r => r.Id == id);
            SimulationsStatus = records.Count == 0 ? "No simulations have been created for this project."
                : $"{records.Count} simulations in this project.";
        }
        catch (Exception ex) { SimulationsStatus = "Could not load simulations: " + ex.Message; }
    }

    [RelayCommand]
    private void BrowseSimulationProject()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select Unreal Engine project",
            Filter = "Unreal Engine projects (*.uproject)|*.uproject",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog() != true) return;
        SimulationProjectPath = dialog.FileName;
        if (string.IsNullOrWhiteSpace(SimulationName))
            SimulationName = System.IO.Path.GetFileNameWithoutExtension(dialog.FileName);
    }

    [RelayCommand]
    private void CreateSimulation()
    {
        try
        {
            var name = string.IsNullOrWhiteSpace(SimulationName)
                ? $"{World.Name} - Simulation" : SimulationName.Trim();
            var record = _simulationsStore.Create(World.WorldId, name, SimulationDescription, SimulationProjectPath);
            // Publish to the view only after the database insert succeeds.
            Simulations.Add(record);
            SelectedSimulation = record;
            SimulationName = "";
            SimulationDescription = "";
            SimulationProjectPath = "";
            SimulationsStatus = $"Created {record.Name}.";
        }
        catch (Exception ex) { SimulationsStatus = "Could not create simulation: " + ex.Message; }
    }
}
