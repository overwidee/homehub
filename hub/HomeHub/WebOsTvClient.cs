using System.Text;
using System.Text.Json;

namespace HomeHub;

/// <summary>
/// HTTP-клиент внутреннего сервиса webostv (Python + aiowebostv) для LG Smart TV.
/// Сервис живёт в отдельном контейнере и не публикуется наружу.
/// </summary>
public sealed class WebOsTvClient
{
    private readonly HttpClient _http;

    public WebOsTvClient(string baseUrl)
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(30)
        };
    }

    public async Task<(int Status, string Body)> SendAsync(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, path.TrimStart('/'));
            if (body != null)
            {
                var json = JsonSerializer.Serialize(body, Json.Options);
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            }

            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            var text = await response.Content.ReadAsStringAsync(ct);
            return ((int)response.StatusCode, string.IsNullOrWhiteSpace(text) ? "{}" : text);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return (504, "{\"error\":\"Сервис LG-пульта не ответил вовремя\"}");
        }
        catch (HttpRequestException)
        {
            return (502, "{\"error\":\"Сервис LG-пульта недоступен\"}");
        }
    }
}
