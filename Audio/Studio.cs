using System.Runtime.InteropServices;
using System.Threading.Channels;
using NAudio.Wave;
using NAudio.CoreAudioApi;

namespace LoopDesk.Audio;

public sealed record StudioSettings(int Bpm, int CountBeats, int CorrectionMs, bool Click, bool Monitor, float BackingGain)
{
    public const int Rate = 48000;
    public int BeatFrame(int beat) => (int)Math.Round(beat * 60d * Rate / Bpm);
    public int Lead => BeatFrame(CountBeats);
    public int Skip => Math.Max(0, Lead + CorrectionMs * 48);
    public int Pad => Math.Max(0, -Lead - CorrectionMs * 48);
    public StudioSettings Check()
    {
        if (Bpm is < 30 or > 300 || CountBeats is < 0 or > 16 ||
            CorrectionMs is < -500 or > 500 || !float.IsFinite(BackingGain) || BackingGain is < 0 or > 1)
            throw new ArgumentException("Use 30-300 BPM, 0-16 count beats and -500 to 500 ms correction.");
        return this;
    }
}

public sealed class StudioGuide : ISampleProvider
{
    private readonly StudioSettings settings;
    private readonly Clip? track;
    private int frame, beat;
    private readonly float[] ring = new float[4800];
    private int read, write;
    private readonly object sync = new();
    public volatile bool Paused;
    public WaveFormat WaveFormat { get; } = NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(48000,2);

    public StudioGuide(StudioSettings s, Clip? backing)
    {
        settings=s.Check();
        track=backing;
    }

    public void MonitorInput(ReadOnlySpan<short> input)
    {
        if (!settings.Monitor || Paused) return;
        lock(sync)
        {
            foreach (short sample in input)
            {
                ring[write]=sample / 32768f;
                write=(write+1)%ring.Length;
                if (write==read) read=(read+1)%ring.Length;
            }
        }
    }

    private float Sample(int channel, double position)
    {
        if (track==null || position<0 || position>=track.Frames) return 0;
        int a=(int)position, b=Math.Min(a+1,track.Frames-1);
        int c=Math.Min(channel,track.Channels-1);
        float x=track.Data[a*track.Channels+c], y=track.Data[b*track.Channels+c];
        return (x+(y-x)*(float)(position-a))*settings.BackingGain;
    }

    public int Read(Span<float> output)
    {
        int n=output.Length & ~1;
        lock(sync)
        {
            if (Paused) { read=write; output[..n].Clear(); return n; }
            for(int i=0;i<n;i+=2,frame++)
            {
                float cue=0;
                if (read!=write) { cue=ring[read]*.32f; read=(read+1)%ring.Length; }
                if(frame>=settings.BeatFrame(beat+1)) beat++;
                int phase=frame-settings.BeatFrame(beat);
                if ((settings.Click || frame<settings.Lead) && phase<960)
                {
                    double frequency=beat%4==0 ? 1500 : 1000;
                    cue+=(float)(.18*Math.Sin(2*Math.PI*frequency*phase/48000)*(1-phase/960d));
                }
                double p=(frame-settings.Lead)*(double)(track?.Rate ?? 48000)/48000;
                output[i]=Math.Clamp(cue+Sample(0,p),-1,1);
                output[i+1]=Math.Clamp(cue+Sample(1,p),-1,1);
            }
        }
        return n;
    }
}

// Only microphone samples reach this sink. The guide is a separate playback stream.
public sealed class TakeSink : IDisposable
{
    private readonly WaveFileWriter writer;
    private int skip;
    public long Frames {get; private set;}
    public TakeSink(string path,StudioSettings s)
    {
        skip=s.Check().Skip;
        writer=new WaveFileWriter(path,new WaveFormat(48000,16,1));
        try
        {
            if (s.Pad>0) { writer.Write(new byte[2*s.Pad].AsSpan()); Frames=s.Pad; }
        }
        catch { writer.Dispose(); throw; }
    }
    public void Append(ReadOnlySpan<byte> data)
    {
        if (data.Length%2!=0) throw new InvalidDataException("Incomplete microphone frame.");
        int drop=Math.Min(skip,data.Length/2);
        skip-=drop;
        data=data[(drop*2)..];
        if (!data.IsEmpty) { writer.Write(data); Frames+=data.Length/2; }
    }
    public static int Peak(ReadOnlySpan<short> samples)
    {
        int peak=0;
        foreach (short sample in samples) peak=Math.Max(peak,Math.Abs((int)sample));
        return peak;
    }
    public void Dispose()=>writer.Dispose();
}

