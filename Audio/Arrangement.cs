using NAudio.Wave;

namespace LoopDesk.Audio;

public sealed record Lane(Region Audio,bool Mute=false,bool Solo=false);
public enum Grip { Move, Left, Right, FadeIn, FadeOut, Volume }

public static class Arrangement
{
    public static Region[] Mix(IReadOnlyList<Lane> rows)
    {
        bool solo=rows.Any(x=>x.Solo);
        if(!rows.Any(x=>!x.Mute && (!solo || x.Solo)))
            throw new InvalidOperationException("No audible lanes. Check mute and solo.");
        // Preserve the absolute timeline, including silent leading/trailing space.
        return rows.Select(x=>x.Mute || (solo && !x.Solo) ? x.Audio with {Gain=0} : x.Audio).ToArray();
    }

    public static Region Drag(Region a,Grip grip,double delta,double sourceLength)
    {
        double d=a.Duration, min=Math.Min(d,.003);
        Region result;
        switch(grip)
        {
            case Grip.Volume: return (a with { Gain=Math.Clamp(a.Gain+delta,0,2) }).Check();
            case Grip.Move: return (a with { At=Math.Clamp(a.At+delta,0,Math.Max(0,7200-d)) }).Check();
            case Grip.FadeIn: return (a with { FadeIn=Math.Clamp(a.FadeIn+delta,0,Math.Max(0,d-a.FadeOut)) }).Check();
            case Grip.FadeOut: return (a with { FadeOut=Math.Clamp(a.FadeOut-delta,0,Math.Max(0,d-a.FadeIn)) }).Check();
            case Grip.Left:
                double before=(a.Reverse ? sourceLength-a.To : a.From)/a.Tempo;
                delta=Math.Clamp(delta,-Math.Min(a.At,Math.Max(0,before)),d-min);
                result=a with {At=a.At+delta,From=a.Reverse?a.From:Math.Max(0,a.From+delta*a.Tempo),
                    To=a.Reverse?Math.Min(sourceLength,a.To-delta*a.Tempo):a.To};
                break;
            default:
                double after=(a.Reverse ? a.From : sourceLength-a.To)/a.Tempo;
                delta=Math.Clamp(delta,min-d,Math.Max(0,Math.Min(7200-a.End,after)));
                result=a with {From=a.Reverse?Math.Max(0,a.From-delta*a.Tempo):a.From,
                    To=a.Reverse?a.To:Math.Min(sourceLength,a.To+delta*a.Tempo)};
                break;
        }
        double ratio=Math.Min(1,result.Duration/Math.Max(.000001,a.FadeIn+a.FadeOut));
        return (result with {FadeIn=a.FadeIn*ratio,FadeOut=a.FadeOut*ratio}).Check();
    }

    public static double Source(Region r,double time) =>
        r.Reverse ? r.To-(time-r.At)*r.Tempo : r.From+(time-r.At)*r.Tempo;

    public static double Envelope(Region r,double time)
    {
        if(time<r.At || time>r.End) return 0;
        double level=r.FadeIn>0 ? Math.Min(1,(time-r.At)/r.FadeIn) : 1;
        if(r.FadeOut>0) level=Math.Min(level,(r.End-time)/r.FadeOut);
        return Math.Sin(level*Math.PI/2);
    }
}

public sealed class EditHistory
{
    private readonly List<Lane[]> past=new(),future=new();
    public bool CanUndo=>past.Count>0;
    public bool CanRedo=>future.Count>0;
    public void Save(IEnumerable<Lane> state)
    {
        if(past.Count==100) past.RemoveAt(0);
        past.Add(state.ToArray());
        future.Clear();
    }
    public Lane[] Travel(IEnumerable<Lane> current,bool redo)
    {
        var from=redo?future:past;
        if(from.Count==0) return current.ToArray();
        (redo?past:future).Add(current.ToArray());
        var target=from[^1]; from.RemoveAt(from.Count-1);
        return target;
    }
}

public sealed record PeakMap(float[] Values,double Rate)
{
    public static PeakMap Scan(string path,CancellationToken token)
    {
        using var reader=new AudioFileReader(path);
        ISampleProvider input=reader;
        int channels=input.WaveFormat.Channels;
        int stride=Math.Max(1,(int)Math.Ceiling(reader.TotalTime.TotalSeconds*input.WaveFormat.SampleRate/100000));
        var peaks=new List<float>();
        var buffer=new float[4096*channels];
        int count,used=0;
        float high=0;
        while((count=input.Read(buffer.AsSpan()))>0)
        {
            token.ThrowIfCancellationRequested();
            for(int i=0;i<count;i++)
            {
                float value=Math.Abs(buffer[i]);
                if(float.IsFinite(value)) high=Math.Max(high,value);
                if(++used==stride*channels)
                {
                    peaks.Add(Math.Min(1,high)); high=0; used=0;
                }
            }
        }
        if(used>0) peaks.Add(Math.Min(1,high));
        return new PeakMap(peaks.ToArray(),(double)input.WaveFormat.SampleRate/stride);
    }
    public float Between(double a,double b)
    {
        if(Values.Length==0) return 0;
        int first=Math.Clamp((int)(Math.Min(a,b)*Rate),0,Values.Length-1);
        int last=Math.Clamp((int)Math.Ceiling(Math.Max(a,b)*Rate),first+1,Values.Length);
        float peak=0;
        for(int i=first;i<last;i++) peak=Math.Max(peak,Values[i]);
        return peak;
    }
}