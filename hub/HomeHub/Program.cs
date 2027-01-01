using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using HomeHub;

var config = HubConfig.FromEnv();
var builder = WebApplication.CreateBuilder(args);
var urls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS");
if (string.IsNullOrWhiteSpace(urls))
{
    builder.WebHost.UseUrls("http://0.0.0.0:8080");
}
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.SerializerOptions.PropertyNameCaseInsensitive = true;
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});
builder.Services.AddSingleton(config);
builder.Services.AddSingleton<HubStore>();
builder.Services.AddSingleton<AgentManager>();
builder.Services.AddSingleton(new TvRemoteClient(
    Environment.GetEnvironmentVariable("TVREMOTE_URL") ?? "http://tvremote:8000"));
builder.Services.AddSingleton(new RouterClient(
    Environment.GetEnvironmentVariable("ROUTER_URL") ?? "http://router:8000"));
builder.Services.AddSingleton(new BeltelecomClient(
    Environment.GetEnvironmentVariable("BELTELECOM_URL") ?? "http://beltelecom:8000"));
builder.Services.AddSingleton(new WebOsTvClient(
    Environment.GetEnvironmentVariable("WEBOSTV_URL") ?? "http://webostv:8000"));
builder.Services.AddSingleton<RouterStateCache>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<RouterStateCache>());
builder.Services.AddSingleton<BeltelecomStateCache>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<BeltelecomStateCache>());
// Частые опросы телефона и кадры превью не должны засорять лог стандартными строками ASP.NET.
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);

var app = builder.Build();
var store = app.Services.GetRequiredService<HubStore>();
var agents = app.Services.GetRequiredService<AgentManager>();
app.UseWebSockets();

app.Logger.LogInformation("HomeHub запущен. Хаб: {Name}, данные: {DataDir}, код сопряжения задан: {HasCode}",
    config.HubName, config.DataDir, !string.IsNullOrWhiteSpace(config.PairingCode));

// Простая проверка токена для всех /api, кроме health и pair.
app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path;
    var isProtectedApi = path.StartsWithSegments("/api") &&
                         !path.Equals("/api/health") &&
                         !path.Equals("/api/pair");
    if (!isProtectedApi)
    {
        await next();
        return;
    }

    var auth = ctx.Request.Headers.Authorization.ToString();
    string? token = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? auth[7..].Trim() : null;
    if (string.IsNullOrEmpty(token) && ctx.Request.Headers.TryGetValue("X-Api-Token", out var headerToken))
    {
        token = headerToken.ToString().Trim();
    }

    var client = string.IsNullOrEmpty(token) ? null : store.FindClientByToken(token);
    if (client == null)
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await ctx.Response.WriteAsJsonAsync(new { error = "Неверный или отсутствующий токен сопряжения" });
        return;
    }

    store.TouchClient(client.Id);
    ctx.Items["client"] = client;
    await next();
});

app.MapGet("/", () => Results.Text("HomeHub работает. Проверка: /api/health", "text/plain; charset=utf-8"));

app.MapGet("/api/health", (HubConfig cfg) => Results.Json(new
{
    status = "ok",
    service = "homehub",
    name = cfg.HubName,
    version = "0.7.0",
    timeUtc = DateTime.UtcNow
}));

app.MapPost("/api/pair", async (HttpContext ctx, HubStore hubStore, HubConfig cfg) =>
{
    PairRequest? request;
    try
    {
        request = await JsonSerializer.DeserializeAsync<PairRequest>(ctx.Request.Body, Json.Options);
    }
    catch
    {
        return Results.Json(new { error = "Некорректный запрос" }, statusCode: StatusCodes.Status400BadRequest);
    }

    if (request == null || !FixedEquals(request.Code?.Trim() ?? "", cfg.PairingCode))
    {
        await Task.Delay(350);
        return Results.Json(new { error = "Неверный код сопряжения" }, statusCode: StatusCodes.Status401Unauthorized);
    }

    var (client, token) = hubStore.AddClient(request.PhoneName ?? "Телефон");
    ctx.RequestServices.GetRequiredService<ILoggerFactory>()
        .CreateLogger("Pairing")
        .LogInformation("Сопряжён телефон {ClientId} ({Name})", client.Id, client.Name);

    return Results.Json(new PairResponse
    {
        Token = token,
        ClientId = client.Id,
        HubName = cfg.HubName,
        HubId = hubStore.State.HubId
    });
});

