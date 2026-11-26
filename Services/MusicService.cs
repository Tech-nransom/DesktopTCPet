using System.IO;
using System.Windows.Media;

namespace DesktopTCPet.Services;

/// <summary>
/// Looping music with smooth fades. Every play/pause/stop bumps a version number, so a fade that
/// is still running from an earlier session quietly gives up instead of stopping new music.
/// </summary>
public sealed class MusicService
{
    private const double Volume = 0.45;
    private readonly MediaPlayer _player = new();
    private readonly MediaPlayer _chime = new();
    private int _version;
    private string? _currentPath;

    public MusicService()
    {
        _player.MediaEnded += (_, _) =>
        {
            _player.Position = TimeSpan.Zero;
            _player.Play();
        };
        _player.MediaFailed += (_, _) => OnFailed();
    }

    public bool IsPlaying { get; private set; }

    public bool IsPaused { get; private set; }

    /// <summary>Raised with a message key when playback fails (and what was done about it).</summary>
    public event Action<string>? Problem;

    /// <param name="path">A custom track, or null for the default music.</param>
    public void Play(string? path, double fadeInSeconds = 2.5)
    {
        int version = ++_version;
        string? resolved = path;
        if (string.IsNullOrWhiteSpace(resolved) || !File.Exists(resolved))
        {
            if (!string.IsNullOrWhiteSpace(path))
            {
                Problem?.Invoke("music_fallback");
            }

            resolved = DefaultMusicService.GetOrCreateDefaultTrack();
        }

        _currentPath = resolved;
        _player.Open(new Uri(resolved));
        _player.Volume = 0;
        _player.Play();
        IsPlaying = true;
        IsPaused = false;
        _ = RampAsync(0, Volume, fadeInSeconds, version);
    }

    public void Pause()
    {
        if (!IsPlaying)
        {
            return;
        }

        _version++;
        _player.Pause();
        _player.Volume = Volume;
        IsPlaying = false;
        IsPaused = true;
    }

    public void Resume()
    {
        if (!IsPaused)
        {
            return;
        }

        int version = ++_version;
        _player.Volume = 0;
        _player.Play();
        IsPlaying = true;
        IsPaused = false;
        _ = RampAsync(0, Volume, 1, version);
    }

    public async Task FadeOutAsync(double seconds = 5)
    {
        if (!IsPlaying && !IsPaused)
        {
            return;
        }

        int version = ++_version;
        if (IsPlaying && seconds > 0)
        {
            await RampAsync(_player.Volume, 0, seconds, version);
        }

        if (version != _version)
        {
            return;
        }

        _player.Stop();
        _player.Close();
        IsPlaying = false;
        IsPaused = false;
    }

    public void PlayChime(double volume = 0.5)
    {
        try
        {
            _chime.Open(new Uri(DefaultMusicService.GetOrCreateChime()));
            _chime.Volume = volume;
            _chime.Play();
        }
        catch (Exception)
        {
        }
    }

    private void OnFailed()
    {
        int version = ++_version;
        string defaultTrack = DefaultMusicService.GetOrCreateDefaultTrack();
        if (!string.Equals(_currentPath, defaultTrack, StringComparison.OrdinalIgnoreCase))
        {
            Problem?.Invoke("music_fallback");
            _currentPath = defaultTrack;
            _player.Open(new Uri(defaultTrack));
            _player.Volume = 0;
            _player.Play();
            _ = RampAsync(0, Volume, 2, version);
            return;
        }

        IsPlaying = false;
        IsPaused = false;
        Problem?.Invoke("music_failed");
    }

    private async Task RampAsync(double from, double to, double seconds, int version)
    {
        if (seconds <= 0)
        {
            _player.Volume = to;
            return;
        }

        const int stepMs = 40;
        int steps = Math.Max(1, (int)(seconds * 1000 / stepMs));
        for (int i = 1; i <= steps; i++)
        {
            await Task.Delay(stepMs);
            if (version != _version)
            {
                return;
            }

            // Ease so the fade sounds even to the ear.
            double p = i / (double)steps;
            double eased = p * p * (3 - 2 * p);
            _player.Volume = from + (to - from) * eased;
        }
    }
}
