// MainViewModel.cs
// Shell view model. Owns navigation between Dashboard / WorldDetail / Library,
// tool status indicators, and wizard overlay state.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using PDQStudio.Models;
using PDQStudio.Services;
using PDQStudio.Views;
using System.Windows;

namespace PDQStudio.ViewModels
{
    public sealed partial class MainViewModel : ObservableObject,
        IRecipient<OpenWizardMessage>,
        IRecipient<OpenWorldMessage>,
        IRecipient<WorldCreatedMessage>, IRecipient<RemoveWorldMessage>, IRecipient<RenameWorldMessage>
    {
        private readonly ToolStatusService _toolStatus;

        // ------------------------------------------------------------------
        // Child view models
        // ------------------------------------------------------------------

        public DashboardViewModel Dashboard { get; } = new();
        public NewWorldWizardViewModel Wizard { get; } = new();
        public LibraryViewModel Library { get; } = new();

        [ObservableProperty] private ObservableObject? _currentView;
        [ObservableProperty] private bool _isWizardOpen;
        [ObservableProperty] private string _activeNavItem = "Dashboard";

        // ------------------------------------------------------------------
        // Tool status (bound to status bar)
        // ------------------------------------------------------------------

        public ToolStatusService ToolStatus => _toolStatus;

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        private readonly WorldLibraryService _library = new();

        public MainViewModel()
        {
            _toolStatus = new ToolStatusService();
            CurrentView = Dashboard;

            LoadLibrary();

            WeakReferenceMessenger.Default.RegisterAll(this);
        }

        private void LoadLibrary()
        {
            var worlds = _library.Load();

            foreach (var world in worlds)
                Dashboard.Worlds.Add(world);

            // Seed the samples ONLY on a genuinely empty first run. Adding them whenever the
            // list is empty would resurrect them every launch, so deleting the last world
            // would appear to work and then undo itself on restart.
            if (_library.WasMissing && _library.LoadMessage is null)
                Dashboard.SeedSampleWorlds();

            if (_library.LoadMessage is not null)
                Dashboard.StatusMessage = _library.LoadMessage;
        }

        public void Receive(RemoveWorldMessage message)
        {
            var world = message.World;
            if (!Dashboard.Worlds.Contains(world)) return;
            if (!RemovalConfirmation.Confirm(null, $"Remove '{world.Name}' from the project library? Model files will remain on disk.", "Remove Project")) return;
            try
            {
                // Persist first so a failed write leaves the visible library unchanged.
                _library.Save(Dashboard.Worlds.Where(w => w != world));
                Dashboard.Worlds.Remove(world);
                if (CurrentView is WorldDetailViewModel detail && detail.World == world)
                    NavigateDashboard();
                Dashboard.StatusMessage = $"Removed {world.Name} from the library. Model files were kept.";
            }
            catch (Exception ex)
            {
                Dashboard.StatusMessage = $"Could not remove {world.Name}: {ex.Message}";
            }
        }

        public void Receive(RenameWorldMessage message)
        {
            var world = message.World;
            if (!Dashboard.Worlds.Contains(world)) return;
            var popup = new RenameProjectWindow(world.Name) { Owner = Application.Current?.MainWindow };
            if (popup.ShowDialog() != true) return;
            var newName = popup.ProjectName.Trim();
            if (Dashboard.Worlds.Any(x => x != world &&
                string.Equals(x.Name, newName, StringComparison.OrdinalIgnoreCase)))
            {
                Dashboard.StatusMessage = $"A project named '{newName}' already exists.";
                return;
            }
            var oldName = world.Name;
            var oldModified = world.LastModifiedOn;
            try
            {
                world.Name = newName;
                world.LastModifiedOn = DateTimeOffset.Now;
                _library.Save(Dashboard.Worlds);
                var index = Dashboard.Worlds.IndexOf(world);
                Dashboard.Worlds[index] = world;
                Dashboard.StatusMessage = $"Renamed {oldName} to {newName}. All project data remains linked by project ID {world.WorldId}.";
            }
            catch (Exception ex)
            {
                world.Name = oldName;
                world.LastModifiedOn = oldModified;
                Dashboard.StatusMessage = $"Could not rename {oldName}: {ex.Message}";
            }
        }

        private void SaveLibrary()
        {
            try
            {
                _library.Save(Dashboard.Worlds);
            }
            catch (Exception ex)
            {
                // A failed save must SAY SO. Swallowing it would leave the world visible on
                // screen and absent from disk -- looking saved is worse than failing to save,
                // because nobody retries something that appeared to work.
                Dashboard.StatusMessage =
                    $"Could not save the project library to {_library.Path}: {ex.Message}";
            }
        }

        /// <summary>
        /// Open a requirement named by a pdq: link from Simulink: find its project and mission,
        /// switch to that project, and select the requirement on its Requirements tab. Returns a
        /// message for the user when it cannot, rather than throwing into the link handler.
        /// </summary>
        public string? OpenRequirement(string requirementId)
        {
            RequirementLocation? location;
            try { location = new RequirementsStore().Locate(requirementId); }
            catch (Exception ex) { return $"Could not look up requirement {requirementId}: {ex.Message}"; }
            if (location is null)
                return $"Requirement {requirementId} is not in this PD Quick database. It may have been removed, " +
                       "or the Simulink link may come from another computer's catalog.";
            var world = Dashboard.Worlds.FirstOrDefault(w => w.WorldId == location.ProjectId);
            if (world is null)
                return $"Requirement '{location.Title}' belongs to a project that is not in the project library.";
            if (CurrentView is not WorldDetailViewModel detail || detail.World != world)
            {
                detail = new WorldDetailViewModel(world);
                CurrentView = detail;
            }
            ActiveNavItem = "World";
            IsWizardOpen = false;
            detail.ShowRequirement(location.MissionId, location.Kind, requirementId);
            return null;
        }

        // ------------------------------------------------------------------
        // Navigation commands
        // ------------------------------------------------------------------

        [RelayCommand]
        private void NavigateDashboard()
        {
            CurrentView = Dashboard;
            ActiveNavItem = "Dashboard";
            IsWizardOpen = false;
        }

        [RelayCommand]
        private void NavigateLibrary()
        {
            CurrentView = Library;
            ActiveNavItem = "Systems Library";
            IsWizardOpen = false;
        }

        [RelayCommand]
        private void CloseWizard()
        {
            IsWizardOpen = false;
            Wizard.Reset();
        }

        // ------------------------------------------------------------------
        // Message handlers
        // ------------------------------------------------------------------

        public void Receive(OpenWizardMessage message)
        {
            Wizard.Reset();
            IsWizardOpen = true;
        }

        public void Receive(OpenWorldMessage message)
        {
            CurrentView = new WorldDetailViewModel(message.World);
            ActiveNavItem = "World";
            IsWizardOpen = false;
        }

        /// <summary>
        /// THE WIZARD'S COMPLETION HANDLER, WHICH DID NOT EXIST.
        ///
        /// NewWorldWizardViewModel has always ended by sending WorldCreatedMessage, and until
        /// now NOTHING ANYWHERE IMPLEMENTED IRecipient&lt;WorldCreatedMessage&gt;. RegisterAll
        /// only registers the recipient interfaces a type actually implements, so the message
        /// was sent into an empty room: no world added, no navigation, and the overlay left
        /// open exactly as it was. From the outside that is indistinguishable from a hang, and
        /// it happened even when the name was filled in correctly.
        ///
        /// A messenger send with no recipient is silent BY DESIGN -- that is what makes
        /// WeakReferenceMessenger decoupled, and it is also why this class of bug does not
        /// announce itself. Adding a message type and forgetting the handler compiles, runs,
        /// and does nothing.
        /// </summary>
        public void Receive(WorldCreatedMessage message)
        {
            Dashboard.Worlds.Add(message.World);
            SaveLibrary();

            IsWizardOpen = false;
            Wizard.Reset();

            // Open the thing that was just made, mirroring OpenWorldMessage. The new card is
            // also on the dashboard behind this, so navigating away loses nothing.
            CurrentView = new WorldDetailViewModel(message.World);
            ActiveNavItem = "World";
        }
    }
}
