using NAudio.Wave;

namespace LoopDesk.Audio;

public sealed class Clip
{
    private readonly float[] samples;
    public int Channels { get; }
    public int Rate { get; }
    public int Frames { get; }
    public IReadOnlyList<float> Peaks { get; }
    internal ReadOnlySpan<float> Data => samples.AsSpan(0, Frames * Channels);

    public Clip(float[] data, int rate, int channels) : this(data, rate, channels, data.Length, default) { }

    internal Clip(float[] data, int rate, int channels, int used, CancellationToken token)
    {
        if (channels is not (1 or 2) || rate <= 0 || used <= 0 || used > data.Length || used % channels != 0)
            throw new ArgumentException("Expected nonempty, complete mono or stereo frames.");
        Frames = used / channels;
        samples = data;
        Rate = rate;
        Channels = channels;
        var peaks = new float[Math.Min(4096, Frames)];
        for (int i = 0; i < used; i++)
        {
            if ((i & 32767) == 0) token.ThrowIfCancellationRequested();
            int bin = (int)((long)(i / channels) * peaks.Length / Frames);
            peaks[bin] = Math.Max(peaks[bin], Math.Min(1f, Math.Abs(data[i])));
        }
        Peaks = Array.AsReadOnly(peaks);
    }

    public static Clip Open(string path) =>
        ClipDecoder.Open(path, 256L << 20, CancellationToken.None, out _);

    public void Export(string original, string target, int start, int end, float gain)
    {
        if (StringComparer.OrdinalIgnoreCase.Equals(Path.GetFullPath(original), Path.GetFullPath(target)))
            throw new IOException("Choose a different name to preserve your original.");
        var render = new Cursor(this) { Gain = gain };
        render.SetRange(start, end, false);
        string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            WaveFileWriter.CreateWaveFile16(temp, render);
            File.Move(temp, target, true);
        }
        finally { File.Delete(temp); }
    }
}
