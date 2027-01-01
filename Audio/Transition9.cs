using System.IO;
using System.Text.Json;
using NAudio.Wave;
namespace LoopDesk.Audio;

public sealed record Join9(int Style=0,double Seconds=4,double Amount=.8,int Bpm=120)
{
    public Automation92 Curves{get;init;}=Automation92.Empty;
    public const int Rate=48000;
    public int Frames => (int)Math.Round(Seconds*Rate);
    public Join9 Check()
    {
        if(Style is <0 or >11 || !double.IsFinite(Seconds) || Seconds is <.25 or >24 ||
           !double.IsFinite(Amount) || Amount is <0 or >1 || Bpm is <40 or >220)
            throw new ArgumentException("Choose 0.25–24 seconds, 0–100% intensity and 40–220 BPM.");
        return this;
    }
    public string Encode()=>JsonSerializer.Serialize(new {Version=2,Style,Seconds,Amount,Bpm,Curves=Curves.Pack()});
    public static Join9 Decode(string text)
    {
        using var doc=JsonDocument.Parse(text);
        var j=doc.RootElement;
        int version=j.GetProperty("Version").GetInt32();
        if(version is not (1 or 2))throw new InvalidDataException("Unknown preset version.");
        return new Join9(j.GetProperty("Style").GetInt32(),j.GetProperty("Seconds").GetDouble(),
            j.GetProperty("Amount").GetDouble(),j.GetProperty("Bpm").GetInt32()){
                Curves=version==1?Automation92.Empty:Automation92.Unpack(j.GetProperty("Curves"))
            }.Check();
    }
}
public sealed class JoinHistory9
{
    readonly List<Join9> values=new();
    int index;
    public JoinHistory9(Join9 first)=>values.Add(first.Check());
    public Join9 Current=>values[index];
    public bool Back=>index>0;
    public bool Forward=>index+1<values.Count;
    public void Add(Join9 value)
    {
        if(value.Check()==Current)return;
        values.RemoveRange(index+1,values.Count-index-1);
        values.Add(value);
        if(values.Count>101)values.RemoveAt(0);
        index=values.Count-1;
    }
    public Join9 Step(int direction)=>values[index=Math.Clamp(index+direction,0,values.Count-1)];
}
public sealed class Pair9
{
    const int R=Join9.Rate;
    sealed class Side
    {
        public readonly string Path;
        public readonly long Offset;
        public readonly int Frames;
        public readonly short[] Pcm;
        public readonly float[] Low;
        public int Count=>Pcm.Length/2;
        public Side(string path,bool tail,CancellationToken token)
        {
            Path=path;
            using var f=File.OpenRead(path);
            using var b=new BinaryReader(f);
            if(b.ReadUInt32()!=0x46464952)throw new InvalidDataException("Expected RIFF.");
            f.Position=8;
            if(b.ReadUInt32()!=0x45564157)throw new InvalidDataException("Expected WAV.");
            bool valid=false;
            while(f.Position+8<=f.Length)
            {
                uint id=b.ReadUInt32(),size=b.ReadUInt32();
                long start=f.Position;
                if(start+size>f.Length)throw new InvalidDataException("Incomplete WAV.");
                if(id==0x20746d66 && size>=16)
                    valid=b.ReadUInt16()==1 && b.ReadUInt16()==2 && b.ReadInt32()==R &&
                        b.ReadInt32()==4*R && b.ReadInt16()==4 && b.ReadInt16()==16;
                if(id==0x61746164 && valid && size%4==0)
                {
                    Offset=start; Frames=checked((int)(size/4));
                    if(Frames<R/4)throw new InvalidDataException("Each clip must last at least 0.25 seconds.");
                    int count=Math.Min(Frames,27*R);
                    if(tail)f.Position+=4L*(Frames-count);
                    Pcm=new short[count*2];
                    f.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(Pcm.AsSpan()));
                    Low=new float[Pcm.Length];
                    for(int i=0;i<Pcm.Length;i++){
                        if((i&16383)==0)token.ThrowIfCancellationRequested();
                        float prev=i<2?0:Low[i-2];
                        Low[i]=prev+.021f*(Pcm[i]/32768f-prev);
                    }
                    return;
                }
                f.Position=start+size+(size&1);
            }
            throw new InvalidDataException("Expected 48 kHz stereo 16-bit PCM.");
        }
        public float Get(int i,int c)=>Pcm[2*Math.Clamp(i,0,Count-1)+c]/32768f;
        public void Copy(Stream dest,int start,int frames,CancellationToken token)
        {
            using var f=File.OpenRead(Path);
            f.Position=Offset+4L*start;
            byte[] bytes=new byte[65536];
            for(long left=4L*frames;left>0;){
                token.ThrowIfCancellationRequested();
                int n=(int)Math.Min(left,bytes.Length);
                f.ReadExactly(bytes.AsSpan(0,n));dest.Write(bytes,0,n);left-=n;
            }
        }
    }
    readonly Side a,b;
    public Tonality93 Key93(bool tail,CancellationToken token=default)
        =>KeyFinder93.Detect(tail?a.Pcm:b.Pcm,token);
    public Pulse91 Analyze91(bool tail,double manual=0,CancellationToken token=default)
        =>Pulse91.Measure(tail?a.Pcm:b.Pcm,tail,manual,token);
    public int Limit=>Math.Min(24*R,Math.Min(a.Frames,b.Frames));
    public int Before(int n)=>Math.Min(3*R,a.Count-n);
    public int After(int n)=>Math.Min(3*R,b.Count-n);
    public int Length(int n,bool raw)=>Before(n)+After(n)+(raw?2:1)*n;
    public int Total(int n)=>a.Frames+b.Frames-n;
    public Energy94 Out94{get;}
    public Energy94 In94{get;}
    public Pair9(string first,string second,CancellationToken token=default)
    {
        a=new(first,true,token);b=new(second,false,token);
        Out94=Energy94.Read(a.Pcm,true,token);In94=Energy94.Read(b.Pcm,false,token);
    }
    public Join9 Validate(Join9 s)
    {
        if(s.Check().Frames>Limit)throw new ArgumentException("Overlap exceeds the shorter clip.");
        return s;
    }
    public float Peak(bool first,int from,int to)
    {
        var side=first?a:b;
        int offset=first?side.Count:0;
        float peak=0;
        for(int i=from;i<to;i+=Math.Max(1,(to-from)/64))
            peak=Math.Max(peak,Math.Max(Math.Abs(side.Get(offset+i,0)),Math.Abs(side.Get(offset+i,1))));
        return peak;
    }
    static double Ramp(double t){t=Math.Clamp(t,0,1);return t*t*(3-2*t);}
    static double Noise(int i)
    {
        unchecked{uint x=(uint)i*2654435761u;x^=x>>16;x*=2246822519u;x^=x>>13;return x/2147483648.0-1;}
    }
    static short Protect(double x,double edge)
    {
        double magnitude=Math.Abs(x);
        if(magnitude>.84)x+=edge*(Math.CopySign(.84+.13*Math.Tanh((magnitude-.84)/.13),x)-x);
        return (short)Math.Clamp(Math.Round(32768*x),-32768,32767);
    }
    // i is relative to the left boundary of the overlap. Negative frames are the pre-roll.
    public short Sample(int i,int c,Join9 s,bool raw=false,Bus92? bus=null)
    {
        int n=s.Frames,k=a.Count-n+i;
        if(i<0)return a.Pcm[2*k+c];
        if(raw)return i<n?a.Pcm[2*k+c]:b.Pcm[2*(i-n)+c];
        if(i>=n)return b.Pcm[2*i+c];
        double t=i/(n-1.0),x=a.Get(k,c),y=b.Get(i,c);
        var auto=s.Curves;
        double ga=auto.Active?auto.Value(0,t):1,gb=auto.Active?auto.Value(1,t):1;
        x*=ga;y*=gb;
        double left=Math.Cos(t*Math.PI/2),right=Math.Sin(t*Math.PI/2);
        double plain=x*(1-t)+y*t,wet=x*left+y*right;
        double arch=4*t*(1-t),beat=60.0*R/s.Bpm,lp=ga*a.Low[2*k+c],lq=gb*b.Low[2*i+c];
        switch(s.Style)
        {
            case 0:break;
            case 1:
                double swap=Ramp((t-.44)/.12);
                wet=(x-lp)*left+(y-lq)*right+lp*(1-swap)+lq*swap;break;
            case 2:
                wet=x*left*left+y*right;
                for(int d=1;d<=4;d++){
                    int lag=(int)(beat*.75*d);
                    if(i>=lag)wet+=arch*.52*Math.Pow(.58,d-1)*ga*a.Get(k-lag,c)*Ramp((i-lag)/450.0);
                }
                break;
            case 3:
                double tail=0;
                for(int d=1;d<=18;d++){
                    int lag=431*d+37*d*d+113*c;
                    if(i>=lag)tail+=ga*a.Get(k-lag,c)*Ramp((i-lag)/240.0)/(1+.12*d);
                }
                wet+=tail*.24*arch;break;
            case 4:wet=left*(lp+(x-lp)*Math.Pow(1-t,3))+right*(y-lq*(1-t));break;
            case 5:
                double pos=k-i+.5*i*(2-t);
                int p=(int)pos;
                wet=left*ga*(a.Get(p,c)*(1-pos+p)+a.Get(p+1,c)*(pos-p))+y*Ramp(2*t-1);break;
            case 6:wet+=.8*arch*t*gb*b.Get(n-1-i,c);break;
            case 7:wet=x*(1-Ramp((t-.54)/.19))+y*Ramp((t-.745)/.01);break;
            case 8:
                int cycle=Math.Max(1,(int)(beat/4)),local=i%cycle;
                double gate=Ramp(Math.Min(local,cycle-1-local)/150.0);
                wet=x*left*(1-arch)+arch*left*ga*a.Get(k-i+local,c)*gate+y*right;break;
            case 9:
                double dt=(i%(int)(beat/2))/(double)R;
                wet+=arch*Ramp(dt*700)*Math.Exp(-25*dt)*(.26*Noise(i)+.33*Math.Sin(2*Math.PI*(145*dt+3*(1-Math.Exp(-50*dt)))));break;
            case 10:wet+=arch*t*(.23*(Noise(i)-Noise(i-1))+.14*Math.Sin(2*Math.PI*s.Seconds*(140*t+550*t*t)));break;
            case 11:wet=x*(1-Ramp((t-.23)/.2))+y*Ramp((t-.68)/.14);break;
        }
        double edge=Ramp(Math.Min(i,n-1-i)/240.0);
        double baseMix=plain+(wet-plain)*s.Amount;
        if(!auto.Active)return Protect(baseMix,edge);
        double mix=plain+(wet-plain)*s.Amount*auto.Value(8,t);
        double echo=auto.Value(9,t),room=auto.Value(10,t);
        if(echo>0){
            for(int d=1;d<=3;d++){
                int lag=(int)Math.Round(beat*d*.5);
                if(i>=lag)mix+=echo*ga*.55/d*a.Get(k-lag,c)*Ramp((i-lag)/180.0);
            }
        }
        if(room>0){
            for(int d=1;d<=14;d++){
                int lag=509*d+31*d*d+97*c;
                if(i>=lag)mix+=room*ga*.16/(1+.08*d)*a.Get(k-lag,c)*Ramp((i-lag)/160.0);
            }
        }
        bus??=new Bus92();
        if(i==0&&c==0)bus.Reset();
        double processed=bus.Process(c,mix,auto,t);
        double dryEdge=t<.5?a.Get(k,c):b.Get(i,c);
        return Protect(edge<1?dryEdge+(processed-dryEdge)*edge:processed,edge);
    }
    public void Write(string file,Join9 settings,CancellationToken token=default)
    {
        int n=Validate(settings).Frames;
        if(Total(n)>7200*R)throw new ArgumentException("Joined clip exceeds two hours.");
        int size=checked(Total(n)*4);
        token.ThrowIfCancellationRequested();
        using var f=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536);
        using var w=new BinaryWriter(f);
        w.Write("RIFF"u8);w.Write(size+36);w.Write("WAVEfmt "u8);w.Write(16);
        w.Write((short)1);w.Write((short)2);w.Write(R);w.Write(4*R);w.Write((short)4);w.Write((short)16);
        w.Write("data"u8);w.Write(size);
        var bus=new Bus92();
        a.Copy(f,0,a.Frames-n,token);
        for(int i=0;i<n;i++){
            if((i&2047)==0)token.ThrowIfCancellationRequested();
            w.Write(Sample(i,0,settings,false,bus));w.Write(Sample(i,1,settings,false,bus));
        }
        b.Copy(f,n,b.Frames-n,token);
    }
}
public sealed class Audition9 : ISampleProvider
{
    readonly Pair9 pair;
    public WaveFormat WaveFormat{get;}=NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(Join9.Rate,2);
    readonly Bus92 live92=new(),old92=new();
    Join9 requested,active;
    public Join9 Settings
    {
        get=>Volatile.Read(ref requested);
        set=>Volatile.Write(ref requested,pair.Validate(value));
    }
    public readonly bool Raw;
    public volatile bool Repeat;
    int position,request=-1;
    public int Position=>Volatile.Read(ref position);
    public void Seek(int frame)=>Interlocked.Exchange(ref request,Math.Max(0,frame));
    public Audition9(Pair9 pair,Join9 s,bool raw)
    {
        this.pair=pair;active=requested=pair.Validate(s);Raw=raw;
    }
    public int Read(Span<float> buffer)
    {
        using var meter96=Health96.Transition.Start(buffer.Length/2,48000);
        var s=Settings;
        int n=s.Frames,len=pair.Length(n,Raw),lead=pair.Before(n);
        int seek=Interlocked.Exchange(ref request,-1),p=seek<0?position:Math.Min(seek,len-1),j=0;
        // Ramp between consecutive settings over at most five milliseconds.
        int ramp=Raw||seek>=0||s==active?0:Math.Min(240,buffer.Length/2);
        if(seek>=0&&!Raw){
            live92.Reset();
            if(s.Curves.Active&&p>lead&&p<lead+n){
                for(int frame=Math.Max(0,p-lead-2400);frame<p-lead;frame++)
                    for(int c=0;c<2;c++)pair.Sample(frame,c,s,false,live92);
            }
        }
        if(ramp>0){
            old92.CopyFrom(live92);
            if(!active.Curves.Active||s.Frames!=active.Frames)live92.Reset();
        }
        int priorLead=pair.Before(active.Frames),priorEnd=pair.Length(active.Frames,false);
        while(j+1<buffer.Length){
            if(p>=len){if(!Repeat)break;p=0;}
            int offset=j/2;
            for(int channel=0;channel<2;channel++){
                float value=pair.Sample(p-lead,channel,s,Raw,live92);
                if(offset<ramp&&p<priorEnd){
                    float old=pair.Sample(p-priorLead,channel,active,false,old92);
                    value=old+(value-old)*((offset+1f)/ramp);
                }
                buffer[j++]=value/32768f;
            }
            p++;
        }
        active=s;Volatile.Write(ref position,p);
        return j;
    }
}

