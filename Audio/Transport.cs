using NAudio.Wave;

namespace LoopDesk.Audio;

public sealed class Transport(Clip clip) : IDisposable
{
    private IWavePlayer? output;
    public Cursor Source { get; } = new(clip);
    public event Action<Exception?>? Ended;

    public void Play()
    {
        if (output == null)
        {
            var device = new WasapiPlayerBuilder().Build();
            try
            {
                device.Init(Source.ToWaveProvider());
                device.PlaybackStopped += (_, e) =>
                {
                    if (ReferenceEquals(output, device)) Ended?.Invoke(e.Exception);
                };
                output = device;
            }
            catch { device.Dispose(); throw; }
        }
        output.Play();
    }

    public void Pause() => output?.Pause();

    public void Dispose()
    {
        var old = output;
        output = null;
        old?.Dispose();
    }
}
