using System.Runtime.InteropServices;
using System.Text.Json;

namespace HomeHub.Agent;

public sealed class AgentRuntime
{
    private sealed record ScanResult(DateTime ScannedAtUtc, List<AgentScanDevice> Devices);

    private readonly AgentConfig _config;
    private readonly AppCatalog _catalog;
    private readonly HubSocket _socket;
    private readonly CommandExecutor _executor;
    private readonly SemaphoreSlim _scanLock = new(1, 1);
    private readonly object _latestLock = new();
    private ScanResult? _latestScan;
    private DiscoveryResponder? _discovery;

    public bool IsHubConnected => _socket.Connected;

    public AgentRuntime(AgentConfig config, AppCatalog catalog)
    {
        _config = config;
        _catalog = catalog;
        _socket = new HubSocket(config);
        _executor = new CommandExecutor(config, catalog, ScanAndSendAsync);
    }

    public async Task RunAsync(CancellationToken ct)
    {
        if (_config.EnableDiscovery)
        {
            if (IsHubOnLocalMachine(_config.HubUrl))
            {
                _discovery = new DiscoveryResponder(_config);
                _discovery.Start();
            }
            else
            {
                Log.Info("Поиск хаба из приложения отключён: хаб расположен на другом компьютере");
            }
        }

        var tasks = new[]
        {
            HubLoopAsync(ct),
            StateLoopAsync(ct),
            ScanLoopAsync(ct)
        };

        try
        {
            await Task.WhenAll(tasks);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _discovery?.Dispose();
            await _socket.DisposeAsync();
        }
    }

    private async Task HubLoopAsync(CancellationToken ct)
    {
        var failures = 0;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await _socket.ConnectAsync(ct);
                failures = 0;
                Log.Ok($"Подключено к хабу {_config.HubUrl}");
                await SendStateAsync(ct);
                ScanResult? latest;
                lock (_latestLock) latest = _latestScan;
                if (latest != null) await SendScanAsync(latest, ct);
                await _socket.ReceiveLoopAsync(HandleCommandAsync, ct);
                Log.Warn("Соединение с хабом закрыто");
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                if (failures % 10 == 0)
                {
                    Log.Warn($"Хаб {_config.HubUrl} недоступен: {ex.Message}");
                }
                failures++;
            }
            finally
            {
                _socket.Disconnect();
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task StateLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (_socket.Connected)
                {
                    await SendStateAsync(ct);
                }
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Log.Warn($"Не удалось отправить состояние: {ex.Message}");
                try { await Task.Delay(TimeSpan.FromSeconds(3), ct); } catch (OperationCanceledException) { break; }
            }
        }
    }

    private async Task ScanLoopAsync(CancellationToken ct)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(1), ct); } catch (OperationCanceledException) { return; }

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await ScanAndSendAsync();
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Log.Error($"Ошибка сканирования сети: {ex.Message}");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(10, _config.ScanIntervalSeconds)), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task ScanAndSendAsync()
    {
        await _scanLock.WaitAsync();
        try
        {
            var devices = await NetworkScanner.ScanAsync(CancellationToken.None);
            var scan = new ScanResult(DateTime.UtcNow, devices);
            lock (_latestLock) _latestScan = scan;
            if (_socket.Connected)
            {
                await SendScanAsync(scan, CancellationToken.None);
            }
        }
        finally
        {
            _scanLock.Release();
        }
    }

    private async Task SendStateAsync(CancellationToken ct)
    {
        if (!_socket.Connected) return;
        await _socket.SendAsync(new { type = "state", pc = BuildState() }, ct);
    }

    private async Task SendScanAsync(ScanResult scan, CancellationToken ct)
    {
        if (!_socket.Connected) return;
        await _socket.SendAsync(new
        {
            type = "scan",
            scannedAt = scan.ScannedAtUtc,
            devices = scan.Devices
        }, ct);
    }

    private AgentPcState BuildState()
    {
        var network = NetworkScanner.GetPrimaryNetwork();
        var (ssid, bssid) = WifiInfo.TryGetCurrent();
        var (volume, muted) = AudioControl.TryGetVolume();

        return new AgentPcState
        {
            Id = _config.PcId,
            Name = string.IsNullOrWhiteSpace(_config.PcName) ? Environment.MachineName : _config.PcName,
            Ip = network?.Ip.ToString(),
            Mac = network?.Mac,
            Ssid = ssid,
            Bssid = bssid,
            Os = RuntimeInformation.OSDescription,
            Volume = volume,
            Muted = muted,
            Apps = _catalog.GetStates(),
            Capabilities = CommandExecutor.Capabilities.ToList(),
            Monitors = ScreenCapture.GetMonitors()
        };
    }

    /// <summary>
    /// Отвечать на UDP-поиск хаба должен только агент, запущенный на том же ПК, что и хаб.
    /// Иначе при нескольких агентах телефон получит адрес ПК без хаба.
    /// </summary>
    private static bool IsHubOnLocalMachine(string hubUrl)
    {
        if (!Uri.TryCreate(hubUrl, UriKind.Absolute, out var uri)) return false;
        if (uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return true;
        if (!System.Net.IPAddress.TryParse(uri.Host, out var hubIp)) return false;

        try
        {
            foreach (var nic in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                        unicast.Address.Equals(hubIp))
                    {
                        return true;
                    }
                }
            }
        }
        catch
        {
            // Не удалось определить локальные адреса — считаем, что хаб не локальный.
        }
        return false;
    }

    private async Task HandleCommandAsync(JsonElement root)
    {
        var id = root.TryGetProperty("id", out var idElement) ? idElement.GetString() ?? "" : "";
        var action = root.TryGetProperty("action", out var actionElement) ? actionElement.GetString() ?? "" : "";
        var payload = root.TryGetProperty("payload", out var p) && p.ValueKind == JsonValueKind.Object
            ? p.Clone()
            : default;

        try
        {
            var data = await _executor.ExecuteAsync(action, payload, CancellationToken.None);
            await _socket.SendAsync(new { type = "result", id, ok = true, data });
        }
        catch (Exception ex)
        {
            Log.Warn($"Команда «{action}» не выполнена: {ex.Message}");
            await _socket.SendAsync(new { type = "result", id, ok = false, error = ex.Message });
        }
    }
}
