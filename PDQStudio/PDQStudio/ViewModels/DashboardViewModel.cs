// DashboardViewModel.cs
// Backs the Dashboard view — world cards and the New World command.

using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using PDQStudio.Models;
using DWM.Shared;
using DWM.Shared.Economy;

namespace PDQStudio.ViewModels
{
    public sealed partial class DashboardViewModel : ObservableObject
    {
        public ObservableCollection<WorldProject> Worlds { get; } = new();

        [ObservableProperty] private string _statusMessage = string.Empty;

        public string ProjectCountLabel =>
            $"{Worlds.Count} {(Worlds.Count == 1 ? "project" : "projects")} in your library";

        public DashboardViewModel()
        {
            Worlds.CollectionChanged += (_, _) => OnPropertyChanged(nameof(ProjectCountLabel));
        }

        [RelayCommand]
        private void LaunchDwm()
        {
            const string editor = @"C:\Program Files\Epic Games\UE_5.8\Engine\Binaries\Win64\UnrealEditor.exe";
            const string project = @"C:\DreamWorldMaker\Repos\DWM\DWM.uproject";
            if (!File.Exists(editor) || !File.Exists(project))
            {
                StatusMessage = "DWM requires UE 5.8 and C:\\DreamWorldMaker\\Repos\\DWM\\DWM.uproject.";
                return;
            }

            try
            {
                var start = new System.Diagnostics.ProcessStartInfo(editor)
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(project)!
                };
                start.ArgumentList.Add(project);
                using var process = System.Diagnostics.Process.Start(start);
                StatusMessage = process is null ? "DWM could not be started." : "DWM launch requested (UE 5.8).";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Could not launch DWM: {ex.Message}";
            }
        }

        /// <summary>
        /// The two hardcoded sample worlds that used to be added in the constructor, kept as
        /// SEED DATA FOR A GENUINELY EMPTY LIBRARY ONLY.
        ///
        /// The distinction matters: adding them unconditionally would resurrect them every
        /// launch, so deleting a sample world would appear to work and then undo itself, and
        /// a user with a real library would find two strangers in it. MainViewModel calls this
        /// only when the store reports no file at all.
        /// </summary>
        public void SeedSampleWorlds()
        {
            Worlds.Add(new WorldProject
            {
                Name        = "Tracer Pendulum",
                Description = "Single rigid body — the Phase 3 tracer bullet project",
                Version     = "0.1.0",
            });
            Worlds.Add(new WorldProject
            {
                Name        = "Satellite Bus Demo",
                Description = "Structural modes under launch loading",
                Version     = "0.2.0",
            });
        }

        [RelayCommand]
        private void OpenNewWorldWizard() =>
            WeakReferenceMessenger.Default.Send(new OpenWizardMessage());

        [RelayCommand]
        private void ExportTestPackage()
        {
            const string outputPath = @"C:\DreamWorldMaker\Repos\DWM_Dev\Content\Databases\pendulum.db";
            const string simResultsCsv = @"C:\DWM\out\pendulum_results.csv";

            var exporter = new DWM.Shared.WorldPackageExporter();
            exporter.WritePendulum(outputPath, "pendulum", simResultsCsv);

            var source = File.Exists(simResultsCsv) ? "Simscape CSV" : "analytic small-angle fallback";
            StatusMessage = $"Package written to {outputPath} ({source}).";
        }

        [RelayCommand]
        private void ExportEconomyPackage()
        {
            const string outputPath = @"C:\DreamWorldMaker\Repos\DWM_Dev\Content\Databases\economy.db";

            var seeder = new EconomySeeder();
            seeder.WriteEconomy(outputPath);

            StatusMessage = $"Economy package written to {outputPath}.";
        }

        [RelayCommand]
        private void RemoveWorld(WorldProject? world)
        {
            if (world is null) return;
            WeakReferenceMessenger.Default.Send(new RemoveWorldMessage(world));
        }

        [RelayCommand]
        private void OpenWorld(WorldProject? world)
        {
            if (world is null) return;
            WeakReferenceMessenger.Default.Send(new OpenWorldMessage(world));
        }
    }
}
