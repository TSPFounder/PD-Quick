using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Rectangle = System.Windows.Shapes.Rectangle;
using DWM.Shared.Reporting;
using Microsoft.Win32;
using PDQStudio.Services;

namespace PDQStudio.Views;

internal sealed class FusionDrawingViewsWindow : Window
{
    public FusionDrawingViewsWindow(ProjectDocumentsStore store, string project, ProjectDocument document,
        ProjectDocumentArtifact artifact)
    {
        Title = "Fusion Drawing Views";
        Width = 920;
        Height = 790;
        MinWidth = 690;
        MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new DockPanel { Margin = new Thickness(16) };
        Content = panel;
        var form = new StackPanel();
        DockPanel.SetDock(form, Dock.Top);
        panel.Children.Add(form);
        var saved = new ComboBox { DisplayMemberPath = nameof(DrawingFigureRevision.Label), Margin = new Thickness(0, 4, 0, 4) };
        form.Children.Add(new TextBlock { Text = "Choose an inserted figure to refresh, or start a new view." });
        form.Children.Add(saved);
        var revisionLabel = new TextBlock { TextWrapping = TextWrapping.Wrap };
        form.Children.Add(revisionLabel);
        var bookmark = Field("Word bookmark (blank adds a drawing figure at the end)");
        bookmark.Text = artifact.SectionAnchor;
        var caption = Field("Figure caption");
        var alt = Field("Alt text (defaults to the caption)");
        var url = Field("Published full-sheet PDF URL (optional HTTPS link)");
        var controls = new WrapPanel { Margin = new Thickness(0, 8, 0, 4) };
        form.Children.Add(controls);
        var status = new TextBlock { Text = "Load a sheet export, then drag to crop the figure.", TextWrapping = TextWrapping.Wrap };
        form.Children.Add(status);
        var previews = new Grid();
        previews.ColumnDefinitions.Add(new ColumnDefinition());
        previews.ColumnDefinitions.Add(new ColumnDefinition());
        var previousColumn = new ColumnDefinition { Width = new GridLength(0) };
        previews.ColumnDefinitions.Add(previousColumn);
        panel.Children.Add(previews);
        var previousImage = new Image { Margin = new Thickness(6, 8, 0, 0), Stretch = Stretch.Uniform,
            ToolTip = "Previously inserted view" };
        Grid.SetColumn(previousImage, 2);
        previews.Children.Add(previousImage);
        var sheetImage = new Image { Stretch = Stretch.Fill };
        var canvas = new Canvas { Background = Brushes.White, ClipToBounds = true,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var frame = new Border { Margin = new Thickness(0, 8, 6, 0), Child = canvas, ClipToBounds = true };
        previews.Children.Add(frame);
        var outline = new Rectangle { Stroke = Brushes.DeepSkyBlue, StrokeThickness = 2, IsHitTestVisible = false };
        canvas.Children.Add(sheetImage);
        canvas.Children.Add(outline);
        var resultImage = new Image { Margin = new Thickness(6, 8, 0, 0), Stretch = Stretch.Uniform, ToolTip = "Proposed drawing view" };
        Grid.SetColumn(resultImage, 1);
        previews.Children.Add(resultImage);

        (FusionSheetExport Manifest, string Pdf)? loaded = null;
        Rect crop = new(0, 0, 1, 1);
        Rect? confirmed = null;
        Point? start = null;
        bool busy = false;
        Closing += (_, e) => e.Cancel = busy;
        var existing = store.ListDrawingViews(project, document.FilePath, artifact.Id);
        saved.ItemsSource = existing;
        frame.SizeChanged += (_, _) => ResizeSheet();
        saved.SelectionChanged += (_, _) =>
        {
            loaded = null;
            sheetImage.Source = null;
            resultImage.Source = null;
            outline.Width = 0;
            outline.Height = 0;
            confirmed = null;
            var selected = saved.SelectedItem as DrawingFigureRevision;
            crop = selected?.Region ?? new Rect(0, 0, 1, 1);
            bookmark.Text = selected?.Bookmark ?? artifact.SectionAnchor;
            bookmark.IsEnabled = selected is null;
            caption.Text = selected?.Caption ?? "";
            alt.Text = selected?.Alt ?? "";
            url.Text = selected?.Url ?? "";
            revisionLabel.Text = selected is null ? "" : $"Inserted source · {selected.Sheet} · {selected.Revision}";
            previousImage.Source = null;
            previousColumn.Width = selected is null ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
            status.Text = selected is null ? "Load a sheet export." : "Load the replacement and compare the proposed crop with the inserted view on the right.";
            if (selected is not null)
            {
                try { previousImage.Source = store.ReadDrawingFigure(selected); }
                catch (IOException error) { status.Text = error.Message; }
            }
        };
        canvas.MouseLeftButtonDown += (_, e) =>
        {
            if (loaded is null) return;
            start = Normalized(e.GetPosition(canvas));
            canvas.CaptureMouse();
        };
        canvas.MouseMove += (_, e) =>
        {
            if (start is not { } first) return;
            Draw(new Rect(first, Normalized(e.GetPosition(canvas))));
        };
        canvas.MouseLeftButtonUp += (_, e) =>
        {
            if (start is not { } first) return;
            start = null;
            canvas.ReleaseMouseCapture();
            var region = new Rect(first, Normalized(e.GetPosition(canvas)));
            if (region.Width >= .005 && region.Height >= .005)
            {
                crop = region;
                confirmed = null;
                resultImage.Source = null;
                status.Text = "Preview the selected crop before inserting.";
            }
            Draw(crop);
        };

        Button("Load Fusion Sheet…", async () =>
        {
            var picker = new OpenFileDialog { Filter = "Fusion sheet exports|*.dwm-sheet.json" };
            if (picker.ShowDialog(this) != true) return;
            var candidate = FusionSheetExport.Read(picker.FileName);
            var preview = await FusionSheetExport.Render(candidate.Pdf, new Rect(0, 0, 1, 1), 1050);
            loaded = candidate;
            sheetImage.Source = preview.Image;
            ResizeSheet();
            confirmed = null;
            resultImage.Source = null;
            if (saved.SelectedItem is null && string.IsNullOrWhiteSpace(caption.Text))
                caption.Text = $"Figure {store.ListDrawingViews(project, document.FilePath).Count + 1} — {candidate.Manifest.Sheet}";
            status.Text = $"Preview source · {candidate.Manifest.Sheet} · {candidate.Manifest.Revision}";
        });
        Button("Preview Crop", async () =>
        {
            var input = loaded ?? throw new InvalidOperationException("Load a Fusion sheet export first.");
            var result = await FusionSheetExport.Render(input.Pdf, crop, 1600);
            resultImage.Source = result.Image;
            confirmed = crop;
            status.Text = "Review the right-hand figure, then insert or refresh it.";
        });
        Button("Use Full Sheet", () =>
        {
            crop = new Rect(0, 0, 1, 1);
            confirmed = null;
            resultImage.Source = null;
            if (loaded is not null) Draw(crop);
            return Task.CompletedTask;
        });
        Button("Insert / Refresh", async () =>
        {
            var input = loaded ?? throw new InvalidOperationException("Load a Fusion sheet export first.");
            if (confirmed != crop) throw new InvalidOperationException("Preview the current crop first.");
            var text = caption.Text.Trim();
            if (text.Length == 0) throw new InvalidOperationException("Enter a figure caption.");
            var description = string.IsNullOrWhiteSpace(alt.Text) ? text : alt.Text.Trim();
            Uri? link = null;
            if (!string.IsNullOrWhiteSpace(url.Text) &&
                (!Uri.TryCreate(url.Text.Trim(), UriKind.Absolute, out link) ||
                 link.Scheme != Uri.UriSchemeHttps || link.UserInfo.Length > 0))
                throw new InvalidOperationException("Use an HTTPS URL for the published full sheet.");
            var previous = saved.SelectedItem as DrawingFigureRevision;
            var result = await FusionSheetExport.Render(input.Pdf, crop, 2600);
            store.SaveDrawingView(project, document.FilePath, artifact.Id, input.Manifest, input.Pdf,
                crop, result.Png, result.Image.PixelWidth, result.Image.PixelHeight, bookmark.Text.Trim(),
                text, description, link, previous);
            saved.ItemsSource = store.ListDrawingViews(project, document.FilePath, artifact.Id);
            saved.SelectedIndex = -1;
            status.Text = "Saved the Word drawing figure. Open HTML Preview to review the reading copy.";
        });
        Button("New Figure", () => { saved.SelectedIndex = -1; return Task.CompletedTask; });
        Button("Open Archived Sheet", () =>
        {
            var figure = saved.SelectedItem as DrawingFigureRevision ?? throw new InvalidOperationException("Select an inserted figure.");
            using var process = Process.Start(new ProcessStartInfo(store.ResolveDrawingSheet(figure)) { UseShellExecute = true });
            return Task.CompletedTask;
        });
        Button("Export Document PDF…", async () =>
        {
            var picker = new SaveFileDialog { Filter = "PDF|*.pdf", FileName = Path.GetFileNameWithoutExtension(document.FilePath) + ".pdf" };
            if (picker.ShowDialog(this) != true) return;
            var append = MessageBox.Show(this, "Append the original Fusion sheets at their exported page sizes? This option requires qpdf.",
                "PDF Drawing Appendix", MessageBoxButton.YesNoCancel);
            if (append == MessageBoxResult.Cancel) return;
            var sheets = append == MessageBoxResult.Yes ? store.ListDrawingViews(project, document.FilePath)
                .Select(store.ResolveDrawingSheet).Distinct(StringComparer.OrdinalIgnoreCase).ToArray() : [];
            await ExportPdf(document.FilePath, picker.FileName, sheets);
            status.Text = $"Exported {picker.FileName}";
        });

        TextBox Field(string label)
        {
            form.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 3, 0, 0) });
            var field = new TextBox { MaxLength = 700 };
            form.Children.Add(field);
            return field;
        }
        void Button(string label, Func<Task> action)
        {
            var button = new Button { Content = label, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(7, 4, 7, 4) };
            controls.Children.Add(button);
            button.Click += async (_, _) =>
            {
                busy = true;
                panel.IsEnabled = false;
                try { await action(); }
                catch (Exception error) { status.Text = error.Message; }
                finally { panel.IsEnabled = true; busy = false; }
            };
        }
        Point Normalized(Point point) => new(Math.Clamp(point.X / canvas.Width, 0, 1), Math.Clamp(point.Y / canvas.Height, 0, 1));
        void Draw(Rect region)
        {
            Canvas.SetLeft(outline, region.Left * canvas.Width);
            Canvas.SetTop(outline, region.Top * canvas.Height);
            outline.Width = region.Width * canvas.Width;
            outline.Height = region.Height * canvas.Height;
        }
        void ResizeSheet()
        {
            if (sheetImage.Source is not { } image || frame.ActualWidth <= 0 || frame.ActualHeight <= 0) return;
            double scale = Math.Min(frame.ActualWidth / image.Width, frame.ActualHeight / image.Height);
            sheetImage.Width = canvas.Width = image.Width * scale;
            sheetImage.Height = canvas.Height = image.Height * scale;
            Draw(crop);
        }
    }

    private static async Task ExportPdf(string word, string destination, string[] sheets)
    {
        var type = Type.GetTypeFromProgID("Word.Application") ?? throw new InvalidOperationException("Install Microsoft Word to export the document as PDF.");
        var temp = Directory.CreateTempSubdirectory("dwm-drawing-");
        var sourcePdf = Path.Combine(temp.FullName, "document.pdf");
        try
        {
            dynamic application = Activator.CreateInstance(type)!;
            dynamic? opened = null;
            dynamic? documents = null;
            try
            {
                application.DisplayAlerts = 0;
                application.AutomationSecurity = 3;
                documents = application.Documents;
                opened = documents.Open(word, ConfirmConversions: false, ReadOnly: true, AddToRecentFiles: false, Visible: false);
                opened.ExportAsFixedFormat(sourcePdf, 17, CreateBookmarks: 2);
            }
            finally
            {
                try { if (opened is not null) { try { opened.Close(false); } finally { Marshal.FinalReleaseComObject(opened); } } }
                finally
                {
                    if (documents is not null) Marshal.FinalReleaseComObject(documents);
                    try { application.Quit(false); }
                    finally { Marshal.FinalReleaseComObject(application); }
                }
            }
            string output = sourcePdf;
            if (sheets.Length > 0)
            {
                var qpdf = Environment.GetEnvironmentVariable("DWM_QPDF_PATH") ?? "qpdf.exe";
                output = Path.Combine(temp.FullName, "with-sheets.pdf");
                var info = new ProcessStartInfo(qpdf) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
                foreach (var argument in new[] { sourcePdf, "--pages", "." }.Concat(sheets).Concat(["--", output]))
                    info.ArgumentList.Add(argument);
                Process process;
                try { process = Process.Start(info) ?? throw new IOException("Could not start qpdf."); }
                catch (System.ComponentModel.Win32Exception) { throw new InvalidOperationException("Install qpdf or set DWM_QPDF_PATH to its executable to append the original Fusion sheets."); }
                using (process)
                {
                    var error = process.StandardError.ReadToEndAsync();
                    await process.WaitForExitAsync();
                    if (process.ExitCode != 0) throw new IOException($"qpdf could not append the sheets. {await error}");
                }
            }
            ReportFiles.ValidatePdf(output);
            var staged = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.Copy(output, staged);
                File.Move(staged, destination, overwrite: true);
            }
            finally { if (File.Exists(staged)) File.Delete(staged); }
        }
        finally
        {
            var directory = new DirectoryInfo(temp.FullName);
            foreach (var path in Directory.EnumerateFiles(directory.FullName)) File.Delete(path);
            directory.Delete();
        }
    }
}
