using System.IO;
using KeySound.Models;
using NAudio.Wave;

namespace KeySound.Services;

internal static class BuiltInSoundGenerator
{
    private const int SampleRate = 44_100;

    public static IReadOnlyList<SoundItem> EnsureBuiltInSounds(string soundsDirectory)
    {
        Directory.CreateDirectory(soundsDirectory);

        var definitions = new (string Id, string Name, string FileName, Func<short[]> Generator)[]
        {
            ("soft-click", "Soft Click", "soft-click.wav", GenerateSoftClick),
            ("mechanical-tap", "Mechanical Tap", "mechanical-tap.wav", GenerateMechanicalTap),
            ("deep-thock", "Deep Thock", "deep-thock.wav", GenerateDeepThock),
            ("glass-ping", "Glass Ping", "glass-ping.wav", GenerateGlassPing),
            ("typewriter-return", "Typewriter Return", "typewriter-return.wav", GenerateTypewriterReturn),
            ("delete-click", "Delete Click", "delete-click.wav", GenerateDeleteClick)
        };

        var items = new List<SoundItem>(definitions.Length);
        foreach (var (id, name, fileName, generator) in definitions)
        {
            var fullPath = Path.Combine(soundsDirectory, fileName);
            double durationSeconds;

            if (!File.Exists(fullPath))
            {
                var pcm = generator();
                using var writer = new WaveFileWriter(fullPath, new WaveFormat(SampleRate, 16, 1));
                writer.WriteSamples(pcm, 0, pcm.Length);
                durationSeconds = Math.Round((double)pcm.Length / SampleRate, 3);
            }
            else
            {
                durationSeconds = ReadDuration(fullPath);
            }

            items.Add(new SoundItem
            {
                Id = id,
                Name = name,
                FileName = fileName,
                DurationSeconds = durationSeconds,
                IsBuiltIn = true,
                AddedUtc = DateTime.UtcNow
            });
        }

        return items;
    }

    private static double ReadDuration(string path)
    {
        try
        {
            using var reader = new AudioFileReader(path);
            return Math.Round(reader.TotalTime.TotalSeconds, 3);
        }
        catch
        {
            return 0.08;
        }
    }

    private static short[] GenerateSoftClick()
    {
        const int count = (int)(SampleRate * 0.065);
        var pcm = new short[count];
        var rng = new Random(101);
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)SampleRate;
            var env = Math.Exp(-t * 85);
            var transient = (rng.NextDouble() * 2 - 1) * Math.Exp(-t * 240) * 0.35;
            var body = Math.Sin(2 * Math.PI * 1450 * t) * 0.45 + Math.Sin(2 * Math.PI * 520 * t) * 0.35;
            pcm[i] = ToPcm((body * env + transient) * 0.42);
        }
        return pcm;
    }

    private static short[] GenerateMechanicalTap()
    {
        const int count = (int)(SampleRate * 0.090);
        var pcm = new short[count];
        var rng = new Random(202);
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)SampleRate;
            var clickEnv = Math.Exp(-t * 160);
            var bodyEnv = Math.Exp(-t * 65);
            var click = (rng.NextDouble() * 2 - 1) * clickEnv * 0.55 + Math.Sin(2 * Math.PI * 3100 * t) * clickEnv * 0.45;
            var body = Math.Sin(2 * Math.PI * 820 * t) * bodyEnv * 0.40;
            pcm[i] = ToPcm((click + body) * 0.45);
        }
        return pcm;
    }

    private static short[] GenerateDeepThock()
    {
        const int count = (int)(SampleRate * 0.110);
        var pcm = new short[count];
        var rng = new Random(303);
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)SampleRate;
            var env = Math.Exp(-t * 48);
            var pitch = 210 + 180 * Math.Exp(-t * 140);
            var thump = Math.Sin(2 * Math.PI * pitch * t) * env * 0.85;
            var texture = (rng.NextDouble() * 2 - 1) * Math.Exp(-t * 220) * 0.25;
            pcm[i] = ToPcm((thump + texture) * 0.50);
        }
        return pcm;
    }

    private static short[] GenerateGlassPing()
    {
        const int count = (int)(SampleRate * 0.140);
        var pcm = new short[count];
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)SampleRate;
            var env = Math.Exp(-t * 32);
            var tone = Math.Sin(2 * Math.PI * 2240 * t) * 0.6 + Math.Sin(2 * Math.PI * 3360 * t) * 0.3;
            pcm[i] = ToPcm(tone * env * 0.35);
        }
        return pcm;
    }

    private static short[] GenerateTypewriterReturn()
    {
        const int count = (int)(SampleRate * 0.180);
        var pcm = new short[count];
        var rng = new Random(505);
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)SampleRate;
            var clack = (rng.NextDouble() * 2 - 1) * Math.Exp(-t * 150) * 0.45;
            var bellEnv = Math.Exp(-t * 20);
            var bell = (Math.Sin(2 * Math.PI * 1950 * t) * 0.55 + Math.Sin(2 * Math.PI * 2925 * t) * 0.30) * bellEnv;
            pcm[i] = ToPcm((clack + bell) * 0.42);
        }
        return pcm;
    }

    private static short[] GenerateDeleteClick()
    {
        const int count = (int)(SampleRate * 0.075);
        var pcm = new short[count];
        var rng = new Random(606);
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)SampleRate;
            var env = Math.Exp(-t * 75);
            var body = Math.Sin(2 * Math.PI * 340 * t) * env * 0.70;
            var snap = (rng.NextDouble() * 2 - 1) * Math.Exp(-t * 190) * 0.35;
            pcm[i] = ToPcm((body + snap) * 0.45);
        }
        return pcm;
    }

    private static short ToPcm(double sample) =>
        (short)Math.Clamp(sample * short.MaxValue, short.MinValue, short.MaxValue);
}
