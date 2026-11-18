using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using PDQStudio.Services;

namespace PDQStudio.ViewModels;
public sealed partial class WorldDetailViewModel
{
    [RelayCommand]
    private void ExportEconomyPackage()
    {
        const string outputPath = @"C:\DreamWorldMaker\Repos\DWM_Dev\Content\Databases\economy.db";
        try
        {
            new DWM.Shared.Economy.EconomySeeder().WriteEconomy(outputPath);
            SimulationsStatus = $"Economy package written to {outputPath}.";
        }
        catch (Exception ex)
        {
            SimulationsStatus = "Could not export economy package: " + ex.Message;
        }
    }

    private readonly SimulationsStore _simulationsStore = new();
    public ObservableCollection<SimulationRecord> Simulations { get; } = new();
    [ObservableProperty] private string _simulationName = "";
    [ObservableProperty] private string _simulationDescription = "";
    [ObservableProperty] private string _simulationProjectPath = "";
    [ObservableProperty] private string _simulationsStatus = "";
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveSimulationCommand))]
    [NotifyCanExecuteChangedFor(nameof(EditSimulationCommand))]
    private SimulationRecord? _selectedSimulation;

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

    [RelayCommand(CanExecute = nameof(CanRemoveSimulation))]
    private void EditSimulation()
    {
        if(SelectedSimulation is not { } selected)return;
        try
        {
            var popup=new PDQStudio.Views.EditSimulationWindow(selected,_simulationsStore){Owner=Application.Current.MainWindow};
            popup.ShowDialog();RefreshSimulations();
            SelectedSimulation=Simulations.FirstOrDefault(s=>s.Id==selected.Id);
        }
        catch(Exception ex){SimulationsStatus="Could not edit simulation: "+ex.Message;}
    }

    private bool CanRemoveSimulation() => SelectedSimulation is not null;
    [RelayCommand(CanExecute = nameof(CanRemoveSimulation))]
    private void RemoveSimulation()
    {
        if (SelectedSimulation is not { } simulation) return;
        if (MessageBox.Show($"Remove '{simulation.Name}' from this project and the database? Its Unreal project will be retained.",
            "Remove Simulation", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            if (!_simulationsStore.Remove(World.WorldId.ToString(), simulation.Id))
                throw new InvalidOperationException("The selected simulation is no longer in this project.");
            RefreshSimulations();
            SimulationsStatus = $"Removed {simulation.Name}. Its Unreal project was retained.";
        }
        catch (Exception ex) { SimulationsStatus = "Could not remove simulation: " + ex.Message; }
    }
}
