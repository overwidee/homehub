using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HomeHub.Agent;

public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static readonly JsonSerializerOptions ConfigOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
}

public sealed class AppConfig
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public string? Arguments { get; set; }
    public string? Process { get; set; }
}

public sealed class AgentConfig
{
    public string HubUrl { get; set; } = "http://127.0.0.1:8787";
    public string PublicHubUrl { get; set; } = "";
    public string AgentKey { get; set; } = "change-me-agent-key";
    public string PcId { get; set; } = "";
    public string PcName { get; set; } = "";
    public int ScanIntervalSeconds { get; set; } = 45;
    public bool EnableDiscovery { get; set; } = true;
    public int DiscoveryPort { get; set; } = 47820;
    public bool DryRun { get; set; }
    public List<AppConfig> Apps { get; set; } = new();
}

public sealed class AgentAppInfo
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Process { get; set; }
    public bool Running { get; set; }
}

public sealed class AgentMonitorInfo
{
    public int Index { get; set; }
    public string Name { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool Primary { get; set; }
}

public sealed class AgentPcState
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
    public List<AgentAppInfo> Apps { get; set; } = new();
    public List<string> Capabilities { get; set; } = new();
    public List<AgentMonitorInfo> Monitors { get; set; } = new();
}

public sealed class AgentScanDevice
{
    public string? Mac { get; set; }
    public string? Ip { get; set; }
    public string? Hostname { get; set; }
    public string? Vendor { get; set; }
    public string? DeviceType { get; set; }
    public bool Alive { get; set; } = true;
    public string? Source { get; set; }
    public string? StableId { get; set; }
}
