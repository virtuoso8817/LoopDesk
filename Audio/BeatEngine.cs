using NAudio.Wave;

namespace LoopDesk.Audio;

public sealed record PadSound(float[] Wave,float Left,float Right);
public sealed record BeatStep(int Pattern,int Column,byte[] Velocities);
public sealed record BeatPlan(int Bpm,int Swing,PadSound[] Pads,BeatStep[] Steps)
{
    public static BeatPlan Build(BeatProject p,float[][]? cache=null)
    {
        p.Check();
        bool solo=p.Pads.Any(x=>x.Solo);
        var pads=p.Pads.Select((x,i)=>{
            float level=x.Mute || (solo&&!x.Solo) ? 0 : x.Volume*.62f;
            return new PadSound(cache?[i]??DrumSounds.Make(x),level*Math.Min(1,1-x.Pan),level*Math.Min(1,1+x.Pan));
        }).ToArray();
        var steps=new List<BeatStep>();
        foreach(int pattern in p.Sequence())
        {
            var bar=p.Patterns[pattern];
            for(int j=0;j<bar.Length;j++)
            {
                byte[] values=new byte[8];
                for(int i=0;i<8;i++)values[i]=bar.Hits[i*64+j];
                steps.Add(new BeatStep(pattern,j,values));
            }
        }
        return new BeatPlan(p.Bpm,p.Swing,pads,steps.ToArray());
    }
    public long Frame(long step)=>(long)Math.Round((step+(step%2==1?Swing/200d:0))*720000d/Bpm);
    public long Length(int repetitions)=>Frame((long)Steps.Length*repetitions);
    public void Export(string path,int repetitions)
    {
        if(repetitions is <1 or >64 || Length(repetitions)>48000L*1800)
            throw new ArgumentException("Choose 1-64 repeats and a total duration under 30 minutes.");
        if(!path.EndsWith(".wav",StringComparison.OrdinalIgnoreCase)||File.Exists(path))
            throw new IOException("Choose a new WAV filename. Existing audio is protected.");
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            WaveFileWriter.CreateWaveFile16(temp,new BeatEngine(this,Length(repetitions)));
            File.Move(temp,path,false);
        }
        finally{File.Delete(temp);}
    }
}

// Immutable snapshots are exchanged on the UI thread. The callback owns voices and timing.
public sealed class BeatEngine(BeatPlan initial,long limit=long.MaxValue):ISampleProvider
{
    private sealed class Voice
    {
        public float[]? Wave;
        public int Position;
        public float L,R;
    }
    private readonly Voice[] voices=Enumerable.Range(0,64).Select(_=>new Voice()).ToArray();
    private BeatPlan pending=initial,current=initial;
    private int voice,position=-1;
    private long frames,until,step,clock;
    public WaveFormat WaveFormat {get;}=NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(48000,2);
    public int Position=>Volatile.Read(ref position);
    public void Update(BeatPlan plan)=>Volatile.Write(ref pending,plan);
    private void Trigger()
    {
        var next=Volatile.Read(ref pending);
        if(next.Bpm!=current.Bpm||next.Swing!=current.Swing)clock=step%2;
        current=next;
        var column=current.Steps[step%current.Steps.Length];
        Volatile.Write(ref position,column.Pattern*64+column.Column);
        for(int pad=0;pad<8;pad++)
        {
            var sound=current.Pads[pad];float level=column.Velocities[pad]/127f;
            if(level==0 || (sound.Left==0 && sound.Right==0)) continue;
            var slot=voices[voice++%voices.Length];
            slot.Wave=sound.Wave;slot.Position=0;
            slot.L=level*sound.Left;slot.R=level*sound.Right;
        }
        until=current.Frame(clock+1)-current.Frame(clock);
        clock++;step++;
    }
    public int Read(Span<float> buffer)
    {
        int count=(int)Math.Min(buffer.Length/2,limit-frames);
        buffer[..(count*2)].Clear();
        for(int offset=0;offset<count;)
        {
            if(until==0)Trigger();
            int block=(int)Math.Min(until,count-offset);
            foreach(var v in voices)
            {
                if(v.Wave is not {} wave)continue;
                int n=Math.Min(block,wave.Length-v.Position);
                for(int i=0;i<n;i++)
                {
                    float sample=wave[v.Position++];
                    buffer[2*(offset+i)]+=sample*v.L;
                    buffer[2*(offset+i)+1]+=sample*v.R;
                }
                if(v.Position>=wave.Length)v.Wave=null;
            }
            offset+=block;frames+=block;until-=block;
        }
        for(int i=0;i<count*2;i++)buffer[i]=Math.Clamp(buffer[i],-1f,1f);
        return count*2;
    }
}