public sealed record Pulse91(double Bpm,double Phase,double Confidence)
{
    public bool Reliable=>Confidence>=.48;
    public double Period=>60/Bpm;
    public static double Mod(double x,double p)=>x-p*Math.Floor(x/p);
    public static Pulse91 Measure(ReadOnlySpan<short> stereo,bool tail,double manual=0,CancellationToken token=default)
    {
        token.ThrowIfCancellationRequested();
        if(manual!=0)Check(manual);
        const int hop=240;
        int frames=stereo.Length/2;
        if(frames>27*48000)throw new ArgumentException("Use up to 27 seconds of stereo PCM.");
        int blocks=frames/hop;
        var env=new double[blocks];
        double last=0,lowL=0,lowR=0,peak=0;
        for(int i=0;i<blocks;i++){
            if(i%128==0)token.ThrowIfCancellationRequested();
            double power=0;
            for(int f=i*hop;f<(i+1)*hop;f++){
                double l=stereo[2*f]/32768.0,r=stereo[2*f+1]/32768.0;
                lowL+=.025*(l-lowL);lowR+=.025*(r-lowR);
                power+=l*l+r*r+4*(lowL*lowL+lowR*lowR);
            }
            double value=Math.Sqrt(power/hop);
            env[i]=Math.Max(0,value-last);
            last=Math.Max(value,last*.88);
            peak=Math.Max(peak,env[i]);
        }
        Pulse91 Missing()=>new(manual,0,0);
        if(peak<.001||blocks<200)return Missing();
        var events=new List<(double time,double weight)>();
        for(int i=0;i<blocks;i++){
            if(env[i]<peak*.045)continue;
            int j=Math.Max(0,i-10);
            for(;j<=Math.Min(blocks-1,i+10);j++)
                if(env[j]>env[i]||j<i&&env[j]==env[i])break;
            if(j<=Math.Min(blocks-1,i+10))continue;
            double time=i*.005-(tail?frames/48000.0:0);
            events.Add((time,Math.Sqrt(env[i]/peak)*(1-.32*Math.Abs(time)/27)));
        }
        if(events.Count<3)return Missing();
        double total=events.Sum(e=>e.weight);
        double best=-1,bpm=0,phase=0,confidence=0;
        double[] bins=new double[320];
        void Score(double tempo)
        {
            token.ThrowIfCancellationRequested();
            double period=60/tempo;
            int count=(int)Math.Round(period/.005);
            Array.Clear(bins);
            foreach(var e in events){
                int index=(int)Math.Round(Mod(e.time,period)*count/period)%count;
                for(int k=-6;k<=6;k++)bins[(index+k+count)%count]+=e.weight*(1-Math.Abs(k)/7.0);
            }
            int max=0;
            for(int k=1;k<count;k++)if(bins[k]>bins[max])max=k;
            double beats=frames/48000.0/period;
            double vote=bins[max]/Math.Sqrt(Math.Max(1,beats));
            if(vote<=best)return;
            double center=max*period/count,shift=0,weight=0;
            int hits=0;
            foreach(var e in events){
                double error=Mod(e.time-center+period/2,period)-period/2;
                if(Math.Abs(error)>.03)continue;
                hits++;shift+=error*e.weight;weight+=e.weight;
            }
            best=vote;bpm=tempo;phase=Mod(center+shift/Math.Max(.0001,weight),period);
            confidence=Math.Min(1,Math.Sqrt(bins[max]/total*Math.Min(1,hits/beats))*Math.Min(1,hits/6.0));
        }
        if(manual!=0)Score(manual);
        else{
            for(int i=120;i<=380;i++)Score(i*.5);
            double coarse=bpm;
            for(int i=-19;i<=19;i++)Score(Math.Clamp(coarse+i*.025,60,190));
        }
        return new(bpm,phase,confidence);
    }
    public static double Check(double tempo)
    {
        if(!double.IsFinite(tempo)||tempo is <40 or >220)throw new ArgumentException("Enter BPM values from 40 to 220.");
        return tempo;
    }
    public static double Ratio(double a,double b)
    {
        double ratio=Check(a)/Check(b);
        if(ratio is <.8 or >1.2)throw new ArgumentException("More than 20% tempo change. Check for half or double BPM, or use a manual transition.");
        return ratio;
    }
    public static double Align(double desired,double limit,Pulse91 a,Pulse91 b)
    {
        Check(a.Bpm);Check(b.Bpm);
        if(Math.Abs(a.Bpm-b.Bpm)>.001||!double.IsFinite(desired)||!double.IsFinite(limit)||limit<.25)
            throw new ArgumentException("Match the tempos and allow at least a quarter second of overlap.");
        double step=a.Period,offset=Mod(b.Phase-a.Phase,step);
        double first=Math.Ceiling((.25-offset)/step),last=Math.Floor((limit-offset)/step);
        if(first>last)throw new ArgumentException("Extend the clips to fit aligned beats.");
        return offset+Math.Clamp(Math.Round((desired-offset)/step),first,last)*step;
    }
}