app.MapGet("/api/me", (HttpContext ctx) =>
{
    var client = (PairedClient)ctx.Items["client"]!;
    return Results.Json(new { client.Id, client.Name, client.LastSeenUtc });
});

app.MapPost("/api/client/presence", async (HttpContext ctx, HubStore hubStore) =>
{
    var client = (PairedClient)ctx.Items["client"]!;
    PresenceRequest? request;
    try
    {
        request = await JsonSerializer.DeserializeAsync<PresenceRequest>(ctx.Request.Body, Json.Options);
    }
    catch
    {
        request = null;
    }
    hubStore.UpdatePresence(client.Id, request ?? new PresenceRequest());
    return Results.Json(new { ok = true });
});

app.MapGet("/api/devices", (HubStore hubStore, AgentManager agentManager, HubConfig cfg, RouterStateCache routerCache, BeltelecomStateCache beltelecomCache) =>
    Results.Json(DeviceAggregator.Build(hubStore, agentManager, cfg, routerCache.Snapshot, beltelecomCache.Snapshot)));

// Связка «телевизор + приставка = один ТВ»: одна приставка привязывается к одному телевизору.
app.MapPost("/api/devices/link", async (HttpContext ctx, HubStore hubStore, AgentManager agentManager, HubConfig cfg, RouterStateCache routerCache, BeltelecomStateCache beltelecomCache) =>
{
    DeviceLinkRequest? request;
    try
    {
        request = await JsonSerializer.DeserializeAsync<DeviceLinkRequest>(ctx.Request.Body, Json.Options);
    }
    catch
    {
        return Results.Json(new { error = "Некорректный запрос" }, statusCode: StatusCodes.Status400BadRequest);
    }

    var parentKey = request?.ParentKey?.Trim() ?? "";
    var childKey = request?.ChildKey?.Trim() ?? "";
    if (parentKey.Length == 0 || childKey.Length == 0)
    {
        return Results.Json(new { error = "Не указаны ключи телевизора и приставки" }, statusCode: StatusCodes.Status400BadRequest);
    }
    if (parentKey.Length > 200 || childKey.Length > 200)
    {
        return Results.Json(new { error = "Слишком длинный ключ устройства" }, statusCode: StatusCodes.Status400BadRequest);
    }
    if (string.Equals(parentKey, childKey, StringComparison.OrdinalIgnoreCase))
    {
        return Results.Json(new { error = "Нельзя привязать устройство к самому себе" }, statusCode: StatusCodes.Status400BadRequest);
    }

    var devices = DeviceAggregator.Build(hubStore, agentManager, cfg, routerCache.Snapshot, beltelecomCache.Snapshot);
    DeviceDto? Find(string key) => devices.FirstOrDefault(d =>
        string.Equals(d.MetaKey, key, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(d.Id, key, StringComparison.OrdinalIgnoreCase));

    var parent = Find(parentKey);
    var child = Find(childKey);
    if (parent == null || child == null)
    {
        return Results.Json(new { error = "Устройство не найдено" }, statusCode: StatusCodes.Status404NotFound);
    }
    if (parent.PcId != null || parent.Pc != null || parent.Type.Equals("computer", StringComparison.OrdinalIgnoreCase))
    {
        return Results.Json(new { error = "Телевизором должно быть ТВ, а не компьютер" }, statusCode: StatusCodes.Status400BadRequest);
    }
    if (child.PcId != null || child.Pc != null || child.Type.Equals("computer", StringComparison.OrdinalIgnoreCase))
    {
        return Results.Json(new { error = "Приставкой не может быть компьютер" }, statusCode: StatusCodes.Status400BadRequest);
    }
    var parentIsTv = parent.TvProtocol == "webos" ||
                     parent.Type.Equals("tv", StringComparison.OrdinalIgnoreCase) ||
                     parent.Type.Equals("console", StringComparison.OrdinalIgnoreCase);
    var childIsTv = child.TvProtocol is "androidtv" or "webos" ||
                    child.Type.Equals("tv", StringComparison.OrdinalIgnoreCase) ||
                    child.Type.Equals("console", StringComparison.OrdinalIgnoreCase);
    if (!parentIsTv || !childIsTv)
    {
        return Results.Json(new { error = "Связать можно только телевизор и приставку/ТВ" }, statusCode: StatusCodes.Status400BadRequest);
    }

    var parentMetaKey = parent.MetaKey ?? parent.Id;
    var childMetaKey = child.MetaKey ?? child.Id;
    hubStore.SetTvLink(parentMetaKey, childMetaKey);
    ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("TvLinks")
        .LogInformation("ТВ {Parent} объединён с приставкой {Child}", parentMetaKey, childMetaKey);
    return Results.Json(new { ok = true, parentKey = parentMetaKey, childKey = childMetaKey });
});

app.MapPost("/api/devices/unlink", async (HttpContext ctx, HubStore hubStore) =>
{
    DeviceLinkRequest? request;
    try
    {
        request = await JsonSerializer.DeserializeAsync<DeviceLinkRequest>(ctx.Request.Body, Json.Options);
    }
    catch
    {
        return Results.Json(new { error = "Некорректный запрос" }, statusCode: StatusCodes.Status400BadRequest);
    }

    var childKey = request?.ChildKey?.Trim() ?? "";
    if (childKey.Length == 0 || childKey.Length > 200)
    {
        return Results.Json(new { error = "Не указан ключ приставки" }, statusCode: StatusCodes.Status400BadRequest);
    }

    var removed = hubStore.RemoveTvLink(childKey);
    return Results.Json(new { ok = true, removed });
});

// Состояние интеграции с роутером TP-Link C80 (для диагностики).
app.MapGet("/api/router/status", (RouterStateCache routerCache) => Results.Json(routerCache.Snapshot));

// Состояние интеграции с роутером Белтелеком TS-4224 (для диагностики).
app.MapGet("/api/beltelecom/status", (BeltelecomStateCache beltelecomCache) => Results.Json(beltelecomCache.Snapshot));

// Пользовательские метаданные устройства: известное/неизвестное, имя, категория.
app.MapPut("/api/devices/metadata", async (HttpContext ctx, HubStore hubStore, AgentManager agentManager, HubConfig cfg, RouterStateCache routerCache, BeltelecomStateCache beltelecomCache) =>
{
    MetadataRequest? request;
    try
    {
        request = await JsonSerializer.DeserializeAsync<MetadataRequest>(ctx.Request.Body, Json.Options);
    }
    catch
    {
        return Results.Json(new { error = "Некорректный запрос" }, statusCode: StatusCodes.Status400BadRequest);
    }

    if (request == null || string.IsNullOrWhiteSpace(request.Key))
    {
        return Results.Json(new { error = "Не указан ключ устройства" }, statusCode: StatusCodes.Status400BadRequest);
    }

    var key = request.Key.Trim();
    if (key.Length > 200)
    {
        return Results.Json(new { error = "Слишком длинный ключ устройства" }, statusCode: StatusCodes.Status400BadRequest);
    }

    var current = DeviceAggregator.Build(hubStore, agentManager, cfg, routerCache.Snapshot, beltelecomCache.Snapshot);
    var device = current.FirstOrDefault(d => string.Equals(d.MetaKey, key, StringComparison.OrdinalIgnoreCase));
    var lookupKeys = new List<string> { key };
    if (device != null) lookupKeys.AddRange(DeviceAggregator.CandidateKeys(device));

    if (!request.Known)
    {
        var removed = hubStore.RemoveMetadata(lookupKeys);
        ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Metadata")
            .LogInformation("Устройство {Key} помечено как неизвестное (removed={Removed})", key, removed);
        return Results.Json(new { ok = true, known = false, removed });
    }

    var category = (request.Category ?? "").Trim().ToLowerInvariant();
    if (!DeviceAggregator.Categories.Contains(category, StringComparer.OrdinalIgnoreCase))
    {
        return Results.Json(new { error = "Некорректная категория устройства" }, statusCode: StatusCodes.Status400BadRequest);
    }

    string? name = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name.Trim();
    if (name != null && name.Length > 64) name = name[..64];

    var record = hubStore.UpsertMetadata(key, name, category, lookupKeys, device);
    ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Metadata")
        .LogInformation("Устройство {Key} сохранено как известное: «{Name}», категория {Category}",
            record.Key, record.CustomName ?? "", record.Category);
    return Results.Json(new
    {
        ok = true,
        known = true,
        metaKey = record.Key,
        name = record.CustomName,
        category = record.Category
    });
});

app.MapPost("/api/scan", async (AgentManager agentManager, CancellationToken ct) =>
{
    var requested = await agentManager.RequestScanAsync(ct);
    if (requested == 0)
    {
        return Results.Json(new { error = "Агент не подключён — сканирование недоступно" }, statusCode: StatusCodes.Status409Conflict);
    }
    return Results.Json(new { ok = true, requested });
});

var allowedActions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "shutdown", "restart", "sleep", "lock", "displayOff", "displayOn",
    "volume", "mute", "toggleMute", "launch", "close", "wake", "scan", "screenshot"
};

