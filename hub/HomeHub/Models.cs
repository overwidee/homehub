using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeHub;

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
}

public sealed class HubConfig
{
    public string PairingCode { get; init; } = "123456";
    public string AgentKey { get; init; } = "change-me-agent-key";
    public string DataDir { get; init; } = "/data";
    public string HubName { get; init; } = "Дом";
    public int ScanFreshSeconds { get; init; } = 120;
    public int PhoneOnlineSeconds { get; init; } = 45;

    public static HubConfig FromEnv()
    {
        var dataDir = Environment.GetEnvironmentVariable("HUB_DATA_DIR");
        if (string.IsNullOrWhiteSpace(dataDir))
        {
            dataDir = Directory.Exists("/data") ? "/data" : Path.Combine(AppContext.BaseDirectory, "data");
        }

        return new HubConfig
        {
            PairingCode = Env("HUB_PAIRING_CODE", "123456"),
            AgentKey = Env("HUB_AGENT_KEY", "change-me-agent-key"),
            DataDir = dataDir,
            HubName = Env("HUB_NAME", "Дом"),
            ScanFreshSeconds = EnvInt("HUB_SCAN_FRESH_SECONDS", 120),
            PhoneOnlineSeconds = EnvInt("HUB_PHONE_ONLINE_SECONDS", 45)
        };
    }

    private static string Env(string name, string fallback)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }

    private static int EnvInt(string name, int fallback)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return int.TryParse(value, out var parsed) && parsed > 0 ? parsed : fallback;
    }
}

public sealed class PairedClient
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string TokenHash { get; set; } = "";
    public DateTime LastSeenUtc { get; set; }
    public string? LocalIp { get; set; }
    public string? Ssid { get; set; }
    public string? Bssid { get; set; }

    public PairedClient Clone() => (PairedClient)MemberwiseClone();
}

public sealed class AgentScanSnapshot
{
    public string AgentId { get; set; } = "";
    public List<ScanDevice> Devices { get; set; } = new();
    public DateTime ScannedAtUtc { get; set; }
}

