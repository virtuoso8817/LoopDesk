using LoopDesk.Audio;

namespace LoopDesk;

internal sealed class EditorModel(Clip clip, string path) : IDisposable
{
    public Clip Track => clip;
    public string FilePath => path;
    public int Start { get; private set; }
    public int End { get; private set; } = clip.Frames;
    public bool Looping { get; private set; }
    public bool Playing { get; private set; }
    public int Position => player.Source.Position;
    public float Gain { get => player.Source.Gain; set => player.Source.Gain = value; }
    private Transport player = new(clip);
    private readonly PlaybackEpoch playback = new();
    private Action<Exception?>? ended;
    public bool IsCurrent(long epoch) => playback.IsCurrent(epoch);
    public event Action<long, Exception?>? Finished;

    public void Select(int a, int b, bool loop)
    {
        if (a < 0 || a >= b || b > clip.Frames)
            throw new ArgumentException("Start must come before end.");
        (Start, End, Looping) = (a, b, loop);
        player.Source.SetRange(loop ? a : 0, loop ? b : clip.Frames, loop, keepPosition: !loop);
    }

    public void Toggle()
    {
        if (Playing)
        {
            playback.Advance();
            player.Pause();
            Playing = false;
            return;
        }
        if (Position == clip.Frames) Seek(0);
        var current = player;
        long epoch = playback.Advance();
        if (ended != null) current.Ended -= ended;
        ended = error => Finished?.Invoke(epoch, error);
        current.Ended += ended;
        current.Play();
        Playing = true;
    }

    // Completion is checked on the UI thread after dispatch.
    public void Seek(long frame) => player.Source.Seek(frame);

    public void Stop()
    {
        float volume = Gain;
        Dispose();
        player = new Transport(clip);
        Gain = volume;
        player.Source.SetRange(Looping ? Start : 0, Looping ? End : clip.Frames, Looping);
        Playing = false;
    }

    public void Dispose()
    {
        playback.Advance();
        if (ended != null) player.Ended -= ended;
        ended = null;
        player.Dispose();
    }
}