app.MapPost("/api/pcs/{pcId}/command", async (string pcId, HttpContext ctx, AgentManager agentManager) =>
{
    JsonElement body;
    try
    {
        using var doc = await JsonDocument.ParseAsync(ctx.Request.Body, cancellationToken: ctx.RequestAborted);
        body = doc.RootElement.Clone();
    }
    catch
    {
        return Results.Json(new { error = "Некорректный JSON команды" }, statusCode: StatusCodes.Status400BadRequest);
    }

    if (body.ValueKind != JsonValueKind.Object ||
        !body.TryGetProperty("action", out var actionElement) ||
        actionElement.ValueKind != JsonValueKind.String)
    {
        return Results.Json(new { error = "Не указано действие" }, statusCode: StatusCodes.Status400BadRequest);
    }

    var action = actionElement.GetString()!.Trim();
    if (!allowedActions.Contains(action))
    {
        return Results.Json(new { error = $"Неизвестное действие: {action}" }, statusCode: StatusCodes.Status400BadRequest);
    }

    try
    {
        var result = await agentManager.SendCommandAsync(pcId, action, body, TimeSpan.FromSeconds(15), ctx.RequestAborted);
        if (!result.Ok)
        {
            return Results.Json(new { error = result.Error ?? "Команда не выполнена" }, statusCode: StatusCodes.Status502BadGateway);
        }
        return Results.Json(new { ok = true, data = result.Data });
    }
    catch (InvalidOperationException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status409Conflict);
    }
    catch (OperationCanceledException) when (!ctx.RequestAborted.IsCancellationRequested)
    {
        return Results.Json(new { error = "Компьютер не ответил вовремя" }, statusCode: StatusCodes.Status504GatewayTimeout);
    }
});

