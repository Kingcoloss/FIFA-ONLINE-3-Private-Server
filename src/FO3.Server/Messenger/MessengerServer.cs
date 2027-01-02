using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace FO3.Server.Messenger;

/// <summary>
/// The TCP server fifazf.exe's MessengerConnection talks to (auth, ping, signon). The game server
/// sends its {"cmd": "push", ...} messages to every connected client through <see cref="PushAsync"/>.
/// </summary>
public sealed class MessengerServer(IOptions<Fo3Options> options, ILogger<MessengerServer> log) : BackgroundService
{
    private readonly ConcurrentDictionary<Socket, byte> _clients = new();
    private readonly SemaphoreSlim _send = new(1, 1);
    private TcpListener? _tcp;

    public int Port => ((IPEndPoint?)_tcp?.LocalEndpoint)?.Port ?? 0;
    public int ClientCount => _clients.Count;
    private readonly TaskCompletionSource _listening = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes once the socket is bound (tests read the port then).</summary>
    public Task Listening => _listening.Task;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var o = options.Value.Messenger;
        _tcp = new TcpListener(IPAddress.Parse(o.Bind), o.Port);
        _tcp.Server.ExclusiveAddressUse = OperatingSystem.IsWindows(); // no second server on the same port
        _tcp.Start();
        log.LogInformation("messenger on {Bind}:{Port}", o.Bind, Port);
        _listening.TrySetResult();
        try
        {
            while (!stop.IsCancellationRequested)
            {
                var s = await _tcp.AcceptSocketAsync(stop);
                _ = Serve(s, stop);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            _tcp.Stop();
            foreach (var c in _clients.Keys) c.Dispose();
        }
    }

    private async Task Send(Socket s, byte[] frame, CancellationToken ct)
    {
        await _send.WaitAsync(ct);
        try { await s.SendAsync(frame, SocketFlags.None, ct); }
        finally { _send.Release(); }
    }

    private async Task Serve(Socket s, CancellationToken stop)
    {
        var who = s.RemoteEndPoint;
        log.LogInformation("connect {Client}", who);
        _clients[s] = 0;
        var buf = new MemoryStream();
        var chunk = new byte[65536];
        try
        {
            while (true)
            {
                var n = await s.ReceiveAsync(chunk, SocketFlags.None, stop);
                if (n == 0) break;
                buf.Write(chunk, 0, n);
                while (true)
                {
                    var data = buf.GetBuffer().AsSpan(0, (int)buf.Length);
                    if (data.Length < 4) break;
                    var len = BinaryPrimitives.ReadUInt16LittleEndian(data);
                    var type = BinaryPrimitives.ReadUInt16LittleEndian(data[2..]);
                    if (data.Length < 4 + len) break;
                    var body = data.Slice(4, len).ToArray();
                    var rest = data[(4 + len)..].ToArray();
                    buf.SetLength(0);
                    buf.Write(rest);

                    JsonNode? msg = null;
                    try
                    {
                        if (type == MessengerCodec.JsonType)
                            msg = MessengerCodec.Decode(body);
                    }
                    catch (Exception e)
                    {
                        log.LogWarning("a frame of type {Type} with {Length} bytes that cannot be read: {Error}", type, len, e.Message);
                    }
                    // the command only: auth and signon carry the session, which is as good as a password
                    if ((msg as JsonObject)?["cmd"]?.ToString() is { } cmd and not "ping")
                        log.LogInformation("<- {Command}", cmd);
                    foreach (var reply in MessengerCodec.Replies(msg))
                    {
                        await Send(s, MessengerCodec.Encode(reply), stop);
                        if ((string?)reply["cmd"] != "ping")
                            log.LogInformation("-> {Reply}", reply.ToJsonString());
                    }
                }
            }
        }
        catch (Exception e) when (e is OperationCanceledException or SocketException or ObjectDisposedException) { }
        finally
        {
            _clients.TryRemove(s, out _);
            s.Dispose();
            log.LogInformation("closed {Client}", who);
        }
    }

    /// <summary>Sends one message to every connected client.</summary>
    public async Task PushAsync(JsonNode message, CancellationToken ct = default)
    {
        var frame = MessengerCodec.Encode(message);
        foreach (var c in _clients.Keys)
        {
            try { await Send(c, frame, ct); }
            catch (Exception e) when (e is SocketException or ObjectDisposedException) { _clients.TryRemove(c, out _); }
        }
        log.LogInformation("push -> {Count} client(s): {Uri}", _clients.Count, (string?)message["uri"]);
    }
}
