using System.Net.Http;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using CAD.Onshape;
using DWM.Shared.Integrations;

namespace PDQStudio.Views;

internal sealed class OnshapeWindow : Window
{
    private sealed record ApiKeys(string AccessKey, string SecretKey);
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(25) };

    private readonly WindowsSecretStore secrets = new(typeof(OnshapeWindow).Assembly.GetName().Name!);
    private readonly TextBox host = new() { Text = "cad.onshape.com" };
    private readonly PasswordBox accessKey = new();
    private readonly PasswordBox secretKey = new();
    private readonly TextBox documentUrl = new();
    private readonly ComboBox models = new() { DisplayMemberPath = nameof(OnshapeModelReference.Name) };
    private readonly ComboBox parts = new() { DisplayMemberPath = nameof(OnshapePart.Name) };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel form = new() { Margin = new Thickness(20) };
    private readonly StackPanel inputs = new();
    private readonly string? designName;
    private readonly OnshapeElementKind? designKind;
    private readonly Action<OnshapeModelReference?>? saveLink;
    private OnshapeModelReference? linkedModel;
    private bool busy;

    public OnshapeWindow(string? designName = null, OnshapeElementKind? designKind = null,
        OnshapeModelReference? current = null, Action<OnshapeModelReference?>? saveLink = null)
    {
        this.designName = designName;
        this.designKind = designKind;
        this.saveLink = saveLink;
        linkedModel = current;

        Title = designName is null ? "Onshape Connection" : $"Onshape · {designName}";
        Width = 650;
        MaxHeight = SystemParameters.WorkArea.Height;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "DwmShellBrush");
        SetResourceReference(ForegroundProperty, "DwmTextBrush");
        Content = new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        form.Children.Add(inputs);
        form.Children.Add(status);
        Closing += (_, e) => e.Cancel = busy;

        Field("Onshape host", host);
        Field("API access key", accessKey);
        Field("API secret key", secretKey);
        inputs.Children.Add(new TextBlock
        {
            Text = "Enter your Onshape API keys to connect. Saved keys stay in Windows Credential Manager. Leave both fields blank to use saved keys for this host.",
            TextWrapping = TextWrapping.Wrap
        });
        Row(ActionButton("Test connection", TestConnectionAsync),
            ActionButton("Test and save keys", SaveCredentialsAsync),
            ActionButton("Forget saved keys", ForgetCredentialsAsync));
        if (saveLink is not null)
        {
            host.Text = current?.Document.Host ?? host.Text;
            if (current is not null)
                documentUrl.Text = current.BrowserUri().ToString();

            Field("Onshape document URL", documentUrl);
            Field("Compatible Onshape tabs", models);
            Field("Part within the selected Part Studio", parts);
            models.SelectionChanged += (_, _) => parts.ItemsSource = null;
            documentUrl.TextChanged += (_, _) => models.ItemsSource = null;
            var operations = new List<Button> { ActionButton("Load tabs", LoadTabsAsync) };
            if (designKind is OnshapeElementKind.PartStudio or OnshapeElementKind.Assembly)
                operations.Add(ActionButton("Create tab…", CreateTabAsync));
            if (designKind is null or OnshapeElementKind.PartStudio)
                operations.Add(ActionButton("Load parts", LoadPartsAsync));
            operations.Add(ActionButton("Link selection", LinkSelectedAsync));
            Row(operations.ToArray());
            Row(ActionButton("Open linked model", OpenLinkedAsync),
                ActionButton("Remove local link…", UnlinkAsync));
        }

        Row(ActionButton("Mounting plate…", ShowMountingPlateAsync),
            ActionButton("Close", () => { Close(); return Task.CompletedTask; }, false));
        ShowLinkStatus();
    }

    private void Field(string label, Control field)
    {
        AutomationProperties.SetName(field, label);
        inputs.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 8, 0, 4) });
        field.Margin = new Thickness(0, 0, 0, 6);
        inputs.Children.Add(field);
    }

    private void Row(params Button[] buttons)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 8, 0, 4) };
        foreach (var button in buttons)
            row.Children.Add(button);
        inputs.Children.Add(row);
    }

    private Button ActionButton(string label, Func<Task> action, bool runBusy = true)
    {
        var button = new Button { Content = label, Margin = new Thickness(0, 0, 8, 4) };
        button.Click += async (_, _) =>
        {
            if (busy) return;
            if (!runBusy) { await action(); return; }
            busy = true;
            inputs.IsEnabled = false;
            status.Text = "Working…";
            try { await action(); }
            catch (Exception ex) { status.Text = ex.Message; }
            finally { busy = false; inputs.IsEnabled = true; }
        };
        return button;
    }

    private Task ShowMountingPlateAsync()
    {
        var target = models.SelectedItem as OnshapeModelReference ?? linkedModel;
        new MountingPlateWindow(targetHost =>
        {
            if (OnshapeDocument.ValidateHost(host.Text) != targetHost)
                throw new ArgumentException("Set the parent Onshape host to match the target Part Studio.");
            return Client(targetHost);
        }, target) { Owner = this }.ShowDialog();
        ShowLinkStatus();
        return Task.CompletedTask;
    }

    private static string CredentialId(string target) => "Onshape:" + target;

    private OnshapeRestClient Client(string target, bool requireEntered = false)
    {
        ApiKeys keys;
        if (requireEntered || accessKey.Password.Length > 0 || secretKey.Password.Length > 0)
            keys = new(accessKey.Password.Trim(), secretKey.Password.Trim());
        else
        {
            var stored = secrets.Read(CredentialId(target));
            keys = (stored is null ? null : JsonSerializer.Deserialize<ApiKeys>(stored)) ??
                throw new InvalidOperationException("Enter API keys for this Onshape host.");
        }

        if (string.IsNullOrWhiteSpace(keys.AccessKey) || string.IsNullOrWhiteSpace(keys.SecretKey))
            throw new InvalidOperationException("Enter both Onshape API keys.");
        return new(Http, target, keys.AccessKey, keys.SecretKey);
    }

    private async Task TestConnectionAsync()
    {
        var target = OnshapeDocument.ValidateHost(host.Text);
        await Client(target).TestConnectionAsync();
        status.Text = $"Connected to {target}.";
    }

    private async Task SaveCredentialsAsync()
    {
        var target = OnshapeDocument.ValidateHost(host.Text);
        await Client(target, requireEntered: true).TestConnectionAsync();
        secrets.Write(CredentialId(target), JsonSerializer.Serialize(new ApiKeys(accessKey.Password.Trim(), secretKey.Password.Trim())));
        accessKey.Clear();
        secretKey.Clear();
        status.Text = $"Connected to {target}. API keys saved.";
    }

    private Task ForgetCredentialsAsync()
    {
        var target = OnshapeDocument.ValidateHost(host.Text);
        secrets.Delete(CredentialId(target));
        accessKey.Clear();
        secretKey.Clear();
        status.Text = $"Local API keys cleared for {target}.";
        return Task.CompletedTask;
    }

    private OnshapeDocument ReadDocument(out string? elementId)
    {
        var document = OnshapeDocument.Parse(documentUrl.Text, out elementId);
        if (OnshapeDocument.ValidateHost(host.Text) != document.Host)
            throw new ArgumentException("Set the Onshape host to match the pasted document URL.");
        return document;
    }

    private async Task LoadTabsAsync()
    {
        var document = ReadDocument(out var elementId);
        var found = await Client(document.Host).ListModelsAsync(document);
        var compatible = found.Where(item => designKind is null || item.Kind == designKind)
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        models.ItemsSource = compatible;
        models.SelectedItem = compatible.FirstOrDefault(item => item.ElementId == elementId);
        status.Text = compatible.Length == 0 ? "No compatible tabs found in this revision." :
            $"Found {compatible.Length:N0} compatible tabs. Select a tab to link." + (designKind == OnshapeElementKind.PartStudio ? " Use Load parts to link a specific part." : "");
    }

    private async Task CreateTabAsync()
    {
        var document = ReadDocument(out _);
        if (document.Selector != "w")
            throw new InvalidOperationException("Use a workspace URL to create a tab.");
        var client = Client(document.Host);
        var kind = designKind ?? throw new InvalidOperationException("Select a supported design.");
        if (MessageBox.Show(this,
            $"Create an empty {kind} named “{designName}” in workspace {document.RevisionId} on {document.Host}?",
            "Create Onshape tab", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            ShowLinkStatus();
            return;
        }

        OnshapeModelReference created;
        try { created = await client.CreateModelAsync(document, designName!, kind); }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException or JsonException or KeyNotFoundException)
        {
            throw new InvalidOperationException($"{ex.Message} Check the workspace before attempting to create the tab again.", ex);
        }
        models.ItemsSource = new[] { created };
        models.SelectedItem = created;
        status.Text = $"Created {created.Name}. Select Link selection to save the association.";
    }

    private async Task LoadPartsAsync()
    {
        if (models.SelectedItem is not OnshapeModelReference { Kind: OnshapeElementKind.PartStudio } model)
            throw new InvalidOperationException("Select a Part Studio first.");
        var document = ReadDocument(out _);
        var found = await Client(document.Host).ListPartsAsync(model);
        parts.ItemsSource = new[] { new OnshapePart(null, "Entire Part Studio") }.Concat(
            found.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)).ToArray();
        parts.SelectedIndex = 0;
        status.Text = $"Found {found.Count:N0} parts. Select a part or link the entire Part Studio.";
    }

    private Task LinkSelectedAsync()
    {
        if (models.SelectedItem is not OnshapeModelReference model)
            throw new InvalidOperationException("Load and select an Onshape tab first.");
        if (parts.SelectedItem is OnshapePart { Id: not null } part)
            model = model with { PartId = part.Id, PartName = part.Name };
        saveLink!(model);
        linkedModel = model;
        ShowLinkStatus();
        return Task.CompletedTask;
    }

    private Task OpenLinkedAsync()
    {
        if (linkedModel is null)
            throw new InvalidOperationException("Link an Onshape tab first.");
        Process.Start(new ProcessStartInfo(linkedModel.BrowserUri().AbsoluteUri) { UseShellExecute = true });
        ShowLinkStatus();
        return Task.CompletedTask;
    }

    private Task UnlinkAsync()
    {
        if (linkedModel is not null && MessageBox.Show(this, $"Remove the local link to {linkedModel.Name}?",
                "Remove Onshape link", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
        {
            saveLink!(null);
            linkedModel = null;
        }
        ShowLinkStatus();
        return Task.CompletedTask;
    }

    private void ShowLinkStatus() => status.Text = linkedModel is not null ? $"Linked model: {linkedModel.PartName ?? linkedModel.Name}" :
        saveLink is null ? "" : "No Onshape tab linked.";
}
