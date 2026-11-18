using System.Configuration;
using System.Data;
using System.Windows;
using System.Windows.Threading;
using PDQStudio.Services;
using PDQStudio.ViewModels;

namespace PDQStudio
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        private PdqUriForwarder.Listener? _pdqListener;

        protected override void OnStartup(StartupEventArgs e)
        {
            // Started by a pdq: link (Simulink > Requirements > follow link). If PD Quick is already
            // running, hand the link to it and exit, so the requirement opens in the existing window.
            var link = e.Args.FirstOrDefault(a => a.StartsWith("pdq:", StringComparison.OrdinalIgnoreCase));
            if (link is not null && PdqUriForwarder.TrySend(link, TimeSpan.FromSeconds(2)))
            {
                Shutdown(0);
                return;
            }

            try { new Services.FusionCadObjectStore().Initialize(); new Services.ManufacturingToolStore().Initialize(); new Services.SysMlObjectSchema().Initialize(); }
            catch (Exception ex)
            {
                MessageBox.Show("Could not initialize project database tables: " + ex.Message,
                    "Database initialization", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(1);
                return;
            }

            _pdqListener = PdqUriForwarder.TryListen(id => Dispatcher.BeginInvoke(() => OpenRequirement(id)));
            RegisterPdqScheme();
            Views.PopupListSearch.Register();
            AppearanceService.Initialize();
            base.OnStartup(e);

            // MainWindow comes from StartupUri, which is processed after OnStartup returns.
            if (link is not null && PdqUri.TryParseRequirement(link, out var requirementId))
                Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => OpenRequirement(requirementId));
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _pdqListener?.Dispose();
            base.OnExit(e);
        }

        /// <summary>
        /// Keep HKCU\Software\Classes\pdq pointing at this exe, so links followed in Simulink open
        /// PD Quick. Per user, so no elevation; failure only means links fall back to MATLAB's dialog.
        /// </summary>
        private static void RegisterPdqScheme()
        {
            if (PdqUriRegistration.CurrentExecutable(Environment.ProcessPath) is not { } exe) return;
            try { PdqUriRegistration.EnsureRegistered(exe); }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException) { }
        }

        private void OpenRequirement(string requirementId)
        {
            if (MainWindow is not { } window || window.DataContext is not MainViewModel shell) return;
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
            // Activate alone does not raise a window over the one the user clicked in (MATLAB);
            // toggling Topmost does, without leaving it always-on-top.
            window.Topmost = true;
            window.Topmost = false;
            if (shell.OpenRequirement(requirementId) is { } problem)
                MessageBox.Show(window, problem, "PD Quick requirement", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

}