public sealed class StudioSession
{
    private readonly StudioGuide guide;
    private readonly StudioSettings settings;
    private readonly Channel<byte[]> queue=Channel.CreateBounded<byte[]>(128);
    private WasapiRecorder? mic;
    private IWavePlayer? player;
    private readonly TaskCompletionSource<Exception?> stopped=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int peak;
    private long captured;
    private volatile bool ending;
    public bool Paused {get=>guide.Paused; set=>guide.Paused=value;}
    public long Frames=>Interlocked.Read(ref captured);
    public int TakePeak()=>Interlocked.Exchange(ref peak,0);
    public StudioSession(StudioSettings options,Clip? backing)
    {
        guide=new StudioGuide(options,backing);
        hasTrack=backing!=null;
        settings=options;
    }
    private void Capture(ReadOnlySpan<byte> input)
    {
        if (ending || Paused || input.IsEmpty) return;
        var samples=MemoryMarshal.Cast<byte,short>(input);
        int high=TakeSink.Peak(samples);
        if(high>Volatile.Read(ref peak)) Interlocked.Exchange(ref peak,high);
        guide.MonitorInput(samples);
        if (!queue.Writer.TryWrite(input.ToArray()))
        {
            stopped.TrySetResult(new IOException("Recording buffer full. Check available disk space."));
            return;
        }
        if (Interlocked.Add(ref captured,samples.Length)>=48000L*60*30)
            stopped.TrySetResult(null);
    }
    private async Task WritePackets(TakeSink sink)
    {
        try { await foreach(var bytes in queue.Reader.ReadAllAsync()) sink.Append(bytes); }
        catch(Exception ex) { stopped.TrySetResult(ex); throw; }
    }
    public void Stop() => stopped.TrySetResult(null);

    public async Task RecordAsync(MMDevice input,string finalPath)
    {
        string temp=finalPath+"."+Guid.NewGuid().ToString("N")+".partial.wav";
        Exception? problem=null;
        try
        {
            using(var sink=new TakeSink(temp,settings))
            {
                var drain=Task.Run(()=>WritePackets(sink));
                try
                {
                    mic=new WasapiRecorderBuilder().WithDevice(input)
                        .WithFormat(new WaveFormat(48000,16,1)).WithBufferLength(40).Build();
                    if(mic.WaveFormat.SampleRate!=48000 || mic.WaveFormat.BitsPerSample!=16 || mic.WaveFormat.Channels!=1)
                        throw new InvalidOperationException("This device did not provide 48 kHz mono PCM16.");
                    mic.DataAvailable+=(bytes,flags,devicePosition,qpcPosition)=>Capture(bytes);
                    mic.RecordingStopped+=(_,e)=>stopped.TrySetResult(e.Exception ??
                        new IOException("Microphone stopped unexpectedly."));
                    if(settings.Monitor || settings.Click || settings.CountBeats>0 || hasTrack)
                    {
                        player=new WasapiPlayerBuilder().Build();
                        player.Init(guide.ToWaveProvider());
                        player.PlaybackStopped+=(_,e)=>stopped.TrySetResult(e.Exception ??
                            new IOException("Output device stopped unexpectedly."));
                    }
                    mic.StartRecording();
                    player?.Play();
                    problem=await stopped.Task;
                }
                finally
                {
                    ending=true;
                    try { mic?.Dispose(); }
                    finally
                    {
                        try { player?.Dispose(); }
                        finally { queue.Writer.TryComplete(); await drain; }
                    }
                }
                if (problem!=null) throw problem;
                if (Frames<=settings.Skip || sink.Frames<48)
                    throw new InvalidOperationException("No usable audio after count-in. Record a longer take.");
            }
            File.Move(temp,finalPath,false);
        }
        catch(Exception ex)
        {
            if (File.Exists(temp) && Frames>settings.Skip)
                throw new IOException(ex.Message+" Check partial take: "+temp,ex);
            if(File.Exists(temp)) File.Delete(temp);
            throw;
        }
    }
    private readonly bool hasTrack;
}