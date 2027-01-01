using System.Collections.Concurrent;
using NAudio.Wave;
namespace LoopDesk.Audio;

public sealed class RollAudio:ISampleProvider
{
    private readonly MeltySynth.Synthesizer synth;
    private readonly ConcurrentQueue<(int Key,int V,int Delay)> keys=new();
    private readonly PriorityQueue<(int Key,int V,int Version),long> delayed=new(128);
    private readonly int[] versions=new int[128];
    public void QueueString(int key,int velocity,int delayMs)
    {
        if(key is >=0 and <=127 && velocity is >=1 and <=127)
            keys.Enqueue((key,velocity,Math.Clamp(delayMs,0,600)*48));
    }
    private readonly record struct Strike(long At,int Key,int Id,bool On);
    private readonly record struct Group(long At,Strike[] Hits);
    private readonly RollScore score;
    private Group[] groups;
    private RollNote[] notes;
    private readonly PriorityQueue<Strike,(long At,int Order)> pending;
    private readonly bool[] held=new bool[128];
    private readonly int[] active=new int[128];
    private readonly float[] left=new float[512],right=new float[512];
    private readonly bool live,repeat;
    private bool pedal;
    private readonly long length;
    private long frame;
    private int next;
    public long Position=>Interlocked.Read(ref frame);
    public WaveFormat WaveFormat {get;}=NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(48000,2);

    public RollAudio(RollScore score,bool keyboard=false,bool loop=false)
    {
        this.score=score.Check();
        synth=RollBank.Create(score);live=keyboard;repeat=loop;notes=score.Notes;
        length=score.Frame(score.Length);pedal=score.Sustain;
        groups=keyboard?[]:Plan(score);
        pending=new PriorityQueue<Strike,(long,int)>(2*notes.Length);
    }
    private static Group[] Plan(RollScore s)
    {
        var shaped=Performance.Shape(s);
        return Enumerable.Range(0,shaped.Length).GroupBy(i=>s.Notes[i].Tick).OrderBy(g=>g.Key)
            .Select(g=>new Group(s.Frame(g.Key),g.SelectMany(i=>{
                var n=shaped[i];
                return new[]{new Strike(s.Frame(n.Tick),n.Key,i,true),new Strike(s.Frame(n.End),n.Key,i,false)};
            }).ToArray())).ToArray();
    }
    public void UpdateStroke(int direction,int ms)
    {
        if(!live)Volatile.Write(ref groups,Plan(score with{Stroke=direction,StrumMs=ms}));
    }
    public void UpdateStrength(RollNote[] changes)
    {
        if(changes.Length!=notes.Length)throw new ArgumentException("Unexpected note count.");
        Volatile.Write(ref notes,changes);
    }
    public void Input(int key,int velocity)
    {
        if(key is >=0 and <=127 && velocity is >=0 and <=127)keys.Enqueue((key,velocity,0));
    }
    public void Sustain(bool down)=>keys.Enqueue((-1,down?1:0,0));
    private void Release()
    {
        for(int k=0;k<128;k++)if(held[k]){synth.NoteOff(0,k);held[k]=false;}
    }
    private void Hit(int k,int v)
    {
        if(k==-1){pedal=v>0;if(!pedal)Release();return;}
        if(v>0){
            if(held[k]){held[k]=false;synth.NoteOff(0,k);}
            if(active[k]++==0)synth.NoteOn(0,k,v);
            else {synth.NoteOff(0,k);synth.NoteOn(0,k,v);}
        }else if(active[k]>0&&--active[k]==0){
            if(pedal)held[k]=true;
            else synth.NoteOff(0,k);
        }
    }
    public int Read(Span<float> buffer)
    {
        int written=0;
        while(keys.TryDequeue(out var hit)){
            if(hit.Key>=0&&hit.V==0)versions[hit.Key]++;
            if(live&&hit.Delay>0)delayed.Enqueue((hit.Key,hit.V,versions[hit.Key]),frame+hit.Delay);
            else Hit(hit.Key,hit.V);
        }
        while(written+1<buffer.Length)
        {
            int count=Math.Min(512,(buffer.Length-written)/2);
            if(live){
                while(delayed.TryPeek(out var item,out long due)&&due<=frame){
                    delayed.Dequeue();
                    if(item.Version==versions[item.Key])Hit(item.Key,item.V);
                }
                if(delayed.TryPeek(out _,out long upcomingFrame))count=(int)Math.Min(count,upcomingFrame-frame);
            }
            if(!live){
                var plan=Volatile.Read(ref groups);
                while(next<plan.Length&&plan[next].At<=frame){
                    foreach(var strike in plan[next++].Hits)pending.Enqueue(strike,(strike.At,strike.On?1:0));
                }
                while(pending.TryPeek(out var e,out _)&&e.At<=frame){
                    pending.Dequeue();Hit(e.Key,e.On?Volatile.Read(ref notes)[e.Id].Velocity:0);
                }
                if(frame>=length){
                    Release();
                    if(!repeat)break;
                    next=0;frame=0;continue;
                }
                long boundary=next<plan.Length?plan[next].At:length;
                if(pending.TryPeek(out var upcoming,out _))boundary=Math.Min(boundary,upcoming.At);
                count=(int)Math.Min(count,boundary-frame);
            }
            synth.Render(left.AsSpan(0,count),right.AsSpan(0,count));
            for(int i=0;i<count;i++)
            {
                buffer[written++]=Math.Clamp(left[i],-1f,1f);
                buffer[written++]=Math.Clamp(right[i],-1f,1f);
            }
            frame+=count;
        }
        return written;
    }
    public static void Export(RollScore score,string path)
    {
        if(File.Exists(path)||!path.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a new .wav filename.");
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{WaveFileWriter.CreateWaveFile16(tmp,new RollAudio(score));File.Move(tmp,path);}
        finally{File.Delete(tmp);}
    }
}