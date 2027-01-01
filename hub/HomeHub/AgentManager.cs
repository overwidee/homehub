using System.Collections.Concurrent;
using System.Text.Json;

namespace HomeHub;

public sealed class AgentManager
{
    private readonly ConcurrentDictionary<string, AgentConnection> _agents = new(StringComparer.OrdinalIgnoreCase);

    public void Register(AgentConnection connection, ILogger logger)
    {
        if (_agents.TryGetValue(connection.PcId, out var old) && !ReferenceEquals(old, connection))
        {
            old.Abort();
        }
        _agents[connection.PcId] = connection;
        logger.LogInformation("Агент {PcId} подключился", connection.PcId);
    }

    public void Unregister(AgentConnection connection)
    {
        // Объект намеренно остаётся в списке: ПК отображается офлайн со своими последними данными.
        // При переподключении Register заменит его новым соединением.
    }

    public IReadOnlyCollection<AgentConnection> All => _agents.Values.ToArray();

    public bool TryGetConnected(string pcId, out AgentConnection connection)
    {
        if (_agents.TryGetValue(pcId, out var found) && found.Connected)
        {
            connection = found;
            return true;
        }
        connection = null!;
        return false;
    }

    public async Task<AgentResult> SendCommandAsync(string pcId, string action, JsonElement payload, TimeSpan timeout, CancellationToken ct)
    {
        if (!TryGetConnected(pcId, out var connection))
        {
            throw new InvalidOperationException("Компьютер не в сети или агент не запущен");
        }
        return await connection.SendCommandAsync(action, payload, timeout, ct);
    }

    public async Task<int> RequestScanAsync(CancellationToken ct)
    {
        var connected = _agents.Values.Where(a => a.Connected).ToArray();
        foreach (var agent in connected)
        {
            try
            {
                await agent.SendAsync(new { type = "command", id = Guid.NewGuid().ToString("N"), action = "scan", payload = new { } }, ct);
            }
            catch
            {
                // Агент мог отключиться между проверкой и отправкой.
            }
        }
        return connected.Length;
    }
}
