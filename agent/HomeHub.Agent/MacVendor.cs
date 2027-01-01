using System.Reflection;

namespace HomeHub.Agent;

public static class MacVendor
{
    private static readonly Lazy<Dictionary<string, string>> Oui = new(Load);

    public static string? Lookup(string? mac)
    {
        if (string.IsNullOrWhiteSpace(mac)) return null;
        var hex = new string(mac.Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant();
        if (hex.Length < 6) return null;
        return Oui.Value.TryGetValue(hex[..6], out var vendor) ? vendor : null;
    }

    private static Dictionary<string, string> Load()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("HomeHub.Agent.oui.tsv");
            if (stream == null) return result;
            using var reader = new StreamReader(stream);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                var tab = line.IndexOf('\t');
                if (tab <= 0) continue;
                var prefix = line[..tab].Trim();
                var vendor = line[(tab + 1)..].Trim();
                if (prefix.Length == 6 && vendor.Length > 0)
                {
                    result[prefix] = vendor;
                }
            }
        }
        catch
        {
            // База OUI не критична для работы.
        }
        return result;
    }
}
