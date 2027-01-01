using NAudio.Wave;
using System.Text.Json;

namespace LoopDesk.Audio;

// Only callbacks belonging to the active transport may update the editor.
public sealed class PlaybackEpoch
{
    private long value;
    public long Advance() => Interlocked.Increment(ref value);
    public bool IsCurrent(long id) => id == Volatile.Read(ref value);
}

public sealed class RecoverySlot
{
    private static string NewPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "LoopDesk", "Recovery", $"Mix-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.ldmix");
    public string Current { get; private set; } = NewPath();
    public void Rotate() => Current = NewPath();
    public bool Accepts(string path) => Current == path;
}

public static class CheckedJson
{
    // The caller owns the unique temporary file and cleans it up on failure.
    public static void Commit<T>(T model, string temp, string target, long limit)
    {
        using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(output, model);
            if (output.Length > limit)
                throw new InvalidDataException("Project exceeds the size this version can reopen. Reduce the project size.");
            output.Flush(true);
        }
        File.Move(temp, target, true);
    }
}

public static class ClipDecoder
{
    public static Clip Open(string path, long bytes, CancellationToken token, out long reserved)
    {
        token.ThrowIfCancellationRequested();
        using var file = new AudioFileReader(path);
        ISampleProvider source = file;
        int channels = source.WaveFormat.Channels, rate = source.WaveFormat.SampleRate;
        if (channels is not (1 or 2) || rate <= 0)
            throw new NotSupportedException("Choose a mono or stereo recording.");
        int limit = (int)Math.Clamp(bytes / sizeof(float), 0L, Array.MaxLength);
        double estimate = Math.Ceiling(file.TotalTime.TotalSeconds * rate) * channels;
        if (estimate > limit + 32768d)
            throw new InvalidDataException("Estimated audio size exceeds the memory budget. Use shorter source files.");
        int initial = (int)Math.Min(limit, Math.Max(32768d, estimate + 8192));
        var samples = new float[initial];
        var block = new float[32768];
        int used = 0;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            int n = source.Read(block.AsSpan());
            if (n == 0) break;
            if (n > limit - used)
                throw new InvalidDataException("Decoded audio exceeds the memory budget. Use shorter source files.");
            if (used + n > samples.Length)
                Array.Resize(ref samples, (int)Math.Min(limit, Math.Max((long)used+n, samples.LongLength*3/2)));
            for (int i = 0; i < n; i++)
                samples[used+i] = float.IsFinite(block[i]) ? block[i] : 0;
            used += n;
        }
        token.ThrowIfCancellationRequested();
        reserved = samples.LongLength * sizeof(float);
        return new Clip(samples, rate, channels, used, token);
    }
}
