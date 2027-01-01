#define RECORDED89
using NAudio.Wave;
namespace LoopDesk.Audio;

// Short offline teaching examples. One frame is a left/right pair at 48 kHz.
public static class Listen89
{
    public const int Rate=48000, Limit=12*Rate;
    static int At(double seconds)=>2*(int)Math.Round(seconds*Rate);
    public static string Cue(string id)=>id switch{
        "Start" or "Path88"=>"First the beat, then the four-note phrase joins it. Tap four steady pulses.",
        "BeatWindow"=>"At 100 BPM the hat ticks twice per beat. Kick and snare alternate underneath.",
        "Grid88"=>"Count 1 and 2 and 3 and 4 and. The third row plays only on the ands.",
        "Kit88"=>"Ke and Na take turns. In the second bar listen for Open Na replacing Na.",
        "Swap88"=>"The same four hits on dhol, then dholak. Compare the bass and treble tails.",
        "Drums88"=>"Three bars of the acoustic groove. Listen for the two toms at the very end of bar four.",
        "PianoWindow"=>"C4, E4, G4, E4 at 100 BPM. The third note is the highest.",
        "FirstChord89"=>"Three notes together on beat one. Listen for a single attack.",
        "Join"=>"Drums and piano start together. Follow the pulse through all four bars.",
        "MainWindow"=>"One short phrase repeats twice. Listen for the exact point where the loop returns.",
        "StudioWindow"=>"Four even recording cues, then a quieter set. Keep your spoken count clear over these clicks.",
        "Pulse"=>"Four beats at 80 BPM, then four at 120. Same beat count, different duration.",
        "PitchBasics"=>"C major rises one step at a time. Listen for the higher C at the end.",
        "Harmony"=>"C major followed by C minor. Only the middle note moves.",
        "Edit"=>"A late second note, then the same phrase on the grid. Listen for the uneven gap.",
        "Devices"=>"Four repeated piano notes grow from soft to strong. Try copying the velocity changes.",
        "SampleLibrary7" or "Library7"=>"Piano, then acoustic guitar on the same notes. Compare the attacks.",
        "Touch"=>"Short piano notes with pedal off and on, then a guitar chord together and strummed.",
        "Orchestra71"=>"Flute followed by violin. Listen to how each note begins.",
        "Arrange"=>"Drums enter first. Piano joins for one bar and then plays alone.",
        "Patterns"=>"A steady pattern followed by a variation with a two-hit fill.",
        "Timing"=>"A high guide click and a late low hit, then both land together.",
        "RemixWindow" or "Finish88"=>"A short crossfade from piano to guitar. Listen for a smooth handover in the middle.",
        "Timeline"=>"Drums start alone. The piano enters exactly one bar later.",
        "Pitch"=>"The phrase at its original pitch, an octave higher, then reversed.",
        "RackWindow"=>"First dry, then a delayed repeat after each note. Listen in the gaps.",
        "Tone"=>"Original phrase, then a softened high end. Listen to the attack of each note.",
        "Space"=>"A centred phrase followed by echoes alternating left and right. Try headphones.",
        "Files"=>"A piano phrase, then the rendered copy. They should sound identical.",
        "Projects"=>"Hear the full mix, then the piano alone, then both parts back together.",
        "Export"=>"Listen for a clean first attack and a smooth fade to silence.",
        "Silent"=>"Left, right, then centre. Start at low volume. Check your output device if you hear nothing.",
        "Diagnose"=>"An abrupt, gated rhythm followed by softer releases. Listen to the ends of notes.",
        "Keys"=>"Two passes of a short loop. Try stopping the example on the first beat of the second pass.",
        "Glossary"=>"A single note, a chord, then a line of notes. Which sounds can you hum?",
        "Mood88"=>"A bright, faster phrase followed by a slower minor version. Generated takes will vary.",
        "Lock88"=>"Two bars, then a repeat. Only the melody in the second bar changes. Follow the held chord.",
        "Select88"=>"The rhythm stays fixed. Listen for the two middle pitches changing on the repeat.",
        "Tone88"=>"Compare the same notes on piano, guitar, flute and violin.",
        "Mix88"=>"Piano dry, then with a short room tail. Listen between notes.",
        "Voice88"=>"A count-in followed by a beat with a guide tone on each pulse. Try speaking in its place.",
        "Setup88"=>"Soft piano sound check. Find a comfortable volume before you start.",
        "Ear88"=>"Hear the same three notes separately and together. Name the chord quality.",
        _=>"Listen for the four-beat pulse. Try tapping along, then compare your take."
    };
    public static bool Recorded {
        get {
#if RECORDED89
            return true;
#else
            return false;
#endif
        }
    }
    static float[] Read(ISampleProvider source,int frames,CancellationToken token){
        var data=new float[2*Math.Clamp(frames,1,Limit)];
        int offset=0;
        while(offset<data.Length){
            token.ThrowIfCancellationRequested();
            int n=source.Read(data.AsSpan(offset,Math.Min(8192,data.Length-offset)));
            if(n<=0)break;
            offset+=n;
        }
        return offset==data.Length?data:data[..offset];
    }
    public static float[] Capture(BeatPlan plan,CancellationToken token)=>
        Read(new BeatEngine(plan,plan.Length(1)),(int)Math.Min(Limit,plan.Length(1)),token);
    public static float[] Capture(RollScore score,CancellationToken token){
        token.ThrowIfCancellationRequested();
        return Read(new RollAudio(score),(int)Math.Min(Limit,score.Frame(score.Length)),token);
    }
    public static float[] FromFile(string file,double start,CancellationToken token){
        if(!double.IsFinite(start)||start<0||start>86400)throw new ArgumentException("Enter a start time from 0 to 86400 seconds.");
        using var reader=new AudioFileReader(file);
        ISampleProvider input=reader;
        if(start>0)reader.CurrentTime=TimeSpan.FromSeconds(start);
        return Excerpt(input,token);
    }
    public static float[] FromSelection(Clip clip,int first,int end,CancellationToken token){
        var cursor=new Cursor(clip);
        cursor.SetRange(first,end,false);
        return Excerpt(cursor,token);
    }
    static float[] Excerpt(ISampleProvider input,CancellationToken token){
        int rate=input.WaveFormat.SampleRate,ch=input.WaveFormat.Channels;
        if(ch is not (1 or 2)||rate<8000||rate>192000)throw new ArgumentException("Choose mono or stereo audio at 8 to 192 kHz.");
        var raw=new float[12*rate*ch];
        int n=0;
        while(n<raw.Length){
            token.ThrowIfCancellationRequested();
            int got=input.Read(raw.AsSpan(n,Math.Min(8192,raw.Length-n)));
            if(got<=0)break;
            n+=got;
        }
        int frames=n/ch;
        if(frames<2)throw new ArgumentException("No sound at this offset. Try an earlier start time.");
        var data=new float[2*(int)Math.Min(Limit,(long)frames*Rate/rate)];
        for(int f=0;f<data.Length/2;f++){
            double x=f*(double)rate/Rate;
            int a=(int)x,b=Math.Min(frames-1,a+1);
            for(int c=0;c<2;c++){
                int side=c%ch;float v=raw[a*ch+side];
                data[2*f+c]=v+(float)(x-a)*(raw[b*ch+side]-v);
            }
        }
        return data;
    }
    public static float[] Prepare(float[] input,bool match){
        if(input.Length<2||input.Length%2!=0)throw new ArgumentException("No audio. Add some notes or hits first.");
        float peak=0;
        foreach(float x in input)if(float.IsFinite(x))peak=Math.Max(peak,Math.Abs(x));
        if(peak<.00001f)throw new ArgumentException("This excerpt is silent. Check the start time, notes, mutes and volume.");
        float gain=match?Math.Min(8f,.72f/peak):1;
        var output=new float[input.Length];
        for(int i=0;i<input.Length;i++){
            float edge=Math.Min(1f,Math.Min(i/2,(input.Length-1-i)/2)/144f);
            output[i]=float.IsFinite(input[i])?Math.Clamp(input[i]*gain,-1f,1f)*edge:0;
        }
        return output;
    }
    static float[] Join(params float[][] pieces){
        var result=new float[pieces.Sum(p=>p.Length)];int pos=0;
        foreach(var piece in pieces){piece.CopyTo(result,pos);pos+=piece.Length;}
        return result;
    }
    static float[] Mix(float[] a,float[] b,int offset=0){
        var result=new float[Math.Max(a.Length,b.Length+offset)];
        for(int i=0;i<a.Length;i++)result[i]=a[i]*.73f;
        for(int i=0;i<b.Length;i++)result[i+offset]+=b[i]*.73f;
        return result;
    }
    public static float[] Pair(float[] a,float[] b)=>Join(a,new float[At(.55)],b);
    public static float[] Example(string id,CancellationToken token=default){
        token.ThrowIfCancellationRequested();
        float[] Notes(RollNote[] notes,int patch=0,int bpm=100,bool sustain=false){
            var score=new RollScore(notes,bpm,patch,1){Sustain=sustain};
            return Capture(score,token);
        }
        float[] Line(int patch=0,int bpm=100,int shift=0)=>Notes(MusicPractice.Targets(false)
            .Select(x=>new RollNote(x.Key+shift,x.Tick,480,84)).ToArray(),patch,bpm);
        float[] Chord(int middle=64,int spread=0,int patch=0)=>Notes(
            new[]{60,middle,67}.Select((k,i)=>new RollNote(k,i*spread,900,80)).ToArray(),patch);
        float[] Bar(int kit=-1,int hats=2,bool fill=false,bool open=false){
            var p=new BeatProject{Bpm=100};
#if RECORDED89
            if(kit>=0)p.Pads=Enumerable.Range(0,8).Select(i=>PercussionLab.Voice(kit,open&&i==1?6:i)).ToArray();
#else
            if(kit is 3 or 4 or 5){
                int patch=kit+9;
                return Notes(Enumerable.Range(0,4).Select(i=>new RollNote(i%2==0?48:open?67:60,480*i,380,95)).ToArray(),patch);
            }
#endif
            var hits=p.Patterns[0].Hits;
            foreach(var (row,col) in MusicPractice.Drums){
                if(row==2&&(hats==0||hats==1&&col%4!=2||fill&&col==14))continue;
                hits[row*64+col]=96;
            }
            if(fill){hits[5*64+14]=96;hits[6*64+15]=96;}
            return Capture(BeatPlan.Build(p),token);
        }
        float[] Pulse(int bpm,int delay=-1){
            var notes=new List<RollNote>();
            for(int i=0;i<4;i++){
                notes.Add(new RollNote(76,i*480,95,78));
                if(delay>=0)notes.Add(new RollNote(43,i*480+delay,130,92));
            }
            return Notes(notes.ToArray(),1,bpm);
        }
        float[] Room(float[] dry,bool stereo,bool shortTail){
            var wet=new float[dry.Length+At(.9)];dry.CopyTo(wet,0);
            for(int n=1;n<=(shortTail?13:3);n++){
                int offset=At(n*(shortTail ? .043:.245));
                float level=(float)(shortTail ? .23*Math.Exp(-n*.19):.55*Math.Pow(.6,n-1));
                for(int j=0;j<dry.Length;j++)if(!stereo||j%2==(n-1)%2)wet[j+offset]+=level*dry[j];
            }
            return Join(dry,wet);
        }
        float[] Lesson(){
            switch(id){
                case "Grid88":return Bar(-1,1);
                case "BeatWindow":return Bar();
                case "Kit88":return Join(Bar(3,0),Bar(3,0,open:true));
                case "Swap88":return Join(Bar(4,0),Bar(5,0));
                case "Drums88":{var a=Bar(6,1);return Join(a,a,a,Bar(6,1,true));}
                case "Patterns":return Join(Bar(),Bar(fill:true));
                case "Start":case "Path88":return Join(Bar(),Mix(Bar(),Line()));
                case "Join":{var a=Mix(Bar(),Line());return Join(a,a,a,a);}
                case "FirstChord89":return Notes(MusicPractice.Targets(true).Select(x=>new RollNote(x.Key,x.Tick,480,80)).ToArray());
                case "PianoWindow":return Line();
                case "MainWindow":case "Files":case "Keys":{var a=Line();return Join(a,a);}
                case "Pulse":return Join(Pulse(80),Pulse(120));
                case "StudioWindow":{var a=Pulse(100);return Join(a,a.Select(x=>x*.38f).ToArray());}
                case "Voice88":return Join(Pulse(100),Mix(Bar(),Pulse(100)));
                case "Timing":return Join(Pulse(100,95),Pulse(100,0));
                case "PitchBasics":return Notes(new[]{60,62,64,65,67,69,71,72}.Select((k,i)=>new RollNote(k,240*i,217,85)).ToArray());
                case "Ear88":return Join(Notes([new(60,0,420,80),new(64,480,420,80),new(67,960,420,80)]),Chord());
                case "Harmony":return Notes([new(60,0,750,80),new(64,0,750,80),new(67,0,750,80),
                    new(60,960,750,80),new(63,960,750,80),new(67,960,750,80)]);
                case "Edit":return Join(Notes([new(60,0,480,84),new(64,600,360,84),new(67,960,480,84),new(64,1440,480,84)]),Line());
                case "Devices":return Notes(Enumerable.Range(0,4).Select(i=>new RollNote(60,i*480,360,38+i*28)).ToArray());
                case "SampleLibrary7":case "Library7":return Join(Line(),Line(2));
                case "Tone88":return Join(Line(),Line(2),Line(6),Line(5));
                case "Orchestra71":return Join(Line(6),Line(5));
                case "Touch":{
                    var a=MusicPractice.Targets(false).Select(x=>new RollNote(x.Key,x.Tick,170,85)).ToArray();
                    return Join(Notes(a),Notes(a,sustain:true),Chord(patch:2),Chord(64,20,2));}
                case "Arrange":return Join(Bar(),Mix(Bar(),Line()),Line());
                case "Timeline":return Join(Bar(),Mix(Bar(),Line()));
                case "Projects":{var a=Mix(Bar(),Line());return Join(a,Line(),a);}
                case "Pitch":{
                    var a=Line();var back=new float[a.Length];
                    for(int i=0;i<a.Length;i+=2){back[i]=a[a.Length-i-2];back[i+1]=a[a.Length-i-1];}
                    return Join(a,Line(shift:12),back);}
                case "RemixWindow":case "Finish88":{
                    var a=Join(Line(),Line());var b=Join(Line(2),Line(2));int overlap=At(2);
                    for(int j=0;j<overlap;j++){float f=(float)j/overlap;a[a.Length-overlap+j]*=1-f;b[j]*=f;}
                    return Mix(a,b,a.Length-overlap);}
                case "Mix88":case "RackWindow":case "Space":return Room(Line(),id=="Space",id=="Mix88");
                case "Tone":{
                    var a=Line();var b=new float[a.Length];
                    for(int i=2;i<a.Length;i++)b[i]=b[i-2]+.075f*(a[i]-b[i-2]);return Join(a,b);}
                case "Export":{
                    var a=Mix(Bar(),Line());for(int j=0;j<a.Length;j++)a[j]*=Math.Min(1f,(a.Length-1-j)/(float)At(.65));return a;}
                case "Silent":{
                    var a=Notes([new(67,0,290,70),new(67,480,290,70),new(67,960,290,70)]);
                    for(int i=0;i<At(1.2);i++)if(i%2==(i<At(.6)?1:0))a[i]=0;return a;}
                case "Diagnose":{
                    var a=Line();var gated=(float[])a.Clone();
                    for(int i=0;i<a.Length;i++)if(i%At(.6)>At(.14))gated[i]=0;return Join(gated,a);}
                case "Glossary":return Notes([new(60,0,280,80),new(60,480,360,80),new(64,480,360,80),new(67,480,360,80),new(60,960,180,80),new(64,1200,180,80),new(67,1440,180,80)]);
                case "Mood88":return Join(Line(bpm:116),Notes([new(67,0,480,80),new(63,480,480,80),new(62,960,480,80),new(60,1440,480,80)],bpm:72));
                case "Lock88":{
                    var a=Mix(Chord(),Line(0,100,12));var b=Mix(Chord(),Notes([new(72,0,480,84),new(74,480,480,84),new(79,960,480,84),new(76,1440,480,84)]));return Join(a,a,a,b);}
                case "Select88":return Join(Line(),Notes([new(60,0,480,84),new(65,480,480,84),new(69,960,480,84),new(64,1440,480,84)]));
                case "Setup88":return Notes([new(60,0,550,55)]);
                default:return Pulse(100);
            }
        }
        return Lesson();
    }
}