public readonly record struct Knot92(double X,double Y);
public sealed class Curve92
{
    readonly Knot92[] nodes;
    public int Shape{get;}
    public int Count=>nodes.Length;
    public Knot92 this[int i]=>nodes[i];
    public Knot92[] Copy()=>nodes.ToArray();
    public Curve92(int shape,params Knot92[] points)
    {
        if(shape is <0 or >2||points==null||points.Length is <2 or >32||points[0].X!=0||points[^1].X!=1)
            throw new InvalidDataException("A curve needs 2–32 points including both ends.");
        nodes=points.ToArray();Shape=shape;
        for(int i=0;i<nodes.Length;i++){
            var k=nodes[i];
            if(!double.IsFinite(k.X)||!double.IsFinite(k.Y)||k.X is <0 or >1||k.Y is <0 or >1||
                i>0&&k.X-nodes[i-1].X<.0001)
                throw new InvalidDataException("Curve points must be ordered, separated and in range.");
        }
    }
    public double At(double time)
    {
        if(time<=0)return nodes[0].Y;
        if(time>=1)return nodes[^1].Y;
        int lo=0,hi=nodes.Length-1;
        while(hi-lo>1){int m=(lo+hi)/2;if(nodes[m].X<=time)lo=m;else hi=m;}
        var a=nodes[lo];var b=nodes[hi];
        double u=(time-a.X)/(b.X-a.X);
        if(Shape==1)u=u*u*(3-2*u);
        if(Shape==2)u=u*u;
        return a.Y+(b.Y-a.Y)*u;
    }
}
public sealed class Automation92:IEquatable<Automation92>
{
    public const int Size=11;
    readonly Curve92?[] lanes;
    public static Automation92 Empty{get;}=new(new Curve92?[Size],false);
    public bool Bypass{get;}
    public int Count{get;}
    public bool Active=>Count>0&&!Bypass;
    public Curve92? this[int i]=>lanes[i];
    Automation92(Curve92?[] data,bool bypass){lanes=data;Bypass=bypass;Count=data.Count(x=>x!=null);}
    public static double Neutral(int i)=>i switch{0 or 1 or 2 or 7 or 8=>1,3 or 4 or 5=>.5,_=>0};
    public double Value(int i,double t)=>lanes[i]?.At(t)??Neutral(i);
    public Automation92 Change(int index,Curve92? lane){
        var copy=lanes.ToArray();copy[index]=lane;return new(copy,Bypass);
    }
    public Automation92 Toggle()=>new(lanes,!Bypass);
    public bool Equals(Automation92? other)
    {
        if(ReferenceEquals(this,other))return true;
        if(other==null||Bypass!=other.Bypass||Count!=other.Count)return false;
        for(int j=0;j<Size;j++){
            var x=lanes[j];var y=other[j];
            if(ReferenceEquals(x,y))continue;
            if(x==null||y==null||x.Shape!=y.Shape||x.Count!=y.Count)return false;
            for(int i=0;i<x.Count;i++)if(x[i]!=y[i])return false;
        }
        return true;
    }
    public override bool Equals(object? o)=>Equals(o as Automation92);
    public override int GetHashCode()=>HashCode.Combine(Count,Bypass);
    public object Pack()=>new {Bypass,Lanes=lanes.Select(c=>c==null?null:new {c.Shape,Nodes=c.Copy()}).ToArray()};
    public static Automation92 Unpack(JsonElement j){
        var array=j.GetProperty("Lanes");
        if(array.GetArrayLength()!=Size)throw new InvalidDataException("Wrong lane count.");
        var data=new Curve92?[Size];
        for(int i=0;i<Size;i++){
            var c=array[i];if(c.ValueKind==JsonValueKind.Null)continue;
            var knots=c.GetProperty("Nodes");
            if(knots.GetArrayLength() is <2 or >32)throw new InvalidDataException("Wrong point count.");
            data[i]=new Curve92(c.GetProperty("Shape").GetInt32(),knots.EnumerateArray().Select(
                k=>new Knot92(k.GetProperty("X").GetDouble(),k.GetProperty("Y").GetDouble())).ToArray());
        }
        return new(data,j.GetProperty("Bypass").GetBoolean());
    }
}
// Each voice owns its filter history. No UI object enters the audio callback.
public sealed class Bus92
{
    struct Band
    {
        public double Bass,Body,HighCut,LowCut;
    }
    readonly Band[] channels=new Band[2];
    public void Reset()=>Array.Clear(channels);
    public void CopyFrom(Bus92 prior)=>Array.Copy(prior.channels,channels,2);
    public static double Hertz(int lane,double v)=>lane==6?25*Math.Pow(160,v):90*Math.Pow(220,v);
    static double Coef(double hz)=>1-Math.Exp(-2*Math.PI*hz/48000);
    static double Gain(double y)=>Math.Pow(10,(y-.5)*1.2);
    public double Process(int c,double x,Automation92 a,double t)
    {
        ref var f=ref channels[c];
        f.Bass+=.02584*(x-f.Bass);
        f.Body+=.32477*(x-f.Body);
        double z=f.Bass*Gain(a.Value(3,t))+(f.Body-f.Bass)*Gain(a.Value(4,t))+(x-f.Body)*Gain(a.Value(5,t));
        double hp=a.Value(6,t),lp=a.Value(7,t);
        f.LowCut+=Coef(Hertz(6,hp))*(z-f.LowCut);
        z-=f.LowCut*Math.Min(1,hp*20);
        f.HighCut+=Coef(Hertz(7,lp))*(z-f.HighCut);
        z+=(f.HighCut-z)*Math.Min(1,(1-lp)*20);
        return z*a.Value(2,t);
    }
}

