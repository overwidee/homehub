using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace HomeHub.Agent;

public sealed record ScreenFrame(
    string MimeType,
    string ImageBase64,
    int Monitor,
    int Width,
    int Height,
    int SourceWidth,
    int SourceHeight,
    DateTime CapturedAtUtc);

public static class ScreenCapture
{
    private static readonly ImageCodecInfo? JpegEncoder =
        ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);

    public static List<AgentMonitorInfo> GetMonitors()
    {
        var result = new List<AgentMonitorInfo>();
        try
        {
            var screens = Screen.AllScreens;
            for (var i = 0; i < screens.Length; i++)
            {
                var screen = screens[i];
                result.Add(new AgentMonitorInfo
                {
                    Index = i,
                    Name = string.IsNullOrWhiteSpace(screen.DeviceName) ? $"Экран {i + 1}" : screen.DeviceName!,
                    X = screen.Bounds.X,
                    Y = screen.Bounds.Y,
                    Width = screen.Bounds.Width,
                    Height = screen.Bounds.Height,
                    Primary = screen.Primary
                });
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"Не удалось получить список мониторов: {ex.Message}");
        }

        if (result.Count == 0)
        {
            try
            {
                var virtualScreen = SystemInformation.VirtualScreen;
                if (virtualScreen.Width > 0 && virtualScreen.Height > 0)
                {
                    result.Add(new AgentMonitorInfo
                    {
                        Index = 0,
                        Name = "Экран",
                        X = virtualScreen.X,
                        Y = virtualScreen.Y,
                        Width = virtualScreen.Width,
                        Height = virtualScreen.Height,
                        Primary = true
                    });
                }
            }
            catch
            {
                // Список мониторов не критичен для работы агента.
            }
        }
        return result;
    }

    /// <summary>
    /// Снимок экрана: monitor = -1 — все мониторы (виртуальный рабочий стол), иначе индекс монитора.
    /// Изображение масштабируется до maxWidth и кодируется в JPEG.
    /// </summary>
    public static ScreenFrame Capture(int monitor, int maxWidth, int quality)
    {
        monitor = Math.Clamp(monitor, -1, 32);
        maxWidth = Math.Clamp(maxWidth, 320, 1600);
        quality = Math.Clamp(quality, 30, 80);

        Rectangle bounds;
        var selectedMonitor = monitor;
        try
        {
            var screens = Screen.AllScreens;
            if (monitor >= 0 && monitor < screens.Length)
            {
                bounds = screens[monitor].Bounds;
            }
            else
            {
                bounds = SystemInformation.VirtualScreen;
                selectedMonitor = -1;
            }
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Не удалось определить экран: {ex.Message}");
        }

        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            throw new InvalidOperationException("Не удалось определить размер экрана");
        }

        var scale = Math.Min(1.0, (double)maxWidth / bounds.Width);
        var outWidth = Math.Max(1, (int)Math.Round(bounds.Width * scale));
        var outHeight = Math.Max(1, (int)Math.Round(bounds.Height * scale));

        try
        {
            using var full = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb);
            using (var graphics = Graphics.FromImage(full))
            {
                graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
            }

            using var output = new Bitmap(outWidth, outHeight, PixelFormat.Format24bppRgb);
            using (var graphics = Graphics.FromImage(output))
            {
                graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.CompositingQuality = CompositingQuality.HighSpeed;
                graphics.DrawImage(full, new Rectangle(0, 0, outWidth, outHeight),
                    new Rectangle(0, 0, bounds.Width, bounds.Height), GraphicsUnit.Pixel);
            }

            using var ms = new MemoryStream();
            SaveJpeg(output, ms, quality);
            return new ScreenFrame(
                "image/jpeg",
                Convert.ToBase64String(ms.ToArray()),
                selectedMonitor,
                outWidth,
                outHeight,
                bounds.Width,
                bounds.Height,
                DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Не удалось захватить экран: {ex.Message}");
        }
    }

    private static void SaveJpeg(Bitmap bitmap, Stream stream, int quality)
    {
        if (JpegEncoder == null)
        {
            bitmap.Save(stream, ImageFormat.Jpeg);
            return;
        }

        using var parameters = new EncoderParameters(1);
        parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality);
        bitmap.Save(stream, JpegEncoder, parameters);
    }
}
