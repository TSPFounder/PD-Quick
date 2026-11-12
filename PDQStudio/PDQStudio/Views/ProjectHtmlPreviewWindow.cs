using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using DWM.Shared.Integrations;
using DWM.Shared.Reporting;
using Microsoft.Win32;
using PDQStudio.Services;

namespace PDQStudio.Views;

internal sealed class ProjectHtmlPreviewWindow : Window
{
    public ProjectHtmlPreviewWindow(ProjectDocumentsStore store, string projectId, string sourcePath, string? displayTitle = null)
    {
        var snapshot = WordHtmlSnapshot.Read(sourcePath, displayTitle);
        var context = new IntegrationContext(store.DatabasePath);
        Title = $"HTML Preview — {snapshot.Title}";
        Width = 1100;
        Height = 800;
        MaxHeight = SystemParameters.WorkArea.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var layout = new DockPanel { Margin = new Thickness(12) };
        Content = layout;
        var controls = new StackPanel();
        DockPanel.SetDock(controls, Dock.Top);
        layout.Children.Add(controls);
        var local = new WrapPanel();
        controls.Children.Add(local);
        var publish = new WrapPanel();
        controls.Children.Add(publish);
        var historyRow = new WrapPanel();
        controls.Children.Add(historyRow);
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
        controls.Children.Add(status);
        var viewer = new WebBrowser();
        layout.Children.Add(viewer);
        viewer.Navigating += (_, e) =>
        {
            if (e.Uri is null || e.Uri.OriginalString.StartsWith("about:blank", StringComparison.OrdinalIgnoreCase)) return;
            e.Cancel = true;
            if (e.Uri.Scheme == "https")
            {
                try { OpenBrowser(e.Uri.AbsoluteUri); }
                catch (Exception ex) { status.Text = ex.Message; }
            }
        };
        Loaded += (_, _) => viewer.NavigateToString(Encoding.UTF8.GetString(snapshot.Bytes));

        var account = new ComboBox { Width = 270, DisplayMemberPath = nameof(IntegrationAccount.DisplayName) };
        var libraries = new ComboBox { Width = 215, DisplayMemberPath = nameof(Destination.Name), Margin = new Thickness(5, 3, 5, 3) };
        var history = new ComboBox { Width = 365, DisplayMemberPath = nameof(ProjectHtmlPublication.Label) };
        bool busy = false;
        Closing += (_, args) => args.Cancel = busy;
        LoadAccounts();
        RefreshHistory();
        account.SelectionChanged += (_, _) => libraries.ItemsSource = null;

        Button(local, "Save HTML…", () =>
        {
            var picker = new SaveFileDialog
            {
                Filter = "HTML files (*.html)|*.html", FileName = snapshot.Title,
                DefaultExt = ".html", AddExtension = true
            };
            if (picker.ShowDialog(this) == true)
            {
                if (!Path.GetExtension(picker.FileName).Equals(".html", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Choose an .html filename.");
                File.WriteAllBytes(picker.FileName, snapshot.Bytes);
                status.Text = "Saved " + picker.FileName;
            }
            return Task.CompletedTask;
        });
        Button(local, "Open in Browser", () =>
        {
            var cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                IntegrationContext.AppId, "HtmlPreview");
            Directory.CreateDirectory(cache);
            var file = Path.Combine(cache, snapshot.HtmlHash + ".html");
            if (!File.Exists(file) || ReportFiles.Hash(file) != snapshot.HtmlHash)
                File.WriteAllBytes(file, snapshot.Bytes);
            OpenBrowser(file);
            return Task.CompletedTask;
        });
        Button(local, "Connect SharePoint…", () =>
        {
            var integrations = new IntegrationsWindow(integrationContext: context) { Owner = this };
            integrations.ShowDialog();
            LoadAccounts();
            libraries.ItemsSource = null;
            return Task.CompletedTask;
        });
        publish.Children.Add(account);
        Button(publish, "Load Libraries", async () =>
        {
            await using var provider = OpenProvider(SelectedAccount());
            var items = await provider.DocumentLibrariesAsync(CancellationToken.None);
            libraries.ItemsSource = items;
            libraries.SelectedIndex = items.Count > 0 ? 0 : -1;
            status.Text = items.Count == 0 ? "No document libraries are available on this site." : "Select a document library.";
        });
        publish.Children.Add(libraries);
        Button(publish, "Publish to SharePoint…", async () =>
        {
            var selected = SelectedAccount();
            if (libraries.SelectedItem is not Destination library)
                throw new InvalidOperationException("Load and select a SharePoint document library.");
            var prior = store.ListHtmlPublications(projectId, sourcePath).FirstOrDefault(row =>
                row.AccountId == selected.Id && row.Item.LibraryId == library.Id && row.HtmlHash == snapshot.HtmlHash);
            if (prior is not null)
            {
                history.SelectedItem = history.Items.Cast<ProjectHtmlPublication>().FirstOrDefault(row => row == prior);
                status.Text = "This snapshot already has a publication link for the selected library.";
                return;
            }
            if (MessageBox.Show(this, $"Publish this HTML snapshot to {library.Name} using {selected.Name}?",
                    "Publish HTML", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
            await using var provider = OpenProvider(selected);
            var publication = await provider.PublishHtmlAsync(library.Id, snapshot, CancellationToken.None);
            try
            {
                store.RecordHtmlPublication(projectId, sourcePath,
                    new(selected.Id, publication, snapshot.SourceHash, snapshot.HtmlHash, DateTimeOffset.UtcNow));
            }
            catch (Exception ex)
            {
                throw new IOException($"SharePoint saved {publication.Url}, but the project link could not be recorded. {ex.Message}", ex);
            }
            RefreshHistory();
            status.Text = $"Published {publication.FileName}. Use Open SharePoint Copy to view it.";
        });

        historyRow.Children.Add(history);
        Button(historyRow, "Open SharePoint Copy", async () =>
        {
            if (history.SelectedItem is not ProjectHtmlPublication publication)
                throw new InvalidOperationException("Select a published HTML snapshot.");
            var connected = context.Store.Accounts().FirstOrDefault(item => item.Id == publication.AccountId && item.Connected)
                ?? throw new InvalidOperationException("Reconnect the SharePoint account used for this publication.");
            await using var provider = OpenProvider(connected);
            if (!provider.IsPublicationUrl(publication.Item.Url))
                throw new InvalidOperationException("The saved link points outside the connected SharePoint tenant.");
            OpenBrowser(publication.Item.Url);
        });

        void LoadAccounts()
        {
            account.ItemsSource = context.Store.Accounts().Where(item => item.Provider == IntegrationProvider.SharePoint && item.Connected).ToArray();
            account.SelectedIndex = account.Items.Count > 0 ? 0 : -1;
        }
        void RefreshHistory()
        {
            history.ItemsSource = store.ListHtmlPublications(projectId, sourcePath);
            history.SelectedIndex = history.Items.Count > 0 ? 0 : -1;
        }
        IntegrationAccount SelectedAccount() => account.SelectedItem as IntegrationAccount
            ?? throw new InvalidOperationException("Use Connect SharePoint to add a Microsoft 365 site connection.");
        SharePointWorkProvider OpenProvider(IntegrationAccount connection) =>
            (SharePointWorkProvider)context.Provider(connection);
        void Button(Panel parent, string label, Func<Task> action)
        {
            var button = new Button { Content = label, Padding = new Thickness(9, 4, 9, 4), Margin = new Thickness(4, 3, 4, 3) };
            parent.Children.Add(button);
            button.Click += async (_, _) =>
            {
                if (busy) return;
                busy = true;
                status.Text = "";
                try { await action(); }
                catch (Exception ex) { status.Text = ex.Message; }
                finally { busy = false; }
            };
        }
    }

    private static void OpenBrowser(string path)
    {
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
