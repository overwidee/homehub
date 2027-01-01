using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace HomeHub.Agent;

public sealed record PrimaryNetwork(
    IPAddress Ip,
    IPAddress Mask,
    IPAddress? Gateway,
    string? Mac,
    string InterfaceName)
{
    public IPAddress DirectedBroadcast
    {
        get
        {
            var ip = Ip.GetAddressBytes();
            var mask = Mask.GetAddressBytes();
            var result = new byte[4];
            for (var i = 0; i < 4; i++) result[i] = (byte)(ip[i] | ~mask[i]);
            return new IPAddress(result);
        }
    }
}

public static class NetworkScanner
{
    private static readonly int[] TcpProbePorts = { 80, 443, 445, 3389, 22, 8060, 5000 };

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern int SendARP(uint destIp, uint srcIp, byte[] macAddress, ref int physicalAddrLen);

    public static PrimaryNetwork? GetPrimaryNetwork()
    {
        PrimaryNetwork? best = null;
        var bestScore = int.MinValue;

        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel or NetworkInterfaceType.Unknown)
            {
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Unknown) continue;
            }

            var props = nic.GetIPProperties();
            var gateway = props.GatewayAddresses
                .Select(g => g.Address)
                .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
            var unicast = props.UnicastAddresses
                .FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(u.Address));
            if (unicast == null) continue;

            var ip = unicast.Address;
            var b = ip.GetAddressBytes();
            if (b[0] == 169 && b[1] == 254) continue; // APIPA

            var desc = (nic.Description + " " + nic.Name).ToLowerInvariant();
            var score = 0;
            if (gateway != null) score += 10;
            // Проводной Ethernet приоритетнее Wi-Fi: стабильнее для сканирования и Wake-on-LAN.
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet
                or NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.FastEthernetFx) score += 6;
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) score += 5;
            if (desc.Contains("vethernet") || desc.Contains("virtual") || desc.Contains("hyper-v") ||
                desc.Contains("wsl") || desc.Contains("tailscale") || desc.Contains("zerotier") ||
                desc.Contains("vpn") || desc.Contains("tap-windows") || desc.Contains("wintun") ||
                desc.Contains("loopback")) score -= 20;

            if (score <= bestScore) continue;
            bestScore = score;
            best = new PrimaryNetwork(ip, unicast.IPv4Mask ?? IPAddress.Parse("255.255.255.0"), gateway,
                FormatMac(nic.GetPhysicalAddress()), nic.Name);
        }

        return best;
    }

    public static async Task<List<AgentScanDevice>> ScanAsync(CancellationToken ct = default)
    {
        var network = GetPrimaryNetwork();
        if (network == null)
        {
            Log.Warn("Не найден активный сетевой интерфейс для сканирования");
            return new();
        }

        var ownBytes = network.Ip.GetAddressBytes();
        var maskBytes = network.Mask.GetAddressBytes();
        var prefix = 0;
        foreach (var mb in maskBytes)
        {
            for (var bit = 7; bit >= 0; bit--)
            {
                if ((mb & (1 << bit)) != 0) prefix++;
                else goto PrefixDone;
            }
        }
        PrefixDone:
        if (prefix < 24)
        {
            // Не сканируем огромные подсети: ограничиваемся локальным /24.
            maskBytes = new byte[] { 255, 255, 255, 0 };
        }

        var ipUint = BinaryPrimitives.ReadUInt32BigEndian(ownBytes);
        var maskUint = BinaryPrimitives.ReadUInt32BigEndian(maskBytes);
        var networkUint = ipUint & maskUint;
        var broadcastUint = networkUint | ~maskUint;
        var gateway = network.Gateway;
        var gatewayBytes = gateway?.GetAddressBytes();

        var addresses = new List<IPAddress>();
        for (var value = networkUint + 1; value < broadcastUint; value++)
        {
            var bytes = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
            var candidate = new IPAddress(bytes);
            if (candidate.Equals(network.Ip)) continue;
            addresses.Add(candidate);
        }

        Log.Info($"Сканирование сети {network.InterfaceName}: {network.Ip}/{prefix}, адресов: {addresses.Count}");

        var results = new System.Collections.Concurrent.ConcurrentBag<AgentScanDevice>();
        using var gate = new SemaphoreSlim(256);
        var tasks = addresses.Select(async ip =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var device = await ProbeHostAsync(ip, ct);
                if (device != null) results.Add(device);
            }
            catch (OperationCanceledException)
            {
            }
            catch
            {
                // Один недоступный адрес не должен ломать всё сканирование.
            }
            finally
            {
                gate.Release();
            }
        }).ToArray();

        await Task.WhenAll(tasks);

        // Имена и тип устройств: Cast (Chromecast/Android TV) и reverse DNS с короткими таймаутами.
        using var metaGate = new SemaphoreSlim(16);
        var metaTasks = results.Select(async device =>
        {
            if (device.Ip == null) return;
            await metaGate.WaitAsync(ct);
            try
            {
                var ip = IPAddress.Parse(device.Ip);
                var cast = await CastProbe.TryGetAsync(ip, ct);
                if (cast != null)
                {
                    // ZALA SmartBox, Chromecast, Android TV: стабильный ключ по UDN и понятное имя.
                    device.Hostname = cast.Value.Name;
                    device.StableId = "cast:" + cast.Value.Udn;
                    device.DeviceType = "tv";
                }
                else
                {
                    var hostname = await ResolveHostnameAsync(ip, ct);
                    if (!string.IsNullOrWhiteSpace(hostname))
                    {
                        device.Hostname = hostname;
                    }
                }

                device.Vendor ??= MacVendor.Lookup(device.Mac);
                if (string.IsNullOrWhiteSpace(device.DeviceType))
                {
                    device.DeviceType = DeviceTypeGuesser.Guess(
                        ip,
                        gatewayBytes == null ? null : new IPAddress(gatewayBytes),
                        device.Hostname,
                        device.Vendor,
                        device.Mac);
                }
            }
            catch
            {
            }
            finally
            {
                metaGate.Release();
            }
        }).ToArray();
        await Task.WhenAll(metaTasks);

        var list = results
            .OrderBy(d => d.Ip == null ? uint.MaxValue : BinaryPrimitives.ReadUInt32BigEndian(IPAddress.Parse(d.Ip).GetAddressBytes()))
            .ToList();
        Log.Info($"Сканирование завершено: найдено устройств {list.Count}");
        return list;
    }

    private static async Task<AgentScanDevice?> ProbeHostAsync(IPAddress ip, CancellationToken ct)
    {
        var sources = new List<string>();
        string? mac = null;
        var alive = false;

        // Сначала быстрый ICMP: SendARP для всех 254 адресов подряд на Windows может занять минуты.
        if (await PingAsync(ip, ct))
        {
            alive = true;
            sources.Add("ping");
        }
        else
        {
            // Хосты, которые не отвечают на ping (телефоны, ПК с брандмауэром), ищем по типовым TCP-портам.
            var port = await ProbeTcpAsync(ip, ct);
            if (port != null)
            {
                alive = true;
                sources.Add($"tcp:{port}");
            }
        }

        if (!alive) return null;

        mac = TryGetMac(ip);
        if (mac != null) sources.Add("arp");

        return new AgentScanDevice
        {
            Ip = ip.ToString(),
            Mac = mac,
            Alive = true,
            Source = string.Join("+", sources)
        };
    }

    private static async Task<bool> PingAsync(IPAddress ip, CancellationToken ct)
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(ip, 250);
            return reply.Status == IPStatus.Success;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<int?> ProbeTcpAsync(IPAddress ip, CancellationToken ct)
    {
        async Task<int?> TryPortAsync(int port)
        {
            try
            {
                using var client = new TcpClient();
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(120);
                await client.ConnectAsync(ip, port, timeout.Token);
                return port;
            }
            catch
            {
                return null;
            }
        }

        var tasks = TcpProbePorts.Select(TryPortAsync).ToArray();
        var results = await Task.WhenAll(tasks);
        return results.FirstOrDefault(r => r.HasValue);
    }

    private static async Task<string?> ResolveHostnameAsync(IPAddress ip, CancellationToken ct)
    {
        try
        {
            // WaitAsync ограничивает ожидание даже если системный DNS-запрос не отменяется сразу.
            var entry = await Dns.GetHostEntryAsync(ip.ToString()).WaitAsync(TimeSpan.FromMilliseconds(1000), ct);
            var name = entry.HostName?.Trim().TrimEnd('.');
            if (string.IsNullOrWhiteSpace(name) || name == ip.ToString()) return null;
            if (name.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return null;
            return name.Length > 128 ? name[..128] : name;
        }
        catch
        {
            return null;
        }
    }

    private static string? TryGetMac(IPAddress ip)
    {
        try
        {
            // SendARP ожидает адрес в сетевом порядке байт внутри in_addr — на little-endian
            // это числовое значение, полученное из байтов IP как есть.
            var dest = BitConverter.ToUInt32(ip.GetAddressBytes(), 0);
            var mac = new byte[6];
            var length = mac.Length;
            var result = SendARP(dest, 0, mac, ref length);
            if (result != 0 || length < 6) return null;
            if (mac.All(b => b == 0)) return null;
            if ((mac[0] & 0x01) != 0) return null; // multicast/broadcast
            return string.Join(":", mac.Select(b => b.ToString("X2")));
        }
        catch
        {
            return null;
        }
    }

    public static string? FormatMac(PhysicalAddress? address)
    {
        if (address == null) return null;
        var bytes = address.GetAddressBytes();
        if (bytes.Length != 6 || bytes.All(b => b == 0)) return null;
        return string.Join(":", bytes.Select(b => b.ToString("X2")));
    }
}
