using System.Text;
using System.Text.Json;
using System.Windows.Forms;

namespace HomeHub.Agent;

internal static class Program
{
    private const string Version = "0.2.0";

    [STAThread]
    private static int Main(string[] args)
    {
        string? configPath = null;
        var dryRun = false;
        var noDiscovery = false;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--config":
                    if (i + 1 < args.Length) configPath = args[++i];
                    break;
                case "--dry-run":
                    dryRun = true;
                    break;
                case "--no-discovery":
                    noDiscovery = true;
                    break;
            }
        }

        configPath ??= Path.Combine(AppContext.BaseDirectory, "agent.json");
        AgentConfig config;
        try
        {
            config = LoadOrCreateConfig(configPath);
        }
        catch (Exception ex)
        {
            Log.Error($"Не удалось загрузить конфигурацию {configPath}: {ex.Message}");
            ShowError($"Не удалось загрузить конфигурацию агента:\n{configPath}\n\n{ex.Message}");
            return 1;
        }

        if (!Uri.TryCreate(config.HubUrl, UriKind.Absolute, out _))
        {
            Log.Error($"Некорректный hubUrl в {configPath}: {config.HubUrl}");
            ShowError($"Некорректный адрес хаба в agent.json:\n{config.HubUrl}");
            return 1;
        }

        // Переопределения командной строки не записываются в agent.json.
        if (dryRun) config.DryRun = true;
        if (noDiscovery) config.EnableDiscovery = false;

        using var mutex = new Mutex(true, @"Local\HomeHub.Agent", out var isFirstInstance);
        if (!isFirstInstance)
        {
            Log.Warn("Агент HomeHub уже запущен в этом сеансе Windows");
            return 2;
        }

        var pcName = string.IsNullOrWhiteSpace(config.PcName) ? Environment.MachineName : config.PcName;
        Log.Info($"HomeHub Agent {Version} (трей)");
        Log.Info($"ПК: {pcName} (id {config.PcId})");
        Log.Info($"Хаб: {config.HubUrl}");
        Log.Info($"Конфигурация: {configPath}");
        if (config.DryRun)
        {
            Log.Warn("Включён режим dry-run: команды управления только пишутся в лог");
        }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var catalog = new AppCatalog(config);
        using var cts = new CancellationTokenSource();
        var runtime = new AgentRuntime(config, catalog);
        var runtimeTask = Task.Run(() => runtime.RunAsync(cts.Token));

        using var tray = new TrayApplicationContext(configPath, runtime, runtimeTask, cts, pcName);
        Application.Run(tray);

        try { cts.Cancel(); } catch { }
        try { runtimeTask.Wait(TimeSpan.FromSeconds(2)); } catch { }
        Log.Info("Агент остановлен");
        return 0;
    }

    private static AgentConfig LoadOrCreateConfig(string path)
    {
        if (File.Exists(path))
        {
            var json = File.ReadAllText(path);
            var existing = JsonSerializer.Deserialize<AgentConfig>(json, JsonDefaults.ConfigOptions)
                ?? throw new InvalidOperationException("Пустой файл конфигурации");
            existing.Apps ??= new();
            var changed = false;
            if (string.IsNullOrWhiteSpace(existing.PcId))
            {
                existing.PcId = Guid.NewGuid().ToString("N");
                changed = true;
            }
            if (existing.ScanIntervalSeconds < 10) existing.ScanIntervalSeconds = 45;
            if (existing.DiscoveryPort is <= 0 or > 65535) existing.DiscoveryPort = 47820;
            if (changed) SaveConfig(path, existing);
            return existing;
        }

        var config = new AgentConfig
        {
            PcId = Guid.NewGuid().ToString("N"),
            Apps = AppCatalog.BuildDefaults()
        };
        SaveConfig(path, config);
        Log.Ok($"Создан файл конфигурации: {path}");
        return config;
    }

    private static void SaveConfig(string path, AgentConfig config)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
        var json = JsonSerializer.Serialize(config, JsonDefaults.ConfigOptions);
        File.WriteAllText(path, json, new UTF8Encoding(false));
    }

    private static void ShowError(string message)
    {
        try
        {
            MessageBox.Show(message, "HomeHub Agent", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch
        {
            // Если показать окно невозможно, ошибка уже записана в лог.
        }
    }
}
