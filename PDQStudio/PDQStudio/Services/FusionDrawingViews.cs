using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Media.Imaging;
using DWM.Shared.Reporting;
using Windows.Data.Pdf;

using Windows.Storage;
using Windows.Storage.Streams;

namespace PDQStudio.Services;

internal sealed record FusionSheetExport(string Scope, string NativeId, string Revision, string Sheet,
    string PdfFile, string Sha256)
{
    public static (FusionSheetExport Manifest, string Pdf) Read(string file)
    {
        if (new FileInfo(file).Length > 32768) throw new InvalidDataException("The export manifest is too large.");
        var manifest = JsonSerializer.Deserialize<FusionSheetExport>(File.ReadAllText(file),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (manifest is null || string.IsNullOrWhiteSpace(manifest.NativeId) || string.IsNullOrWhiteSpace(manifest.Scope) ||
            string.IsNullOrWhiteSpace(manifest.Revision) || string.IsNullOrWhiteSpace(manifest.Sheet) ||
            string.IsNullOrWhiteSpace(manifest.PdfFile) || Path.GetFileName(manifest.PdfFile) != manifest.PdfFile ||
            !Path.GetExtension(manifest.PdfFile).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Select a valid Fusion drawing sheet export.");
        var pdf = Path.Combine(Path.GetDirectoryName(file)!, manifest.PdfFile);
        Verify(pdf, manifest.Sha256);
        return (manifest, pdf);
    }

    public static void Verify(string file, string hash)
    {
        var info = new FileInfo(file);
        if (!info.Exists || info.Length > 50 * 1024 * 1024 ||
            !string.Equals(ReportFiles.Hash(file), hash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The sheet PDF is missing, exceeds 50 MiB, or differs from the archived export.");
    }

    public static async Task<(byte[] Png, BitmapImage Image)> Render(string pdf, Rect crop, uint longSide)
    {
        var storage = await StorageFile.GetFileFromPathAsync(pdf);
        var document = await PdfDocument.LoadFromFileAsync(storage);
        if (document.PageCount != 1) throw new InvalidDataException("Export one active Fusion sheet at a time.");
        using var page = document.GetPage(0);
        double width = page.Size.Width * crop.Width;
        double height = page.Size.Height * crop.Height;
        double scale = longSide / Math.Max(width, height);
        var options = new PdfPageRenderOptions
        {
            SourceRect = new Windows.Foundation.Rect(crop.X * page.Size.Width, crop.Y * page.Size.Height, width, height),
            DestinationWidth = (uint)Math.Max(1, Math.Round(width * scale)),
            DestinationHeight = (uint)Math.Max(1, Math.Round(height * scale)),
            BitmapEncoderId = Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId

        };
        using var buffer = new InMemoryRandomAccessStream();
        await page.RenderToStreamAsync(buffer, options);
        buffer.Seek(0);
        using var stream = buffer.AsStreamForRead();
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);
        byte[] bytes = copy.ToArray();
        using var input = new MemoryStream(bytes);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = input;
        image.EndInit();
        image.Freeze();
        return (bytes, image);
    }
}

internal sealed record DrawingFigureRevision(string Placement, string Snapshot, string Revision, string Sheet,
    string Bookmark, string Caption, string Alt, string Url, string Crop, string PdfPath, string PdfHash,
    string ImagePath, string ImageHash)
{
    public string Label => $"{Caption} · {Sheet}";
    public Rect Region => Rect.Parse(Crop);
}

internal sealed partial class ProjectDocumentsStore
{
    private Microsoft.Data.Sqlite.SqliteConnection OpenDrawingViews()
    {
        var connection = Open();
        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS FusionDrawingViewSnapshots (
                    Snapshot TEXT PRIMARY KEY NOT NULL, Placement TEXT NOT NULL, ArtifactId TEXT NOT NULL,
                    DrawingVersion TEXT NOT NULL, Sheet TEXT NOT NULL, Bookmark TEXT NOT NULL, Caption TEXT NOT NULL,
                    Alt TEXT NOT NULL, Url TEXT NOT NULL, Crop TEXT NOT NULL, PdfPath TEXT NOT NULL, PdfHash TEXT NOT NULL,
                    ImagePath TEXT NOT NULL, ImageHash TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS FusionDrawingViewPlacements (
                    Id TEXT PRIMARY KEY NOT NULL, CurrentSnapshot TEXT NOT NULL
                );
                """;
            command.ExecuteNonQuery();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public IReadOnlyList<DrawingFigureRevision> ListDrawingViews(string project, string path, string? artifact = null)
    {
        using var connection = OpenDrawingViews();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT s.Placement, s.Snapshot, s.DrawingVersion, s.Sheet, s.Bookmark, s.Caption, s.Alt, s.Url,
                   s.Crop, s.PdfPath, s.PdfHash, s.ImagePath, s.ImageHash
            FROM FusionDrawingViewPlacements p
            JOIN FusionDrawingViewSnapshots s ON s.Snapshot = p.CurrentSnapshot
            JOIN ProjectDocumentArtifacts a ON a.Id = s.ArtifactId
            WHERE a.ProjectId = $project AND a.DocumentPath = $path AND ($artifact IS NULL OR a.Id = $artifact)
            ORDER BY s.Caption, s.Placement;
            """;
        command.Parameters.AddWithValue("$project", project);
        command.Parameters.AddWithValue("$path", path);
        command.Parameters.AddWithValue("$artifact", (object?)artifact ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var results = new List<DrawingFigureRevision>();
        while (reader.Read())
            results.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                reader.GetString(4), reader.GetString(5), reader.GetString(6), reader.GetString(7),
                reader.GetString(8), reader.GetString(9), reader.GetString(10), reader.GetString(11), reader.GetString(12)));
        return results;
    }

    public string ResolveDrawingSheet(DrawingFigureRevision figure)
    {
        var file = Path.Combine(Path.GetDirectoryName(DatabasePath)!, figure.PdfPath);
        FusionSheetExport.Verify(file, figure.PdfHash);
        return file;
    }

    public BitmapImage ReadDrawingFigure(DrawingFigureRevision figure)
    {
        var file = Path.Combine(Path.GetDirectoryName(DatabasePath)!, figure.ImagePath);
        if (!File.Exists(file) || ReportFiles.Hash(file) != figure.ImageHash)
            throw new IOException("The archived figure is unavailable or has changed.");
        using var stream = File.OpenRead(file);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    public void SaveDrawingView(string project, string path, string artifact, FusionSheetExport sheet, string pdf,
        Rect crop, byte[] png, int width, int height, string bookmark, string caption, string alt, Uri? url,
        DrawingFigureRevision? previous)
    {
        if (!Path.GetExtension(path).Equals(".docx", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Open a .docx document to insert a drawing view.");
        if (png.Length > 4 * 1024 * 1024) throw new InvalidDataException("The figure exceeds the HTML image limit. Select a smaller crop.");
        using var connection = OpenDrawingViews();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT 1 FROM ProjectDocumentArtifacts a
            JOIN ProjectNativeDocumentLinks l ON l.ArtifactId = a.Id
            JOIN ProjectNativeDocumentTargets t ON t.Id = l.TargetId
            WHERE a.ProjectId = $project AND a.DocumentPath = $path AND a.Id = $artifact
                AND t.Kind = 'Fusion Design or Drawing' AND t.ExternalScope = $scope AND t.NativeId = $native
                AND (a.Revision = '' OR a.Revision = $revision)
                AND EXISTS (SELECT 1 FROM ProjectDocuments WHERE ProjectId = $project AND FilePath = $path);
            """;
        command.Parameters.AddWithValue("$project", project);
        command.Parameters.AddWithValue("$path", path);
        command.Parameters.AddWithValue("$artifact", artifact);
        command.Parameters.AddWithValue("$scope", sheet.Scope);
        command.Parameters.AddWithValue("$native", sheet.NativeId);
        command.Parameters.AddWithValue("$revision", sheet.Revision);
        if (command.ExecuteScalar() is null)
            throw new InvalidOperationException("The exported sheet must match the linked Fusion drawing and its pinned revision, if set.");
        command.Parameters.Clear();

        string snapshot = Guid.NewGuid().ToString("N");
        string placement = previous?.Placement ?? snapshot;
        string root = Path.GetDirectoryName(DatabasePath)!;
        string pdfHash = sheet.Sha256.ToUpperInvariant();
        string imageHash = Convert.ToHexString(SHA256.HashData(png));
        string pdfRelative = Path.Combine("DocumentEvidence", "Fusion", pdfHash + ".pdf");
        string imageRelative = Path.Combine("DocumentEvidence", "Fusion", imageHash + ".png");
        var folder = Path.GetDirectoryName(path)!;
        var staged = Path.Combine(folder, ".dwm-figure-" + snapshot + ".docx");
        var backup = Path.Combine(folder, ".dwm-figure-" + snapshot + ".bak");
        bool installed = false, committed = false;
        try
        {
            using (var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                using var copy = new FileStream(staged, FileMode.CreateNew);
                source.CopyTo(copy);
            }
            string originalHash = ReportFiles.Hash(staged);
            WordDrawingFigure.Embed(staged, placement, bookmark, caption, alt, png, width, height, url, previous is not null);
            WordHtmlSnapshot.Read(staged, Path.GetFileNameWithoutExtension(path));

            byte[] sheetBytes = File.ReadAllBytes(pdf);
            if (Convert.ToHexString(SHA256.HashData(sheetBytes)) != pdfHash)
                throw new IOException("The source sheet changed after preview. Load the export again.");
            Archive(root, pdfRelative, sheetBytes);
            Archive(root, imageRelative, png);
            command.CommandText = """
                INSERT INTO FusionDrawingViewSnapshots VALUES ($snapshot, $placement, $artifact, $revision,
                    $sheet, $bookmark, $caption, $alt, $url, $crop, $pdf, $pdfHash, $image, $imageHash);
                """;
            foreach (var (name, value) in new (string, string)[] {
                ("$snapshot", snapshot), ("$placement", placement), ("$artifact", artifact), ("$revision", sheet.Revision),
                ("$sheet", sheet.Sheet), ("$bookmark", bookmark), ("$caption", caption), ("$alt", alt),
                ("$url", url?.AbsoluteUri ?? ""), ("$crop", crop.ToString(CultureInfo.InvariantCulture)),
                ("$pdf", pdfRelative), ("$pdfHash", pdfHash), ("$image", imageRelative), ("$imageHash", imageHash) })
                command.Parameters.AddWithValue(name, value);
            command.ExecuteNonQuery();
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$snapshot", snapshot);
            command.Parameters.AddWithValue("$placement", placement);
            if (previous is null)
                command.CommandText = "INSERT INTO FusionDrawingViewPlacements (Id, CurrentSnapshot) VALUES ($placement, $snapshot);";
            else
            {
                command.CommandText = "UPDATE FusionDrawingViewPlacements SET CurrentSnapshot = $snapshot WHERE Id = $placement AND CurrentSnapshot = $previous;";
                command.Parameters.AddWithValue("$previous", previous.Snapshot);
            }
            if (command.ExecuteNonQuery() != 1)
                throw new InvalidOperationException("This drawing view was refreshed elsewhere. Reopen the editor.");

            File.Replace(staged, path, backup);
            installed = true;
            if (ReportFiles.Hash(backup) != originalHash)
                throw new IOException("The Word document changed during insertion. Close it and retry.");
            transaction.Commit();
            committed = true;
        }
        finally
        {
            if (installed && !committed) File.Replace(backup, path, null);
            if (File.Exists(staged)) File.Delete(staged);
            if (committed) File.Delete(backup);
        }
    }

    private static void Archive(string root, string relative, byte[] bytes)
    {
        var file = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        if (File.Exists(file))
        {
            if (ReportFiles.Hash(file) != Path.GetFileNameWithoutExtension(file))
                throw new IOException("An archived drawing file has changed.");
            return;
        }
        var temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, file);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
