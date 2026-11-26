using System.IO;
using System.Media;

namespace DesktopTCPet.Services;

public enum Fx
{
    Pop,
    Gulp,
    Sparkle,
    Whoosh,
    Ting,
    Splash
}

/// <summary>
/// Small, soft sound effects, synthesised in memory (no files). Played through the Windows
/// sound API so they don't interrupt the meditation music.
/// </summary>
public static class SoundFx
{
    private const int Rate = 22050;
    private static readonly Dictionary<Fx, SoundPlayer> Players = [];
    private static readonly object Gate = new();

    public static bool Enabled { get; set; } = true;

    /// <summary>Build every effect ahead of time so the first one plays without delay.</summary>
    public static void Warm()
    {
        foreach (Fx fx in Enum.GetValues<Fx>())
        {
            try
            {
                Get(fx);
            }
            catch (Exception)
            {
            }
        }
    }

    public static void Play(Fx fx)
    {
        if (!Enabled)
        {
            return;
        }

        try
        {
            Get(fx).Play();
        }
        catch (Exception)
        {
        }
    }

    private static SoundPlayer Get(Fx fx)
    {
        lock (Gate)
        {
            if (!Players.TryGetValue(fx, out SoundPlayer? player))
            {
                player = new SoundPlayer(new MemoryStream(ToWav(Render(fx))));
                player.Load();
                Players[fx] = player;
            }

            return player;
        }
    }

    private static float[] Render(Fx fx) => fx switch
    {
        Fx.Pop => Pop(),
        Fx.Gulp => Gulp(),
        Fx.Sparkle => Sparkle(),
        Fx.Whoosh => Whoosh(),
        Fx.Ting => Ting(),
        _ => Splash()
    };

    private const double Tau = Math.PI * 2;

    /// <summary>A light bubble "pop", rising in pitch.</summary>
    private static float[] Pop()
    {
        var s = new float[(int)(Rate * 0.16)];
        double phase = 0;
        for (int i = 0; i < s.Length; i++)
        {
            double t = i / (double)Rate;
            double f = 520 + 900 * (t / 0.16);
            phase += Tau * f / Rate;
            double env = Math.Min(1, t / 0.004) * Math.Exp(-t * 28);
            s[i] = (float)(Math.Sin(phase) * env * 0.5);
        }

        return s;
    }

    /// <summary>A soft, round "glug": a low bubble sweeping upward.</summary>
    private static float[] Gulp()
    {
        var s = new float[(int)(Rate * 0.22)];
        double phase = 0;
        for (int i = 0; i < s.Length; i++)
        {
            double t = i / (double)Rate;
            double f = 170 + 330 * Math.Pow(t / 0.22, 0.6);
            phase += Tau * f / Rate;
            double env = Math.Min(1, t / 0.01) * Math.Exp(-t * 16);
            s[i] = (float)((Math.Sin(phase) + 0.25 * Math.Sin(phase * 2)) * env * 0.55);
        }

        return s;
    }

    /// <summary>Four little bell notes going up, with a shimmer.</summary>
    private static float[] Sparkle()
    {
        var s = new float[(int)(Rate * 1.3)];
        double[] notes = [1046.5, 1318.5, 1568.0, 2093.0];
        for (int n = 0; n < notes.Length; n++)
        {
            int start = (int)(Rate * 0.075 * n);
            for (int i = start; i < s.Length; i++)
            {
                double t = (i - start) / (double)Rate;
                double env = Math.Min(1, t / 0.003) * Math.Exp(-t * 5.5);
                double v = Math.Sin(Tau * notes[n] * t) + 0.3 * Math.Sin(Tau * notes[n] * 2.76 * t) * Math.Exp(-t * 9);
                s[i] += (float)(v * env * 0.16);
            }
        }

        return s;
    }

    /// <summary>A gentle breath of air, for stretching.</summary>
    private static float[] Whoosh()
    {
        var s = new float[(int)(Rate * 0.75)];
        var random = new Random(7);
        double low = 0, band = 0;
        for (int i = 0; i < s.Length; i++)
        {
            double t = i / (double)s.Length;
            double cutoff = 0.02 + 0.10 * Math.Sin(Math.PI * t);
            double noise = random.NextDouble() * 2 - 1;
            low += cutoff * (noise - low);
            band += cutoff * (low - band);
            double env = Math.Pow(Math.Sin(Math.PI * t), 1.5);
            s[i] = (float)((low - band) * env * 2.4);
        }

        return s;
    }

    /// <summary>A small, clear "ting" for moving to the next step.</summary>
    private static float[] Ting()
    {
        var s = new float[(int)(Rate * 0.7)];
        for (int i = 0; i < s.Length; i++)
        {
            double t = i / (double)Rate;
            double env = Math.Min(1, t / 0.003) * Math.Exp(-t * 6);
            double v = Math.Sin(Tau * 1318.5 * t) + 0.25 * Math.Sin(Tau * 1318.5 * 3.01 * t) * Math.Exp(-t * 12);
            s[i] = (float)(v * env * 0.22);
        }

        return s;
    }

    /// <summary>A tiny splash of droplets: a few quick bubbles at random pitches.</summary>
    private static float[] Splash()
    {
        var s = new float[(int)(Rate * 0.6)];
        var random = new Random(11);
        for (int n = 0; n < 7; n++)
        {
            int start = (int)(Rate * (0.02 + random.NextDouble() * 0.3));
            double f0 = 700 + random.NextDouble() * 900;
            double phase = 0;
            for (int i = start; i < Math.Min(s.Length, start + (int)(Rate * 0.08)); i++)
            {
                double t = (i - start) / (double)Rate;
                phase += Tau * (f0 + 2500 * t) / Rate;
                s[i] += (float)(Math.Sin(phase) * Math.Exp(-t * 45) * 0.16);
            }
        }

        return s;
    }

    private static byte[] ToWav(float[] samples)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        int dataLength = samples.Length * 2;
        writer.Write("RIFF"u8.ToArray());
        writer.Write(36 + dataLength);
        writer.Write("WAVE"u8.ToArray());
        writer.Write("fmt "u8.ToArray());
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(Rate);
        writer.Write(Rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8.ToArray());
        writer.Write(dataLength);
        foreach (float sample in samples)
        {
            writer.Write((short)(Math.Clamp(sample, -1f, 1f) * short.MaxValue * 0.8));
        }

        writer.Flush();
        return stream.ToArray();
    }
}
