using System.Net.WebSockets;
using System.Text.Json;

namespace HomeHub.Agent;

public sealed class HubSocket : IAsyncDisposable
{
    private readonly AgentConfig _config;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private ClientWebSocket? _socket;
    private volatile bool _connected;

    public bool Connected => _connected;

    public HubSocket(AgentConfig config)
    {
        _config = config;
    }

    public Uri BuildUri()
    {
        var baseUri = new Uri(_config.HubUrl.TrimEnd('/'));
        var builder = new UriBuilder(baseUri)
        {
            Scheme = baseUri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ? "wss" : "ws",
            Path = "/ws/agent",
            Query = $"key={Uri.EscapeDataString(_config.AgentKey)}&pcId={Uri.EscapeDataString(_config.PcId)}"
        };
        return builder.Uri;
    }

    public async Task ConnectAsync(CancellationToken ct)
    {
        var socket = new ClientWebSocket();
        socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
        await socket.ConnectAsync(BuildUri(), ct);
        _socket = socket;
        _connected = true;
    }

    public async Task<bool> SendAsync(object message, CancellationToken ct = default)
    {
        if (!_connected || _socket == null) return false;
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message, JsonDefaults.Options);
        await _sendLock.WaitAsync(ct);
        try
        {
            var socket = _socket;
            if (!_connected || socket == null || socket.State != WebSocketState.Open) return false;
            await socket.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
            return true;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            _connected = false;
            return false;
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async Task ReceiveLoopAsync(Func<JsonElement, Task> onCommand, CancellationToken ct)
    {
        var socket = _socket ?? throw new InvalidOperationException("Нет соединения");
        var buffer = new byte[16 * 1024];
        try
        {
            while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                    if (result.MessageType == WebSocketMessageType.Close) return;
                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        ms.Write(buffer, 0, result.Count);
                        if (ms.Length > 2 * 1024 * 1024) throw new InvalidOperationException("Слишком большое сообщение от хаба");
                    }
                } while (!result.EndOfMessage);

                if (ms.Length == 0) continue;

                JsonElement root;
                using (var doc = JsonDocument.Parse(ms.ToArray()))
                {
                    root = doc.RootElement.Clone();
                }

                var type = root.TryGetProperty("type", out var t) ? t.GetString() : null;
                if (type == "command")
                {
                    _ = Task.Run(() => onCommand(root), CancellationToken.None);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (WebSocketException)
        {
        }
        finally
        {
            _connected = false;
        }
    }

    public void Disconnect()
    {
        _connected = false;
        var socket = _socket;
        _socket = null;
        if (socket == null) return;
        try { socket.Abort(); } catch { }
        try { socket.Dispose(); } catch { }
    }

    public ValueTask DisposeAsync()
    {
        Disconnect();
        return ValueTask.CompletedTask;
    }
}