// Превью экрана ПК: по запросу телефона агент делает снимок выбранного монитора (-1 = все экраны).
app.MapGet("/api/pcs/{pcId}/screen", async (string pcId, HttpContext ctx, AgentManager agentManager) =>
{
    var monitor = ParseInt(ctx.Request.Query["monitor"], -1, -1, 32);
    var width = ParseInt(ctx.Request.Query["width"], 1280, 320, 1600);
    var quality = ParseInt(ctx.Request.Query["quality"], 65, 30, 80);

    try
    {
        var payload = JsonSerializer.SerializeToElement(new
        {
            action = "screenshot",
            monitor,
            width,
            quality
        }, Json.Options);
        var result = await agentManager.SendCommandAsync(pcId, "screenshot", payload, TimeSpan.FromSeconds(15), ctx.RequestAborted);
        if (!result.Ok)
        {
            return Results.Json(new { error = result.Error ?? "Не удалось получить изображение экрана" }, statusCode: StatusCodes.Status502BadGateway);
        }
        if (result.Data is not { } data)
        {
            return Results.Json(new { error = "Агент не вернул изображение" }, statusCode: StatusCodes.Status502BadGateway);
        }
        return Results.Json(data);
    }
    catch (InvalidOperationException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status409Conflict);
    }
    catch (OperationCanceledException) when (!ctx.RequestAborted.IsCancellationRequested)
    {
        return Results.Json(new { error = "Компьютер не ответил вовремя" }, statusCode: StatusCodes.Status504GatewayTimeout);
    }
});

// --- Android TV Remote v2: проксирование к внутреннему сервису tvremote ---

