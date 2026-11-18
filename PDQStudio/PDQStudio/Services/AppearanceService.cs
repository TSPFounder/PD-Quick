using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MaterialDesignThemes.Wpf;

namespace PDQStudio.Services;

/// <summary>Shared application palettes, including editors built with code instead of XAML.</summary>
public static class AppearanceService
{
    public static bool IsDark { get; private set; }
    public static event EventHandler? Changed;
    public static string? SaveError { get; private set; }
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        Assembly.GetEntryAssembly()?.GetName().Name == "RocketSim" ? "RocketSim" : "PDQuick", "appearance.txt");

    private static readonly Dictionary<string, string> LegacyColors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["#FF1A1D21"]="DwmShellBrush", ["#FF191D21"]="DwmShellBrush",
        ["#FF181C20"]="DwmShellBrush", ["#FF13161A"]="DwmNavBrush",
        ["#FF111418"]="DwmNavBrush", ["#FF22262C"]="DwmCardBrush",
        ["#FF22272D"]="DwmCardBrush", ["#FF24282D"]="DwmCardBrush",
        ["#FF2E333B"]="DwmDividerBrush", ["#FF708090"]="DwmDividerBrush",
        ["#FFE0E4EC"]="DwmTextBrush", ["#FFFFFFFF"]="DwmTextBrush",
        ["#FFC8D0DC"]="DwmTextBrush", ["#FFD3D3D3"]="DwmMutedBrush",
        ["#FF9AA3B0"]="DwmMutedBrush", ["#FF5A6070"]="DwmMutedBrush",
        ["#FF70809A"]="DwmMutedBrush", ["#FF00BCD4"]="DwmCadBrush",
        ["#FF00BFFF"]="DwmCadBrush", ["#FFFF8080"]="DwmErrorBrush",
        ["#FFFF9D9D"]="DwmErrorBrush"
    };

    public static void Initialize()
    {
        EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnElementLoaded), handledEventsToo: true);
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnWindowLoaded), handledEventsToo: true);
        var dark = false;
        try { dark = File.Exists(SettingsPath) && File.ReadAllText(SettingsPath).Trim() == "Dark"; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Apply(dark, persist: false);
    }

    public static void Apply(bool dark, bool persist = true)
    {
        IsDark = dark;
        var palette = new PaletteHelper();
        var theme = palette.GetTheme();
        theme.SetBaseTheme(dark ? BaseTheme.Dark : BaseTheme.Light);
        palette.SetTheme(theme);
        var resources = Application.Current.Resources;
        var colors = dark
            ? new Dictionary<string, string>
            {
                ["DwmShellBrush"]="#141B24", ["DwmNavBrush"]="#192331", ["DwmCardBrush"]="#202B38",
                ["DwmInputBrush"]="#182231", ["DwmTextBrush"]="#F1F5F9", ["DwmMutedBrush"]="#BBC7D5",
                ["DwmDividerBrush"]="#506078", ["DwmCadBrush"]="#8AB4F8", ["DwmAccentTextBrush"]="#10233D",
                ["DwmHoverBrush"]="#2B3B51", ["DwmSelectionBrush"]="#304968", ["DwmErrorBrush"]="#FFB4AB",
                ["DwmSuccessBrush"]="#81D5AC", ["DwmFocusBrush"]="#B7D4FF", ["DwmCanvasBrush"]="#18212D"
            }
            : new Dictionary<string, string>
            {
                ["DwmShellBrush"]="#F5F7FA", ["DwmNavBrush"]="#EEF2F7", ["DwmCardBrush"]="#FFFFFF",
                ["DwmInputBrush"]="#FFFFFF", ["DwmTextBrush"]="#182235", ["DwmMutedBrush"]="#45566B",
                ["DwmDividerBrush"]="#BBC8D8", ["DwmCadBrush"]="#174EA6", ["DwmAccentTextBrush"]="#FFFFFF",
                ["DwmHoverBrush"]="#E8EFF9", ["DwmSelectionBrush"]="#DCE9FC", ["DwmErrorBrush"]="#B3261E",
                ["DwmSuccessBrush"]="#17643D", ["DwmFocusBrush"]="#174EA6", ["DwmCanvasBrush"]="#FFFFFF"
            };
        foreach (var (key, value) in colors)
            resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
        // Native WPF popups and selection templates also consume system brush keys.
        foreach (var (key, paletteKey) in new (ResourceKey, string)[]
        {
            (SystemColors.WindowBrushKey, "DwmInputBrush"),
            (SystemColors.WindowTextBrushKey, "DwmTextBrush"),
            (SystemColors.ControlBrushKey, "DwmCardBrush"),
            (SystemColors.ControlTextBrushKey, "DwmTextBrush"),
            (SystemColors.ControlLightBrushKey, "DwmCardBrush"),
            (SystemColors.ControlLightLightBrushKey, "DwmHoverBrush"),
            (SystemColors.ControlDarkBrushKey, "DwmDividerBrush"),
            (SystemColors.MenuBrushKey, "DwmCardBrush"),
            (SystemColors.MenuTextBrushKey, "DwmTextBrush"),
            (SystemColors.HighlightBrushKey, "DwmSelectionBrush"),
            (SystemColors.HighlightTextBrushKey, "DwmTextBrush"),
            (SystemColors.InactiveSelectionHighlightBrushKey, "DwmSelectionBrush"),
            (SystemColors.InactiveSelectionHighlightTextBrushKey, "DwmTextBrush"),
            (SystemColors.GrayTextBrushKey, "DwmMutedBrush")
        }) resources[key] = resources[paletteKey];
        SaveError = null;
        if (persist)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
                var temporary = SettingsPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temporary, dark ? "Dark" : "Light");
                    File.Move(temporary, SettingsPath, overwrite: true);
                }
                finally { if (File.Exists(temporary)) File.Delete(temporary); }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { SaveError = "The theme was applied, but the preference could not be saved. " + ex.Message; }
        }
        foreach (Window window in Application.Current.Windows) AdaptTree(window);
        Changed?.Invoke(null, EventArgs.Empty);
    }

    private static void OnWindowLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is Window window) AdaptTree(window);
    }

    // WPF can skip Loaded delivery for descendants without instance handlers.
    // Traverse the completed window so code-built labels receive palette references too.
    private static void AdaptTree(DependencyObject root)
    {
        if (root is FrameworkElement element) OnElementLoaded(element, new RoutedEventArgs());
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            AdaptTree(VisualTreeHelper.GetChild(root, i));
    }

    private static void OnElementLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is not FrameworkElement element) return;
        // Legacy editors set local brush values. Give those known UI colors live palette references.
        if (element is Control control)
        {
            AdaptBrush(control, Control.ForegroundProperty);
            AdaptBrush(control, Control.BackgroundProperty);
            AdaptBrush(control, Control.BorderBrushProperty);
            if (control.ReadLocalValue(Control.FontSizeProperty) is double size && size < 14)
                control.SetCurrentValue(Control.FontSizeProperty, 14d);
        }
        else if (element is TextBlock text)
        {
            AdaptBrush(text, TextBlock.ForegroundProperty);
            AdaptBrush(text, TextBlock.BackgroundProperty);
            if (text.ReadLocalValue(TextBlock.FontSizeProperty) is double size && size < 14)
                text.SetCurrentValue(TextBlock.FontSizeProperty, 14d);
        }
        else if (element is Border border)
        {
            AdaptBrush(border, Border.BackgroundProperty);
            AdaptBrush(border, Border.BorderBrushProperty);
        }
        else if (element is Panel panel) AdaptBrush(panel, Panel.BackgroundProperty);
    }

    private static void AdaptBrush(FrameworkElement element, DependencyProperty property)
    {
        var local = element.ReadLocalValue(property);
        if (local is not SolidColorBrush brush) return;
        foreach (var key in new[] { "DwmShellBrush", "DwmNavBrush", "DwmCardBrush", "DwmTextBrush",
            "DwmMutedBrush", "DwmDividerBrush", "DwmInputBrush", "DwmCadBrush", "DwmAccentTextBrush" })
        {
            if (!ReferenceEquals(brush, Application.Current.TryFindResource(key))) continue;
            element.SetResourceReference(property, key);
            return;
        }
        var color = brush.Color.ToString();
        if ((property == Control.BackgroundProperty || property == Border.BackgroundProperty || property == Panel.BackgroundProperty || property == TextBlock.BackgroundProperty) &&
            color == "#FFFFFFFF")
        {
            element.SetResourceReference(property, element is TextBox or ComboBox or PasswordBox ? "DwmInputBrush" : "DwmCardBrush");
            return;
        }
        if (LegacyColors.TryGetValue(color, out var resource))
            element.SetResourceReference(property, resource);
    }
}
