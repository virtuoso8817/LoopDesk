using System.IO;
using LoopDesk.Audio;
using Xunit;
namespace LoopDesk.Checks;
public sealed class Transition9Tests:IDisposable
{
    readonly DirectoryInfo dir=Directory.CreateTempSubdirectory("LD9-");
    string F(string name)=>Path.Combine(dir.FullName,name);
    public void Dispose()=>dir.Delete(true);
    const int R=48000;
    static void Signal(string file,int seed)
    {
        using var w=new BinaryWriter(File.Create(file));
        w.Write("RIFF"u8);w.Write(36+R*4);w.Write("WAVEfmt "u8);w.Write(16);
        w.Write((short)1);w.Write((short)2);w.Write(R);w.Write(R*4);w.Write((short)4);w.Write((short)16);
        w.Write("data"u8);w.Write(R*4);
        for(int i=0;i<R;i++){
            w.Write((short)(30000*Math.Sin(i*.0123*seed)));
            w.Write((short)(28000*Math.Cos(i*.0167*seed)));
        }
    }
    Pair9 Create()
    {
        Signal(F("a.wav"),1);Signal(F("b.wav"),2);
        return new(F("a.wav"),F("b.wav"));
    }
    [Fact] public void AllTwelveDistinctAndProtected()
    {
        var pair=Create();var signatures=new HashSet<string>();
        for(int style=0;style<12;style++){
            var s=new Join9(style,1,1,180);
            var values=Enumerable.Range(1,200).Select(i=>pair.Sample(i*233,0,s)).ToArray();
            Assert.True(signatures.Add(string.Join(",",values)));
            Assert.All(values.Skip(1),v=>Assert.InRange((int)v,-31786,31786));
        }
    }
    [Fact] public void SettingsChecked()
    {
        var s=new Join9(9,.5,.66,97);
        Assert.Equal(s,Join9.Decode(s.Encode()));
        Assert.Throws<ArgumentException>(()=>(s with{Amount=double.NaN}).Check());
        Assert.Throws<ArgumentException>(()=>(s with{Style=12}).Check());
        Assert.Throws<ArgumentException>(()=>(s with{Bpm=0}).Check());
        var pair=Create();
        Assert.Throws<ArgumentException>(()=>pair.Validate(new()));
    }
    [Fact] public void HistoryBranches()
    {
        var h=new JoinHistory9(new());
        h.Add(new(1));h.Add(new(2));Assert.Equal(1,h.Step(-1).Style);
        Assert.Equal(2,h.Step(1).Style);h.Step(-1);h.Add(new(4));Assert.False(h.Forward);
    }
    [Fact] public void PreviewMatchesEveryJoinedFrame()
    {
        var pair=Create();var s=new Join9(3,.5,.72);
        string file=F("result.wav");pair.Write(file,s);
        var reader=new Audition9(pair,s,false);
        var buffer=new float[R*3];
        Assert.Equal(buffer.Length,reader.Read(buffer));
        Assert.Equal(0,reader.Read(buffer));
        using var b=new BinaryReader(File.OpenRead(file));b.BaseStream.Position=44;
        bool equal=true;
        foreach(float v in buffer)equal&=v==b.ReadInt16()/32768f;
        Assert.True(equal);
        Assert.Equal(b.BaseStream.Length,b.BaseStream.Position);
    }
    [Fact] public void RawHasBothFullClipsAndLoops()
    {
        var pair=Create();var s=new Join9(1,.5);
        var player=new Audition9(pair,s,true){Repeat=true};
        var buffer=new float[R*4+2];
        Assert.Equal(buffer.Length,player.Read(buffer));
        Assert.Equal(1,player.Position);Assert.Equal(buffer[1],buffer[^1]);
        Assert.Equal(0f,buffer[2*R]);
    }
    [Fact] public void LiveUpdateAndSeek()
    {
        var pair=Create();var s=new Join9(11,1,0);
        var player=new Audition9(pair,s,false);var buffer=new float[2];
        player.Seek(R/2);player.Read(buffer);Assert.NotEqual(0f,buffer[0]);
        player.Settings=s with{Amount=1};player.Read(buffer);Assert.Equal(0f,buffer[0]);
    }
    [Fact] public void RefusesOverwriteAndHonorsCancellation()
    {
        var pair=Create();var s=new Join9(1,.5);
        Assert.Throws<IOException>(()=>pair.Write(F("a.wav"),s));
        Assert.Throws<OperationCanceledException>(()=>pair.Write(F("cancel.wav"),s,new CancellationToken(true)));
        Assert.False(File.Exists(F("cancel.wav")));
    }
    [Fact] public void JoinedProjectReopens()
    {
        var pair=Create();string file=F("join.wav");
        pair.Write(file,new(5,.5));
        MixProject.Save(F("mix.ldmix"),new MixState([new Lane(Remix.Load(file))],0,0,false));
        var data=MixProject.Open(F("mix.ldmix"),F("opened"));
        Assert.Equal(File.ReadAllBytes(file),File.ReadAllBytes(Assert.Single(data.Lanes).Audio.File));
    }
    [Fact] public async Task EditedAudioThroughFfmpeg()
    {
        Create();
        await Remix.Render([new Region(F("a.wav"),0,1,Reverse:true)],F("print.wav"));
        var pair=new Pair9(F("print.wav"),F("b.wav"));
        pair.Write(F("combined.wav"),new(4,.5));
        Assert.InRange(Remix.Load(F("combined.wav")).Duration,1.499,1.501);
    }
    static short[] Click91(double bpm,double offset=.125,int seconds=12)
    {
        var data=new short[seconds*R*2];
        for(double t=offset;t<seconds;t+=60/bpm){
            int pos=(int)Math.Round(t*R);
            for(int i=0;i<1200&&pos+i<R*seconds;i++)
                data[2*(pos+i)+1]=(short)(26000*Math.Exp(-i/340.0)*Math.Sin(.09*i));
        }
        return data;
    }
    [Fact] public void Detect91SeveralRates()
    {
        foreach(double value in new[]{75,97.5,120,137,174}){
            var pulse=Pulse91.Measure(Click91(value),false);
            Assert.True(pulse.Reliable);
            Assert.InRange(Math.Abs(pulse.Bpm-value),0,.35);
            Assert.InRange(Math.Abs(pulse.Phase-.125),0,.016);
        }
    }
    [Fact] public void Quiet91NoInventedBeat()
    {
        Assert.Equal(0d,Pulse91.Measure(new short[2*R*5],false).Bpm);
        Assert.False(Pulse91.Measure(Click91(100,.1,1),false).Reliable);
    }
    [Fact] public void Align91TailAndHead()
    {
        var a=Pulse91.Measure(Click91(120,.125,11),true,120);
        var b=Pulse91.Measure(Click91(120,.325),false,120);
        double seconds=Pulse91.Align(4,10,a,b);
        Assert.InRange(seconds,4.19,4.21);
        Assert.InRange(Pulse91.Align(4,4,a,b),3.69,3.71);
    }
    [Fact] public void Guard91Ranges()
    {
        Assert.Equal(1.125,Pulse91.Ratio(135,120),6);
        Assert.Throws<ArgumentException>(()=>Pulse91.Ratio(80,160));
        Assert.Throws<ArgumentException>(()=>Pulse91.Ratio(double.NaN,110));
        Assert.Throws<ArgumentException>(()=>Pulse91.Measure([],true,230));
        Assert.Throws<OperationCanceledException>(()=>Pulse91.Measure([],true,0,new CancellationToken(true)));
    }
    [Fact] public async Task Match91RenderAndCompare()
    {
        var data=Click91(110);
        using(var w=new BinaryWriter(File.Create(F("pulse.wav")))){
            int size=data.Length*2;
            w.Write("RIFF"u8);w.Write(36+size);w.Write("WAVEfmt "u8);w.Write(16);
            w.Write((short)1);w.Write((short)2);w.Write(R);w.Write(R*4);w.Write((short)4);w.Write((short)16);
            w.Write("data"u8);w.Write(size);
            foreach(var v in data)w.Write(v);
        }
        var clip=new Region(F("pulse.wav"),0,12,Tempo:Pulse91.Ratio(120,110));
        await Remix.Render([clip],F("matched.wav"));
        var pair=new Pair9(F("pulse.wav"),F("matched.wav"));
        var result=pair.Analyze91(false);
        Assert.InRange(result.Bpm,119.4,120.6);
        Assert.InRange(Remix.Load(F("matched.wav")).Duration,10.999,11.001);
        var settings=new Join9(2,4,1,120);
        pair.Write(F("joined.wav"),settings);
        var audition=new Audition9(pair,settings,false);
        var samples=new float[20*R];
        Assert.Equal(samples.Length,audition.Read(samples));
        using var reader=new BinaryReader(File.OpenRead(F("joined.wav")));
        reader.BaseStream.Position=44+5*R*4;
        bool same=true;
        foreach(float sample in samples)same&=reader.ReadInt16()/32768f==sample;
        Assert.True(same);
    }
    [Fact] public void Drum91HitsHaveAttackAndDecay()
    {
        var pair=Create();
        var fill=new Join9(9,1,1,120);
        var power=fill with{Style=0};
        int Difference(int i)=>Math.Abs(pair.Sample(i,0,fill)-pair.Sample(i,0,power));
        // The second half-beat starts at 12000 frames and the third at 24000.
        foreach(int start in new[]{12000,24000}){
            Assert.Equal(0,Difference(start));
            double attack=Enumerable.Range(start+100,1000).Average(i=>Difference(i));
            double tail=Enumerable.Range(start+10500,1000).Average(i=>Difference(i));
            Assert.True(attack>200&&attack>tail*5,$"Drum hit at {start} frames: attack {attack}, tail {tail}.");
        }
    }
    static Curve92 Flat92(double y)=>new Curve92(0,new Knot92(0,y),new Knot92(1,y));
    static Join9 Full92(){
        var curves=Automation92.Empty;
        for(int i=0;i<Automation92.Size;i++)
            curves=curves.Change(i,new Curve92(i%3,new Knot92(0,.25),new Knot92(.4,.8),new Knot92(1,.35)));
        return new Join9(2,.75,.83,180){Curves=curves};
    }
    [Fact] public void Shapes92EndpointsAndValues(){
        for(int i=0;i<3;i++){
            var curve=new Curve92(i,new Knot92(0,0),new Knot92(.5,1),new Knot92(1,0));
            Assert.Equal(0d,curve.At(0));Assert.Equal(1d,curve.At(.5));Assert.Equal(0d,curve.At(1));
            Assert.Equal(new[]{.25,.15625,.0625}[i],curve.At(.125),8);
        }
    }
    [Fact] public void Invalid92CurvesRejected(){
        Assert.Throws<InvalidDataException>(()=>Flat92(double.NaN));
        Assert.Throws<InvalidDataException>(()=>Flat92(1.1));
        Assert.Throws<InvalidDataException>(()=>new Curve92(3,new Knot92(0,0),new Knot92(1,1)));
        Assert.Throws<InvalidDataException>(()=>new Curve92(1,new Knot92(0,0),new Knot92(0,1),new Knot92(1,1)));
        Assert.Throws<InvalidDataException>(()=>new Curve92(0,new Knot92[33]));
    }
    [Fact] public void Presets92AndLegacy(){
        var s=Full92();
        Assert.Equal(s,Join9.Decode(s.Encode()));
        var off=s with{Curves=s.Curves.Toggle()};
        Assert.Equal(off,Join9.Decode(off.Encode()));
        var old=Join9.Decode("{\"Version\":1,\"Style\":1,\"Seconds\":2,\"Amount\":0.75,\"Bpm\":123}");
        Assert.Equal(new Join9(1,2,.75,123),old);
    }
    [Fact] public void History92SnapshotsAreImmutable(){
        var points=Flat92(.33).Copy();
        var m=new Curve92(1,points);
        points[1]=new Knot92(1,1);
        var s=Full92();var h=new JoinHistory9(s);
        h.Add(s with{Curves=s.Curves.Change(2,m)});
        Assert.Equal(s,h.Step(-1));
        Assert.Equal(.33,h.Step(1).Curves.Value(2,1),6);
    }
    [Fact] public void Bypass92AndRawRemainUnaltered(){
        var pair=Create();var s=Full92();var clean=s with{Curves=Automation92.Empty};
        var bypass=s with{Curves=s.Curves.Toggle()};
        for(int i=0;i<s.Frames;i+=101){
            Assert.Equal(pair.Sample(i,1,clean),pair.Sample(i,1,bypass));
            Assert.Equal(pair.Sample(i,0,clean,true),pair.Sample(i,0,s,true));
        }
    }
    [Fact] public void Each92LaneChangesSignal(){
        var pair=Create();var clean=new Join9(3,.75,.9,180);
        for(int lane=0;lane<Automation92.Size;lane++){
            double y=Automation92.Neutral(lane)==1?.18:.93;
            var s=clean with{Curves=Automation92.Empty.Change(lane,Flat92(y))};
            var bus=new Bus92();long change=0;
            for(int i=0;i<s.Frames;i++)change+=Math.Abs(pair.Sample(i,0,s,false,bus)-pair.Sample(i,0,clean));
            Assert.True(change>10000,$"Lane {lane} failed to alter the signal.");
        }
    }
    [Fact] public void Automated92WavMatchesChunkedPlayback(){
        var pair=Create();var s=Full92();string name=F("curves.wav");pair.Write(name,s);
        var player=new Audition9(pair,s,false);var block=new float[734];
        using var b=new BinaryReader(File.OpenRead(name));b.BaseStream.Position=44;
        int read,total=0;
        while((read=player.Read(block))>0){
            for(int i=0;i<read;i++)if(block[i]!=b.ReadInt16()/32768f)throw new InvalidDataException($"Preview mismatch at {total+i}.");
            total+=read;
        }
        Assert.Equal(2*pair.Total(s.Frames),total);
        Assert.Equal(b.BaseStream.Length,b.BaseStream.Position);
    }
    [Fact] public void Automation92MutedCentreAndCleanEdges(){
        var pair=Create();var s=new Join9(0,.5){Curves=Automation92.Empty.Change(2,Flat92(0))};
        var dry=s with{Curves=Automation92.Empty};
        Assert.Equal((short)0,pair.Sample(7000,1,s));
        Assert.Equal(pair.Sample(0,0,dry),pair.Sample(0,0,s));
        Assert.Equal(pair.Sample(s.Frames-1,0,dry),pair.Sample(s.Frames-1,0,s));
    }
    static short[] Chord93(int key)
    {
        int[] intervals=[0,key<12?4:3,7];
        var samples=new short[R*4];
        foreach(int interval in intervals){
            double hz=440*Math.Pow(2,(60+key%12+interval-69)/12.0);
            for(int i=0;i<R*2;i++){
                samples[2*i]+=(short)(5700*Math.Sin(2*Math.PI*hz*i/R));
                samples[2*i+1]=(short)-samples[2*i];
            }
        }
        return samples;
    }
    [Fact] public void Keys93AllMajorAndMinor(){
        for(int key=0;key<24;key++)
            Assert.Equal(key,KeyFinder93.Detect(Chord93(key)).Key);
    }
    [Fact] public void Keys93UnpitchedAndCancelled(){
        Assert.Equal(-1,KeyFinder93.Detect(new short[4*R]).Key);
        Assert.Equal(-1,KeyFinder93.Detect(new short[32]).Key);
        var single=new short[4*R];
        for(int i=0;i<2*R;i++)single[2*i]=(short)(8000*Math.Sin(2*Math.PI*440*i/R));
        Assert.Equal(-1,KeyFinder93.Detect(single).Key);
        Assert.Throws<OperationCanceledException>(()=>KeyFinder93.Detect([],new CancellationToken(true)));
    }
    [Fact] public void Wheel93NeighborsAndRelatives(){
        Assert.Equal(8,Harmonic93.Wheel(0));Assert.Equal(8,Harmonic93.Wheel(21));
        Assert.Equal(3,Harmonic93.Grade(0,0));Assert.Equal(2,Harmonic93.Grade(0,21));
        Assert.Equal(1,Harmonic93.Grade(0,7));Assert.Equal(1,Harmonic93.Grade(4,11));
        Assert.Equal(0,Harmonic93.Grade(0,6));
        Assert.Equal(23,Harmonic93.Move(12,-1));
        Assert.Equal(0,Harmonic93.Move(11,1));
    }
    [Fact] public void Match93MinimalShift(){
        Assert.Null(Harmonic93.Suggest(-1,0,0));
        Assert.Equal<int?>(0,Harmonic93.Suggest(0,21,0));
        Assert.Equal<int?>(-2,Harmonic93.Suggest(0,2,0));
        for(int a=0;a<24;a++)for(int b=0;b<24;b++){
            int? suggestion=Harmonic93.Suggest(a,b,0);
            if(suggestion is not int shift)continue;
            Assert.InRange(shift,-3,3);
            Assert.True(Harmonic93.Grade(a,Harmonic93.Move(b,shift))>0);
            for(int d=-Math.Abs(shift)+1;d<Math.Abs(shift);d++)
                Assert.Equal(0,Harmonic93.Grade(a,Harmonic93.Move(b,d)));
        }
    }
    [Fact] public void Pitch93HonorsExistingEdits(){
        var r=new Region("clip.wav",0,6,At:4,Pitch:10,Tempo:.9,Reverse:true);
        var next=Harmonic93.Prepare(r,1.1,2);
        Assert.Equal(12d,next.Pitch);Assert.Equal(.99,next.Tempo,6);
        Assert.True(next.Reverse);Assert.Equal(0d,next.At);Assert.Equal(10d,r.Pitch);
        Assert.Throws<ArgumentException>(()=>Harmonic93.Prepare(r,1,3));
        Assert.Throws<ArgumentException>(()=>Harmonic93.Prepare(r,1,-7));
    }
    [Fact] public async Task Pitch93RendersWithoutDrifting(){
        var samples=Chord93(0);
        string input=F("original.wav");
        using(var w=new BinaryWriter(File.Create(input))){
            int size=samples.Length*2;
            w.Write("RIFF"u8);w.Write(36+size);w.Write("WAVEfmt "u8);w.Write(16);
            w.Write((short)1);w.Write((short)2);w.Write(R);w.Write(R*4);w.Write((short)4);w.Write((short)16);
            w.Write("data"u8);w.Write(size);
            foreach(short v in samples)w.Write(v);
        }
        var saved=File.ReadAllBytes(input);
        foreach(double ratio in new[]{1.0,1.1}){
            string name=F(ratio==1?"tuned.wav":"faster.wav");
            var clip=Harmonic93.Prepare(new Region(input,0,2),ratio,2);
            await Remix.Render([clip],name);
            var pair=new Pair9(input,name);
            Assert.Equal(0,pair.Key93(true).Key);Assert.Equal(2,pair.Key93(false).Key);
            Assert.InRange(Math.Abs(Remix.Load(name).Duration-2/ratio),0,.001);
        }
        Assert.Equal(saved,File.ReadAllBytes(input));
    }
    static Energy94 E94(double level,double bass=.1,double attack=.2)=>new(-20,attack,bass,level);
    static Advice94 Rank94(double a=50,double b=50,double bpm=120,int key=0,int goal=0,double max=10)=>
        Mixer94.Rank(E94(a),E94(b),120,bpm,true,0,key,true,goal,max,120);
    [Fact] public void Energy94SilenceAndCancellation(){
        var e=Energy94.Read(new short[96000],false);
        Assert.True(e.Quiet);Assert.Equal(0d,e.Level);
        Assert.Throws<OperationCanceledException>(()=>Energy94.Read([],false,new CancellationToken(true)));
        var picks=Mixer94.Rank(e,e,0,0,false,-1,-1,false,0,1,120);
        Assert.Equal(0,picks.Picks[0].Settings.Style);
        Assert.Contains("Trim silence",picks.Action);
    }
    [Fact] public void Energy94UsesLocalStereoEdges(){
        var data=new short[24*R*2];
        for(int i=0;i<24*R;i++){
            int value=(int)((i<12*R?1000:18000)*Math.Sin(i*.012));
            data[2*i]=(short)value;data[2*i+1]=(short)-value;
        }
        var a=Energy94.Read(data,false);var b=Energy94.Read(data,true);
        Assert.True(b.Db-a.Db>24);Assert.True(b.Level>a.Level+30);
        Assert.True(b.Bass>.4);
    }
    [Fact] public void Rank94TempoAndKeyChangeAdvice(){
        var easy=Rank94();
        Assert.Equal(0,easy.Picks[0].Settings.Style);
        Assert.Equal(4d,easy.Picks[0].Settings.Seconds);
        var difficult=Rank94(bpm:90,key:6);
        Assert.Equal(11,difficult.Picks[0].Settings.Style);
        Assert.Contains("stretch limit",difficult.Action);
        Assert.Contains("Match key",difficult.Action);
        Assert.True(difficult.Picks[0].Settings.Seconds<easy.Picks[0].Settings.Seconds);
        Assert.NotEqual(0,Rank94(key:6).Picks[0].Settings.Style);
    }
    [Fact] public void Rank94EnergyAndGoals(){
        Assert.Equal(10,Rank94(a:30,b:80).Picks[0].Settings.Style);
        Assert.Equal(2,Rank94(a:80,b:30).Picks[0].Settings.Style);
        var low=E94(50,.7,.7);
        var picks=Mixer94.Rank(low,low,120,121,true,0,21,true,0,10,120);
        Assert.Equal(1,picks.Picks[0].Settings.Style);
        Assert.NotEqual(Rank94(bpm:90).Picks[0].Settings.Style,Rank94(bpm:90,goal:3).Picks[0].Settings.Style);
    }
    [Fact] public void Rank94MissingInformation(){
        var report=Mixer94.Rank(E94(20),E94(30),0,double.NaN,false,-1,-1,false,0,2,96);
        Assert.Contains("uncertain",report.Summary);
        Assert.All(report.Picks,p=>{
            Assert.Equal(96,p.Settings.Bpm);
            Assert.DoesNotContain(p.Settings.Style,new[]{1,8,9});
        });
    }
    [Fact] public void Rank94BoundedAndRepeatable(){
        foreach(int goal in Enumerable.Range(0,4))
        foreach(int key in Enumerable.Range(0,24))
        foreach(double tempo in new[]{40d,80,119,120,128,190,220}){
            var picks=Rank94(bpm:tempo,key:key,goal:goal,max:.31).Picks;
            Assert.Equal(3,picks.Length);
            Assert.Equal(3,picks.Select(p=>p.Settings.Style).Distinct().Count());
            Assert.Equal(picks,Rank94(bpm:tempo,key:key,goal:goal,max:.31).Picks);
            foreach(var p in picks)Assert.InRange(p.Settings.Check().Seconds,.25,.31);
        }
    }
    [Fact] public void Rank94PreservesCurvesAndUndo(){
        var original=Full92();
        var history=new JoinHistory9(original);
        var proposed=Rank94().Picks[0].Settings with{Curves=original.Curves};
        Assert.Equal(original,history.Current);
        history.Add(proposed);
        Assert.Same(original.Curves,history.Current.Curves);
        Assert.Equal(original,history.Step(-1));
    }
    [Fact] public void Prep95ConservativeLimits(){
        var r=new Region("a.wav",0,30);
        Assert.True(Preparation95.CanOverlap(r,r,4,8L<<30));
        Assert.False(Preparation95.CanOverlap(r,r,2,8L<<30));
        Assert.False(Preparation95.CanOverlap(r,r,8,2L<<30));
        Assert.False(Preparation95.CanOverlap(r,r with{Reverse=true},8,8L<<30));
        Assert.False(Preparation95.CanOverlap(r with{To=901},r,8,8L<<30));
    }
    [Fact] public async Task Prep95CancellationAndExistingFiles(){
        var r=new Region("unused.wav",0,1);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>Preparation95.Prepare(r,r,F("x.wav"),F("y.wav"),new CancellationToken(true)));
        Assert.False(File.Exists(F("x.wav")));
        Signal(F("source.wav"),1);
        var bytes=File.ReadAllBytes(F("source.wav"));
        await Assert.ThrowsAsync<IOException>(()=>Preparation95.Prepare(r,r,F("source.wav"),F("y.wav"),CancellationToken.None));
        Assert.Equal(bytes,File.ReadAllBytes(F("source.wav")));
    }
    [Fact] public async Task Prep95SerialAndConcurrentAgree(){
        Signal(F("one.wav"),1);Signal(F("two.wav"),2);
        var a=new Region(F("one.wav"),0,1);var b=new Region(F("two.wav"),0,1,Pitch:2);
        await Preparation95.Prepare(a,b,F("a.wav"),F("b.wav"),CancellationToken.None,false);
        await Preparation95.Prepare(a,b,F("x.wav"),F("y.wav"),CancellationToken.None,true);
        Assert.Equal(File.ReadAllBytes(F("a.wav")),File.ReadAllBytes(F("x.wav")));
        Assert.Equal(File.ReadAllBytes(F("b.wav")),File.ReadAllBytes(F("y.wav")));
    }
    [Fact] public void Preview95RepeatedStopsAndSeeksStayBounded(){
        var pair=Create();var block=new float[960];
        for(int round=0;round<12;round++){
            var player=new Audition9(pair,Full92() with{Style=round},false){Repeat=true};
            for(int n=0;n<14;n++){
                player.Seek(3557*n);
                player.Settings=player.Settings with{Amount=n/14.0};
                Assert.Equal(block.Length,player.Read(block));
                Assert.True(Array.TrueForAll(block,v=>float.IsFinite(v)&&Math.Abs(v)<=1));
            }
        }
    }
    [Fact] public void Health96MeterDeadline(){
        var meter=new Meter96();
        meter.Record(System.Diagnostics.Stopwatch.Frequency/200,480,48000);
        Assert.Equal(1L,meter.Count);Assert.Equal(0L,meter.Late);Assert.Equal(10d,meter.Budget);
        meter.Record(System.Diagnostics.Stopwatch.Frequency/50,480,48000);
        Assert.Equal(1L,meter.Late);Assert.InRange(meter.Peak,19.95,20.05);
        meter.Record(1,0,48000);Assert.Equal(2L,meter.Count);
    }
    [Fact] public void Health96ConcurrentCounters(){
        var meter=new Meter96();
        Parallel.For(0,10000,i=>meter.Record(System.Diagnostics.Stopwatch.Frequency,480,48000));
        Assert.Equal(10000L,meter.Count);Assert.Equal(10000L,meter.Late);
    }
    [Fact] public void Health96NoAllocationInMeter(){
        var meter=new Meter96();
        for(int i=0;i<200;i++){using var mark=meter.Start(480,48000);}
        long start=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<10000;i++){using var mark=meter.Start(480,48000);}
        long delta=GC.GetAllocatedBytesForCurrentThread()-start;
        Assert.Equal(0L,delta);
    }
    [Fact] public async Task Health96CapsEncoderLog(){
        using var stream=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(new string('z',70000)+"error-end"));
        using var reader=new StreamReader(stream);
        string text=await Health96.ReadErrors96(reader);
        Assert.Equal(16384,text.Length);Assert.EndsWith("error-end",text);
    }
    [Fact] public void Health96CapturesTransitionRead(){
        var preview=new Audition9(Create(),new Join9(2,.5),false);
        long before=Health96.Transition.Count;
        Assert.Equal(960,preview.Read(new float[960]));
        Assert.True(Health96.Transition.Count>before);
    }
}