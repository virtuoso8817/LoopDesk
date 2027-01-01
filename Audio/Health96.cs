using System.Diagnostics;
namespace LoopDesk.Audio;

public sealed class Meter96
{
    long count,late,lastCost,lastBudget,lastSeen,peak;
    public long Count=>Interlocked.Read(ref count);
    public long Late=>Interlocked.Read(ref late);
    public double Budget=>Interlocked.Read(ref lastBudget)/1000d;
    public double Cost=>Interlocked.Read(ref lastCost)/1000d;
    public double Peak=>Interlocked.Read(ref peak)/1000d;
    public bool Recent=>Count>0&&Environment.TickCount64-Interlocked.Read(ref lastSeen)<1800;
    public void Record(long elapsed,int frames,int rate){
        if(frames<=0||rate<=0)return;
        long us=(long)(elapsed*(1000000d/Stopwatch.Frequency));
        long limit=Math.Max(1,1000000L*frames/rate);
        Interlocked.Exchange(ref lastCost,us);Interlocked.Exchange(ref lastBudget,limit);
        Interlocked.Exchange(ref lastSeen,Environment.TickCount64);
        long old=Interlocked.Read(ref peak);
        while(us>old){
            long found=Interlocked.CompareExchange(ref peak,us,old);
            if(found==old)break;
            old=found;
        }
        if(us>=limit)Interlocked.Increment(ref late);
        Interlocked.Increment(ref count);
    }
    public readonly struct Sample(Meter96 target,int frames,int rate,long start):IDisposable
    {
        public void Dispose()=>target.Record(Stopwatch.GetTimestamp()-start,frames,rate);
    }
    public Sample Start(int frames,int rate)=>new(this,frames,rate,Stopwatch.GetTimestamp());
}
public sealed class MixOutput96(NAudio.Wave.ISampleProvider source) : NAudio.Wave.ISampleProvider
{
    public NAudio.Wave.WaveFormat WaveFormat=>source.WaveFormat;
    public int Read(Span<float> buffer){
        var fmt=WaveFormat;
        using var timer=Health96.Mix.Start(buffer.Length/Math.Max(1,(int)fmt.Channels),fmt.SampleRate);
        return source.Read(buffer);
    }
}
public static class Health96
{
    public static readonly Meter96 Edit=new(),Mix=new(),Transition=new();
    static int jobs,children;
    public static int Jobs=>Volatile.Read(ref jobs);
    public static int Children=>Volatile.Read(ref children);
    public sealed class Ticket:IDisposable
    {
        int closed;readonly bool child;
        internal Ticket(bool process){
            child=process;
            if(child)Interlocked.Increment(ref children);else Interlocked.Increment(ref jobs);
        }
        public void Dispose(){
            if(Interlocked.Exchange(ref closed,1)!=0)return;
            if(child)Interlocked.Decrement(ref children);else Interlocked.Decrement(ref jobs);
        }
    }
    public static Ticket Job()=>new(false);
    public static Ticket Encoder()=>new(true);
    public static async Task Wait96(Process process,CancellationToken token){
        using var active=Encoder();
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromHours(2));
        try{
            await process.WaitForExitAsync(deadline.Token).ConfigureAwait(false);
        }catch(OperationCanceledException){
            try{
                if(!process.HasExited)process.Kill(true);
            }catch(InvalidOperationException){}
            catch(System.ComponentModel.Win32Exception){
                if(!process.HasExited)process.Kill();
            }
            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try{await process.WaitForExitAsync(stop.Token).ConfigureAwait(false);}
            catch(OperationCanceledException){throw new IOException($"FFmpeg PID {process.Id} did not exit within 10 seconds.");}
            token.ThrowIfCancellationRequested();
            throw new TimeoutException("FFmpeg exceeded the two-hour export time limit.");
        }
        token.ThrowIfCancellationRequested();
    }
    public static async Task<string> ReadErrors96(StreamReader pipe){
        char[] data=new char[4096];var tail=new System.Text.StringBuilder();
        int n;
        while((n=await pipe.ReadAsync(data.AsMemory()).ConfigureAwait(false))>0){
            tail.Append(data,0,n);
            if(tail.Length>16384)tail.Remove(0,tail.Length-16384);
        }
        return tail.ToString();
    }
}