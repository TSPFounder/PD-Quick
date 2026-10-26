using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using DWM.Shared.Reporting;

namespace DWM.Shared.Integrations;

public sealed record PdfAttachmentReceipt(string Id,string FileName,string Sha256);
public interface IPdfUploadTransport
{
    Task PutAsync(Uri url,IReadOnlyDictionary<string,string> headers,byte[] pdf,CancellationToken ct);
}
public sealed class SignedPdfUploadTransport : IPdfUploadTransport
{
    public static void ValidateUrl(Uri uri)
    {
        var allowed=new[]{"evernote.com","amazonaws.com","googleapis.com","blob.core.windows.net"};
        if(uri.Scheme!="https"||uri.Port!=443||uri.UserInfo.Length>0||uri.Fragment.Length>0||!allowed.Any(host=>uri.Host.Equals(host,StringComparison.OrdinalIgnoreCase)||uri.Host.EndsWith("."+host,StringComparison.OrdinalIgnoreCase)))
            throw new ProviderException("Evernote returned an unsupported upload host. No PDF was transmitted.");
    }
    public async Task PutAsync(Uri url,IReadOnlyDictionary<string,string> headers,byte[] pdf,CancellationToken ct)
    {
        ValidateUrl(url);
        using var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false};
        using var http=new HttpClient(handler){Timeout=TimeSpan.FromMinutes(2)};
        using var request=new HttpRequestMessage(HttpMethod.Put,url){Content=new ByteArrayContent(pdf)};
        request.Content.Headers.ContentType=new MediaTypeHeaderValue("application/pdf");
        foreach(var (name,value) in headers)
        {
            if(name.Equals("Content-Type",StringComparison.OrdinalIgnoreCase))
            {if(value!="application/pdf")throw new ProviderException("Unexpected PDF upload content type.");continue;}
            if(!name.StartsWith("x-amz-",StringComparison.OrdinalIgnoreCase)&&!name.StartsWith("x-ms-",StringComparison.OrdinalIgnoreCase)&&!name.Equals("Content-MD5",StringComparison.OrdinalIgnoreCase))throw new ProviderException("Unsupported signed-upload header. No credentials were forwarded.");
            if(!request.Content.Headers.TryAddWithoutValidation(name,value))request.Headers.Add(name,value);
        }
        using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
        if(!response.IsSuccessStatusCode)throw new ProviderException("PDF upload returned HTTP "+(int)response.StatusCode+". Inspect the note before retrying.",uncertain:true);
    }
}

public sealed partial class EvernoteWorkProvider
{
    private static IEnumerable<(string[] Names,object? Value)> AttachmentFields(string noteId,string file,long length,string md5,string? uploadId=null)=>
    [(["note_id","note_guid","noteGuid","guid"],noteId),(["filename","file_name","name"],file),(["mime_type","content_type","mime"],"application/pdf"),
     (["size","size_bytes","file_size","content_length"],length),(["md5","content_md5"],md5),(["upload_id","attachment_id","resource_id"],uploadId)];
    public async Task EnsurePdfUploadSupportedAsync(CancellationToken ct)
    {
        var begin=await ArgsAsync("start_attachment_upload",AttachmentFields("note","report.pdf",8,"00000000000000000000000000000000"),ct);
        var finish=await ArgsAsync("finalize_attachment",AttachmentFields("note","report.pdf",8,"00000000000000000000000000000000","upload"),ct);
        if(!begin.Keys.Any(k=>k is "filename" or "file_name" or "name")||!finish.Keys.Any(k=>k is "upload_id" or "attachment_id" or "resource_id"))throw new ProviderException("Evernote does not expose a supported file upload/finalization schema. Note publication is unavailable.");
        if(!finish.Keys.Concat(begin.Keys).Any(k=>k is "note_id" or "note_guid" or "noteGuid" or "guid"))throw new ProviderException("Evernote cannot associate the upload with an explicit note.");
    }
    public async Task<PdfAttachmentReceipt> UploadPdfAsync(string noteId,string path,string expectedHash,CancellationToken ct,IPdfUploadTransport? transport=null)
    {
        ReportFiles.ValidatePdf(path,expectedHash);await EnsurePdfUploadSupportedAsync(ct);
        var bytes=await File.ReadAllBytesAsync(path,ct);
        if(Convert.ToHexString(SHA256.HashData(bytes))!=expectedHash)throw new IOException("PDF changed before upload.");
        var md5=Convert.ToHexString(MD5.HashData(bytes)).ToLowerInvariant();var file=Path.GetFileName(path);
        var start=Unwrap(await CallAsync("start_attachment_upload",await ArgsAsync("start_attachment_upload",AttachmentFields(noteId,file,bytes.Length,md5),ct),ct));
        if(start.TryGetProperty("upload",out var upload))start=upload;
        var uploadId=start.Text("upload_id",start.Text("attachment_id",start.Text("resource_id")));
        if(uploadId.Length==0||!Uri.TryCreate(start.Text("upload_url",start.Text("url")),UriKind.Absolute,out var url))throw new ProviderException("Evernote returned an unsupported signed-upload response. Inspect the note.",uncertain:true);
        var method=start.Text("method",start.Text("http_method","PUT"));if(!method.Equals("PUT",StringComparison.OrdinalIgnoreCase))throw new ProviderException("Evernote requires an unsupported upload method. No PDF was sent.");
        SignedPdfUploadTransport.ValidateUrl(url);
        var headers=new Dictionary<string,string>();if(start.TryGetProperty("headers",out var h))foreach(var p in h.EnumerateObject())headers[p.Name]=p.Value.GetString()??"";
        await (transport??new SignedPdfUploadTransport()).PutAsync(url,headers,bytes,ct);
        var completed=Unwrap(await CallAsync("finalize_attachment",await ArgsAsync("finalize_attachment",AttachmentFields(noteId,file,bytes.Length,md5,uploadId),ct),ct));
        if(completed.TryGetProperty("attachment",out var attachment)||completed.TryGetProperty("resource",out attachment))completed=attachment;
        var id=completed.Text("attachment_id",completed.Text("resource_id",completed.Text("guid",completed.Text("id"))));
        if(id.Length==0)throw new ProviderException("PDF finalization returned no attachment identity. Inspect the note before trying again.",uncertain:true);
        return new(id,file,expectedHash);
    }
    public async Task<PdfAttachmentReceipt?> FindPdfAsync(string noteId,string path,string expectedHash,CancellationToken ct)
    {
        ReportFiles.ValidatePdf(path,expectedHash);var bytes=await File.ReadAllBytesAsync(path,ct);var md5=Convert.ToHexString(MD5.HashData(bytes));
        var note=Unwrap(await CallAsync("get_note",await ArgsAsync("get_note",[(["note_id","guid","note_guid","noteGuid"],noteId)],ct),ct));
        if(!note.TryGetProperty("attachments",out var rows)&&!note.TryGetProperty("resources",out rows))return null;
        foreach(var row in rows.EnumerateArray())
        {
            var hash=row.Text("sha256");var digest=row.Text("md5",row.Text("content_md5"));
            if(digest.Length==0&&row.TryGetProperty("data",out var data))digest=data.Text("bodyHash");
            var id=row.Text("attachment_id",row.Text("resource_id",row.Text("guid",row.Text("id"))));
            if(id.Length>0&&(hash.Equals(expectedHash,StringComparison.OrdinalIgnoreCase)||digest.Equals(md5,StringComparison.OrdinalIgnoreCase)||digest==Convert.ToBase64String(MD5.HashData(bytes))))return new(id,Path.GetFileName(path),expectedHash);
        }
        return null;
    }
}