app.MapGet("/api/tvs/{key}/status", async (string key, HttpContext ctx, HubStore hubStore, AgentManager agentManager, HubConfig cfg, RouterStateCache routerCache, BeltelecomStateCache beltelecomCache, TvRemoteClient tv) =>
{
    var device = FindTvDevice(key, hubStore, agentManager, cfg, routerCache, beltelecomCache);
    if (device == null) return Results.Json(new { error = "ТВ не найден" }, statusCode: StatusCodes.Status404NotFound);
    if (string.IsNullOrWhiteSpace(device.Ip)) return Results.Json(new { error = "У ТВ сейчас нет IP-адреса" }, statusCode: StatusCodes.Status409Conflict);

    var tvKey = device.MetaKey ?? device.Id;
    var path = $"/status?tvId={Uri.EscapeDataString(tvKey)}&host={Uri.EscapeDataString(device.Ip)}&clientName=HomeHub";
    var (status, body) = await tv.SendAsync(HttpMethod.Get, path, null, ctx.RequestAborted);
    return Results.Text(body, "application/json; charset=utf-8", Encoding.UTF8, status);
});

app.MapPost("/api/tvs/{key}/pair/start", async (string key, HttpContext ctx, HubStore hubStore, AgentManager agentManager, HubConfig cfg, RouterStateCache routerCache, BeltelecomStateCache beltelecomCache, TvRemoteClient tv) =>
{
    var device = FindTvDevice(key, hubStore, agentManager, cfg, routerCache, beltelecomCache);
    if (device == null) return Results.Json(new { error = "ТВ не найден" }, statusCode: StatusCodes.Status404NotFound);
    if (string.IsNullOrWhiteSpace(device.Ip)) return Results.Json(new { error = "У ТВ сейчас нет IP-адреса" }, statusCode: StatusCodes.Status409Conflict);

    var tvKey = device.MetaKey ?? device.Id;
    var (status, body) = await tv.SendAsync(HttpMethod.Post, "/pair/start",
        new { tvId = tvKey, host = device.Ip, clientName = "HomeHub" }, ctx.RequestAborted);
    return Results.Text(body, "application/json; charset=utf-8", Encoding.UTF8, status);
});

app.MapPost("/api/tvs/{key}/pair/finish", async (string key, HttpContext ctx, HubStore hubStore, AgentManager agentManager, HubConfig cfg, RouterStateCache routerCache, BeltelecomStateCache beltelecomCache, TvRemoteClient tv) =>
{
    TvPairFinishRequest? request;
    try
    {
        request = await JsonSerializer.DeserializeAsync<TvPairFinishRequest>(ctx.Request.Body, Json.Options);
    }
    catch
    {
        return Results.Json(new { error = "Некорректный запрос" }, statusCode: StatusCodes.Status400BadRequest);
    }

    var code = request?.Code?.Trim() ?? "";
    if (code.Length != 6)
    {
        return Results.Json(new { error = "Код должен состоять из 6 символов" }, statusCode: StatusCodes.Status400BadRequest);
    }

    var device = FindTvDevice(key, hubStore, agentManager, cfg, routerCache, beltelecomCache);
    if (device == null) return Results.Json(new { error = "ТВ не найден" }, statusCode: StatusCodes.Status404NotFound);
    if (string.IsNullOrWhiteSpace(device.Ip)) return Results.Json(new { error = "У ТВ сейчас нет IP-адреса" }, statusCode: StatusCodes.Status409Conflict);

    var tvKey = device.MetaKey ?? device.Id;
    var (status, body) = await tv.SendAsync(HttpMethod.Post, "/pair/finish",
        new { tvId = tvKey, host = device.Ip, code }, ctx.RequestAborted);
    return Results.Text(body, "application/json; charset=utf-8", Encoding.UTF8, status);
});