/// <summary>
/// Пользовательские данные об устройстве: имя, категория и признак «известное».
/// Ключ — стабильный идентификатор (cast UDN, MAC, pcId или IP); Aliases помогают
/// находить запись, когда у устройства меняется IP или интерфейс (Wi-Fi/Ethernet).
/// </summary>
public sealed class DeviceMetadata
{
    public string Key { get; set; } = "";
    public string? CustomName { get; set; }
    public string Category { get; set; } = "other";
    public bool Known { get; set; } = true;
    public List<string> Aliases { get; set; } = new();
    public string? LastAutoName { get; set; }
    public string? LastType { get; set; }
    public string? LastIp { get; set; }
    public string? LastMac { get; set; }
    public string? LastTvProtocol { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public DeviceMetadata Clone() => new()
    {
        Key = Key,
        CustomName = CustomName,
        Category = Category,
        Known = Known,
        Aliases = Aliases.ToList(),
        LastAutoName = LastAutoName,
        LastType = LastType,
        LastIp = LastIp,
        LastMac = LastMac,
        LastTvProtocol = LastTvProtocol,
        UpdatedAtUtc = UpdatedAtUtc
    };
}

public sealed class PersistedState
{
    public string HubId { get; set; } = "";
    public string HubName { get; set; } = "Дом";
    public List<PairedClient> Clients { get; set; } = new();
    public Dictionary<string, AgentScanSnapshot> Scans { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, DeviceMetadata> DeviceMetadata { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Связки ТВ и приставок: ключ приставки (child) → ключ телевизора (parent).</summary>
    public Dictionary<string, string> TvLinks { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class AccessPointDto
{
    public string? Ssid { get; set; }
    public string? Bssid { get; set; }
    /// <summary>Имя точки доступа/роутера, например «TP-Link Archer C80» (из интеграции с роутером).</summary>
    public string? Name { get; set; }
}

public sealed class RouterClientInfo
{
    public string Mac { get; set; } = "";
    public string? Ip { get; set; }
    public string? Hostname { get; set; }
    public string? Connection { get; set; }
    public string? ConnectionLabel { get; set; }
    public bool Online { get; set; }
    public int? Signal { get; set; }
    public int? UpSpeed { get; set; }
    public int? DownSpeed { get; set; }
    public int? TxRate { get; set; }
    public int? RxRate { get; set; }
    public string? Ssid { get; set; }
}

public sealed class RouterState
{
    public bool Ok { get; set; }
    public bool Configured { get; set; }
    public string? Name { get; set; }
    public string? Host { get; set; }
    public string? Model { get; set; }
    public string? Firmware { get; set; }
    public string? Error { get; set; }
    public DateTime? LastPollUtc { get; set; }
    public DateTime? LastSuccessUtc { get; set; }
    public List<RouterClientInfo> Clients { get; set; } = new();
}

public sealed class BeltelecomClientInfo
{
    public string Mac { get; set; } = "";
    public string? Ip { get; set; }
    public string? Hostname { get; set; }
    public string? Connection { get; set; }
    public string? ConnectionLabel { get; set; }
    public int Port { get; set; }
    public bool Online { get; set; }
    public int? Signal { get; set; }
    public string? TxRate { get; set; }
    public int? WorkTime { get; set; }
}

public sealed class BeltelecomState
{
    public bool Ok { get; set; }
    public bool Configured { get; set; }
    public bool Busy { get; set; }
    public string? Name { get; set; }
    public string? Host { get; set; }
    public string? Model { get; set; }
    public string? Firmware { get; set; }
    public int? UplinkPort { get; set; }
    public string? Error { get; set; }
    public DateTime? LastPollUtc { get; set; }
    public DateTime? LastSuccessUtc { get; set; }
    public List<BeltelecomClientInfo> Clients { get; set; } = new();
}

public sealed class AppInfo
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Process { get; set; }
    public bool Running { get; set; }
}

public sealed class MonitorInfo
{
    public int Index { get; set; }
    public string Name { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool Primary { get; set; }
}

public sealed class PcState
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Ip { get; set; }
    public string? Mac { get; set; }
    public string? Ssid { get; set; }
    public string? Bssid { get; set; }
    public string? Os { get; set; }
    public double? Volume { get; set; }
    public bool? Muted { get; set; }
    public List<AppInfo> Apps { get; set; } = new();
    public List<string> Capabilities { get; set; } = new();
    public List<MonitorInfo> Monitors { get; set; } = new();
}

public sealed class ScanDevice
{
    public string? Mac { get; set; }
    public string? Ip { get; set; }
    public string? Hostname { get; set; }
    public string? Vendor { get; set; }
    public string? DeviceType { get; set; }
    public bool Alive { get; set; }
    public string? Source { get; set; }
    /// <summary>Стабильный ID от сервиса устройства: например, cast:&lt;UDN&gt; для Chromecast/Android TV.</summary>
    public string? StableId { get; set; }
}

public sealed class DeviceDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Type { get; set; } = "unknown";
    public bool Online { get; set; }
    public string? Ip { get; set; }
    public string? Mac { get; set; }
    public string? Vendor { get; set; }
    public string? Hostname { get; set; }
    public AccessPointDto? AccessPoint { get; set; }
    public string? Source { get; set; }
    public DateTime? LastSeenUtc { get; set; }
    public string? PcId { get; set; }
    public PcState? Pc { get; set; }

    // Данные от роутера (TP-Link C80): тип подключения клиента.
    public string? Connection { get; set; }
    public string? ConnectionLabel { get; set; }

    // Протокол управления телевизором: "webos" (LG) или "androidtv" (Android TV Remote v2).
    public string? TvProtocol { get; set; }

    // Связка «телевизор + приставка = один ТВ»: у приставки ParentKey, у телевизора ChildKey.
    public string? ParentKey { get; set; }
    public string? ChildKey { get; set; }

    // Пользовательские метаданные (известное/неизвестное, имя, категория).
    public bool Known { get; set; }
    public string? MetaKey { get; set; }
    public string? AutoName { get; set; }
    public string? AutoType { get; set; }
    public string? CustomName { get; set; }
}

public sealed class MetadataRequest
{
    public string? Key { get; set; }
    public string? Name { get; set; }
    public string? Category { get; set; }
    public bool Known { get; set; } = true;
}

public sealed class TvPairFinishRequest
{
    public string? Code { get; set; }
}

public sealed class TvCommandRequest
{
    public string? Action { get; set; }
    public string? Key { get; set; }
    public string? Direction { get; set; }
    public string? Target { get; set; }
    public string? Text { get; set; }
}

public sealed class DeviceLinkRequest
{
    public string? ParentKey { get; set; }
    public string? ChildKey { get; set; }
}

public sealed class LgCommandRequest
{
    public string? Action { get; set; }
    public string? Key { get; set; }
    public string? Target { get; set; }
    public int? Level { get; set; }
    public bool? Muted { get; set; }
}

public sealed class PairRequest
{
    public string? Code { get; set; }
    public string? PhoneName { get; set; }
}

public sealed class PairResponse
{
    public string Token { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string HubName { get; set; } = "";
    public string HubId { get; set; } = "";
}

public sealed class PresenceRequest
{
    public string? LocalIp { get; set; }
    public string? Ssid { get; set; }
    public string? Bssid { get; set; }
    public string? Name { get; set; }
}

public sealed class CommandRequest
{
    public string Action { get; set; } = "";
}

public sealed class AgentResult
{
    public bool Ok { get; set; }
    public string? Error { get; set; }
    public JsonElement? Data { get; set; }
}
