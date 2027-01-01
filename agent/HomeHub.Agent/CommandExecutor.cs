using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace HomeHub.Agent;

public sealed class CommandExecutor
{
    private readonly AgentConfig _config;
    private readonly AppCatalog _catalog;
    private readonly Func<Task> _triggerScan;

    public static readonly string[] Capabilities =
    {
        "shutdown", "restart", "sleep", "lock", "displayOff", "displayOn",
        "volume", "mute", "toggleMute", "launch", "close", "wake", "screenshot"
    };

    [DllImport("powrprof.dll", SetLastError = true)]
    private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool LockWorkStation();

    public CommandExecutor(AgentConfig config, AppCatalog catalog, Func<Task> triggerScan)
    {
        _config = config;
        _catalog = catalog;
        _triggerScan = triggerScan;
    }

    public async Task<object?> ExecuteAsync(string action, JsonElement payload, CancellationToken ct)
    {
        switch (action.Trim().ToLowerInvariant())
        {
            case "shutdown":
                SchedulePower("/s /t 2 /f", "Выключение");
                return new { scheduled = true, delaySeconds = 2 };
            case "restart":
                SchedulePower("/r /t 2 /f", "Перезагрузка");
                return new { scheduled = true, delaySeconds = 2 };
            case "sleep":
                if (_config.DryRun)
                {
                    Log.Info("[dry-run] Сон ПК");
                    return new { scheduled = true, dryRun = true };
                }
                ScheduleSleep();
                return new { scheduled = true, delaySeconds = 1 };
            case "lock":
                if (_config.DryRun)
                {
                    Log.Info("[dry-run] Блокировка ПК");
                    return new { locked = true, dryRun = true };
                }
                if (!LockWorkStation())
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Не удалось заблокировать сеанс Windows");
                }
                return new { locked = true };
            case "displayoff":
                if (_config.DryRun)
                {
                    Log.Info("[dry-run] Выключение экрана");
                    return new { dryRun = true };
                }
                var off = MonitorControl.DisplayOff();
                return new { monitors = off.Total, ddcOk = off.DdcOk };
            case "displayon":
                if (_config.DryRun)
                {
                    Log.Info("[dry-run] Включение экрана");
                    return new { dryRun = true };
                }
                var on = MonitorControl.DisplayOn();
                return new { monitors = on.Total, ddcOk = on.DdcOk };
            case "volume":
                if (!TryGetInt(payload, "level", out var level))
                {
                    throw new InvalidOperationException("Не указан уровень громкости (level)");
                }
                level = Math.Clamp(level, 0, 100);
                if (_config.DryRun)
                {
                    Log.Info($"[dry-run] Громкость {level}%");
                    return new { volume = level, dryRun = true };
                }
                RunWithAudioErrors(() => AudioControl.SetVolume(level));
                return new { volume = level };
            case "mute":
                if (!TryGetBool(payload, "muted", out var muted))
                {
                    throw new InvalidOperationException("Не указан параметр muted");
                }
                if (_config.DryRun)
                {
                    Log.Info($"[dry-run] Mute={muted}");
                    return new { muted, dryRun = true };
                }
                RunWithAudioErrors(() => AudioControl.SetMute(muted));
                return new { muted };
            case "togglemute":
                if (_config.DryRun)
                {
                    Log.Info("[dry-run] Переключение mute");
                    return new { dryRun = true };
                }
                var nowMuted = false;
                RunWithAudioErrors(() => nowMuted = AudioControl.ToggleMute());
                return new { muted = nowMuted };
            case "launch":
                var launchId = RequireString(payload, "appId");
                if (_config.DryRun)
                {
                    Log.Info($"[dry-run] Запуск приложения {launchId}");
                    return new { appId = launchId, dryRun = true };
                }
                return _catalog.Launch(launchId);
            case "close":
                var closeId = RequireString(payload, "appId");
                if (_config.DryRun)
                {
                    Log.Info($"[dry-run] Закрытие приложения {closeId}");
                    return new { appId = closeId, dryRun = true };
                }
                return await _catalog.CloseAsync(closeId);
            case "wake":
                var mac = RequireString(payload, "mac");
                var ip = TryGetString(payload, "ip");
                if (_config.DryRun)
                {
                    Log.Info($"[dry-run] Wake-on-LAN {mac} {ip}");
                    return new { sent = 1, dryRun = true };
                }
                var sentTo = WakeOnLan.Send(mac, ip);
                return new { sent = sentTo.Count, targets = sentTo };
            case "screenshot":
                var monitor = -1;
                if (TryGetInt(payload, "monitor", out var requestedMonitor)) monitor = requestedMonitor;
                var width = 1280;
                if (TryGetInt(payload, "width", out var requestedWidth)) width = requestedWidth;
                var quality = 65;
                if (TryGetInt(payload, "quality", out var requestedQuality)) quality = requestedQuality;
                // Снимок экрана — операция только на чтение, поэтому не блокируется режимом dry-run.
                return ScreenCapture.Capture(monitor, width, quality);
            case "scan":
                _ = Task.Run(async () =>
                {
                    try { await _triggerScan(); }
                    catch (Exception ex) { Log.Warn($"Сканирование по запросу не удалось: {ex.Message}"); }
                });
                return new { started = true };
            default:
                throw new InvalidOperationException($"Неизвестное действие: {action}");
        }
    }

    private void SchedulePower(string arguments, string title)
    {
        if (_config.DryRun)
        {
            Log.Info($"[dry-run] {title}");
            return;
        }
        _ = Task.Run(async () =>
        {
            await Task.Delay(1200);
            try
            {
                Log.Info($"{title}: shutdown.exe {arguments}");
                Process.Start(new ProcessStartInfo("shutdown.exe", arguments)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }
            catch (Exception ex)
            {
                Log.Error($"{title} не выполнено: {ex.Message}");
            }
        });
    }

    private void ScheduleSleep()
    {
        _ = Task.Run(async () =>
        {
            await Task.Delay(1000);
            try
            {
                Log.Info("Перевод ПК в сон");
                if (!SetSuspendState(false, true, false))
                {
                    Log.Error($"Сон не выполнен: Win32 error {Marshal.GetLastWin32Error()}");
                }
            }
            catch (Exception ex)
            {
                Log.Error($"Сон не выполнен: {ex.Message}");
            }
        });
    }

    private static void RunWithAudioErrors(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Не удалось управлять звуком: {ex.Message}");
        }
    }

    private static bool TryGetProperty(JsonElement payload, string name, out JsonElement value)
    {
        if (payload.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in payload.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }
        value = default;
        return false;
    }

    private static string? TryGetString(JsonElement payload, string name)
    {
        if (!TryGetProperty(payload, name, out var value)) return null;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
    }

    private static string RequireString(JsonElement payload, string name)
    {
        var value = TryGetString(payload, name);
        if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException($"Не указан параметр {name}");
        return value.Trim();
    }

    private static bool TryGetInt(JsonElement payload, string name, out int value)
    {
        value = 0;
        if (!TryGetProperty(payload, name, out var element)) return false;
        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value)) return true;
        if (element.ValueKind == JsonValueKind.String && int.TryParse(element.GetString(), out value)) return true;
        return false;
    }

    private static bool TryGetBool(JsonElement payload, string name, out bool value)
    {
        value = false;
        if (!TryGetProperty(payload, name, out var element)) return false;
        if (element.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            value = element.GetBoolean();
            return true;
        }
        return false;
    }
}