public sealed record Tonality93(int Key,int Alternate,double Score,double Margin)
{
    // Indices 0..11 are major, 12..23 minor. Each group begins at C.
    public static readonly Tonality93 Unknown=new(-1,-1,0,0);
    public bool Strong=>Key>=0&&Score>=.67&&Margin>=.085;
    public string Summary=>Key<0?"No clear key":Strong?Harmonic93.Name(Key)+" · likely":
        Harmonic93.Name(Key)+" · check "+Harmonic93.Name(Alternate);
}
public static class Harmonic93
{
    static readonly string[] Names=["C","D♭","D","E♭","E","F","G♭","G","A♭","A","B♭","B"];
    static int Valid(int key)=>key is >=0 and <24?key:throw new ArgumentOutOfRangeException(nameof(key));
    public static int Wheel(int key)=>(7*(Valid(key)%12+(key>=12?3:0))+7)%12+1;
    public static string Name(int key)=>key<0?"Unknown":Names[Valid(key)%12]+(key>=12?" minor":" major")+
        "  "+Wheel(key)+(key>=12?"A":"B");
    public static int Move(int key,int by)=>Valid(key)/12*12+(key%12+12+by%12)%12;
    public static bool Allowed(double existing,int by)=>double.IsFinite(existing)&&by>=-6&&by<=6&&Math.Abs(existing+by)<=12;
    public static int Grade(int a,int b)
    {
        int d=Math.Abs(Wheel(a)-Wheel(b));
        if(a==b)return 3;
        if(d==0)return 2;
        return a/12==b/12&&(d==1||d==11)?1:0;
    }
    public static string Relationship(int a,int b)=>Grade(a,b) switch{
        3=>"Same key",2=>"Relative major / minor",1=>"Neighbor on the wheel",_=>"Check for clashes"};
    public static int? Suggest(int a,int b,double existing)
    {
        if(a<0||b<0)return null;
        // Keep a compatible original. Prefer small moves, then closer harmonic relationships.
        int? best=null;int cost=int.MaxValue;
        for(int d=-3;d<=3;d++){
            if(!Allowed(existing,d))continue;
            int grade=Grade(a,Move(b,d));
            if(grade==0)continue;
            int value=Math.Abs(d)*4-grade;
            if(value<cost){cost=value;best=d;}
        }
        return best;
    }
    public static Region Prepare(Region clip,double ratio,int by)
    {
        if(!Allowed(clip.Pitch,by))throw new ArgumentException("B’s total pitch edit must stay within ±12 semitones.");
        return (clip with{At=0,FadeIn=0,Pitch=clip.Pitch+by,Tempo=clip.Tempo*ratio}).Check();
    }
}
public static class KeyFinder93
{
    const int N=8192,Rate=12000;
    static readonly double[][] Templates=[
        [6.5,1,3,1.35,4.9,3.5,1,5.4,1.4,3.35,1.3,2.9],
        [6.5,1,3,4.9,1.3,3.5,1,5.4,3.35,1.35,2.95,1.95]];
    static readonly double[] Window=Enumerable.Range(0,N).Select(i=>.5-.5*Math.Cos(2*Math.PI*i/(N-1))).ToArray();
    // Real and imaginary inputs carry left and right separately to avoid phase cancellation.
    static void Spectrum(double[] x,double[] y){
        for(int i=1,j=0;i<N;i++){
            int bit=N>>1;
            while((j&bit)!=0){j^=bit;bit>>=1;}
            j^=bit;
            if(i<j){(x[i],x[j])=(x[j],x[i]);(y[i],y[j])=(y[j],y[i]);}
        }
        for(int size=2;size<=N;size*=2){
            double c=Math.Cos(2*Math.PI/size),s=-Math.Sin(2*Math.PI/size);
            for(int pos=0;pos<N;pos+=size){
                double u=1,v=0;
                for(int k=pos;k<pos+size/2;k++){
                    int r=k+size/2;
                    double real=u*x[r]-v*y[r],imag=v*x[r]+u*y[r];
                    x[r]=x[k]-real;y[r]=y[k]-imag;x[k]+=real;y[k]+=imag;
                    (u,v)=(u*c-v*s,u*s+v*c);
                }
            }
        }
    }
    public static Tonality93 Detect(ReadOnlySpan<short> stereo,CancellationToken token=default)
    {
        token.ThrowIfCancellationRequested();
        int frames=stereo.Length/2;
        if(frames<N*4)return Tonality93.Unknown;
        int windows=Math.Min(48,1+(frames-4*N)/(N*2)),accepted=0;
        var x=new double[N];var y=new double[N];var power=new double[1400];
        var chroma=new double[12];var frame=new double[12];
        for(int w=0;w<windows;w++){
            token.ThrowIfCancellationRequested();
            int start=(int)((long)w*(frames-4*N)/Math.Max(1,windows-1));
            double energy=0;
            for(int i=0;i<N;i++){
                int f=(start+4*i)*2;
                double l=(stereo[f]+stereo[f+2]+stereo[f+4]+stereo[f+6])/131072.0;
                double r=(stereo[f+1]+stereo[f+3]+stereo[f+5]+stereo[f+7])/131072.0;
                x[i]=l*Window[i];y[i]=r*Window[i];energy+=l*l+r*r;
            }
            if(energy/N<1e-7)continue;
            Spectrum(x,y);
            double max=0,sumPower=0;
            for(int i=42;i<power.Length;i++){
                double p=x[i]*x[i]+y[i]*y[i]+x[N-i]*x[N-i]+y[N-i]*y[N-i];
                power[i]=p;max=Math.Max(max,p);sumPower+=p;
            }
            if(max<1e-6||max<sumPower*.012)continue;
            Array.Clear(frame);
            double total=0;
            for(int i=43;i<power.Length-1;i++){
                double p=power[i];
                if(p<max*.008||p<power[i-1]||p<=power[i+1])continue;
                double delta=.5*(power[i-1]-power[i+1])/(power[i-1]+power[i+1]-2*p);
                double hz=(i+delta)*Rate/N;
                double note=69+12*Math.Log2(hz/440);
                int m=(int)Math.Round(note);
                double weight=Math.Pow(p/max,.37)*(1-1.45*Math.Abs(note-m))/(1+hz/1600);
                frame[m%12]+=weight;total+=weight;
            }
            if(total<=0)continue;
            for(int k=0;k<12;k++)chroma[k]+=frame[k]/total;
            accepted++;
        }
        if(accepted==0||accepted*5<windows)return Tonality93.Unknown;
        double mean=chroma.Average(),variance=chroma.Sum(v=>(v-mean)*(v-mean));
        if(variance<.001||chroma.Count(v=>v>mean*.75)<3)return Tonality93.Unknown;
        double best=-2,next=-2;int winner=-1,second=-1;
        for(int key=0;key<24;key++){
            double[] model=Templates[key/12];double center=model.Average(),dot=0,norm=0;
            for(int k=0;k<12;k++){
                double d=model[k]-center;
                dot+=d*(chroma[(k+key)%12]-mean);norm+=d*d;
            }
            double score=dot/Math.Sqrt(variance*norm);
            if(score>best){next=best;second=winner;winner=key;best=score;}
            else if(score>next){next=score;second=key;}
        }
        return best<.43?Tonality93.Unknown:new Tonality93(winner,second,best,accepted<2?0:best-next);
    }
}

