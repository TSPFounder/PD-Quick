using System.IO;
using System.Text;

namespace PDQStudio.Services;

/// <summary>Edits a Mystran deck while preserving its encoding and line endings.</summary>
public sealed class MystranTextFileSession
{
    private const int MaximumBytes=10*1024*1024;
    private readonly string path;
    private readonly Encoding encoding;
    private readonly byte[] preamble;
    private readonly string newline;
    private byte[] snapshot;
    public string Text {get;private set;}
    public string Path => path;
    private MystranTextFileSession(string path,byte[] bytes,Encoding encoding,byte[] preamble,string text)
    {
        this.path=path;this.snapshot=bytes;this.encoding=encoding;this.preamble=preamble;Text=text;
        newline=text.Contains("\r\n",StringComparison.Ordinal)?"\r\n":text.Contains('\n')?"\n":text.Contains('\r')?"\r":"\r\n";
    }
    public static MystranTextFileSession Open(string input)
    {
        if (string.IsNullOrWhiteSpace(input) || !System.IO.Path.IsPathFullyQualified(input.Trim()))
            throw new ArgumentException("Select an absolute path to an existing Mystran model.");
        var path = System.IO.Path.GetFullPath(input.Trim());
        var extension = System.IO.Path.GetExtension(path).ToLowerInvariant();
        if (extension is not (".bdf" or ".dat" or ".nas"))
            throw new ArgumentException("Select a .bdf, .dat, or .nas Mystran model.");
        var info = new FileInfo(path);
        if (!info.Exists) throw new FileNotFoundException("The selected Mystran model does not exist.", path);
        if(info.Length>MaximumBytes)throw new InvalidDataException("The file is too large to edit here (maximum 10 MB).");
        var bytes=File.ReadAllBytes(path);if(bytes.Length>MaximumBytes)throw new InvalidDataException("The file is too large to edit here (maximum 10 MB).");
        Encoding enc;int skip;
        if(bytes.AsSpan().StartsWith(new byte[]{0xEF,0xBB,0xBF})){enc=new UTF8Encoding(true,true);skip=3;}
        else if(bytes.AsSpan().StartsWith(new byte[]{0xFF,0xFE})){enc=new UnicodeEncoding(false,true,true);skip=2;}
        else if(bytes.AsSpan().StartsWith(new byte[]{0xFE,0xFF})){enc=new UnicodeEncoding(true,true,true);skip=2;}
        else {enc=new UTF8Encoding(false,true);skip=0;}
        string text;
        try {text=enc.GetString(bytes,skip,bytes.Length-skip);}
        catch(DecoderFallbackException) {throw new InvalidDataException("This file is not valid UTF-8 or UTF-16 text; it may be a binary or legacy-encoded file.");}
        if(text.Any(c=>char.IsControl(c) && c is not ('\r' or '\n' or '\t' or '\f')))throw new InvalidDataException("This file contains binary control characters and cannot be edited as text.");
        return new MystranTextFileSession(path,bytes,enc,bytes.Take(skip).ToArray(),text);
    }
    public void Save(string edited)
    {
        ArgumentNullException.ThrowIfNull(edited);
        if(edited.Any(c=>char.IsControl(c) && c is not ('\r' or '\n' or '\t' or '\f')))throw new ArgumentException("The text contains unsupported control characters.");
        // WPF normalizes line endings. Restore the source convention when saving edits.
        var normalized=edited.Replace("\r\n","\n",StringComparison.Ordinal).Replace("\r","\n",StringComparison.Ordinal).Replace("\n",newline,StringComparison.Ordinal);
        if(normalized==Text)return;
        var content=encoding.GetBytes(normalized);if(content.Length+preamble.Length>MaximumBytes)throw new InvalidDataException("The edited file exceeds 10 MB.");
        var replacement=preamble.Concat(content).ToArray();
        using var file=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
        if(file.Length!=snapshot.Length)throw new IOException("The file changed since it was opened. Close and reopen it before saving.");
        var current=new byte[snapshot.Length];file.ReadExactly(current);
        if(!current.AsSpan().SequenceEqual(snapshot))throw new IOException("The file changed since it was opened. Close and reopen it before saving.");
        try {file.Position=0;file.Write(replacement);file.SetLength(replacement.Length);file.Flush(true);}
        catch {try {file.Position=0;file.Write(snapshot);file.SetLength(snapshot.Length);file.Flush(true);}catch { }throw;}
        snapshot=replacement;Text=normalized;
    }
}
