using System.Text.Json;

namespace HomeHub;

/// <summary>HTTP-клиент внутреннего сервиса router (опрос TP-Link Archer C80).</summary>
public sealed class RouterClient
{
    private readonly HttpClient _http;

    public RouterClient(string baseUrl)
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(8)
        };
    }

    public async Task<RouterState?> GetClientsAsync(CancellationToken ct)
    {
        try
        {
            using var response = await _http.GetAsync("clients", HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode) return null;
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            return await JsonSerializer.DeserializeAsync<RouterState>(stream, Json.Options, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>
/// Держит последний снимок списка клиентов C80 в памяти хаба, чтобы /api/devices
/// не ждал похода в сервис router и работал синхронно.
/// </summary>
public sealed class RouterStateCache : BackgroundService
{
    private readonly RouterClient _client;
    private readonly ILogger<RouterStateCache> _logger;
    private RouterState _snapshot = new()
    {
        Ok = false,
        Configured = false,
        Name = "TP-Link Archer C80",
        Error = "Список клиентов роутера ещё не получен"
    };

    public RouterState Snapshot => Volatile.Read(ref _snapshot);

    public RouterStateCache(RouterClient client, ILogger<RouterStateCache> logger)
    {
        _client = client;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var hadClients = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            var state = await _client.GetClientsAsync(stoppingToken);
            if (state != null)
            {
                Volatile.Write(ref _snapshot, state);
                if (state.Ok && !hadClients)
                {
                    _logger.LogInformation("Роутер {Name}: получено клиентов {Count} (онлайн {Online})",
                        state.Name, state.Clients.Count, state.Clients.Count(c => c.Online));
                }
                hadClients = state.Ok;
            }
            else
            {
                _logger.LogDebug("Сервис router недоступен");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
