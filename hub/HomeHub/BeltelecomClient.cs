using System.Text.Json;

namespace HomeHub;

/// <summary>HTTP-клиент внутреннего сервиса beltelecom (опрос TS-4224 Белтелеком через веб-интерфейс).</summary>
public sealed class BeltelecomClient
{
    private readonly HttpClient _http;

    public BeltelecomClient(string baseUrl)
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(8)
        };
    }

    public async Task<BeltelecomState?> GetClientsAsync(CancellationToken ct)
    {
        try
        {
            using var response = await _http.GetAsync("clients", HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode) return null;
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            return await JsonSerializer.DeserializeAsync<BeltelecomState>(stream, Json.Options, ct);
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
/// Держит последний снимок клиентов TS-4224 (Белтелеком) в памяти хаба,
/// чтобы /api/devices не ждал похода в сервис beltelecom.
/// </summary>
public sealed class BeltelecomStateCache : BackgroundService
{
    private readonly BeltelecomClient _client;
    private readonly ILogger<BeltelecomStateCache> _logger;
    private BeltelecomState _snapshot = new()
    {
        Ok = false,
        Configured = false,
        Name = "Beltelecom TS-4224",
        Error = "Список клиентов TS-4224 ещё не получен"
    };

    public BeltelecomState Snapshot => Volatile.Read(ref _snapshot);

    public BeltelecomStateCache(BeltelecomClient client, ILogger<BeltelecomStateCache> logger)
    {
        _client = client;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var lastOk = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            var state = await _client.GetClientsAsync(stoppingToken);
            if (state != null)
            {
                Volatile.Write(ref _snapshot, state);
                if (state.Ok && !lastOk)
                {
                    _logger.LogInformation("Beltelecom {Name}: получено клиентов {Count} (Wi-Fi {Wifi}, проводных {Wired})",
                        state.Name, state.Clients.Count,
                        state.Clients.Count(c => c.Connection is "wifi_2g" or "wifi_5g"),
                        state.Clients.Count(c => c.Connection == "wired"));
                }
                else if (!state.Ok && state.Busy && lastOk)
                {
                    _logger.LogInformation("Beltelecom {Name}: веб-интерфейс занят администратором, данные временно не обновляются", state.Name);
                }
                lastOk = state.Ok;
            }
            else
            {
                _logger.LogDebug("Сервис beltelecom недоступен");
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
