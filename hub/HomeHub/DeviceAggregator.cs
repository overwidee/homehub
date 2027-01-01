namespace HomeHub;

public static class DeviceAggregator
{
    public static readonly string[] Categories = { "computer", "phone", "tv", "router", "console", "iot", "other" };

    public static List<DeviceDto> Build(HubStore store, AgentManager agents, HubConfig config, RouterState? router = null, BeltelecomState? beltelecom = null)
    {
        var now = DateTime.UtcNow;
        var (clients, scans, metadata) = store.Snapshot();

        var devices = new Dictionary<string, DeviceDto>(StringComparer.OrdinalIgnoreCase);
        var byMac = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var byIp = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        string ScanKey(ScanDevice d)
        {
            if (!string.IsNullOrWhiteSpace(d.Mac)) return "mac:" + NormalizeMac(d.Mac);
            if (!string.IsNullOrWhiteSpace(d.Ip)) return "ip:" + d.Ip.Trim();
            return "scan:" + Guid.NewGuid().ToString("N");
        }

        void Index(DeviceDto d)
        {
            if (!string.IsNullOrWhiteSpace(d.Mac)) byMac[NormalizeMac(d.Mac)] = d.Id;
            if (!string.IsNullOrWhiteSpace(d.Ip)) byIp[d.Ip.Trim()] = d.Id;
        }

        string? FindExisting(string? mac, string? ip)
        {
            if (!string.IsNullOrWhiteSpace(mac) && byMac.TryGetValue(NormalizeMac(mac), out var idByMac) && devices.ContainsKey(idByMac))
                return idByMac;
            if (!string.IsNullOrWhiteSpace(ip) && byIp.TryGetValue(ip.Trim(), out var idByIp) && devices.ContainsKey(idByIp))
                return idByIp;
            return null;
        }

        void Remove(DeviceDto d)
        {
            devices.Remove(d.Id);
            foreach (var kv in byMac.Where(kv => kv.Value == d.Id).ToArray()) byMac.Remove(kv.Key);
            foreach (var kv in byIp.Where(kv => kv.Value == d.Id).ToArray()) byIp.Remove(kv.Key);
        }

        // 1. Устройства из сканов всех агентов (объединяем по MAC/IP/стабильному ID).
        foreach (var scan in scans)
        {
            var scanFresh = scan.ScannedAtUtc != default && now - scan.ScannedAtUtc <= TimeSpan.FromSeconds(config.ScanFreshSeconds);
            foreach (var sd in scan.Devices)
            {
                if (string.IsNullOrWhiteSpace(sd.Mac) && string.IsNullOrWhiteSpace(sd.Ip) && string.IsNullOrWhiteSpace(sd.StableId)) continue;

                var key = !string.IsNullOrWhiteSpace(sd.StableId) ? sd.StableId!.Trim() : ScanKey(sd);
                var online = sd.Alive && scanFresh;
                var existingId = FindExisting(sd.Mac, sd.Ip);
                DeviceDto? existing = existingId != null && devices.TryGetValue(existingId, out var found) ? found : null;

                // Если устройство раньше было известно только по IP, а теперь появился MAC или Cast UDN,
                // переносим запись под более стабильный ключ.
                if (existing != null &&
                    existing.Source == "scan" &&
                    existing.Id.StartsWith("ip:", StringComparison.OrdinalIgnoreCase) &&
                    (key.StartsWith("mac:", StringComparison.OrdinalIgnoreCase) || key.StartsWith("cast:", StringComparison.OrdinalIgnoreCase)))
                {
                    Remove(existing);
                    existing = null;
                }

                if (existing == null)
                {
                    var dto = new DeviceDto
                    {
                        Id = key,
                        Name = string.IsNullOrWhiteSpace(sd.Hostname) ? (sd.Ip ?? sd.StableId ?? "Устройство") : sd.Hostname!,
                        Type = string.IsNullOrWhiteSpace(sd.DeviceType) ? "unknown" : sd.DeviceType!,
                        Online = online,
                        Ip = sd.Ip,
                        Mac = string.IsNullOrWhiteSpace(sd.Mac) ? null : NormalizeMac(sd.Mac!),
                        Vendor = sd.Vendor,
                        Hostname = sd.Hostname,
                        Source = "scan",
                        LastSeenUtc = scanFresh ? scan.ScannedAtUtc : null
                    };
                    devices[dto.Id] = dto;
                    Index(dto);
                    continue;
                }

                // Слияние данных из скана другого агента или более свежего скана.
                if (!string.IsNullOrWhiteSpace(sd.Mac) && string.IsNullOrWhiteSpace(existing.Mac))
                {
                    existing.Mac = NormalizeMac(sd.Mac!);
                }
                if (!string.IsNullOrWhiteSpace(sd.Ip)) existing.Ip = sd.Ip;
                if (!string.IsNullOrWhiteSpace(sd.Vendor)) existing.Vendor ??= sd.Vendor;
                if (!string.IsNullOrWhiteSpace(sd.Hostname))
                {
                    existing.Hostname ??= sd.Hostname;
                    // Имя из сервиса (например, Cast) информативнее, чем прошлый IP.
                    if (string.IsNullOrWhiteSpace(existing.Name) || existing.Name == existing.Ip || System.Net.IPAddress.TryParse(existing.Name, out _))
                    {
                        existing.Name = sd.Hostname!;
                    }
                }
                if (!string.IsNullOrWhiteSpace(sd.DeviceType) &&
                    !sd.DeviceType.Equals("unknown", StringComparison.OrdinalIgnoreCase) &&
                    (string.IsNullOrWhiteSpace(existing.Type) || existing.Type.Equals("unknown", StringComparison.OrdinalIgnoreCase)))
                {
                    existing.Type = sd.DeviceType!;
                }
                existing.Online |= online;
                if (scanFresh && (existing.LastSeenUtc == null || scan.ScannedAtUtc > existing.LastSeenUtc))
                {
                    existing.LastSeenUtc = scan.ScannedAtUtc;
                }
                Index(existing);
            }
        }

        // 2. Компьютеры с агентом (включая отключённые — показываем офлайн с последними данными).
        foreach (var agent in agents.All)
        {
            var pc = agent.Pc;
            if (pc == null) continue;

            var existingId = FindExisting(pc.Mac, pc.Ip);
            DeviceDto? existing = existingId != null ? devices[existingId] : null;
            if (existing != null) Remove(existing);

            var dto = new DeviceDto
            {
                Id = "pc:" + pc.Id,
                Name = pc.Name,
                Type = "computer",
                Online = agent.Connected,
                Ip = pc.Ip ?? existing?.Ip,
                Mac = string.IsNullOrWhiteSpace(pc.Mac) ? existing?.Mac : NormalizeMac(pc.Mac!),
                Vendor = existing?.Vendor,
                Hostname = existing?.Hostname ?? pc.Name,
                AccessPoint = !string.IsNullOrWhiteSpace(pc.Ssid)
                    ? new AccessPointDto { Ssid = pc.Ssid, Bssid = pc.Bssid }
                    : existing?.AccessPoint,
                Source = "agent",
                LastSeenUtc = agent.LastSeenUtc,
                PcId = pc.Id,
                Pc = pc
            };
            devices[dto.Id] = dto;
            Index(dto);
        }

        // 3. Сопряжённые телефоны: добавляем имя, IP и точку доступа.
        foreach (var client in clients)
        {
            var existingId = FindExisting(null, client.LocalIp);
            if (existingId != null && devices.TryGetValue(existingId, out var candidate) &&
                (candidate.Type == "computer" || candidate.PcId != null || candidate.Id.StartsWith("cast:", StringComparison.OrdinalIgnoreCase)))
            {
                // IP телефона не должен «перекрашивать» компьютер или ТВ.
                existingId = null;
            }
            var fresh = now - client.LastSeenUtc <= TimeSpan.FromSeconds(config.PhoneOnlineSeconds);
            if (existingId != null && devices.TryGetValue(existingId, out var existing))
            {
                existing.Type = "phone";
                existing.Name = client.Name;
                existing.Online = fresh || existing.Online;
                existing.Ip ??= client.LocalIp;
                existing.Source = "client+scan";
                if (!string.IsNullOrWhiteSpace(client.Ssid))
                {
                    existing.AccessPoint = new AccessPointDto { Ssid = client.Ssid, Bssid = client.Bssid };
                }
                existing.LastSeenUtc = client.LastSeenUtc;
                if (!string.IsNullOrWhiteSpace(client.LocalIp)) byIp[client.LocalIp!] = existing.Id;
                continue;
            }

            var key = "phone:" + client.Id;
            if (!devices.ContainsKey(key))
            {
                var phone = new DeviceDto
                {
                    Id = key,
                    Name = client.Name,
                    Type = "phone",
                    Online = fresh,
                    Ip = client.LocalIp,
                    Source = "client",
                    AccessPoint = !string.IsNullOrWhiteSpace(client.Ssid)
                        ? new AccessPointDto { Ssid = client.Ssid, Bssid = client.Bssid }
                        : null,
                    LastSeenUtc = client.LastSeenUtc
                };
                devices[key] = phone;
                Index(phone);
            }
        }

        // 3b. Клиенты TP-Link Archer C80 (интеграция с роутером): точка доступа и тип подключения.
        if (router is { Ok: true } && router.Clients.Count > 0)
        {
            var routerName = string.IsNullOrWhiteSpace(router.Name) ? "TP-Link Archer C80" : router.Name!;
            foreach (var client in router.Clients)
            {
                if (!client.Online || string.IsNullOrWhiteSpace(client.Mac)) continue;
                var mac = NormalizeMac(client.Mac);
                var existingId = FindExisting(mac, client.Ip);
                if (existingId != null && devices.TryGetValue(existingId, out var existing))
                {
                    existing.Connection = client.Connection;
                    existing.ConnectionLabel = client.ConnectionLabel;
                    if (string.IsNullOrWhiteSpace(existing.Ip) && !string.IsNullOrWhiteSpace(client.Ip))
                    {
                        existing.Ip = client.Ip;
                    }
                    if (!string.IsNullOrWhiteSpace(client.Hostname))
                    {
                        existing.Hostname ??= client.Hostname;
                        if (string.IsNullOrWhiteSpace(existing.Name) ||
                            System.Net.IPAddress.TryParse(existing.Name, out _))
                        {
                            existing.Name = client.Hostname!;
                        }
                        // LG Smart TV (webOS) узнаём по имени хоста в списке клиентов C80.
                        if (IsLgWebOsHost(client.Hostname) &&
                            (string.IsNullOrWhiteSpace(existing.Type) ||
                             existing.Type.Equals("unknown", StringComparison.OrdinalIgnoreCase)))
                        {
                            existing.Type = "tv";
                        }
                    }
                    if (string.IsNullOrWhiteSpace(existing.Mac))
                    {
                        existing.Mac = mac;
                        // Если устройство было найдено сканом без MAC (только по IP),
                        // переводим его на стабильный ключ mac:<MAC> из списка клиентов C80.
                        if (existing.Id.StartsWith("ip:", StringComparison.OrdinalIgnoreCase))
                        {
                            var stableKey = "mac:" + mac;
                            if (!devices.ContainsKey(stableKey))
                            {
                                Remove(existing);
                                existing.Id = stableKey;
                                devices[stableKey] = existing;
                            }
                        }
                    }
                    existing.AccessPoint = new AccessPointDto
                    {
                        Name = routerName,
                        Ssid = existing.AccessPoint?.Ssid ?? client.Ssid,
                        Bssid = existing.AccessPoint?.Bssid
                    };
                    Index(existing);
                }
                else
                {
                    var dto = new DeviceDto
                    {
                        Id = "mac:" + mac,
                        Name = string.IsNullOrWhiteSpace(client.Hostname) ? (client.Ip ?? mac) : client.Hostname!,
                        Type = IsLgWebOsHost(client.Hostname) ? "tv" : "unknown",
                        Online = true,
                        Ip = client.Ip,
                        Mac = mac,
                        Hostname = client.Hostname,
                        AccessPoint = new AccessPointDto { Name = routerName, Ssid = client.Ssid },
                        Source = "router",
                        LastSeenUtc = now,
                        Connection = client.Connection,
                        ConnectionLabel = client.ConnectionLabel
                    };
                    devices[dto.Id] = dto;
                    Index(dto);
                }
            }
        }

        // 3c. Клиенты TS-4224 (Белтелеком): Wi-Fi 2.4/5 ГГц — достоверно подключены к Wi-Fi этого роутера.
        // Проводные клиенты на порту uplink (к которому подключён C80) не используются: за этим портом
        // видны и клиенты C80, поэтому их точку доступа определяет только сам C80.
        if (beltelecom is { Ok: true } && beltelecom.Clients.Count > 0)
        {
            var belName = string.IsNullOrWhiteSpace(beltelecom.Name) ? "Beltelecom TS-4224" : beltelecom.Name!;
            var c80Name = string.IsNullOrWhiteSpace(router?.Name) ? null : router!.Name;
            foreach (var client in beltelecom.Clients)
            {
                if (!client.Online || string.IsNullOrWhiteSpace(client.Mac)) continue;
                var isWifi = client.Connection is "wifi_2g" or "wifi_5g";
                if (!isWifi)
                {
                    // Проводной клиент: учитываем только если точно знаем uplink-порт C80
                    // и это не он (иначе за портом C80 могут скрываться его клиенты).
                    if (beltelecom.UplinkPort is not int uplink || client.Port == uplink) continue;
                }

                var mac = NormalizeMac(client.Mac);
                var existingId = FindExisting(mac, client.Ip);
                if (existingId != null && devices.TryGetValue(existingId, out var existing))
                {
                    var existingAp = existing.AccessPoint?.Name;
                    if (!string.IsNullOrWhiteSpace(existingAp) &&
                        !existingAp.Equals(belName, StringComparison.OrdinalIgnoreCase))
                    {
                        // Устройство уже привязано к другой точке доступа (например, TP-Link C80).
                        continue;
                    }
                    existing.Connection = client.Connection;
                    existing.ConnectionLabel = client.ConnectionLabel;
                    if (string.IsNullOrWhiteSpace(existing.Ip) && !string.IsNullOrWhiteSpace(client.Ip))
                    {
                        existing.Ip = client.Ip;
                    }
                    if (!string.IsNullOrWhiteSpace(client.Hostname))
                    {
                        existing.Hostname ??= client.Hostname;
                        if (string.IsNullOrWhiteSpace(existing.Name) ||
                            System.Net.IPAddress.TryParse(existing.Name, out _))
                        {
                            existing.Name = client.Hostname!;
                        }
                        if (IsLgWebOsHost(client.Hostname) &&
                            (string.IsNullOrWhiteSpace(existing.Type) ||
                             existing.Type.Equals("unknown", StringComparison.OrdinalIgnoreCase)))
                        {
                            existing.Type = "tv";
                        }
                    }
                    if (string.IsNullOrWhiteSpace(existing.Mac))
                    {
                        existing.Mac = mac;
                        if (existing.Id.StartsWith("ip:", StringComparison.OrdinalIgnoreCase))
                        {
                            var stableKey = "mac:" + mac;
                            if (!devices.ContainsKey(stableKey))
                            {
                                Remove(existing);
                                existing.Id = stableKey;
                                devices[stableKey] = existing;
                            }
                        }
                    }
                    existing.AccessPoint = new AccessPointDto
                    {
                        Name = belName,
                        Ssid = existing.AccessPoint?.Ssid,
                        Bssid = existing.AccessPoint?.Bssid
                    };
                    Index(existing);
                }
                else
                {
                    // Новые клиенты TS-4224: беспроводные добавляем всегда, проводные — только на прямых портах.
                    var dto = new DeviceDto
                    {
                        Id = "mac:" + mac,
                        Name = string.IsNullOrWhiteSpace(client.Hostname) ? (client.Ip ?? mac) : client.Hostname!,
                        Type = IsLgWebOsHost(client.Hostname) ? "tv" : "unknown",
                        Online = true,
                        Ip = client.Ip,
                        Mac = mac,
                        Hostname = client.Hostname,
                        AccessPoint = new AccessPointDto { Name = belName },
                        Source = "beltelecom",
                        LastSeenUtc = now,
                        Connection = client.Connection,
                        ConnectionLabel = client.ConnectionLabel
                    };
                    devices[dto.Id] = dto;
                    Index(dto);
                }
            }
        }

        // 4. Пользовательские метаданные: известные/неизвестные, свои имена и категории.
        var metaLookup = new Dictionary<string, DeviceMetadata>(StringComparer.OrdinalIgnoreCase);
        foreach (var meta in metadata)
        {
            if (!meta.Known) continue;
            metaLookup[meta.Key] = meta;
            foreach (var alias in meta.Aliases)
            {
                metaLookup.TryAdd(alias, meta);
            }
        }

        var matchedMeta = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var dto in devices.Values.ToList())
        {
            dto.AutoName = dto.Name;
            dto.AutoType = dto.Type;
            var keys = CandidateKeys(dto);

            DeviceMetadata? meta = null;
            foreach (var key in keys)
            {
                if (metaLookup.TryGetValue(key, out meta)) break;
            }

            if (meta == null)
            {
                dto.Known = false;
                dto.MetaKey = PrimaryKey(dto);
                continue;
            }

            dto.Known = true;
            dto.MetaKey = meta.Key;
            dto.CustomName = meta.CustomName;
            if (!string.IsNullOrWhiteSpace(meta.CustomName))
            {
                dto.Name = meta.CustomName!;
            }
            if (Categories.Contains(meta.Category, StringComparer.OrdinalIgnoreCase))
            {
                dto.Type = meta.Category.ToLowerInvariant();
            }
            matchedMeta.Add(meta.Key);

            // Запоминаем новые алиасы (например, MAC, появившийся после привязки по IP).
            store.RefreshMetadataMatch(meta.Key, keys, dto);
        }

