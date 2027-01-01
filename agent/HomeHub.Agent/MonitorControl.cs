using System.ComponentModel;
using System.Runtime.InteropServices;

namespace HomeHub.Agent;

public static class MonitorControl
{
    private const int WmSysCommand = 0x0112;
    private const int ScMonitorPower = 0xF170;
    private const uint SmtoAbortIfHung = 0x0002;
    private static readonly IntPtr HwndBroadcast = new(0xffff);
    private const byte VcpPowerMode = 0xD6;

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr lprcMonitor, IntPtr dwData);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PhysicalMonitor
    {
        public IntPtr Handle;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint count, [Out] PhysicalMonitor[] monitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool SetVCPFeature(IntPtr hMonitor, byte vcpCode, uint newValue);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool DestroyPhysicalMonitors(uint count, [In] PhysicalMonitor[] monitors);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);

    public static (int Total, int DdcOk) DisplayOff()
    {
        SendMonitorPowerBroadcast(2); // SC_MONITORPOWER: выключить
        var (total, ok) = SetDdcPower(on: false);
        return (total, ok);
    }

    public static (int Total, int DdcOk) DisplayOn()
    {
        var (total, ok) = SetDdcPower(on: true);
        SendMonitorPowerBroadcast(-1); // SC_MONITORPOWER: включить (работает не на всех драйверах)
        if (total > 0 && ok == 0)
        {
            throw new InvalidOperationException(
                "Монитор не принял команду DDC/CI. Включите его кнопкой или включите DDC/CI в меню монитора.");
        }
        return (total, ok);
    }

    private static void SendMonitorPowerBroadcast(int state)
    {
        try
        {
            SendMessageTimeout(HwndBroadcast, WmSysCommand, new IntPtr(ScMonitorPower), new IntPtr(state),
                SmtoAbortIfHung, 1000, out _);
        }
        catch
        {
            // Не критично: DDC/CI попробуем отдельно.
        }
    }

    private static (int Total, int DdcOk) SetDdcPower(bool on)
    {
        var monitorHandles = new List<IntPtr>();
        MonitorEnumProc callback = (hMonitor, _, _, _) =>
        {
            monitorHandles.Add(hMonitor);
            return true;
        };

        try
        {
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
            GC.KeepAlive(callback);

            var total = 0;
            var ok = 0;
            foreach (var hMonitor in monitorHandles)
            {
                if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var count) || count == 0) continue;
                var physical = new PhysicalMonitor[count];
                if (!GetPhysicalMonitorsFromHMONITOR(hMonitor, count, physical)) continue;

                try
                {
                    foreach (var monitor in physical)
                    {
                        total++;
                        // VCP 0xD6: 1 = On, 4 = Off (DPMS).
                        if (SetVCPFeature(monitor.Handle, VcpPowerMode, on ? 1u : 4u))
                        {
                            ok++;
                        }
                    }
                }
                finally
                {
                    DestroyPhysicalMonitors(count, physical);
                }
            }
            return (total, ok);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return (0, 0);
        }
    }
}
