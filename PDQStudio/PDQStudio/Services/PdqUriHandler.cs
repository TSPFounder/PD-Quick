using System.IO;
using System.IO.Pipes;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace PDQStudio.Services;

/// <summary>
/// The pdq: URI scheme, registered per user under HKCU\Software\Classes\pdq so no elevation is
/// needed. rmipdqlinktype.m checks for exactly that key's shell\open\command and, when present,
/// runs "start pdq://requirement/&lt;id&gt;" instead of showing its fallback dialog.
/// </summary>
public static class PdqUriRegistration
{
    public const string KeyPath = @"Software\Classes\pdq";

    /// <summary>The shell\open\command value: the exe quoted (its name has a space), then the URI.</summary>
    public static string CommandFor(string exePath) => "\"" + exePath + "\" \"%1\"";

    /// <summary>
    /// The exe to register, or null when there is no app host to point at: under "dotnet PD Quick.dll"
    /// ProcessPath is dotnet.exe, and registering that would open a console instead of PD Quick.
    /// </summary>
    public static string? CurrentExecutable(string? processPath)
    {
        if (string.IsNullOrWhiteSpace(processPath)) return null;
        // Split on both separators by hand: off Windows, where the tests run, Path.GetFileName ignores backslashes.
        var name = processPath[(processPath.LastIndexOfAny(new[] { '\\', '/' }) + 1)..];
        return name.Equals("dotnet", StringComparison.OrdinalIgnoreCase) || name.Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase) ? null : processPath;
    }

    /// <summary>
    /// Point pdq: at this exe. Rewrites only when missing or pointing elsewhere, so a normal start
    /// costs one registry read. The last PD Quick build started wins, which is the one being used.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static bool EnsureRegistered(string exePath)
    {
        var command = CommandFor(exePath);
        using (var existing = Registry.CurrentUser.OpenSubKey(KeyPath + @"\shell\open\command"))
            if (existing?.GetValue(null) as string == command) return false;
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
        key.SetValue(null, "URL:PD Quick requirement");
        key.SetValue("URL Protocol", "");
        using (var icon = key.CreateSubKey("DefaultIcon")) icon.SetValue(null, "\"" + exePath + "\",0");
        using (var open = key.CreateSubKey(@"shell\open\command")) open.SetValue(null, command);
        return true;
    }
}

/// <summary>
/// Hands a pdq: URI to the PD Quick that is already running. Following a link in Simulink starts a
/// second PD Quick process with the URI as its argument; that process sends it here and exits, so
/// the requirement opens in the window the user already has instead of a fresh copy of the app.
/// The pipe is CurrentUserOnly and its name includes the user, so another user's session on the
/// same machine can neither send to nor squat on it.
/// </summary>
public static class PdqUriForwarder
{
    private const int MaxLine = 4096;
    public const string Accepted = "OK", Rejected = "BAD";

    public static string PipeName(string? user = null) => "PDQuick.pdq." + Convert.ToHexString(
        SHA256.HashData(Encoding.UTF8.GetBytes((user ?? Environment.UserDomainName + "\\" + Environment.UserName).ToUpperInvariant())))[..16];

    /// <summary>True when a running PD Quick accepted the URI; false when none is listening or it refused.</summary>
    /// <remarks>
    /// A connection that drops before the reply is retried until the deadline: it can land while the
    /// listener is closing the previous client's connection. A retry can at worst open the same
    /// requirement twice, which only selects it again.
    /// </remarks>
    public static bool TrySend(string uri, TimeSpan timeout, string? pipeName = null)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            var remaining = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
            if (remaining <= 0) return false;
            try
            {
                using var client = new NamedPipeClientStream(".", pipeName ?? PipeName(), PipeDirection.InOut, PipeOptions.CurrentUserOnly);
                client.Connect(remaining);
                using var writer = new StreamWriter(client, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true, NewLine = "\n" };
                using var reader = new StreamReader(client, Encoding.UTF8, leaveOpen: true);
                writer.WriteLine(uri);
                switch (reader.ReadLine())
                {
                    case Accepted: return true;
                    case Rejected: return false;
                }
            }
            catch (TimeoutException) { return false; }    // nobody listening: no PD Quick is running
            catch (UnauthorizedAccessException) { return false; }
            catch (IOException) { }                       // dropped mid-exchange; try again
            Thread.Sleep(50);
        }
    }

    /// <summary>
    /// Listen for URIs. Returns null when another PD Quick already owns the pipe; that instance
    /// keeps receiving links and this one simply does not.
    /// </summary>
    public static Listener? TryListen(Action<string> openRequirement, string? pipeName = null)
    {
        var name = pipeName ?? PipeName();
        NamedPipeServerStream first;
        try { first = Listener.CreateServer(name); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        return new Listener(name, first, openRequirement);
    }

    public sealed class Listener : IDisposable
    {
        private readonly CancellationTokenSource _stop = new();
        private readonly Task _loop;

        internal Listener(string name, NamedPipeServerStream first, Action<string> openRequirement) =>
            _loop = Task.Run(() => RunAsync(name, first, openRequirement, _stop.Token));

        internal static NamedPipeServerStream CreateServer(string name) => new(name, PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

        private static async Task RunAsync(string name, NamedPipeServerStream server, Action<string> openRequirement, CancellationToken stop)
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    await using (server)
                    {
                        await server.WaitForConnectionAsync(stop);
                        using var reader = new StreamReader(server, Encoding.UTF8, leaveOpen: true);
                        await using var writer = new StreamWriter(server, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true, NewLine = "\n" };
                        var line = await ReadBoundedLineAsync(reader, stop);
                        var ok = PdqUri.TryParseRequirement(line, out var id);
                        await writer.WriteLineAsync(ok ? Accepted : Rejected);
                        if (ok) openRequirement(id);
                    }
                }
                catch (OperationCanceledException) { return; }
                catch (IOException) { /* client vanished mid-message; serve the next one */ }
                if (stop.IsCancellationRequested) return;
                try { server = CreateServer(name); }
                catch (IOException) { return; }
            }
        }

        // A line longer than MaxLine is not a pdq URI; stop reading rather than buffer it.
        private static async Task<string?> ReadBoundedLineAsync(StreamReader reader, CancellationToken stop)
        {
            var text = new StringBuilder();
            var buffer = new char[1];
            while (text.Length <= MaxLine && await reader.ReadAsync(buffer.AsMemory(), stop) == 1)
            {
                if (buffer[0] == '\n') return text.ToString().TrimEnd('\r');
                text.Append(buffer[0]);
            }
            return text.Length <= MaxLine ? text.ToString() : null;
        }

        public void Dispose()
        {
            _stop.Cancel();
            try { _loop.Wait(TimeSpan.FromSeconds(2)); } catch (AggregateException) { }
            _stop.Dispose();
        }
    }
}
