using System.IO;
using System.Text;

namespace DesktopTCPet.Services;

public static class DefaultMusicService
{
    private static readonly string[] SupportedExtensions = [".mp3", ".wav", ".wma", ".aac", ".m4a"];

    public static string DefaultMusicFolder
    {
        get
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(appData, "DesktopTCPet", "DefaultMusic");
        }
    }

    public static string GetOrCreateDefaultTrack()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string appFolder = Path.Combine(appData, "DesktopTCPet");
        Directory.CreateDirectory(appFolder);
        Directory.CreateDirectory(DefaultMusicFolder);

        string? userTrack = Directory
            .EnumerateFiles(DefaultMusicFolder)
            .FirstOrDefault(path => SupportedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase));

        if (userTrack is not null)
        {
            return userTrack;
        }

        string path = Path.Combine(appFolder, "default-meditation.mp3");
        if (!File.Exists(path))
        {
            WriteMeditationWav(path);
        }

        return path;
    }

    private static void WriteMeditationWav(string path)
    {
        const int sampleRate = 44100;
        const int seconds = 60;
        const short channels = 1;
        const short bitsPerSample = 16;
        int sampleCount = sampleRate * seconds;
        int dataLength = sampleCount * channels * bitsPerSample / 8;

        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream, Encoding.ASCII);

        writer.Write("RIFF"u8.ToArray());
        writer.Write(36 + dataLength);
        writer.Write("WAVE"u8.ToArray());
        writer.Write("fmt "u8.ToArray());
        writer.Write(16);
        writer.Write((short)1);
        writer.Write(channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * channels * bitsPerSample / 8);
        writer.Write((short)(channels * bitsPerSample / 8));
        writer.Write(bitsPerSample);
        writer.Write("data"u8.ToArray());
        writer.Write(dataLength);

        for (int i = 0; i < sampleCount; i++)
        {
            double t = i / (double)sampleRate;
            double fadeIn = Math.Min(1, t / 4);
            double fadeOut = Math.Min(1, (seconds - t) / 5);
            double envelope = Math.Min(fadeIn, fadeOut);
            double breath = 0.58 + Math.Sin(t * Math.PI / 4) * 0.22;
            double tone =
                Math.Sin(2 * Math.PI * 136.10 * t) * 0.28 +
                Math.Sin(2 * Math.PI * 204.15 * t) * 0.18 +
                Math.Sin(2 * Math.PI * 272.20 * t) * 0.10;
            double shimmer = Math.Sin(2 * Math.PI * 544.40 * t + Math.Sin(t * 0.7) * 0.8) * 0.035;
            short sample = (short)(Math.Clamp((tone + shimmer) * breath * envelope, -1, 1) * short.MaxValue * 0.36);
            writer.Write(sample);
        }
    }
}
