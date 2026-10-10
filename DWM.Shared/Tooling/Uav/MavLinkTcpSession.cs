using System.Buffers;
using System.Net;
using System.Net.Sockets;
using MavLinkSharp;
using MavLinkSharp.Enums;

namespace DWM.Shared.Tooling.Uav;

public sealed record MavMessage(uint Id, byte SystemId, byte ComponentId, IReadOnlyDictionary<string, object> Fields)
{
    public double Number(string field) => Fields.TryGetValue(field, out var value) ? Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture) : 0;
}
public interface IMavLinkSession : IAsyncDisposable
{
    Task SendAsync(uint id, IReadOnlyDictionary<string, object> fields, CancellationToken cancellationToken);
    Task<MavMessage> ReceiveAsync(TimeSpan timeout, CancellationToken cancellationToken);
}

/// <summary>Local simulator transport only; construction requires a live process owned by this stage.</summary>
public sealed class MavLinkTcpSession : IMavLinkSession
{
    private static readonly object InitializationLock = new();
    private readonly TcpClient _client = new();
    private readonly SemaphoreSlim _sendLock = new(1);
    private byte _sequence;
    private byte[] _pending = [];
    private readonly CancellationTokenSource _stop = new();
    private Task? _heartbeat;
    private MavLinkTcpSession() { lock (InitializationLock) MavLink.Initialize(DialectType.Ardupilotmega); }
    public static async Task<MavLinkTcpSession> ConnectOwnedAsync(ISitlProcess owner, CancellationToken ct)
    {
        if (!owner.IsRunning) throw new InvalidOperationException("PD Quick's simulator process is not running.");
        var session = new MavLinkTcpSession();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            while (true)
            {
                if (!owner.IsRunning) throw new IOException("SITL exited before TCP connection.");
                try { await session._client.ConnectAsync(IPAddress.Loopback, 5760, timeout.Token); break; }
                catch (SocketException) { await Task.Delay(250, timeout.Token); }
            }
            session._heartbeat = session.HeartbeatsAsync(); return session;
        }
        catch { await session.DisposeAsync(); throw; }
    }
    public async Task SendAsync(uint id, IReadOnlyDictionary<string, object> fields, CancellationToken ct)
    {
        await _sendLock.WaitAsync(ct);
        try
        {
            using var frame = new Frame { StartMarker = Protocol.V2.StartMarker, SystemId = 255, ComponentId = 190,
                PacketSequence = _sequence++, MessageId = id, Message = Metadata.Messages[id] };
            frame.SetFields(fields.ToDictionary(x => x.Key, x => x.Value));
            await _client.GetStream().WriteAsync(frame.ToBytes(), ct);
        }
        finally { _sendLock.Release(); }
    }
    private async Task HeartbeatsAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                await SendAsync(0, new Dictionary<string, object> { ["type"] = 6, ["autopilot"] = 8, ["base_mode"] = 0,
                    ["custom_mode"] = 0, ["system_status"] = 4, ["mavlink_version"] = 3 }, _stop.Token);
                await Task.Delay(1000, _stop.Token);
            }
        }
        catch (Exception) when (_stop.IsCancellationRequested) { }
        catch (IOException) { }
        catch (SocketException) { }
    }
    public async Task<MavMessage> ReceiveAsync(TimeSpan timeout, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(timeout);
        try
        {
            while (true)
            {
                if (_pending.Length > 0)
                {
                    var sequence = new ReadOnlySequence<byte>(_pending);
                    using var frame = new Frame();
                    var parsed = frame.TryParse(sequence, out var consumed, out _);
                    _pending = sequence.Slice(consumed).ToArray();
                    if (parsed) return new(frame.MessageId, frame.SystemId, frame.ComponentId,
                        frame.Fields.ToDictionary(x => x.Key, x => x.Value));
                }
                var buffer = new byte[4096];
                var count = await _client.GetStream().ReadAsync(buffer, deadline.Token);
                if (count == 0) throw new IOException("SITL closed the MAVLink connection.");
                _pending = _pending.Concat(buffer.Take(count)).ToArray();
                if (_pending.Length > 65536) throw new InvalidDataException("Invalid MAVLink stream.");
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new TimeoutException("MAVLink message wait timed out."); }
    }
    public async ValueTask DisposeAsync()
    {
        _stop.Cancel(); _client.Dispose();
        if (_heartbeat is not null) { try { await _heartbeat; } catch (ObjectDisposedException) { } }
        _stop.Dispose(); _sendLock.Dispose();
    }
}
