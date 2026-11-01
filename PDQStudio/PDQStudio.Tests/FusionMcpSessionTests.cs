// FusionMcpSessionTests.cs
// Covers the MCP route into Fusion without an MCP server, by faking the JSON-RPC channel.
//
// That split is why IJsonRpcChannel exists: the process plumbing is dull and untestable here,
// the protocol handling is neither. What is pinned below is the handshake, the mapping from
// DWM's command names onto Autodesk's tool names, and the one thing about MCP that will
// otherwise be read wrong -- where a tool failure actually appears.

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DWM.Shared.Tooling.Cad;
using Xunit;

namespace PDQStudio.Tests
{
    public sealed class FusionMcpSessionTests
    {
        [Fact]
        public async Task AToolFailure_ArrivesAsASuccessfulCallCarryingIsError()
        {
            // THE TEST THIS FILE EXISTS FOR. In MCP a failed tool call is NOT a JSON-RPC
            // error -- it is an ordinary successful response whose result carries
            // isError: true. A client checking only the protocol layer reads every failure as
            // a success.
            //
            // Fourth instance of one bug on this project: FEMAP returns 0 without throwing,
            // MYSTRAN exits 0 after a FATAL, the bridge answers HTTP 200 with ok:false, and
            // MCP hides it here. Four tools, four places to put the verdict, none of them
            // where a caller would naturally look.
            var channel = new FakeChannel(Json(@"
                { ""isError"": true,
                  ""content"": [ { ""type"": ""text"", ""text"": ""RuntimeError: no active design"" } ] }"));

            var result = await new FusionMcpSession(channel, FakeOptions()).InvokeAsync("massProperties");

            Assert.False(result.Ok);
            Assert.Contains("no active design", result.Error);
        }

        [Fact]
        public async Task AGoodCall_ReturnsTheTextBlockParsedAsJson()
        {
            var channel = new FakeChannel(Json(@"
                { ""content"": [ { ""type"": ""text"",
                                   ""text"": ""{\""components\"": [{\""name\"": \""Blade\"", \""mass\"": 6500.0}]}"" } ] }"));

            var result = await new FusionMcpSession(channel, FakeOptions()).InvokeAsync("massProperties");

            Assert.True(result.Ok);
            Assert.NotNull(result.Json);
            Assert.True(result.Json!.Value.TryGetProperty("components", out _));
        }

        [Fact]
        public async Task TheServiceWorksOverMcp_UnchangedIncludingTheZeroMassRefusal()
        {
            // THE WHOLE POINT OF IFusionSession. FusionStageService does not know or care
            // which transport it is on, so the judgement that matters -- refusing a zero mass
            // that cannot be explained by an empty component -- is identical either way.
            // Without this, "supports both" would mean two code paths and one of them tested.
            //
            // THE NACELLE IS LOAD-BEARING, and it was not here originally. With the blade
            // alone, every component in the document weighs nothing, and the wrong-document
            // guard fires first -- a correct refusal, but a different one, so this test was
            // asserting a message it no longer produced. Something with mass has to be
            // present for the zero-mass path to be the one under test.
            var channel = new FakeChannel(Json(@"
                { ""content"": [ { ""type"": ""text"",
                                   ""text"": ""{\""components\"": [{\""name\"": \""Nacelle\"", \""mass\"": 12.5, \""bodyCount\"": 2}, {\""name\"": \""Blade\"", \""mass\"": 0.0, \""bodyCount\"": 3}]}"" } ] }"));

            var result = await new FusionStageService(() => new FusionMcpSession(channel, FakeOptions()))
                .ReadMassPropertiesAsync();

            Assert.False(result.Succeeded);
            Assert.Contains("ZERO OR NEGATIVE MASS", result.Run.FailureMessage);
        }

        [Fact]
        public async Task TheHandshakeHappensOnce_AndSendsTheInitializedNotification()
        {
            // The notification is required by the spec and easy to omit, because nothing
            // answers it. A server that never receives it may refuse every later call, which
            // then looks like a wrong tool name rather than a missing handshake step.
            var channel = new FakeChannel(Json(@"{ ""content"": [] }"));
            var session = new FusionMcpSession(channel, FakeOptions());

            await session.InvokeAsync("massProperties");
            await session.InvokeAsync("massProperties");

            Assert.Equal(1, channel.Methods.FindAll(m => m == "initialize").Count);
            Assert.Contains("notifications/initialized", channel.Notifications);
            Assert.Equal(2, channel.Methods.FindAll(m => m == "tools/call").Count);
        }

        [Fact]
        public async Task DwmCommandNames_AreMappedOntoAutodesksToolNames()
        {
            // Ours stay put; theirs are guesses. The mapping is the seam that keeps a wrong
            // guess from reaching FusionStageService.
            var channel = new FakeChannel(Json(@"{ ""content"": [] }"));
            var options = new FusionMcpOptions
            {
                ToolNames = new Dictionary<string, string> { ["massProperties"] = "fusion_mass_props" }
            };

            await new FusionMcpSession(channel, options).InvokeAsync("massProperties");

            Assert.Equal("fusion_mass_props", channel.LastToolName);
        }

        [Fact]
        public async Task AnUnmappedCommand_SaysSoAndPointsAtToolsList()
        {
            // Reported rather than thrown, and it names the way to get the real answer instead
            // of inviting another guess.
            var channel = new FakeChannel(Json(@"{ ""content"": [] }"));

            var result = await new FusionMcpSession(channel, FakeOptions()).InvokeAsync("somethingUnmapped");

            Assert.False(result.Ok);
            Assert.Contains("ListToolsAsync", result.Error);
            Assert.Null(channel.LastToolName);   // nothing was sent
        }

        [Fact]
        public async Task ListTools_ReadsTheServersRealNames()
        {
            var channel = new FakeChannel(Json(@"
                { ""tools"": [ { ""name"": ""run_script"" }, { ""name"": ""export_design"" } ] }"));

            var names = await new FusionMcpSession(channel, FakeOptions()).ListToolsAsync();

            Assert.Equal(new[] { "run_script", "export_design" }, names);
        }

        [Fact]
        public async Task ANonJsonTextBlock_IsCarriedAsRawBody_NotSwallowed()
        {
            // A Python traceback comes back as prose. Losing it would throw away the one thing
            // that explains the failure.
            var channel = new FakeChannel(Json(@"
                { ""content"": [ { ""type"": ""text"", ""text"": ""Traceback (most recent call last)..."" } ] }"));

            var result = await new FusionMcpSession(channel, FakeOptions()).InvokeAsync("build");

            Assert.True(result.Ok);
            Assert.Null(result.Json);
            Assert.Contains("Traceback", result.RawBody);
        }

        [Fact]
        public void TheDefaultMcpEndpoint_IsTheOneFusionPrints()
        {
            // VERIFIED, NOT GUESSED. Fusion's Text Commands panel prints
            // "MCP - http://127.0.0.1:65517/mcp", and netstat confirmed 127.0.0.1:65517
            // LISTENING. Pinned so a later edit cannot quietly move it back to a guess.
            var options = new FusionMcpOptions();

            Assert.NotNull(options.ServerUrl);
            Assert.Equal(65517, options.ServerUrl!.Port);
            Assert.Equal("/mcp", options.ServerUrl.AbsolutePath);
        }

        [Fact]
        public async Task DefaultsUseVerifiedNativeToolsAndAdaptBridgeCommands()
        {
            var options = new FusionMcpOptions();
            Assert.Equal("fusion_mcp_execute",options.ToolNames["execute"]);
            Assert.Equal("fusion_mcp_read",options.ToolNames["read"]);
            Assert.Equal("fusion_mcp_update",options.ToolNames["update"]);
            Assert.Equal("fusion_mcp_electronics_read",options.ToolNames["electronicsRead"]);
            var channel=new FakeChannel(McpText("{\"components\":[{\"name\":\"Wing\",\"mass\":1}]}"));
            var response=await new FusionMcpSession(channel).InvokeAsync("massProperties");
            Assert.True(response.Ok); Assert.Equal("fusion_mcp_execute",channel.LastToolName);
            Assert.Equal("script",channel.LastArguments.GetProperty("featureType").GetString());
            Assert.True(channel.LastArguments.GetProperty("object").GetProperty("readOnly").GetBoolean());
            Assert.Contains("getPhysicalProperties",channel.LastArguments.GetProperty("object").GetProperty("script").GetString());
        }

        [Fact]
        public async Task BuildAndExportUseScriptExecutorAndRequireReceipts()
        {
            var build=new FakeChannel(McpText("{\"componentCount\":2}"));
            var result=await new FusionMcpSession(build).InvokeAsync("build",new { blades=3 });
            Assert.True(result.Ok); Assert.Equal("fusion_mcp_execute",build.LastToolName);
            Assert.False(build.LastArguments.GetProperty("object").GetProperty("readOnly").GetBoolean());
            Assert.Contains("build_rotor",build.LastArguments.GetProperty("object").GetProperty("script").GetString());
            var export=new FakeChannel(McpText(JsonSerializer.Serialize(new {outputPath=@"C:\test.step"})));
            var exported=await new FusionMcpSession(export).InvokeAsync("export",new FusionExportRequest { OutputPath=@"C:\test.step" });
            Assert.True(exported.Ok); var script=export.LastArguments.GetProperty("object").GetProperty("script").GetString();
            Assert.Contains("if not _em.execute(_eo)",script); Assert.Contains("os.path.isfile",script);
            var missing=await new FusionMcpSession(new FakeChannel(Json(@"{""content"":[]}"))).InvokeAsync("export",new FusionExportRequest { OutputPath="out.step" });
            Assert.False(missing.Ok); Assert.Contains("receipt",missing.Error);
            var bad=await new FusionMcpSession(export).InvokeAsync("export",new object()); Assert.False(bad.Ok);
        }

        [Fact]
        public async Task ScriptFailuresAndWrappedOutputAreNotMistakenForSuccess()
        {
            var failure=new FakeChannel(McpText("{\"error\":\"No active design\"}"));
            var result=await new FusionMcpSession(failure).InvokeAsync("massProperties");
            Assert.False(result.Ok); Assert.Contains("No active design",result.Error);
            var wrapped=new FakeChannel(Json("{\"content\":[{\"type\":\"text\",\"text\":\"{\\\"success\\\":true,\\\"output\\\":\\\"{\\\\\\\"components\\\\\\\":[]}\\\"}\"}]}"));
            var ok=await new FusionMcpSession(wrapped).InvokeAsync("massProperties"); Assert.True(ok.Ok);
        }

        [Fact]
        public void TheFactory_ConnectsOverHttpRatherThanLaunchingAnything()
        {
            // The server is already running, so connecting beats launching: nothing to start,
            // nothing to own, nothing to orphan. An earlier version assumed stdio and would
            // have tried to spawn a process that was already there.
            using var session = FusionSessionFactory.For(FusionTransport.Mcp)();

            Assert.IsType<FusionMcpSession>(session);
        }

        [Fact]
        public void TheFactory_RefusesMcpWithNothingToReach_RatherThanFailingLater()
        {
            // A misconfigured transport should fail where it is configured, not on the first
            // build three screens away.
            var ex = Assert.Throws<InvalidOperationException>(
                () => FusionSessionFactory.For(FusionTransport.Mcp,
                    mcp: new FusionMcpOptions { ServerUrl = null }));

            Assert.Contains("ServerUrl", ex.Message);
            Assert.Contains("Bridge", ex.Message);
        }

        [Theory]
        [InlineData("application/json")]
        [InlineData(null)]
        public void APlainJsonBody_IsParsedDirectly(string? mediaType)
        {
            var msg = HttpJsonRpcChannel.ParseMessage(
                @"{""jsonrpc"":""2.0"",""id"":1,""result"":{""tools"":[]}}", mediaType);

            Assert.True(msg.TryGetProperty("result", out _));
        }

        [Fact]
        public void AnSseBody_IsParsed_BecauseAStreamableServerMayAnswerEitherWay()
        {
            // A streamable-HTTP server is free to answer application/json OR text/event-stream
            // for the same request. A client that only parses JSON gets a parse error on a
            // perfectly good response.
            var sse = "event: message\n" +
                      "data: {\"jsonrpc\":\"2.0\",\"id\":1,\"result\":{\"ok\":true}}\n\n";

            var msg = HttpJsonRpcChannel.ParseMessage(sse, "text/event-stream");

            Assert.True(msg.TryGetProperty("result", out _));
        }

        [Fact]
        public void SseNotifications_DoNotDisplaceTheActualReply()
        {
            // Servers send progress notifications before the result. A notification has no
            // result and no error; letting the last frame win regardless would return nothing.
            var sse = "data: {\"jsonrpc\":\"2.0\",\"method\":\"notifications/progress\"}\n\n" +
                      "data: {\"jsonrpc\":\"2.0\",\"id\":1,\"result\":{\"tools\":[]}}\n\n" +
                      "data: {\"jsonrpc\":\"2.0\",\"method\":\"notifications/message\"}\n\n";

            var msg = HttpJsonRpcChannel.ParseMessage(sse, "text/event-stream");

            Assert.True(msg.TryGetProperty("result", out _));
        }

        [Fact]
        public void AnSseStreamWithNoReply_SaysSoRatherThanReturningNothing()
        {
            var sse = ": keep-alive\n\ndata: {\"jsonrpc\":\"2.0\",\"method\":\"notifications/progress\"}\n\n";

            var ex = Assert.Throws<InvalidOperationException>(
                () => HttpJsonRpcChannel.ParseMessage(sse, "text/event-stream"));

            Assert.Contains("no JSON-RPC reply", ex.Message);
        }

        [Fact]
        public void TheFactory_BuildsABridgeSessionWithoutAnyMcpConfiguration()
        {
            // The bridge is the transport that needs nothing beyond an add-in, and asking for
            // it must not drag MCP settings along. It is now FusionLibrary's HTTP client behind
            // an adapter rather than a second client of DWM's own.
            using var session = FusionSessionFactory.For(FusionTransport.Bridge)();

            Assert.IsType<FusionRunnerSession>(session);
        }

        // ------------------------------------------------------------------
        private static JsonElement McpText(string text) => JsonSerializer.SerializeToElement(new { content = new[] { new { type="text", text } } });

        private static FusionMcpOptions FakeOptions() => new()
        {
            ToolNames = new Dictionary<string,string> { ["massProperties"]="fake_mass", ["build"]="fake_build" }
        };

        private static JsonElement Json(string text) =>
            JsonDocument.Parse(text).RootElement.Clone();

        private sealed class FakeChannel : IJsonRpcChannel
        {
            private readonly JsonElement _result;

            public FakeChannel(JsonElement result) => _result = result;

            public List<string> Methods { get; } = new();
            public List<string> Notifications { get; } = new();
            public string? LastToolName { get; private set; }
            public JsonElement LastArguments { get; private set; }

            public Task<JsonElement> SendAsync(string method, object? parameters, CancellationToken ct)
            {
                Methods.Add(method);

                if (method == "tools/call" && parameters is not null)
                {
                    // Round-trip through JSON so the anonymous type is read the way a server
                    // would read it, rather than by reflecting over C# property names.
                    var sent = JsonDocument.Parse(JsonSerializer.Serialize(parameters)).RootElement;
                    if (sent.TryGetProperty("name", out var n)) LastToolName = n.GetString();
                    if (sent.TryGetProperty("arguments", out var args)) LastArguments = args.Clone();
                }

                return Task.FromResult(_result);
            }

            public Task NotifyAsync(string method, object? parameters, CancellationToken ct)
            {
                Notifications.Add(method);
                return Task.CompletedTask;
            }

            public void Dispose() { }
        }
    }
}

\r\n