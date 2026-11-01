// FusionMcpSession.cs
// The second way into Fusion: an MCP server, instead of the DwmBridge add-in.
//
// WHY TWO TRANSPORTS RATHER THAN A CHOICE BETWEEN THEM
//
// Autodesk ships a Fusion connector for Claude Desktop, which is an MCP server talking to
// Fusion on the same machine. A DWM user who already has it working should not have to
// install an add-in as well; a user who does not have it, or who wants PDQStudio running
// unattended with no Claude in the loop, needs the bridge. Neither is a subset of the other:
//
//   BRIDGE   Our code, our command set, runs headless, needs the add-in installed.
//   MCP      Autodesk's code, their command set, no add-in, but a server process to launch.
//
// Both sit behind IFusionSession, so FusionStageService -- including its refusal to believe
// a zero mass -- is identical either way. That interface is the whole point of having built
// the client half first.
//
// Autodesk's local server was queried with ListToolsAsync on 2026-11-01. Its four
// tools are listed in FusionMcpOptions. The bridge's build/massProperties/export
// commands use the script executor through explicit argument and result adapters.
//
// THE TRANSPORT WAS GUESSED WRONG ONCE, AND THE EVIDENCE WAS ON SCREEN. This was first built
// for stdio -- launch the server, talk over its pipes -- on the assumption that a local MCP
// server has to be started. Fusion's own Text Commands panel was printing
// "MCP - http://127.0.0.1:65517/mcp" the whole time, and netstat confirmed it LISTENING on
// 2026-08-05. The server is already running and speaks streamable HTTP, so HttpJsonRpcChannel
// is the default and the stdio channel is kept only for a server that is not already up.
//
// THE MCP TRAP, WHICH IS THIS PROJECT'S OLDEST BUG IN A NEW COAT
//
// A tool call that FAILS does not come back as a JSON-RPC error. It comes back as a perfectly
// ordinary JSON-RPC SUCCESS whose result carries `isError: true`. A client that checks only
// the protocol layer sees every failure as a success -- exactly like FEMAP returning 0 without
// throwing, MYSTRAN exiting 0 after a FATAL, and an HTTP 200 carrying {"ok": false}. Four
// tools, four different places to hide the verdict. Both layers are checked below.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Fusion.Application;

namespace DWM.Shared.Tooling.Cad
{
    /// <summary>
    /// One JSON-RPC round trip. An interface so the MCP logic is testable without spawning
    /// anything -- the framing and the process are separable, and only one of them is
    /// interesting.
    /// </summary>
    public interface IJsonRpcChannel : IDisposable
    {
        Task<JsonElement> SendAsync(string method, object? parameters, CancellationToken ct);

        /// <summary>Fire-and-forget. MCP requires `notifications/initialized` after handshake.</summary>
        Task NotifyAsync(string method, object? parameters, CancellationToken ct);
    }

    /// <summary>
    /// How to reach Autodesk's Fusion MCP server, and what its tools are called.
    ///
    /// The default names were read from a running local Fusion MCP server on 2026-11-01.
    /// </summary>
    public sealed class FusionMcpOptions
    {
        /// <summary>
        /// The server's HTTP endpoint. THE DEFAULT IS VERIFIED, not guessed: Fusion's Text
        /// Commands panel prints "MCP - http://127.0.0.1:65517/mcp", and netstat confirmed
        /// 127.0.0.1:65517 LISTENING on 2026-08-05.
        ///
        /// Preferred over ServerCommand because the server is ALREADY RUNNING -- PDQStudio
        /// launches nothing, owns no child process, and cannot orphan one.
        /// </summary>
        public Uri? ServerUrl { get; init; } = new("http://127.0.0.1:65517/mcp");

        /// <summary>
        /// Executable that speaks MCP on stdio, for a server that is not already listening.
        /// Empty means "not configured"; ServerUrl wins when both are set.
        /// </summary>
        public string ServerCommand { get; init; } = string.Empty;

        public IReadOnlyList<string> ServerArguments { get; init; } = Array.Empty<string>();