app.MapPost("/api/tvs/{key}/command", async (string key, HttpContext ctx, HubStore hubStore, AgentManager agentManager, HubConfig cfg, RouterStateCache routerCache, BeltelecomStateCache beltelecomCache, TvRemoteClient tv) =>
{
    TvCommandRequest? request;
    try
    {
        request = await JsonSerializer.DeserializeAsync<TvCommandRequest>(ctx.Request.Body, Json.Options);
    }
    catch
    {
        return Results.Json(new { error = "Некорректный запрос" }, statusCode: StatusCodes.Status400BadRequest);
    }

    if (request == null || string.IsNullOrWhiteSpace(request.Action))
    {
        return Results.Json(new { error = "Не указано действие" }, statusCode: StatusCodes.Status400BadRequest);
    }

    var device = FindTvDevice(key, hubStore, agentManager, cfg, routerCache, beltelecomCache);
    if (device == null) return Results.Json(new { error = "ТВ не найден" }, statusCode: StatusCodes.Status404NotFound);
    if (string.IsNullOrWhiteSpace(device.Ip)) return Results.Json(new { error = "У ТВ сейчас нет IP-адреса" }, statusCode: StatusCodes.Status409Conflict);

    var tvKey = device.MetaKey ?? device.Id;
    var (status, body) = await tv.SendAsync(HttpMethod.Post, "/command", new
    {
        tvId = tvKey,
        host = device.Ip,
        action = request.Action,
        key = request.Key,
        direction = request.Direction,
        target = request.Target,
        text = request.Text
    }, ctx.RequestAborted);
    return Results.Text(body, "application/json; charset=utf-8", Encoding.UTF8, status);
});

app.MapPost("/api/tvs/{key}/unpair", async (string key, HttpContext ctx, HubStore hubStore, AgentManager agentManager, HubConfig cfg, RouterStateCache routerCache, BeltelecomStateCache beltelecomCache, TvRemoteClient tv) =>
{
    var device = FindTvDevice(key, hubStore, agentManager, cfg, routerCache, beltelecomCache);
    if (device == null) return Results.Json(new { error = "ТВ не найден" }, statusCode: StatusCodes.Status404NotFound);

    var tvKey = device.MetaKey ?? device.Id;
    var (status, body) = await tv.SendAsync(HttpMethod.Post, "/unpair",
        new { tvId = tvKey, host = device.Ip ?? "" }, ctx.RequestAborted);
    return Results.Text(body, "application/json; charset=utf-8", Encoding.UTF8, status);
});

// --- LG webOS: проксирование к внутреннему сервису webostv ---

app.MapGet("/api/lgtv/{key}/status", async (string key, HttpContext ctx, HubStore hubStore, AgentManager agentManager, HubConfig cfg, RouterStateCache routerCache, BeltelecomStateCache beltelecomCache, WebOsTvClient lg) =>
{
    var device = FindTvDevice(key, hubStore, agentManager, cfg, routerCache, beltelecomCache);
    if (device == null) return Results.Json(new { error = "ТВ не найден" }, statusCode: StatusCodes.Status404NotFound);
    if (string.IsNullOrWhiteSpace(device.Ip)) return Results.Json(new { error = "У ТВ сейчас нет IP-адреса" }, statusCode: StatusCodes.Status409Conflict);

    var tvKey = device.MetaKey ?? device.Id;
    var path = $"/status?tvId={Uri.EscapeDataString(tvKey)}&host={Uri.EscapeDataString(device.Ip)}";
    if (!string.IsNullOrWhiteSpace(device.Mac)) path += $"&mac={Uri.EscapeDataString(device.Mac)}";
    var (status, body) = await lg.SendAsync(HttpMethod.Get, path, null, ctx.RequestAborted);
    return Results.Text(body, "application/json; charset=utf-8", Encoding.UTF8, status);
});

app.MapPost("/api/lgtv/{key}/pair/start", async (string key, HttpContext ctx, HubStore hubStore, AgentManager agentManager, HubConfig cfg, RouterStateCache routerCache, BeltelecomStateCache beltelecomCache, WebOsTvClient lg) =>
{
    var device = FindTvDevice(key, hubStore, agentManager, cfg, routerCache, beltelecomCache);
    if (device == null) return Results.Json(new { error = "ТВ не найден" }, statusCode: StatusCodes.Status404NotFound);
    if (string.IsNullOrWhiteSpace(device.Ip)) return Results.Json(new { error = "У ТВ сейчас нет IP-адреса" }, statusCode: StatusCodes.Status409Conflict);

    var tvKey = device.MetaKey ?? device.Id;
    var (status, body) = await lg.SendAsync(HttpMethod.Post, "/pair/start",
        new { tvId = tvKey, host = device.Ip, mac = device.Mac }, ctx.RequestAborted);
    return Results.Text(body, "application/json; charset=utf-8", Encoding.UTF8, status);
});