        // 5. Известные устройства, которых сейчас нет в сети: показываем офлайн по последнему снимку.
        foreach (var meta in metadata)
        {
            if (!meta.Known || matchedMeta.Contains(meta.Key)) continue;
            var autoName = meta.LastAutoName ?? meta.CustomName ?? "Устройство";
            var autoType = meta.LastType ?? (Categories.Contains(meta.Category) ? meta.Category : "other");
            var category = Categories.Contains(meta.Category, StringComparer.OrdinalIgnoreCase)
                ? meta.Category.ToLowerInvariant()
                : autoType;
            var dto = new DeviceDto
            {
                Id = "known:" + meta.Key,
                Name = string.IsNullOrWhiteSpace(meta.CustomName) ? autoName : meta.CustomName!,
                Type = category,
                Known = true,
                MetaKey = meta.Key,
                AutoName = autoName,
                AutoType = autoType,
                CustomName = meta.CustomName,
                Online = false,
                Ip = meta.LastIp,
                Mac = string.IsNullOrWhiteSpace(meta.LastMac) ? null : NormalizeMac(meta.LastMac!),
                TvProtocol = meta.LastTvProtocol,
                Source = "metadata"
            };
            devices[dto.Id] = dto;
        }

        // Связка «телевизор + приставка = один ТВ» (пользовательская привязка в метаданных хаба).
        var tvLinks = store.GetTvLinks();
        if (tvLinks.Count > 0)
        {
            bool MatchesLink(DeviceDto d, string key) =>
                string.Equals(d.MetaKey, key, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(d.Id, key, StringComparison.OrdinalIgnoreCase);

            foreach (var (childKey, parentKey) in tvLinks)
            {
                var parent = devices.Values.FirstOrDefault(d => MatchesLink(d, parentKey));
                var child = devices.Values.FirstOrDefault(d => MatchesLink(d, childKey));
                if (parent == null || child == null || ReferenceEquals(parent, child)) continue;
                if (parent.ChildKey != null) continue;
                parent.ChildKey = childKey;
                child.ParentKey = parentKey;
            }
        }

        // Протокол управления ТВ: LG webOS или Android TV Remote v2 (Cast/Android TV).
        foreach (var dto in devices.Values)
        {
            if (IsLgWebOsHost(dto.Hostname) || IsLgWebOsHost(dto.Name) ||
                (dto.Type.Equals("tv", StringComparison.OrdinalIgnoreCase) &&
                 (dto.Vendor ?? "").Contains("LG", StringComparison.OrdinalIgnoreCase)))
            {
                dto.TvProtocol = "webos";
            }
            else if (string.IsNullOrWhiteSpace(dto.TvProtocol) &&
                     (dto.Type.Equals("tv", StringComparison.OrdinalIgnoreCase) ||
                      dto.Id.StartsWith("cast:", StringComparison.OrdinalIgnoreCase)))
            {
                dto.TvProtocol = "androidtv";
            }
        }

        return devices.Values
            .OrderByDescending(d => d.Type == "computer")
            .ThenByDescending(d => d.Known)
            .ThenByDescending(d => d.Online)
            .ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Все ключи, по которым устройство может быть сопоставлено с метаданными.</summary>
    public static List<string> CandidateKeys(DeviceDto dto)
    {
        var keys = new List<string>();

        void Add(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            key = key.Trim();
            if (key.StartsWith("known:", StringComparison.OrdinalIgnoreCase)) return;
            if (!keys.Contains(key, StringComparer.OrdinalIgnoreCase)) keys.Add(key);
        }

        if (!string.IsNullOrWhiteSpace(dto.Id) && !dto.Id.StartsWith("known:", StringComparison.OrdinalIgnoreCase))
        {
            Add(dto.Id);
        }
        if (!string.IsNullOrWhiteSpace(dto.Mac)) Add("mac:" + NormalizeMac(dto.Mac!));
        if (!string.IsNullOrWhiteSpace(dto.PcId)) Add("pc:" + dto.PcId);
        if (!string.IsNullOrWhiteSpace(dto.Ip)) Add("ip:" + dto.Ip!.Trim());
        if (!string.IsNullOrWhiteSpace(dto.MetaKey)) Add(dto.MetaKey);
        return keys;
    }

    public static string PrimaryKey(DeviceDto dto)
    {
        if (dto.Id.StartsWith("cast:", StringComparison.OrdinalIgnoreCase)) return dto.Id;
        if (!string.IsNullOrWhiteSpace(dto.Mac)) return "mac:" + NormalizeMac(dto.Mac!);
        if (!string.IsNullOrWhiteSpace(dto.PcId)) return "pc:" + dto.PcId;
        if (!string.IsNullOrWhiteSpace(dto.Ip)) return "ip:" + dto.Ip!.Trim();
        return dto.Id;
    }

    private static bool IsLgWebOsHost(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var text = value.Trim();
        return text.Contains("webostv", StringComparison.OrdinalIgnoreCase) ||
               text.Contains("webos", StringComparison.OrdinalIgnoreCase) ||
               text.StartsWith("lg-", StringComparison.OrdinalIgnoreCase) ||
               text.StartsWith("lg_", StringComparison.OrdinalIgnoreCase);
    }

    public static string NormalizeMac(string mac)
    {
        var hex = new string(mac.Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant();
        if (hex.Length == 12)
        {
            return string.Join(":", Enumerable.Range(0, 6).Select(i => hex.Substring(i * 2, 2)));
        }
        return mac.Trim().ToUpperInvariant();
    }
}
