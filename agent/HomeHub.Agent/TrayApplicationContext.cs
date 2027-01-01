using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace HomeHub.Agent;

/// <summary>
/// Иконка агента в системном трее. Консольного окна и кнопки на панели задач нет.
/// </summary>
public sealed class TrayApplicationContext : ApplicationContext
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private readonly AgentRuntime _runtime;
    private readonly Task _runtimeTask;
    private readonly CancellationTokenSource _cts;
    private readonly string _configPath;
    private readonly string _pcName;
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _statusItem;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly Icon _iconConnected;
    private readonly Icon _iconDisconnected;
    private bool? _lastConnected;
    private bool _balloonShown;

    public TrayApplicationContext(
        string configPath,
        AgentRuntime runtime,
        Task runtimeTask,
        CancellationTokenSource cts,
        string pcName)
    {
        _configPath = configPath;
        _runtime = runtime;
        _runtimeTask = runtimeTask;
        _cts = cts;
        _pcName = pcName;

        _iconConnected = CreateStatusIcon(true);
        _iconDisconnected = CreateStatusIcon(false);

        _menu = new ContextMenuStrip();
        _statusItem = new ToolStripMenuItem("Хаб: подключение…") { Enabled = false };

        var logItem = new ToolStripMenuItem("Открыть лог");
        logItem.Click += (_, _) => OpenInNotepad(Log.LogPath);

        var configItem = new ToolStripMenuItem("Открыть agent.json");
        configItem.Click += (_, _) => OpenInNotepad(_configPath);

        var folderItem = new ToolStripMenuItem("Открыть папку агента");
        folderItem.Click += (_, _) => OpenAgentFolder();

        var exitItem = new ToolStripMenuItem("Выход");
        exitItem.Click += (_, _) => ExitApplication();

        _menu.Items.AddRange(new ToolStripItem[]
        {
            _statusItem,
            new ToolStripSeparator(),
            logItem,
            configItem,
            folderItem,
            new ToolStripSeparator(),
            exitItem
        });

        _notifyIcon = new NotifyIcon
        {
            Icon = _iconDisconnected,
            Text = BuildTooltip(false),
            Visible = true,
            ContextMenuStrip = _menu
        };
        _notifyIcon.DoubleClick += (_, _) => OpenInNotepad(Log.LogPath);
        _notifyIcon.BalloonTipClicked += (_, _) => OpenInNotepad(Log.LogPath);

        _timer = new System.Windows.Forms.Timer { Interval = 1500 };
        _timer.Tick += (_, _) => UpdateStatus();
        _timer.Start();

        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var connected = _runtime.IsHubConnected;

        if (_lastConnected == null || _lastConnected != connected)
        {
            _lastConnected = connected;
            _notifyIcon.Icon = connected ? _iconConnected : _iconDisconnected;
            _statusItem.Text = connected ? "Хаб: подключён" : "Хаб: недоступен — проверьте лог";
            _notifyIcon.Text = BuildTooltip(connected);

            if (!_balloonShown)
            {
                _balloonShown = true;
                _notifyIcon.ShowBalloonTip(3000, "HomeHub Agent",
                    "Агент запущен в трее. Правый клик по иконке — меню, двойной клик — лог.",
                    ToolTipIcon.Info);
            }
        }
    }

    private string BuildTooltip(bool connected)
    {
        var text = $"HomeHub: {_pcName} — {(connected ? "хаб подключён" : "хаб недоступен")}";
        return text.Length <= 63 ? text : text[..60] + "…";
    }

    private void OpenInNotepad(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                Log.Warn($"Файл ещё не создан: {path}");
                return;
            }
            Process.Start(new ProcessStartInfo("notepad.exe", $"\"{path}\"")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось открыть {path}: {ex.Message}");
        }
    }

    private void OpenAgentFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_configPath}\"")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось открыть папку агента: {ex.Message}");
        }
    }

    private void ExitApplication()
    {
        _timer.Stop();
        try { _cts.Cancel(); } catch { }
        try { _runtimeTask.Wait(TimeSpan.FromSeconds(2)); } catch { }
        _notifyIcon.Visible = false;
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _menu.Dispose();
            _iconConnected.Dispose();
            _iconDisconnected.Dispose();
        }
        base.Dispose(disposing);
    }

    private static Icon CreateStatusIcon(bool connected)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var background = new SolidBrush(Color.FromArgb(37, 99, 235));
            g.FillEllipse(background, 1, 1, 30, 30);

            using var white = new SolidBrush(Color.White);
            g.FillRectangle(white, 7, 9, 18, 12);       // монитор
            g.FillRectangle(white, 14, 22, 4, 4);       // ножка
            g.FillRectangle(white, 10, 25, 12, 2);      // подставка

            using var dotBrush = new SolidBrush(connected ? Color.FromArgb(34, 197, 94) : Color.FromArgb(239, 68, 68));
            g.FillEllipse(dotBrush, 20, 20, 10, 10);
            using var dotBorder = new Pen(Color.White, 2);
            g.DrawEllipse(dotBorder, 20, 20, 10, 10);
        }

        var handle = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(handle);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }
}
