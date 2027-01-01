using System.Net;
using System.Net.Sockets;

namespace HomeHub.Agent;

public static class WakeOnLan
{
    public static List<string> Send(string mac, string? ip = null)
    {
        var macBytes = ParseMac(mac);
        var packet = new byte[6 + 16 * 6];
        for (var i = 0; i < 6; i++) packet[i] = 0xFF;
        for (var i = 0; i < 16; i++)
        {
            Array.Copy(macBytes, 0, packet, 6 + i * 6, 6);
        }

        var targets = new List<string> { "255.255.255.255" };
        var primary = NetworkScanner.GetPrimaryNetwork();
        if (primary != null)
        {
            var directed = primary.DirectedBroadcast.ToString();
            if (!targets.Contains(directed)) targets.Add(directed);
        }
        if (!string.IsNullOrWhiteSpace(ip) && IPAddress.TryParse(ip, out _) && !targets.Contains(ip))
        {
            targets.Add(ip);
        }

        var sent = new List<string>();
        foreach (var target in targets)
        {
            foreach (var port in new[] { 9, 7 })
            {
                try
                {
                    using var udp = new UdpClient();
                    udp.EnableBroadcast = true;
                    udp.Send(packet, packet.Length, target, port);
                    if (!sent.Contains(target)) sent.Add(target);
                }
                catch
                {
                    // Попробуем следующие адреса/порты.
                }
            }
        }

        if (sent.Count == 0)
        {
            throw new InvalidOperationException("Не удалось отправить Wake-on-LAN пакет");
        }
        return sent;
    }

    public static byte[] ParseMac(string mac)
    {
        var hex = new string(mac.Where(Uri.IsHexDigit).ToArray());
        if (hex.Length != 12)
        {
            throw new ArgumentException("Некорректный MAC-адрес");
        }
        var bytes = new byte[6];
        for (var i = 0; i < 6; i++)
        {
            bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
        }
        return bytes;
    }
}
