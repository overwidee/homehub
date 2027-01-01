using System.Net;

namespace HomeHub.Agent;

public static class DeviceTypeGuesser
{
    public static string Guess(IPAddress? ip, IPAddress? gateway, string? hostname, string? vendor, string? mac)
    {
        if (ip != null && gateway != null && ip.Equals(gateway)) return "router";

        var host = (hostname ?? "").ToLowerInvariant();
        var vend = (vendor ?? "").ToLowerInvariant();

        if (LooksLikeNetworkGear(host, vend)) return "router";
        if (LooksLikeTv(host, vend)) return "tv";
        if (LooksLikePhone(host, vend)) return "phone";
        if (LooksLikeComputer(host, vend)) return "computer";
        return "unknown";
    }

    private static bool LooksLikeNetworkGear(string host, string vend)
    {
        string[] hostMarkers =
        {
            "router", "archer", "igd", "access-point", "accesspoint", "repeater", "openwrt", "keenetic",
            "mikrotik", "routeros", "unifi", "edgerouter", "airport"
        };
        if (hostMarkers.Any(host.Contains)) return true;

        // Huawei/ZTE часто встречаются и в телефонах, поэтому для них нужны признаки имени хоста выше.
        string[] vendors =
        {
            "tp-link", "netgear", "d-link", "tenda", "mikrotik", "ubiquiti", "cisco", "aruba", "ruckus",
            "juniper", "fortinet", "keenetic", "zyxel", "sercomm", "calix", "actiontec", "avm gmbh"
        };
        return vendors.Any(v => vend.Contains(v));
    }

    private static bool LooksLikeTv(string host, string vend)
    {
        string[] hostMarkers =
        {
            "bravia", "webos", "webostv", "lgwebostv", "tizen", "smarttv", "smart-tv", "androidtv", "android-tv",
            "googletv", "google-tv", "chromecast", "appletv", "apple-tv", "hisense", "mi-tv", "mitv", "tvbox",
            "-tv", "tv-", "tv."
        };
        if (hostMarkers.Any(host.Contains)) return true;

        string[] tvVendors =
        {
            "lg electronics", "sony", "tcl", "hisense", "philips", "vestel", "funai", "skyworth", "changhong",
            "konka", "haier", "sharp", "panasonic", "toshiba", "seiki", "vizio", "roku", "google, inc."
        };
        if (tvVendors.Any(v => vend.Contains(v))) return true;

        // Samsung и Xiaomi делают и телевизоры, и телефоны — только по имени хоста.
        if ((vend.Contains("samsung") || vend.Contains("xiaomi")) && (host.Contains("tv") || host.Contains("bravia") || host.Contains("cast")))
            return true;

        return false;
    }

    private static bool LooksLikePhone(string host, string vend)
    {
        string[] hostMarkers =
        {
            "iphone", "ipad", "ipod", "android-", "android_", "android.", "pixel", "galaxy", "sm-g", "sm-s", "sm-a",
            "sm-n", "redmi", "oneplus", "one-plus", "huawei", "honor", "oppo", "vivo", "realme", "moto", "xperia",
            "phone"
        };
        if (hostMarkers.Any(host.Contains)) return true;

        string[] phoneVendors =
        {
            "xiaomi communications", "oneplus", "oppo", "vivo", "realme", "meizu", "guangdong mobility",
            "bbk electronics", "honor device", "huawei device", "motorola mobility", "sony mobile", "itel"
        };
        if (phoneVendors.Any(v => vend.Contains(v))) return true;

        if (vend.Contains("apple"))
        {
            if (host.Contains("macbook") || host.Contains("imac") || host.Contains("mac-mini") || host.Contains("mac pro")) return false;
            if (host.Contains("iphone") || host.Contains("ipad")) return true;
        }

        return false;
    }

    private static bool LooksLikeComputer(string host, string vend)
    {
        string[] hostMarkers =
        {
            "desktop", "laptop", "notebook", "macbook", "imac", "mac-mini", "win-", "windows", "ubuntu", "debian",
            "-pc", "pc-", "pc.", "linux"
        };
        if (hostMarkers.Any(host.Contains)) return true;

        string[] pcVendors =
        {
            "asustek", "micro-star", "giga-byte", "gigabyte", "asrock", "dell", "hewlett packard", "hp inc",
            "lenovo", "acer", "msi", "clevo", "medion", "system76", "framework"
        };
        if (pcVendors.Any(v => vend.Contains(v))) return true;

        if (vend.Contains("intel corporate") || vend.Contains("realtek semiconductor"))
        {
            // Сетевые карты ПК и ноутбуков; без имени хоста не берёмся утверждать.
            if (host.Length > 0 && !host.Contains("tv") && !host.Contains("phone")) return true;
        }

        return false;
    }
}
