using System.Net;
using System.Text.Json;

namespace HomeHub.Agent;

/// <summary>
/// Опрос Chromecast/Android TV по HTTP 8008 (eureka_info). Даёт стабильный UDN,
/// по которому ТВ можно узнавать даже после смены IP или MAC (Wi-Fi/Ethernet).
/// </summary>
public static class CastProbe
{
    private static readonly HttpClient Http = new()
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    public static async Task<(string Name, string Udn)?> TryGetAsync(IPAddress ip, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(700);
            var url = $"http://{ip}:8008/setup/eureka_info";
            using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            if (!response.IsSuccessStatusCode) return null;

            await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cts.Token);
            var root = doc.RootElement;
            var name = root.TryGetProperty("name", out var nameElement) && nameElement.ValueKind == JsonValueKind.String
                ? nameElement.GetString()
                : null;
            var udn = root.TryGetProperty("ssdp_udn", out var udnElement) && udnElement.ValueKind == JsonValueKind.String
                ? udnElement.GetString()
                : null;

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(udn)) return null;
            return (name.Trim(), udn.Trim());
        }
        catch
        {
            return null;
        }
    }
}