public sealed record Energy94(double Db,double Attack,double Bass,double Level)
{
    public bool Quiet=>Db< -57;
    public static Energy94 Read(ReadOnlySpan<short> stereo,bool tail,CancellationToken token=default)
    {
        token.ThrowIfCancellationRequested();
        int count=Math.Min(12*48000,stereo.Length/2),offset=tail?stereo.Length/2-count:0;
        double total=0,low=0,prev=0,flux=0,envelope=0,l=0,r=0;
        for(int i=0;i<count;i+=1200){
            token.ThrowIfCancellationRequested();
            double power=0;int end=Math.Min(i+1200,count);
            for(int j=i;j<end;j++){
                int k=2*(j+offset);
                double a=stereo[k]/32768.0,b=stereo[k+1]/32768.0;
                l+=.019*(a-l);r+=.019*(b-r);
                power+=a*a+b*b;low+=l*l+r*r;
            }
            double rms=Math.Sqrt(power/(2*(end-i)));
            if(i>0)flux+=Math.Max(0,rms-prev);
            envelope+=rms;prev=rms;total+=power;
        }
        double db=10*Math.Log10(Math.Max(1e-10,total/Math.Max(1,2*count)));
        double attack=Math.Clamp(4*flux/Math.Max(.00001,envelope),0,1);
        double bass=Math.Clamp(low/Math.Max(.00001,total),0,1);
        double level=db< -57?0:Math.Clamp(70*Math.Clamp((db+44)/36,0,1)+20*attack+10*bass,0,100);
        return new(db,attack,bass,level);
    }
}
public sealed record Pick94(Join9 Settings,string Why);
public sealed record Advice94(string Summary,string Action,Pick94[] Picks);
public static class Mixer94
{
    public static Advice94 Rank(Energy94 a,Energy94 b,double bpmA,double bpmB,bool pulseTrusted,
        int keyA,int keyB,bool keyTrusted,int goal,double limit,int fallbackBpm)
    {
        if(!double.IsFinite(limit)||limit<.25||limit>24||goal is <0 or >3)throw new ArgumentException("Check the available overlap and mixing goal.");
        bool silent=a.Quiet||b.Quiet;
        bool timed=pulseTrusted&&bpmA is >=40 and <=220&&bpmB is >=40 and <=220&&!silent;
        double gap=timed?Math.Abs(bpmA/bpmB-1):0;
        bool close=timed&&gap<=.025,apart=timed&&gap>.08;
        bool known=keyTrusted&&keyA is >=0 and <24&&keyB is >=0 and <24&&!silent;
        int grade=known?Harmonic93.Grade(keyA,keyB):-1;
        bool clash=grade==0,fit=grade>0;
        double delta=b.Level-a.Level;
        bool up=delta>=12,down=delta<=-12,heavy=Math.Min(a.Bass,b.Bass)>.28;
        bool rhythmic=close&&(a.Attack+b.Attack>.58);
        double[] scores=[
            56+(close?14:0)+(fit?16:0)-(clash?40:0)-(apart?24:0)-(up||down?8:0),
            25+(close?30:0)+(heavy?36:0)+(rhythmic?14:0)-(clash?34:0),
            42+(down?34:0)+(apart?14:0)+(clash?9:0)+(timed?8:0),
            31+(down?21:0)+(fit?20:0)-(clash?22:0)+(!timed?12:0),
            45+(clash?13:0)+(heavy?12:0)+(apart?6:0),
            18+(apart?32:0)+(down?11:0)+(clash?13:0),
            19+(up?28:0)+(fit?15:0),
            24+(up?43:0)+(rhythmic?22:0)+(clash?18:0),
            10+(rhythmic?42:0)+(fit?12:0),
            14+(rhythmic?34:0)+(up?16:0),
            24+(up?48:0)+(close?8:0)+(fit?6:0),
            14+(clash?49:0)+(apart?36:0)+(!timed?7:0)];
        if(goal==1){scores[0]+=28;scores[3]+=25;scores[4]+=18;}
        if(goal==2){scores[10]+=32;scores[7]+=25;scores[6]+=20;scores[9]+=20;}
        if(goal==3){scores[11]+=35;scores[5]+=32;scores[2]+=20;}
        if(!close){scores[1]-=50;scores[8]-=50;scores[9]-=50;}
        if(!timed)scores[2]-=22;
        if(silent)scores=[90,0,0,70,80,0,0,0,0,0,0,0];
        int fx=timed?(int)Math.Round(bpmA):Math.Clamp(fallbackBpm,40,220);
        string pace=timed?$"{bpmA:F1} → {bpmB:F1} BPM ({gap:P1} change)":"Tempo uncertain";
        string keys=known?Harmonic93.Relationship(keyA,keyB):"Key uncertain";
        string energy=silent?"Very quiet edge":up?"Energy rising":down?"Energy falling":"Similar energy";
        string summary=$"{pace}   •   {keys}   •   {energy}   {a.Level:F0} → {b.Level:F0} / 100";
        var tips=new List<string>();
        if(silent)tips.Add("Trim silence or move the join to louder material before relying on suggestions.");
        else{
            if(!timed)tips.Add("Check both BPM values by ear. Beat-dependent choices are downranked.");
            else if(gap>.20)tips.Add("Outside the stretch limit. Check for half or double BPM, then try a short break.");
            else if(!close)tips.Add("Try Match B to A first for longer blends.");
            else tips.Add("Check the kicks line up. Similar tempos can still be out of phase.");
            if(clash)tips.Add("Try Match key or separate the melodies.");
            if(!known)tips.Add("Check the key labels before overlapping vocals.");
            if(Math.Abs(a.Db-b.Db)>5)tips.Add($"Review the gain of {(b.Db>a.Db?"B":"A")} in Remix. The level gap is {Math.Abs(a.Db-b.Db):F1} dB RMS.");
        }
        Pick94 Build(int style){
            double beats=style switch{5 or 11=>2,0 or 3 or 6 or 10 when fit&&close=>8,_=>4};
            if(apart||clash)beats=Math.Min(beats,2);
            double length=timed?beats*60/bpmA:style==11?1:2;
            double amount=style switch{7 or 11=>1,2 or 3 or 6 or 9=>.60,8=>.75,_=>.85};
            string why=style switch{
                0=>fit?"Compatible keys let the melodies overlap. Listen for competing vocals.":"A gentle fade gives you a simple comparison before adding effects.",
                1=>heavy?"Both clips carry bass. Swapping the lows reduces competing kicks.":"Close tempos favor a clean handoff of the bass.",
                2=>down?"Echo softens the move into a quieter section.":"Repeats let A trail off while B takes over.",
                3=>"A short room tail softens the exit. Check that the words stay clear.",
                4=>heavy?"Thin out the low end of B as it enters to avoid a bass buildup.":"A change of brightness separates the two parts.",
                5=>"The slowdown signals a deliberate change of pace.",
                6=>"A reversed layer introduces B before the main beat.",
                7=>up?"Leave space just before the louder entrance of B.":"Briefly duck A so B can land on its own.",
                8=>"A repeating slice works best with a clear, steady pulse.",
                9=>"A short fill connects two rhythmic sections. Check the FX BPM first.",
                10=>up?"Build tension into the higher energy of B.":"Use a rising sweep to draw attention to B.",
                _=>"A deliberate gap keeps competing rhythms and melodies apart."};
            var settings=new Join9(style,Math.Clamp(length,.25,limit),amount,fx).Check();
            return new(settings,why+(length>limit?" Shortened to fit these clips.":""));
        }
        return new(summary,string.Join(" ",tips),Enumerable.Range(0,12).OrderByDescending(i=>scores[i]).Take(3).Select(Build).ToArray());
    }
}

