using System.IO;
using System.Text;

namespace DesktopTCPet.Services;

/// <summary>
/// Provides the built-in music. A user can drop their own track into the DefaultMusic folder
/// to replace it. The generated pad loops seamlessly: every frequency fits a whole number of
/// cycles into the loop length.
/// </summary>
public static class DefaultMusicService
{
    private static readonly string[] SupportedExtensions = [".mp3", ".wav", ".wma", ".aac", ".m4a"];
    private static readonly object Gate = new();

    public static string DefaultMusicFolder => Path.Combine(PetStateStore.AppFolder, "DefaultMusic");

    private static string PadPath => Path.Combine(PetStateStore.AppFolder, "default-meditation-v2.wav");

    private static string ChimePath => Path.Combine(PetStateStore.AppFolder, "chime-v1.wav");

    /// <summary>Generate the files ahead of time so the first meditation starts instantly.</summary>
    public static void Warm()
    {
        try
        {
            GetOrCreateDefaultTrack();
            GetOrCreateChime();
        }
        catch (Exception)
        {
        }
    }

    public static string GetOrCreateDefaultTrack()
    {
        lock (Gate)
        {
            Directory.CreateDirectory(DefaultMusicFolder);

            string? userTrack = Directory
                .EnumerateFiles(DefaultMusicFolder)
                .Where(path => SupportedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();

            if (userTrack is not null)
            {
                return userTrack;
            }

            if (!File.Exists(PadPath))
            {
                WritePad(PadPath);
            }

            return PadPath;
        }
    }

    public static string GetOrCreateChime()
    {
        lock (Gate)
        {
            if (!File.Exists(ChimePath))
            {
                WriteChime(ChimePath);
            }

            return ChimePath;
        }
    }

    private static void WritePad(string path)
    {
        const int sampleRate = 22050;
        const int seconds = 180;
        int count = sampleRate * seconds;
        var samples = new short[count];

        // Snap every frequency to a whole number of cycles over the loop.
        static double Snap(double hz) => Math.Round(hz * seconds) / seconds;

        double root = Snap(136.1);       // "Om" tone
        double chorus = Snap(136.3);     // slow, gentle beating against the root
        double fifth = Snap(204.15);
        double octave = Snap(272.2);
        double air = Snap(408.3);
        double swellA = Snap(1 / 12.0);
        double swellB = Snap(1 / 20.0);
        double swellC = Snap(1 / 30.0);

        const double tau = Math.PI * 2;
        for (int i = 0; i < count; i++)
        {
            double t = i / (double)sampleRate;
            double a = 0.5 + 0.5 * Math.Sin(tau * swellA * t);
            double b = 0.5 + 0.5 * Math.Sin(tau * swellB * t + 1.3);
            double c = 0.5 + 0.5 * Math.Sin(tau * swellC * t + 2.1);

            double v =
                Math.Sin(tau * root * t) * 0.30 +
                Math.Sin(tau * chorus * t) * 0.14 +
                Math.Sin(tau * fifth * t) * (0.08 + 0.10 * b) +
                Math.Sin(tau * octave * t) * (0.04 + 0.08 * c) +
                Math.Sin(tau * air * t) * (0.01 + 0.03 * a);

            double swell = 0.78 + 0.22 * a;
            samples[i] = (short)(Math.Clamp(v * swell, -1, 1) * short.MaxValue * 0.42);
        }

        WriteWav(path, sampleRate, samples);
    }

    private static void WriteChime(string path)
    {
        const int sampleRate = 44100;
        const double seconds = 4.5;
        int count = (int)(sampleRate * seconds);
        var samples = new short[count];

        // A soft singing-bowl: slightly inharmonic partials with long, different decays.
        (double Ratio, double Amp, double Decay)[] partials =
        [
            (1.0, 1.0, 0.9),
            (2.71, 0.45, 1.6),
            (4.95, 0.18, 2.6),
            (7.6, 0.06, 3.8),
        ];
        const double fundamental = 432;
        const double tau = Math.PI * 2;

        for (int i = 0; i < count; i++)
        {
            double t = i / (double)sampleRate;
            double attack = Math.Min(1, t / 0.012);
            double v = 0;
            foreach ((double ratio, double amp, double decay) in partials)
            {
                double wobble = 1 + 0.002 * Math.Sin(tau * 3 * t);
                v += Math.Sin(tau * fundamental * ratio * wobble * t) * amp * Math.Exp(-decay * t);
            }

            samples[i] = (short)(Math.Clamp(v * attack * 0.5, -1, 1) * short.MaxValue * 0.6);
        }

        WriteWav(path, sampleRate, samples);
    }

    private static void WriteWav(string path, int sampleRate, short[] samples)
    {
        const short channels = 1;
        const short bitsPerSample = 16;
        int dataLength = samples.Length * channels * bitsPerSample / 8;

        string temp = path + ".tmp";
        using (var stream = File.Create(temp))
        using (var writer = new BinaryWriter(stream, Encoding.ASCII))
        {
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
            foreach (short sample in samples)
            {
                writer.Write(sample);
            }
        }

        File.Move(temp, path, overwrite: true);
    }
}