        /// <summary>
        /// Native operations and adapted bridge commands mapped to verified server tools.
        /// </summary>
        public IReadOnlyDictionary<string, string> ToolNames { get; init; } =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["execute"] = "fusion_mcp_execute",
                ["read"] = "fusion_mcp_read",
                ["update"] = "fusion_mcp_update",
                ["electronicsRead"] = "fusion_mcp_electronics_read",
                ["build"] = "fusion_mcp_execute",
                ["massProperties"] = "fusion_mcp_execute",
                ["export"] = "fusion_mcp_execute"
            };

        public string ProtocolVersion { get; init; } = "2024-11-05";
        public string ClientName { get; init; } = "PDQStudio";
        public string ClientVersion { get; init; } = "1.0.0";
    }

    public sealed class FusionMcpSession : IFusionSession
    {
        private readonly IJsonRpcChannel _channel;
        private readonly FusionMcpOptions _options;
        private readonly FusionProtocol _protocol;
        private bool _initialised;

        public FusionMcpSession(IJsonRpcChannel channel, FusionMcpOptions? options = null, FusionProtocol? protocol = null)
        {
            _channel = channel ?? throw new ArgumentNullException(nameof(channel));
            _options = options ?? new FusionMcpOptions();
            _protocol = protocol ?? new FusionProtocol();
        }

        /// <summary>
        /// MCP has no ping. Reaching the server at all is the liveness signal, so the handshake
        /// stands in for one -- which is honest, because a server that will not initialise is
        /// no more usable than one that is not there.
        /// </summary>
        public async Task<bool> PingAsync(CancellationToken ct = default)
        {
            try
            {
                await EnsureInitialisedAsync(ct).ConfigureAwait(false);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>The server's actual tool names. The only way to correct ToolNames honestly.</summary>
        public async Task<IReadOnlyList<string>> ListToolsAsync(CancellationToken ct = default)
        {
            await EnsureInitialisedAsync(ct).ConfigureAwait(false);
            var result = await _channel.SendAsync("tools/list", new { }, ct).ConfigureAwait(false);

            if (!result.TryGetProperty("tools", out var tools) || tools.ValueKind != JsonValueKind.Array)
                return Array.Empty<string>();

            return tools.EnumerateArray()
                .Where(t => t.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
                .Select(t => t.GetProperty("name").GetString()!)
                .ToList();
        }

        public async Task<FusionResponse> InvokeAsync(string command, object? payload = null,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(command))
                throw new ArgumentException("A command is required.", nameof(command));

            if (!_options.ToolNames.TryGetValue(command, out var toolName))
            {
                return new FusionResponse
                {
                    Ok = false,
                    Error = $"No MCP tool is mapped to '{command}'. Mapped: " +
                            string.Join(", ", _options.ToolNames.Keys) + ".\n\n" +
                            "Use ListToolsAsync to inspect the server's available tools."
                };
            }

            try
            {
                bool adapted = _options.ToolNames.TryGetValue("execute",out var executor) && toolName == executor &&
                    (string.Equals(command,_protocol.BuildCommand,StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(command,_protocol.MassPropertiesCommand,StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(command,_protocol.ExportCommand,StringComparison.OrdinalIgnoreCase));
                object arguments = payload ?? new { };
                if (adapted)
                {
                    string script;
                    try { script = FusionRunnerSession.BuildPackage(command,payload,_protocol,new FusionPythonScriptFactory()).EntrySource; }
                    catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
                    { return new FusionResponse { Ok=false, Error=ex.Message }; }
                    bool isExport=string.Equals(command,_protocol.ExportCommand,StringComparison.OrdinalIgnoreCase);
                    if (isExport)
                    {
                        // The common emitter otherwise discards execute()'s verdict and prints no receipt.
                        const string call="_em.execute(_eo)";
                        if (!script.Contains(call,StringComparison.Ordinal)) return new FusionResponse { Ok=false,Error="The generated export script has no executable export operation." };
                        script=script.Replace(call,"if not _em.execute(_eo):\n            raise RuntimeError('Fusion export failed.')",StringComparison.Ordinal);
                        var path=JsonSerializer.Serialize(((FusionExportRequest)payload!).OutputPath);
                        script += "\n_dwm_export_run = run\ndef run(context):\n    _dwm_export_run(context)\n    import json, os\n    path = " + path + "\n    if not os.path.isfile(path):\n        raise RuntimeError('Fusion did not create the export file.')\n    print(json.dumps({'outputPath': path}))\n";
                    }
                    arguments = new { featureType="script", @object=new { script, readOnly=string.Equals(command,_protocol.MassPropertiesCommand,StringComparison.OrdinalIgnoreCase) } };
                }
                await EnsureInitialisedAsync(ct).ConfigureAwait(false);

                var result = await _channel.SendAsync("tools/call", new
                {
                    name = toolName,
                    arguments
                }, ct).ConfigureAwait(false);

                var text = ExtractText(result);

                // THE FAILURE FLAG LIVES IN THE RESULT, NOT IN THE PROTOCOL. A failed tool
                // call is a successful JSON-RPC response carrying isError. Checking only the
                // transport would read every failure as a success.
                var isError = result.TryGetProperty("isError", out var err) &&
                              err.ValueKind == JsonValueKind.True;

                if (adapted && !isError) return AdaptScriptResult(command, text, _protocol, payload);

                JsonElement? json = null;
                try { json = JsonDocument.Parse(text).RootElement.Clone(); }
                catch (JsonException) { /* prose, not JSON; RawBody carries it */ }

                return new FusionResponse
                {
                    Ok = !isError,
                    Json = json,
                    RawBody = text,
                    Error = isError
                        ? (string.IsNullOrWhiteSpace(text)
                            ? $"The MCP tool '{toolName}' reported an error without saying why."
                            : text)
                        : null
                };
            }
            catch (Exception ex)
            {
                return new FusionResponse
                {
                    Ok = false,
                    Error = $"The Fusion MCP server did not answer '{toolName}': {ex.Message}\n\n" +
                            "Check that Fusion has finished starting and its local MCP server is responding. " +
                            "The Fusion bridge is available as an alternative transport."
                };
            }
        }

        private async Task EnsureInitialisedAsync(CancellationToken ct)
        {
            if (_initialised) return;

            await _channel.SendAsync("initialize", new
            {
                protocolVersion = _options.ProtocolVersion,
                capabilities = new { },
                clientInfo = new { name = _options.ClientName, version = _options.ClientVersion }
            }, ct).ConfigureAwait(false);

            // REQUIRED BY THE SPEC, and easy to omit because nothing answers it. A server that
            // never receives it may refuse every subsequent call, which then looks like a
            // broken tool name rather than a missing handshake step.
            await _channel.NotifyAsync("notifications/initialized", new { }, ct)
                .ConfigureAwait(false);

            _initialised = true;
        }

        private static FusionResponse AdaptScriptResult(string command, string text, FusionProtocol protocol, object? payload)
        {
            string output=text;
            try
            {
                using var envelope=JsonDocument.Parse(text);
                var root=envelope.RootElement;
                if(root.ValueKind==JsonValueKind.Object)
                {
                    if(root.TryGetProperty("success",out var success) && success.ValueKind==JsonValueKind.False)
                        return new FusionResponse { Ok=false,RawBody=text,Error=text };
                    if(root.TryGetProperty("error",out var error) && error.ValueKind==JsonValueKind.String && !string.IsNullOrWhiteSpace(error.GetString()))
                        return new FusionResponse { Ok=false,RawBody=text,Error=error.GetString() };
                    if(root.TryGetProperty("output",out var value) && value.ValueKind==JsonValueKind.String) output=value.GetString() ?? "";
                }
            }
            catch(JsonException) { }
            try
            {
                using var parsed=JsonDocument.Parse(output);
                var root=parsed.RootElement;
                if(root.ValueKind!=JsonValueKind.Object) throw new JsonException("Expected a JSON object.");
                if(root.TryGetProperty("error",out var error) && error.ValueKind==JsonValueKind.String && !string.IsNullOrWhiteSpace(error.GetString()))
                    return new FusionResponse { Ok=false,RawBody=output,Error=error.GetString() };
                var required=string.Equals(command,protocol.MassPropertiesCommand,StringComparison.OrdinalIgnoreCase) ? "components" :
                    string.Equals(command,protocol.BuildCommand,StringComparison.OrdinalIgnoreCase) ? "componentCount" : "outputPath";
                if(!root.TryGetProperty(required,out var receipt))
                    return new FusionResponse { Ok=false,RawBody=output,Error=$"Fusion returned no {required} receipt for '{command}'. Check the active design before retrying." };
                if ((required=="components" && receipt.ValueKind!=JsonValueKind.Array) ||
                    (required=="componentCount" && (receipt.ValueKind!=JsonValueKind.Number || !receipt.TryGetInt32(out var count) || count < 1)) ||
                    (required=="outputPath" && (receipt.ValueKind!=JsonValueKind.String || payload is not FusionExportRequest request || !string.Equals(receipt.GetString(),request.OutputPath,StringComparison.Ordinal))))
                    return new FusionResponse { Ok=false,RawBody=output,Error=$"Fusion returned an invalid {required} receipt for '{command}'. Check the active design before retrying." };
                return new FusionResponse { Ok=true,RawBody=output,Json=root.Clone() };
            }
            catch(JsonException)
            { return new FusionResponse { Ok=false,RawBody=output,Error=$"Fusion returned no readable receipt for '{command}'. Check the active design before retrying. {output}" }; }
        }

        /// <summary>
        /// Flatten MCP's content blocks into one string.
        ///
        /// A tool result is a LIST of typed blocks, not a payload. Text blocks are joined;
        /// anything else (images, embedded resources) is skipped rather than stringified into
        /// noise the parser would then fail on.
        /// </summary>
        private static string ExtractText(JsonElement result)
        {
            if (!result.TryGetProperty("content", out var content) ||
                content.ValueKind != JsonValueKind.Array)
            {
                return result.ValueKind == JsonValueKind.Undefined ? string.Empty : result.ToString();
            }

            var parts = content.EnumerateArray()
                .Where(b => b.TryGetProperty("type", out var t) && t.GetString() == "text")
                .Where(b => b.TryGetProperty("text", out var x) && x.ValueKind == JsonValueKind.String)
                .Select(b => b.GetProperty("text").GetString()!)
                .ToList();

            return string.Join("\n", parts);
        }

        public void Dispose() => _channel.Dispose();
    }

    /// <summary>Which way into Fusion a project uses.</summary>
    public enum FusionTransport
    {
        /// <summary>The DwmBridge add-in over localhost HTTP. Runs unattended.</summary>
        Bridge,

        /// <summary>Autodesk's Fusion MCP server. No add-in, but a server to launch.</summary>
        Mcp
    }

    public static class FusionSessionFactory
    {
        /// <summary>
        /// Build the session a project has asked for.
        ///
        /// PER PROJECT, NOT PER INSTALL. One user may have Autodesk's connector working and
        /// another may not, and the same PDQStudio has to serve both. The choice belongs
        /// beside the other per-project tool settings -- the same argument that put a MATLAB
        /// ProgID in WorldProjectRecord.ToolVersions rather than in a constant.
        /// </summary>
        public static Func<IFusionSession> For(
            FusionTransport transport,
            FusionProtocol? protocol = null,
            FusionMcpOptions? mcp = null,
            Func<FusionMcpOptions, IJsonRpcChannel>? channelFactory = null)
        {
            switch (transport)
            {
                case FusionTransport.Bridge:
                    // FusionLibrary's client, adapted -- not one of ours. See
                    // FusionRunnerSession for why the one this replaced is gone.
                    return () => new FusionRunnerSession(protocol);

                case FusionTransport.Mcp:
                    var options = mcp ?? new FusionMcpOptions();

                    if (channelFactory is not null)
                        return () => new FusionMcpSession(channelFactory(options), options, protocol);

                    // HTTP FIRST. Autodesk's server is already listening, so connecting beats
                    // launching: nothing to start, nothing to own, nothing to leave behind.
                    if (options.ServerUrl is not null)
                        return () => new FusionMcpSession(
                            new HttpJsonRpcChannel(options.ServerUrl), options, protocol);

                    if (!string.IsNullOrWhiteSpace(options.ServerCommand))
                        return () => new FusionMcpSession(new StdioJsonRpcChannel(options), options, protocol);

                    throw new InvalidOperationException(
                        "The MCP transport needs a ServerUrl to connect to, a ServerCommand to " +
                        "launch, or a channel factory. None was supplied.\n\n" +
                        "Fusion prints its endpoint in the Text Commands panel as " +
                        "\"MCP - http://127.0.0.1:<port>/mcp\". If no server is running, use " +
                        "FusionTransport.Bridge instead.");

                default:
                    throw new ArgumentOutOfRangeException(nameof(transport));
            }
        }
    }

    /// <summary>
    /// JSON-RPC over a child process's stdin/stdout, which is how a local MCP server runs.
    ///
    /// UNTESTED AGAINST A REAL SERVER. The framing is newline-delimited JSON, one object per
    /// line, which is what MCP's stdio transport specifies -- but no Autodesk server has
    /// answered it here. Kept deliberately thin: everything worth testing lives in
    /// FusionMcpSession, behind IJsonRpcChannel.
    /// </summary>
    public sealed class StdioJsonRpcChannel : IJsonRpcChannel
    {
        private readonly Process _process;
        private readonly SemaphoreSlim _turn = new(1, 1);
        private int _nextId = 1;

        public StdioJsonRpcChannel(FusionMcpOptions options)
        {
            var info = new ProcessStartInfo
            {
                FileName = options.ServerCommand,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            foreach (var arg in options.ServerArguments) info.ArgumentList.Add(arg);

            _process = Process.Start(info)
                       ?? throw new InvalidOperationException(
                           $"Could not start the MCP server '{options.ServerCommand}'.");
        }

        public async Task<JsonElement> SendAsync(string method, object? parameters, CancellationToken ct)
        {
            // ONE CALL AT A TIME. Responses are correlated by id, but reading them in order
            // from a single pipe means an interleaved second request would be matched to the
            // first reply. A semaphore is cheaper than a correlation table for a client that
            // makes one call at a time anyway.
            await _turn.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var id = _nextId++;
                await WriteAsync(new { jsonrpc = "2.0", id, method, @params = parameters }, ct)
                    .ConfigureAwait(false);

                while (true)
                {
                    var line = await _process.StandardOutput.ReadLineAsync(ct).ConfigureAwait(false);
                    if (line is null)
                        throw new InvalidOperationException(
                            "The MCP server closed its output. Stderr:\n" +
                            await _process.StandardError.ReadToEndAsync(ct).ConfigureAwait(false));

                    if (string.IsNullOrWhiteSpace(line)) continue;

                    JsonElement message;
                    try { message = JsonDocument.Parse(line).RootElement.Clone(); }
                    catch (JsonException) { continue; }   // servers do log to stdout sometimes

                    // Skip notifications and anything answering a different request.
                    if (!message.TryGetProperty("id", out var mid) ||
                        mid.ValueKind != JsonValueKind.Number ||
                        mid.GetInt32() != id) continue;

                    if (message.TryGetProperty("error", out var error))
                        throw new InvalidOperationException("MCP error: " + error.ToString());

                    return message.TryGetProperty("result", out var result)
                        ? result.Clone()
                        : default;
                }
            }
            finally
            {
                _turn.Release();
            }
        }

        public Task NotifyAsync(string method, object? parameters, CancellationToken ct) =>
            WriteAsync(new { jsonrpc = "2.0", method, @params = parameters }, ct);

        private async Task WriteAsync(object message, CancellationToken ct)
        {
            var json = JsonSerializer.Serialize(message);
            await _process.StandardInput.WriteLineAsync(json.AsMemory(), ct).ConfigureAwait(false);
            await _process.StandardInput.FlushAsync(ct).ConfigureAwait(false);
        }

        public void Dispose()
        {
            try
            {
                if (!_process.HasExited) _process.Kill(entireProcessTree: true);
            }
            catch (Exception) { }
            _process.Dispose();
            _turn.Dispose();
        }
    }
}
