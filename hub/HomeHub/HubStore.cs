using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace HomeHub;

public sealed class HubStore
{
    private readonly object _lock = new();
    private readonly string _path;
    private readonly HubConfig _config;
    private DateTime _lastSaveUtc = DateTime.MinValue;

    public PersistedState State { get; private set; }

    public HubStore(HubConfig config)
    {
        _config = config;
        Directory.CreateDirectory(config.DataDir);
        _path = Path.Combine(config.DataDir, "state.json");
        State = Load();
        lock (_lock)
        {
            State.Clients ??= new();
            State.Scans ??= new(StringComparer.OrdinalIgnoreCase);
            State.DeviceMetadata ??= new(StringComparer.OrdinalIgnoreCase);
            State.TvLinks ??= new(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(State.HubId))
            {
                State.HubId = Guid.NewGuid().ToString("N");
            }
            State.HubName = config.HubName;
            SaveLocked(force: true);
        }
    }

    private PersistedState Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                var json = File.ReadAllText(_path);
                var state = JsonSerializer.Deserialize<PersistedState>(json, Json.Options);
                if (state != null)
                {
                    state.Clients ??= new();
                    state.Scans ??= new(StringComparer.OrdinalIgnoreCase);
                    state.DeviceMetadata ??= new(StringComparer.OrdinalIgnoreCase);
                    state.TvLinks ??= new(StringComparer.OrdinalIgnoreCase);
                    return state;
                }
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Не удалось загрузить state.json: {ex.Message}");
        }

        return new PersistedState();
    }

    private void SaveLocked(bool force = false)
    {
        var now = DateTime.UtcNow;
        if (!force && now - _lastSaveUtc < TimeSpan.FromSeconds(10))
        {
            return;
        }

        try
        {
            var json = JsonSerializer.Serialize(State, Json.Options);
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, json, new UTF8Encoding(false));
            File.Move(tmp, _path, overwrite: true);
            _lastSaveUtc = now;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Не удалось сохранить state.json: {ex.Message}");
        }
    }

    public (PairedClient Client, string Token) AddClient(string name)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var client = new PairedClient
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            Name = string.IsNullOrWhiteSpace(name) ? "Телефон" : Truncate(name.Trim(), 64),
            TokenHash = HashToken(token),
            LastSeenUtc = DateTime.UtcNow
        };

        lock (_lock)
        {
            State.Clients.Add(client);
            SaveLocked(force: true);
        }

        // Токен возвращается вызывающему коду один раз; в state.json хранится только хеш.
        return (client.Clone(), token);
    }

    public PairedClient? FindClientByToken(string token)
    {
        var hash = HashToken(token);
        lock (_lock)
        {
            var client = State.Clients.FirstOrDefault(c => CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(c.TokenHash),
                Encoding.UTF8.GetBytes(hash)));
            return client?.Clone();
        }
    }

    public void TouchClient(string clientId)
    {
        lock (_lock)
        {
            var client = State.Clients.FirstOrDefault(c => c.Id == clientId);
            if (client == null) return;
            client.LastSeenUtc = DateTime.UtcNow;
            SaveLocked();
        }
    }

    public void UpdatePresence(string clientId, PresenceRequest request)
    {
        lock (_lock)
        {
            var client = State.Clients.FirstOrDefault(c => c.Id == clientId);
            if (client == null) return;

            client.LastSeenUtc = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(request.Name))
            {
                client.Name = Truncate(request.Name.Trim(), 64);
            }
            if (!string.IsNullOrWhiteSpace(request.LocalIp))
            {
                client.LocalIp = Truncate(request.LocalIp.Trim(), 64);
            }
            if (!string.IsNullOrWhiteSpace(request.Ssid))
            {
                client.Ssid = Truncate(request.Ssid.Trim(), 128);
            }
            if (!string.IsNullOrWhiteSpace(request.Bssid))
            {
                client.Bssid = Truncate(request.Bssid.Trim(), 32);
            }
            SaveLocked();
        }
    }

    public void UpdateScan(string agentId, List<ScanDevice> devices, DateTime scannedAtUtc)
    {
        lock (_lock)
        {
            State.Scans[agentId] = new AgentScanSnapshot
            {
                AgentId = agentId,
                Devices = devices,
                ScannedAtUtc = scannedAtUtc
            };
            SaveLocked(force: true);
        }
    }

    public (List<PairedClient> Clients, List<AgentScanSnapshot> Scans, List<DeviceMetadata> Metadata) Snapshot()
    {
        lock (_lock)
        {
            return (
                State.Clients.Select(c => c.Clone()).ToList(),
                State.Scans.Values.Select(s => new AgentScanSnapshot
                {
                    AgentId = s.AgentId,
                    ScannedAtUtc = s.ScannedAtUtc,
                    Devices = s.Devices.Select(CloneScan).ToList()
                }).ToList(),
                State.DeviceMetadata.Values.Select(m => m.Clone()).ToList());
        }
    }

    public DeviceMetadata UpsertMetadata(
        string requestedKey,
        string? customName,
        string category,
        IReadOnlyCollection<string> lookupKeys,
        DeviceDto? device)
    {
        lock (_lock)
        {
            var existing = FindMetadataLocked(lookupKeys);
            var record = existing ?? new DeviceMetadata
            {
                Key = !string.IsNullOrWhiteSpace(device?.MetaKey) ? device!.MetaKey! : requestedKey
            };

            record.CustomName = customName;
            record.Category = category;
            record.Known = true;
            record.UpdatedAtUtc = DateTime.UtcNow;

            if (!string.IsNullOrWhiteSpace(device?.AutoName)) record.LastAutoName = device!.AutoName;
            if (!string.IsNullOrWhiteSpace(device?.AutoType)) record.LastType = device!.AutoType;
            if (!string.IsNullOrWhiteSpace(device?.Ip)) record.LastIp = device!.Ip;
            if (!string.IsNullOrWhiteSpace(device?.Mac)) record.LastMac = device!.Mac;
            if (!string.IsNullOrWhiteSpace(device?.TvProtocol)) record.LastTvProtocol = device!.TvProtocol;

            foreach (var key in lookupKeys.Concat(new[] { requestedKey }))
            {
                AddAliasLocked(record, key);
            }

            State.DeviceMetadata[record.Key] = record;
            SaveLocked(force: true);
            return record.Clone();
        }
    }

    public Dictionary<string, string> GetTvLinks()
    {
        lock (_lock)
        {
            return new Dictionary<string, string>(State.TvLinks, StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Привязывает приставку к телевизору (одна приставка ↔ один телевизор).
    /// Прежние связи этой приставки или этого телевизора заменяются.
    /// </summary>
    public void SetTvLink(string parentKey, string childKey)
    {
        lock (_lock)
        {
            foreach (var kv in State.TvLinks.Where(kv =>
                         string.Equals(kv.Key, childKey, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(kv.Value, parentKey, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(kv.Key, parentKey, StringComparison.OrdinalIgnoreCase)).ToArray())
            {
                State.TvLinks.Remove(kv.Key);
            }
            State.TvLinks[childKey] = parentKey;
            SaveLocked(force: true);
        }
    }

    public bool RemoveTvLink(string childKey)
    {
        lock (_lock)
        {
            var removed = State.TvLinks.Remove(childKey);
            if (removed) SaveLocked(force: true);
            return removed;
        }
    }

    public bool RemoveMetadata(IReadOnlyCollection<string> lookupKeys)
    {
        lock (_lock)
        {
            var existing = FindMetadataLocked(lookupKeys);
            if (existing == null) return false;
            State.DeviceMetadata.Remove(existing.Key);
            SaveLocked(force: true);
            return true;
        }
    }

    /// <summary>
    /// Обновляет алиасы и последние известные данные для уже отмеченного устройства
    /// (например, когда телефон без MAC в presence позже находится сканером по MAC).
    /// </summary>
    public void RefreshMetadataMatch(string metadataKey, IReadOnlyCollection<string> candidateKeys, DeviceDto device)
    {
        lock (_lock)
        {
            if (!State.DeviceMetadata.TryGetValue(metadataKey, out var record)) return;
            var changed = false;

            foreach (var key in candidateKeys)
            {
                if (AddAliasLocked(record, key)) changed = true;
            }
            if (!string.IsNullOrWhiteSpace(device.Ip) && record.LastIp != device.Ip)
            {
                record.LastIp = device.Ip;
                changed = true;
            }
            if (!string.IsNullOrWhiteSpace(device.Mac) && record.LastMac != device.Mac)
            {
                record.LastMac = device.Mac;
                changed = true;
            }
            if (!string.IsNullOrWhiteSpace(device.AutoName) && record.LastAutoName != device.AutoName)
            {
                record.LastAutoName = device.AutoName;
                changed = true;
            }
            if (!string.IsNullOrWhiteSpace(device.AutoType) && record.LastType != device.AutoType)
            {
                record.LastType = device.AutoType;
                changed = true;
            }
            if (!string.IsNullOrWhiteSpace(device.TvProtocol) && record.LastTvProtocol != device.TvProtocol)
            {
                record.LastTvProtocol = device.TvProtocol;
                changed = true;
            }
            if (!changed) return;
            record.UpdatedAtUtc = DateTime.UtcNow;
            SaveLocked();
        }
    }

    private DeviceMetadata? FindMetadataLocked(IReadOnlyCollection<string> keys)
    {
        foreach (var key in keys)
        {
            if (string.IsNullOrWhiteSpace(key)) continue;
            if (State.DeviceMetadata.TryGetValue(key, out var direct))
            {
                return direct;
            }
        }

        foreach (var record in State.DeviceMetadata.Values)
        {
            if (record.Aliases.Any(alias => keys.Contains(alias, StringComparer.OrdinalIgnoreCase)))
            {
                return record;
            }
        }
        return null;
    }

    private static bool AddAliasLocked(DeviceMetadata record, string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return false;
        if (key.StartsWith("known:", StringComparison.OrdinalIgnoreCase)) return false;
        if (string.Equals(record.Key, key, StringComparison.OrdinalIgnoreCase)) return false;
        if (record.Aliases.Contains(key, StringComparer.OrdinalIgnoreCase)) return false;
        record.Aliases.Add(key);
        return true;
    }

    private static ScanDevice CloneScan(ScanDevice d) => new()
    {
        Mac = d.Mac,
        Ip = d.Ip,
        Hostname = d.Hostname,
        Vendor = d.Vendor,
        DeviceType = d.DeviceType,
        Alive = d.Alive,
        Source = d.Source,
        StableId = d.StableId
    };

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    public static string HashToken(string token)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
    }
}
