using NAudio.Wave;

namespace LoopDesk.Audio;

// The renderer works in frames. NAudio supplies interleaved samples.
public sealed class Cursor : ISampleProvider
{
    private readonly Clip clip;
    private readonly object gate = new();
    private int first, limit, position;
    private bool repeat;
    private float gain = 1;
    public WaveFormat WaveFormat { get; }
    public int Position { get { lock (gate) return position; } }
    public float Gain
    {
        get => Volatile.Read(ref gain);
        set => Volatile.Write(ref gain, float.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0);
    }

    public Cursor(Clip source)
    {
        clip = source;
        limit = clip.Frames;
        WaveFormat = NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(clip.Rate, clip.Channels);
    }

    public void SetRange(int start, int end, bool loop) => SetRange(start, end, loop, false);

    public void SetRange(int start, int end, bool loop, bool keepPosition)
    {
        if (start < 0 || end > clip.Frames || start >= end)
            throw new ArgumentOutOfRangeException(nameof(start), "Select a nonempty interval.");
        lock (gate)
        {
            first = start;
            limit = end;
            repeat = loop;
            position = keepPosition ? Math.Clamp(position, first, repeat ? limit - 1 : limit) : first;
        }
    }

    public void Seek(long frame)
    {
        lock (gate) position = (int)Math.Clamp(frame, first, repeat ? limit - 1 : limit);
    }

    public int Read(Span<float> buffer)
    { using var monitor96=Health96.Edit.Start(buffer.Length/clip.Channels,clip.Rate);
        lock (gate)
        {
            int written = 0;
            int channels = clip.Channels;
            float level = Gain;
            while (buffer.Length - written >= channels)
            {
                if (position == limit)
                {
                    if (!repeat) break;
                    position = first;
                }
                int frames = Math.Min(limit - position, (buffer.Length - written) / channels);
                var source = clip.Data.Slice(position * channels, frames * channels);
                foreach (float value in source)
                    buffer[written++] = Math.Clamp(value * level, -1f, 1f);
                position += frames;
            }
            return written;
        }
    }
}