app.MapPost("/api/lgtv/{key}/command", async (string key, HttpContext ctx, HubStore hubStore, AgentManager agentManager, HubConfig cfg, RouterStateCache routerCache, BeltelecomStateCache beltelecomCache, WebOsTvClient lg) =>
{
    LgCommandRequest? request;
    try
    {
        request = await JsonSerializer.DeserializeAsync<LgCommandRequest>(ctx.Request.Body, Json.Options);
    }
    catch
    {
        return Results.Json(new { error = "Некорректный запрос" }, statusCode: StatusCodes.Status400BadRequest);
    }

    if (request == null || string.IsNullOrWhiteSpace(request.Action))
    {
        return Results.Json(new { error = "Не указано действие" }, statusCode: StatusCodes.Status400BadRequest);
    }

    var device = FindTvDevice(key, hubStore, agentManager, cfg, routerCache, beltelecomCache);
    if (device == null) return Results.Json(new { error = "ТВ не найден" }, statusCode: StatusCodes.Status404NotFound);
    if (string.IsNullOrWhiteSpace(device.Ip)) return Results.Json(new { error = "У ТВ сейчас нет IP-адреса" }, statusCode: StatusCodes.Status409Conflict);

    var tvKey = device.MetaKey ?? device.Id;
    var (status, body) = await lg.SendAsync(HttpMethod.Post, "/command", new
    {
        tvId = tvKey,
        host = device.Ip,
        mac = device.Mac,
        action = request.Action,
        key = request.Key,
        target = request.Target,
        level = request.Level,
        muted = request.Muted
    }, ctx.RequestAborted);
    return Results.Text(body, "application/json; charset=utf-8", Encoding.UTF8, status);
});

app.MapPost("/api/lgtv/{key}/unpair", async (string key, HttpContext ctx, HubStore hubStore, AgentManager agentManager, HubConfig cfg, RouterStateCache routerCache, BeltelecomStateCache beltelecomCache, WebOsTvClient lg) =>
{
    var device = FindTvDevice(key, hubStore, agentManager, cfg, routerCache, beltelecomCache);
    if (device == null) return Results.Json(new { error = "ТВ не найден" }, statusCode: StatusCodes.Status404NotFound);

    var tvKey = device.MetaKey ?? device.Id;
    var (status, body) = await lg.SendAsync(HttpMethod.Post, "/unpair",
        new { tvId = tvKey, host = device.Ip ?? "", mac = device.Mac }, ctx.RequestAborted);
    return Results.Text(body, "application/json; charset=utf-8", Encoding.UTF8, status);
});

// WebSocket для Windows-агента: агент сам подключается к хабу и получает команды.
app.Map("/ws/agent", async (HttpContext ctx, AgentManager agentManager, HubStore hubStore, HubConfig cfg) =>
{
    if (!ctx.WebSockets.IsWebSocketRequest)
    {
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    var key = ctx.Request.Query["key"].ToString();
    var pcId = ctx.Request.Query["pcId"].ToString().Trim();
    if (!FixedEquals(key, cfg.AgentKey) || string.IsNullOrEmpty(pcId) || pcId.Length > 64)
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }

    using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
    var connection = new AgentConnection(pcId, socket);
    agentManager.Register(connection, app.Logger);
    try
    {
        await connection.RunAsync(hubStore, agentManager, app.Logger);
    }
    finally
    {
        agentManager.Unregister(connection);
    }
});

app.Run();

static bool FixedEquals(string a, string b)
{
    var aBytes = Encoding.UTF8.GetBytes(a);
    var bBytes = Encoding.UTF8.GetBytes(b);
    return aBytes.Length == bBytes.Length && CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
}

static int ParseInt(Microsoft.Extensions.Primitives.StringValues raw, int fallback, int min, int max)
{
    if (!int.TryParse(raw.ToString(), out var value)) return fallback;
    return Math.Clamp(value, min, max);
}

static DeviceDto? FindTvDevice(string key, HubStore hubStore, AgentManager agentManager, HubConfig cfg, RouterStateCache routerCache, BeltelecomStateCache beltelecomCache)
{
    var devices = DeviceAggregator.Build(hubStore, agentManager, cfg, routerCache.Snapshot, beltelecomCache.Snapshot);
    return devices.FirstOrDefault(d =>
        string.Equals(d.MetaKey, key, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(d.Id, key, StringComparison.OrdinalIgnoreCase));
}
