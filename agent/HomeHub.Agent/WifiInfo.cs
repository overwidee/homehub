using System.Runtime.InteropServices;
using System.Text;

namespace HomeHub.Agent;

/// <summary>
/// Текущее подключение Wi-Fi (SSID и BSSID) через нативный wlanapi.dll.
/// Работает без привязки к языку Windows, в отличие от разбора вывода netsh.
/// </summary>
public static class WifiInfo
{
    private const int WlanIntfOpcodeCurrentConnection = 7;

    [DllImport("wlanapi.dll")]
    private static extern uint WlanOpenHandle(uint clientVersion, IntPtr reserved, out uint negotiatedVersion, out IntPtr clientHandle);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanCloseHandle(IntPtr clientHandle, IntPtr reserved);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanEnumInterfaces(IntPtr clientHandle, IntPtr reserved, out IntPtr interfaceList);

    [DllImport("wlanapi.dll")]
    private static extern uint WlanQueryInterface(IntPtr clientHandle, ref Guid interfaceGuid, int opcode,
        IntPtr reserved, out int dataSize, out IntPtr data, out int opcodeValueType);

    [DllImport("wlanapi.dll")]
    private static extern void WlanFreeMemory(IntPtr memory);

    public static (string? Ssid, string? Bssid) TryGetCurrent()
    {
        IntPtr handle = IntPtr.Zero;
        IntPtr listPtr = IntPtr.Zero;
        try
        {
            if (WlanOpenHandle(2, IntPtr.Zero, out _, out handle) != 0 || handle == IntPtr.Zero)
            {
                return (null, null);
            }
            if (WlanEnumInterfaces(handle, IntPtr.Zero, out listPtr) != 0 || listPtr == IntPtr.Zero)
            {
                return (null, null);
            }

            var itemCount = Marshal.ReadInt32(listPtr, 0);
            // WLAN_INTERFACE_INFO_LIST: dwNumberOfItems (4), dwIndex (4), затем WLAN_INTERFACE_INFO[532]:
            // GUID (16) + описание (512) + состояние (4).
            for (var i = 0; i < itemCount; i++)
            {
                var itemPtr = IntPtr.Add(listPtr, 8 + i * 532);
                var guid = Marshal.PtrToStructure<Guid>(itemPtr);
                if (WlanQueryInterface(handle, ref guid, WlanIntfOpcodeCurrentConnection, IntPtr.Zero,
                        out var dataSize, out var dataPtr, out _) != 0 || dataPtr == IntPtr.Zero)
                {
                    continue;
                }

                try
                {
                    if (dataSize < 566) continue;
                    var buffer = new byte[dataSize];
                    Marshal.Copy(dataPtr, buffer, 0, dataSize);

                    // WLAN_CONNECTION_ATTRIBUTES (x86/x64):
                    // isState @0; wlanConnectionMode @4; strProfileName[256] @8..519;
                    // wlanAssociationAttributes @520: uSSIDLength @520, ucSSID[32] @524, bssType @556,
                    // dot11Bssid[6] @560.
                    var state = BitConverter.ToInt32(buffer, 0);
                    var ssidLength = Math.Clamp(BitConverter.ToInt32(buffer, 520), 0, 32);
                    if (state != 1 || ssidLength == 0) continue;

                    var ssid = Encoding.UTF8.GetString(buffer, 524, ssidLength).TrimEnd('\0');
                    var bssid = string.Join(":", Enumerable.Range(0, 6).Select(j => buffer[560 + j].ToString("X2")));
                    if (string.IsNullOrWhiteSpace(ssid)) continue;
                    return (ssid, bssid);
                }
                finally
                {
                    WlanFreeMemory(dataPtr);
                }
            }
        }
        catch
        {
            // Нет Wi-Fi адаптера или wlanapi недоступна.
        }
        finally
        {
            if (listPtr != IntPtr.Zero) WlanFreeMemory(listPtr);
            if (handle != IntPtr.Zero) WlanCloseHandle(handle, IntPtr.Zero);
        }
        return (null, null);
    }
}
