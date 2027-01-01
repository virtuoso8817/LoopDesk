using System.Text.Json;
using System.Runtime.InteropServices;
using NAudio.Wave;

namespace LoopDesk.Audio;

public sealed class DrumPad
{
    public int Kind {get;set;}
    public string Name {get;set;}="Pad";
    public float Volume {get;set;}=.8f;
    public float Pan {get;set;}
    public int Pitch {get;set;}
    public int Decay {get;set;}=100;
    public bool Mute {get;set;}
    public bool Solo {get;set;}
    public byte[]? Pcm {get;set;}
    public void Check()
    {
        if(Kind is <0 or >7 || string.IsNullOrWhiteSpace(Name) || Name.Length>300 ||
            Pitch is <-24 or >24 || Decay is <10 or >200 || !float.IsFinite(Volume) ||
            Volume is <0 or >1 || !float.IsFinite(Pan) || Pan is <-1 or >1 ||
            (Pcm!=null && (Pcm.Length is <2 or >480000 || Pcm.Length%2!=0)))
            throw new InvalidDataException("Invalid pad or sample data.");
    }
}

public sealed class DrumPattern
{
    public int Length {get;set;}=16;
    public byte[] Hits {get;set;}=new byte[512];
    public DrumPattern Copy()=>new(){Length=Length,Hits=(byte[])Hits.Clone()};
}

public sealed class BeatProject
{
    public int Version {get;set;}=1;
    public int Bpm {get;set;}=120;
    public int Swing {get;set;}
    public int Active {get;set;}
    public string Order {get;set;}="A";
    public bool Chain {get;set;}
    public int Repeats {get;set;}=1;
    public DrumPad[] Pads {get;set;}=Enumerable.Range(0,8).Select(DrumSounds.Default).ToArray();
    public DrumPattern[] Patterns {get;set;}=Enumerable.Range(0,8).Select(_=>new DrumPattern()).ToArray();
    public int[] Sequence()
    {
        if(!Chain)return [Active];
        string s=new string((Order??"").ToUpperInvariant().Where(c=>!char.IsWhiteSpace(c)&&c!=','&&c!='-').ToArray());
        if(s.Length is <1 or >64 || s.Any(c=>c<'A'||c>'H'))
            throw new ArgumentException("Enter 1 to 64 pattern letters A-H, for example A A B C.");
        return s.Select(c=>c-'A').ToArray();
    }
    public void Check()
    {
        if(Version!=1 || Bpm is <40 or >240 || Active is <0 or >7 || Swing is <0 or >75 ||
            Repeats is <1 or >64 || Patterns?.Length!=8 || Pads?.Length!=8 ||
            Order==null || Order.Length>256 ||
            Patterns.Any(p=>p==null || p.Length is not (8 or 16 or 32 or 64) ||
                p.Hits?.Length!=512 || p.Hits.Any(x=>x>127)) || Pads.Any(x=>x==null))
            throw new InvalidDataException("Invalid LoopDesk beat project.");
        foreach(var p in Pads)p.Check();
        _=Sequence();
    }
    public void Save(string file)
    {
        Check();
        if(!file.EndsWith(".ldbeat",StringComparison.OrdinalIgnoreCase))throw new IOException("Use a .ldbeat filename.");
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{CheckedJson.Commit(this,temp,file,8000000);}
        finally{File.Delete(temp);}
    }
    public static BeatProject Load(string file)
    {
        if(new FileInfo(file).Length>8000000)throw new InvalidDataException("Beat project too large.");
        var p=JsonSerializer.Deserialize<BeatProject>(File.ReadAllText(file))??throw new InvalidDataException("Empty file.");
        p.Check();return p;
    }
}

public static class DrumSounds
{
    public const int Rate=48000;
    private static readonly string[] names=["Kick","Snare","Closed hat","Open hat","Clap","Tom","Shaker","Woodblock"];
    public static DrumPad Default(int kind)=>new(){Kind=kind,Name=names[kind]};
    public static byte[] Import(string file)
    {
        using var reader=new AudioFileReader(file);
        ISampleProvider input=reader;
        int channels=input.WaveFormat.Channels,rate=input.WaveFormat.SampleRate;
        if(channels is not (1 or 2) || rate<8000 || rate>384000)throw new InvalidDataException("Choose a mono or stereo sample.");
        var block=new float[8192];var mono=new List<float>();
        int n;
        while((n=input.Read(block.AsSpan()))>0)
        {
            for(int i=0;i+channels<=n;i+=channels)
            {
                float v=channels==1?block[i]:(block[i]+block[i+1])*.5f;
                mono.Add(float.IsFinite(v)?Math.Clamp(v,-1,1):0);
            }
            if(mono.Count>rate*5)throw new InvalidDataException("Trim this sample to five seconds or less in the main editor first.");
        }
        if(mono.Count==0)throw new InvalidDataException("Empty sample.");
        short[] pcm=new short[Math.Max(1,(int)Math.Round(mono.Count*(double)Rate/rate))];
        for(int i=0;i<pcm.Length;i++)
        {
            double pos=i*(double)rate/Rate;
            int a=Math.Min((int)pos,mono.Count-1);
            pcm[i]=(short)(32767*(mono[a]+(mono[Math.Min(a+1,mono.Count-1)]-mono[a])*(pos-a)));
        }
        return MemoryMarshal.AsBytes(pcm.AsSpan()).ToArray();
    }
    public static float[] Make(DrumPad pad)
    {
        pad.Check();
        double ratio=Math.Pow(2,pad.Pitch/12d),decay=pad.Decay/100d;
        if(pad.Pcm is {} pcm)
        {
            var samples=MemoryMarshal.Cast<byte,short>(pcm.AsSpan());
            var output=new float[Math.Max(1,(int)Math.Ceiling(samples.Length/ratio))];
            for(int i=0;i<output.Length;i++)
            {
                double pos=i*ratio;
                int a=Math.Min((int)pos,samples.Length-1);
                double value=samples[a]+(samples[Math.Min(a+1,samples.Length-1)]-samples[a])*(pos-a);
                output[i]=(float)(value/32768d*Math.Exp(-Math.Max(0,1/decay-1)*6*i/output.Length));
            }
            return output;
        }
        double[] durations=[.65,.36,.095,.52,.29,.55,.17,.19];
        var result=new float[(int)(Rate*durations[pad.Kind]*decay)];
        var rng=new Random(817+pad.Kind);
        double previous=0,phase=0;
        for(int i=0;i<result.Length;i++)
        {
            double t=i/(double)Rate,u=(double)i/result.Length,noise=rng.NextDouble()*2-1;
            double bright=(noise-previous)*.5;previous=noise;
            phase+=Math.Tau*ratio*(49+135*Math.Exp(-t*32))/Rate;
            double x=Math.Tau*t*ratio;
            double v=pad.Kind switch
            {
                0=>Math.Sin(phase)+.12*noise*Math.Exp(-t*340),
                1=>.6*noise+.38*Math.Sin(x*184),
                2 or 3=>.63*bright+.15*Math.Sin(4211*x)*Math.Sin(2741*x),
                4=>noise*(t<.037 ? .35+.65*Math.Abs(Math.Sin(t*260)):.56),
                5=>Math.Sin(phase*2.37),
                6=>bright*Math.Min(1,t*170),
                _=>.54*Math.Sin(732*x)+.39*Math.Sin(1097*x)
            };
            result[i]=(float)(v*Math.Exp(-6*u)*Math.Min(1,i/12d)*Math.Min(1,(result.Length-i)/64d));
        }
        return result;
    }
}