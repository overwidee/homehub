using NAudio.CoreAudioApi;

namespace HomeHub.Agent;

public static class AudioControl
{
    public static (double? Volume, bool? Muted) TryGetVolume()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            var endpoint = device.AudioEndpointVolume;
            return (Math.Round(endpoint.MasterVolumeLevelScalar * 100.0), endpoint.Mute);
        }
        catch
        {
            return (null, null);
        }
    }

    public static void SetVolume(int level)
    {
        level = Math.Clamp(level, 0, 100);
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        device.AudioEndpointVolume.MasterVolumeLevelScalar = level / 100f;
    }

    public static void SetMute(bool muted)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        device.AudioEndpointVolume.Mute = muted;
    }

    public static bool ToggleMute()
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        var endpoint = device.AudioEndpointVolume;
        endpoint.Mute = !endpoint.Mute;
        return endpoint.Mute;
    }
}
