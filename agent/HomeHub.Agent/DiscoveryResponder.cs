using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace HomeHub.Agent;

public sealed class DiscoveryResponder : IDisposable
{
    private const string RequestText = "HOMEHUB_DISCOVER_V1";
    private readonly AgentConfig _config;
    private readonly CancellationTokenSource _cts = new();
    private UdpClient? _udp;
    private Task? _loop;

    public DiscoveryResponder(AgentConfig config)
    {
        _config = config;
    }

    public void Start()
    {
        try
        {
            _udp = new UdpClient(new IPEndPoint(IPAddress.Any, _config.DiscoveryPort))
            {
                EnableBroadcast = true
            };
            _loop = Task.Run(() => LoopAsync(_cts.Token));
            Log.Info($"Поиск хаба из приложения включён (UDP {_config.DiscoveryPort})");
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось занять UDP {_config.DiscoveryPort} для поиска хаба: {ex.Message}");
            _udp = null;
        }
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        var udp = _udp;
        if (udp == null) return;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var received = await udp.ReceiveAsync(ct);
                var text = Encoding.UTF8.GetString(received.Buffer).Trim();
                if (!string.Equals(text, RequestText, StringComparison.OrdinalIgnoreCase)) continue;

                var url = BuildHubUrl();
                if (string.IsNullOrWhiteSpace(url)) continue;

                var reply = JsonSerializer.SerializeToUtf8Bytes(new
                {
                    type = "homehub",
                    url,
                    name = string.IsNullOrWhiteSpace(_config.PcName) ? Environment.MachineName : _config.PcName,
                    version = 1
                }, JsonDefaults.Options);
                await udp.SendAsync(reply, reply.Length, received.RemoteEndPoint);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception ex)
            {
                Log.Warn($"Ошибка ответчика поиска хаба: {ex.Message}");
                try { await Task.Delay(1000, ct); } catch (OperationCanceledException) { break; }
            }
        }
    }

    private string BuildHubUrl()
    {
        if (!string.IsNullOrWhiteSpace(_config.PublicHubUrl))
        {
            return _config.PublicHubUrl.TrimEnd('/');
        }

        string scheme;
        int port;
        try
        {
            var uri = new Uri(_config.HubUrl);
            scheme = uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ? "https" : "http";
            port = uri.Port;
        }
        catch
        {
            scheme = "http";
            port = 8787;
        }

        var network = NetworkScanner.GetPrimaryNetwork();
        if (network == null) return "";
        return $"{scheme}://{network.Ip}:{port}";
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _udp?.Dispose(); } catch { }
        try { _loop?.Wait(500); } catch { }
        _cts.Dispose();
    }
}
