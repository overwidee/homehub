using System.Text;

namespace HomeHub.Agent;

public static class Log
{
    private static readonly object Sync = new();

    public static string LogDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HomeHub");

    public static string LogPath { get; } = Path.Combine(LogDirectory, "agent.log");

    public static void Info(string message) => Write("INFO ", message);
    public static void Ok(string message) => Write("OK   ", message);
    public static void Warn(string message) => Write("WARN ", message);
    public static void Error(string message) => Write("ERROR", message);

    private static void Write(string level, string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}";
        lock (Sync)
        {
            // Агент работает как WinExe в трее, консоли нет — пишем в файл.
            // Console оставляем только для отладочного запуска из консоли.
            try
            {
                if (Console.IsOutputRedirected || Environment.UserInteractive)
                {
                    // В WinExe без консоли Console.WriteLine безопасно игнорируется;
                    // не используем цвета, чтобы не зависеть от наличия консольного буфера.
                    Console.WriteLine(line);
                }
            }
            catch
            {
            }

            try
            {
                Directory.CreateDirectory(LogDirectory);
                var info = new FileInfo(LogPath);
                if (info.Exists && info.Length > 2 * 1024 * 1024)
                {
                    File.Move(LogPath, LogPath + ".old", overwrite: true);
                }
                File.AppendAllText(LogPath, line + Environment.NewLine, new UTF8Encoding(false));
            }
            catch
            {
                // Логирование не должно ронять агент.
            }
        }
    }
}
