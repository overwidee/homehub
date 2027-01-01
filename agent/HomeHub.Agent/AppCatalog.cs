using System.Diagnostics;
using System.Text.Json;

namespace HomeHub.Agent;

public sealed class AppCatalog
{
    private static readonly HashSet<string> ProtectedProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer", "winlogon", "csrss", "wininit", "services", "lsass", "smss",
        "system", "idle", "dwm", "svchost", "fontdrvhost", "sihost", "taskhostw", "conhost", "runtimebroker"
    };

    private readonly AgentConfig _config;

    public AppCatalog(AgentConfig config)
    {
        _config = config;
    }

    public List<AgentAppInfo> GetStates()
    {
        return _config.Apps
            .Where(a => !string.IsNullOrWhiteSpace(a.Id))
            .Select(a => new AgentAppInfo
            {
                Id = a.Id,
                Name = string.IsNullOrWhiteSpace(a.Name) ? a.Id : a.Name,
                Process = ProcessName(a),
                Running = IsRunning(ProcessName(a))
            })
            .ToList();
    }

    public object Launch(string appId)
    {
        var app = Find(appId);
        var path = app.Path?.Trim() ?? "";
        if (string.IsNullOrEmpty(path))
        {
            throw new InvalidOperationException($"Для приложения «{app.Name}» не указан путь");
        }

        if (Path.IsPathRooted(path) && !File.Exists(path))
        {
            throw new InvalidOperationException($"Файл не найден: {path}");
        }

        var psi = new ProcessStartInfo
        {
            FileName = path,
            Arguments = app.Arguments ?? "",
            UseShellExecute = true
        };
        var process = Process.Start(psi);
        if (process == null)
        {
            throw new InvalidOperationException($"Не удалось запустить «{app.Name}»");
        }
        return new { appId = app.Id, pid = process.Id };
    }

    public async Task<object> CloseAsync(string appId)
    {
        var app = Find(appId);
        var name = ProcessName(app);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException($"Для приложения «{app.Name}» не указано имя процесса");
        }
        if (ProtectedProcesses.Contains(name))
        {
            throw new InvalidOperationException($"Закрытие системного процесса «{name}» запрещено");
        }

        var processes = Process.GetProcessesByName(name)
            .Where(p => !p.HasExited)
            .ToList();
        var total = processes.Count;
        if (total == 0)
        {
            return new { appId = app.Id, closed = 0, killed = 0, message = "Приложение не запущено" };
        }

        foreach (var p in processes)
        {
            try
            {
                if (p.MainWindowHandle != IntPtr.Zero)
                {
                    p.CloseMainWindow();
                }
            }
            catch
            {
                // Попробуем завершить ниже.
            }
        }

        await Task.Delay(1500);
        var killed = 0;
        foreach (var p in processes)
        {
            try
            {
                if (!p.HasExited)
                {
                    p.Kill(entireProcessTree: true);
                    killed++;
                }
            }
            catch
            {
                // Процесс уже завершился или нет прав.
            }
            finally
            {
                p.Dispose();
            }
        }

        return new { appId = app.Id, closed = total - killed, killed };
    }

    private AppConfig Find(string appId)
    {
        var app = _config.Apps.FirstOrDefault(a => string.Equals(a.Id, appId, StringComparison.OrdinalIgnoreCase));
        if (app == null)
        {
            throw new InvalidOperationException($"Приложение «{appId}» не настроено в agent.json");
        }
        return app;
    }

    private static string ProcessName(AppConfig app)
    {
        var raw = !string.IsNullOrWhiteSpace(app.Process) ? app.Process! : app.Path;
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var fileName = raw.Replace('/', '\\');
        var idx = fileName.LastIndexOf('\\');
        if (idx >= 0) fileName = fileName[(idx + 1)..];
        if (fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            fileName = fileName[..^4];
        }
        return fileName.Trim();
    }

    public static bool IsRunning(string processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return false;
        try
        {
            var processes = Process.GetProcessesByName(processName);
            var running = processes.Any(p =>
            {
                try { return !p.HasExited; }
                catch { return false; }
            });
            foreach (var p in processes) p.Dispose();
            return running;
        }
        catch
        {
            return false;
        }
    }

    public static List<AppConfig> BuildDefaults()
    {
        var apps = new List<AppConfig>
        {
            new() { Id = "notepad", Name = "Блокнот", Path = "notepad.exe", Process = "notepad" }
        };

        AddIfExists(apps, "chrome", "Google Chrome", "chrome",
            Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\Google\Chrome\Application\chrome.exe"),
            Environment.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\Google\Chrome\Application\chrome.exe"),
            Environment.ExpandEnvironmentVariables(@"%LOCALAPPDATA%\Google\Chrome\Application\chrome.exe"));
        AddIfExists(apps, "edge", "Microsoft Edge", "msedge",
            Environment.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe"),
            Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\Microsoft\Edge\Application\msedge.exe"));
        AddIfExists(apps, "steam", "Steam", "steam",
            Environment.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\Steam\steam.exe"),
            Environment.ExpandEnvironmentVariables(@"%ProgramFiles%\Steam\steam.exe"));
        AddIfExists(apps, "telegram", "Telegram", "Telegram",
            Environment.ExpandEnvironmentVariables(@"%APPDATA%\Telegram Desktop\Telegram.exe"));

        return apps;
    }

    private static void AddIfExists(List<AppConfig> apps, string id, string name, string process, params string[] candidates)
    {
        var found = candidates.FirstOrDefault(File.Exists);
        if (found != null)
        {
            apps.Add(new AppConfig { Id = id, Name = name, Path = found, Process = process });
        }
    }
}
