using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace HomeHub;

public sealed class AgentConnection
{
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<AgentResult>> _pending = new();
    private readonly WebSocket _socket;

    public string PcId { get; }
    public PcState? Pc { get; private set; }
    public List<ScanDevice>? ScanDevices { get; private set; }
    public DateTime ScanAtUtc { get; private set; }
    public bool Connected { get; private set; } = true;
    public DateTime LastSeenUtc { get; private set; } = DateTime.UtcNow;

    public AgentConnection(string pcId, WebSocket socket)
    {
        PcId = pcId;
        _socket = socket;
    }

    public async Task RunAsync(HubStore store, AgentManager manager, ILogger logger)
    {
        var buffer = new byte[16 * 1024];
        try
        {
            while (_socket.State == WebSocketState.Open)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return;
                    }
                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        ms.Write(buffer, 0, result.Count);
                        if (ms.Length > 4 * 1024 * 1024)
                        {
                            throw new InvalidOperationException("Слишком большое сообщение от агента");
                        }
                    }
                } while (!result.EndOfMessage);

                if (ms.Length == 0) continue;

                try
                {
                    using var doc = JsonDocument.Parse(ms.ToArray());
                    var root = doc.RootElement;
                    var type = root.TryGetProperty("type", out var t) ? t.GetString() : null;
                    switch (type)
                    {
                        case "state":
                            HandleState(root, store);
                            break;
                        case "scan":
                            HandleScan(root, store);
                            break;
                        case "result":
                            HandleResult(root);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning("Некорректное сообщение от агента {PcId}: {Error}", PcId, ex.Message);
                }
            }
        }
        catch (WebSocketException)
        {
            // Штатное завершение при обрыве связи или переподключении.
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            Connected = false;
            FailPending("Агент отключился");
            logger.LogInformation("Агент {PcId} отключился", PcId);
        }
    }

    private void HandleState(JsonElement root, HubStore store)
    {
        if (!root.TryGetProperty("pc", out var pcElement)) return;
        var pc = pcElement.Deserialize<PcState>(Json.Options);
        if (pc == null) return;
        pc.Id = PcId;
        if (string.IsNullOrWhiteSpace(pc.Name)) pc.Name = "Компьютер";
        pc.Apps ??= new();
        pc.Capabilities ??= new();
        Pc = pc;
        LastSeenUtc = DateTime.UtcNow;
    }

    private void HandleScan(JsonElement root, HubStore store)
    {
        if (!root.TryGetProperty("devices", out var devicesElement)) return;
        var devices = devicesElement.Deserialize<List<ScanDevice>>(Json.Options) ?? new();
        var scannedAt = DateTime.UtcNow;
        if (root.TryGetProperty("scannedAt", out var at) && at.ValueKind == JsonValueKind.String &&
            DateTime.TryParse(at.GetString(), null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var parsed))
        {
            scannedAt = parsed.ToUniversalTime();
        }
        ScanDevices = devices;
        ScanAtUtc = scannedAt;
        LastSeenUtc = DateTime.UtcNow;
        store.UpdateScan(PcId, devices, scannedAt);
    }

    private void HandleResult(JsonElement root)
    {
        var id = root.TryGetProperty("id", out var idElement) ? idElement.GetString() : null;
        if (string.IsNullOrEmpty(id) || !_pending.TryRemove(id, out var tcs)) return;

        var result = new AgentResult
        {
            Ok = root.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True,
            Error = root.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.String ? err.GetString() : null,
            Data = root.TryGetProperty("data", out var data) ? data.Clone() : null
        };
        tcs.TrySetResult(result);
    }

    public async Task SendAsync(object message, CancellationToken ct = default)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message, Json.Options);
        await _sendLock.WaitAsync(ct);
        try
        {
            if (_socket.State != WebSocketState.Open)
            {
                throw new InvalidOperationException("Соединение с агентом закрыто");
            }
            await _socket.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async Task<AgentResult> SendCommandAsync(string action, JsonElement payload, TimeSpan timeout, CancellationToken ct)
    {
        if (!Connected)
        {
            throw new InvalidOperationException("Агент не подключён");
        }

        var id = Guid.NewGuid().ToString("N");
        var tcs = new TaskCompletionSource<AgentResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;
        try
        {
            await SendAsync(new { type = "command", id, action, payload }, ct);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(timeout);
            using var reg = timeoutCts.Token.Register(() => tcs.TrySetCanceled(timeoutCts.Token));
            return await tcs.Task;
        }
        finally
        {
            _pending.TryRemove(id, out _);
        }
    }

    public void Abort()
    {
        Connected = false;
        FailPending("Агент переподключился");
        try
        {
            _socket.Abort();
        }
        catch
        {
            // ignore
        }
    }

    private void FailPending(string error)
    {
        foreach (var key in _pending.Keys.ToArray())
        {
            if (_pending.TryRemove(key, out var tcs))
            {
                tcs.TrySetException(new InvalidOperationException(error));
            }
        }
    }
}