public static class Preparation95
{
    public static bool CanOverlap(Region a,Region b,int cpus,long memory)=>
        cpus>=4&&memory>=4L*1024*1024*1024&&!a.Reverse&&!b.Reverse&&
        a.Duration<=900&&b.Duration<=900&&a.To-a.From<=900&&b.To-b.From<=900;
    public static async Task Prepare(Region a,Region b,string first,string second,CancellationToken token,bool? parallel=null)
    {
        token.ThrowIfCancellationRequested();
        if(string.Equals(Path.GetFullPath(first),Path.GetFullPath(second),StringComparison.OrdinalIgnoreCase)||
           File.Exists(first)||File.Exists(second))throw new IOException("Expected two fresh render paths.");
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(20));
        async Task Render(Region clip,string path){
            try{await Remix.Render([clip],path,deadline.Token).ConfigureAwait(false);}
            catch{deadline.Cancel();throw;}
        }
        try{
            if(parallel??CanOverlap(a,b,Environment.ProcessorCount,GC.GetGCMemoryInfo().TotalAvailableMemoryBytes))
                await Task.WhenAll(Render(a,first),Render(b,second)).ConfigureAwait(false);
            else{
                await Render(a,first).ConfigureAwait(false);
                await Render(b,second).ConfigureAwait(false);
            }
        }catch(OperationCanceledException)when(!token.IsCancellationRequested){
            throw new TimeoutException("Audio preparation did not finish in 20 minutes. Check the clips or try shorter sections.");
        }
    }
}