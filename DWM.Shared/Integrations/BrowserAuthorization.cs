using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DWM.Shared.Integrations;

public sealed record GoogleCredentials(string ClientId,string ClientSecret,string AccessToken,string RefreshToken,DateTimeOffset ExpiresUtc);
public static class BrowserAuthorization
{
    public static Uri NewRedirect()
    {
        var socket=new TcpListener(IPAddress.Loopback,0); socket.Start();
        var port=((IPEndPoint)socket.LocalEndpoint).Port; socket.Stop();
        return new Uri($"http://127.0.0.1:{port}/callback/");
    }
    public static async Task<Dictionary<string,string>> ReceiveAsync(Uri authorization,Uri redirect,CancellationToken ct,Action<Uri>? openBrowser=null)
    {
        if(!redirect.IsLoopback || redirect.Scheme!="http") throw new ArgumentException("A local authorization callback is required.");
        // A loopback TCP listener avoids HTTP.sys URL reservations and administrator rights.
        using var listener=new TcpListener(IPAddress.Loopback,redirect.Port); listener.Start();
        if(openBrowser!=null)openBrowser(authorization);else Process.Start(new ProcessStartInfo(authorization.AbsoluteUri) {UseShellExecute=true});
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromMinutes(3));
        while(true)
        {
            using var connection=await listener.AcceptTcpClientAsync(timeout.Token);using var stream=connection.GetStream();
            using var requestTimeout=CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);requestTimeout.CancelAfter(TimeSpan.FromSeconds(10));
            var header=new List<byte>();var one=new byte[1];
            while(header.Count<8192 && await stream.ReadAsync(one,requestTimeout.Token)>0)
            {header.Add(one[0]);if(header.Count>=4 && header[^4]==13&&header[^3]==10&&header[^2]==13&&header[^1]==10)break;}
            var line=Encoding.ASCII.GetString(header.ToArray()).Split("\r\n")[0].Split(' ');
            if(line.Length!=3 || line[0]!="GET" || !Uri.TryCreate(redirect,line[1],out var callback) || callback.AbsolutePath!=redirect.AbsolutePath)continue;
            var result=new Dictionary<string,string>();
            foreach(var part in callback.Query.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries))
            {var pair=part.Split('=',2);result[Uri.UnescapeDataString(pair[0])]=pair.Length==2?Uri.UnescapeDataString(pair[1].Replace('+',' ')):"";}
            var bytes=Encoding.UTF8.GetBytes("Authorization received. You can return to your engineering application.");
            var response=Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(response,timeout.Token);await stream.WriteAsync(bytes,timeout.Token);
            if(result.ContainsKey("code") || result.ContainsKey("error")) return result;
        }
    }
    public static string Form(IEnumerable<KeyValuePair<string,string>> fields) => string.Join("&",fields.Select(p=>$"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value)}"));
    public static async Task<GoogleCredentials> ConnectGoogleAsync(HttpClient http,string clientId,string clientSecret,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(clientId)) throw new ArgumentException("Select a Google Desktop OAuth client JSON file first.");
        var verifier=Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)).TrimEnd('=').Replace('+','-').Replace('/','_');
        var challenge=Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+','-').Replace('/','_');
        var state=Convert.ToHexString(RandomNumberGenerator.GetBytes(24)); var redirect=NewRedirect();
        var url=new Uri("https://accounts.google.com/o/oauth2/v2/auth?"+Form(new Dictionary<string,string>
        {
            ["client_id"]=clientId,["redirect_uri"]=redirect.AbsoluteUri,["response_type"]="code",
            ["scope"]="https://www.googleapis.com/auth/calendar.events https://www.googleapis.com/auth/calendar.calendarlist.readonly",
            ["state"]=state,["code_challenge"]=challenge,["code_challenge_method"]="S256",["access_type"]="offline",["prompt"]="consent"
        }));
        var response=await ReceiveAsync(url,redirect,ct);
        if(!response.TryGetValue("state",out var returned) || returned!=state) throw new InvalidOperationException("Authorization state did not match. Connect again.");
        if(response.ContainsKey("error")) throw new InvalidOperationException("Google authorization was declined.");
        var data=new Dictionary<string,string> { ["client_id"]=clientId,["code"]=response["code"],["code_verifier"]=verifier,["redirect_uri"]=redirect.AbsoluteUri,["grant_type"]="authorization_code" };
        if(clientSecret.Length>0) data["client_secret"]=clientSecret;
        using var token=await http.PostAsync("https://oauth2.googleapis.com/token",new FormUrlEncodedContent(data),ct);
        if(!token.IsSuccessStatusCode) throw new ProviderException("Google token exchange failed. Check the Desktop client registration and consent configuration.");
        using var doc=JsonDocument.Parse(await token.Content.ReadAsStringAsync(ct)); var t=doc.RootElement;
        return new(clientId,clientSecret,t.Text("access_token"),t.Text("refresh_token"),DateTimeOffset.UtcNow.AddSeconds(t.GetProperty("expires_in").GetInt32()));
    }
}
