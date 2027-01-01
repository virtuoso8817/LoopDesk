namespace LoopDesk.Audio;

public enum IdeaMood { Free, Happy, Sad, Romantic, Cinematic, Dark, Energetic }

public static class MoodIdeas
{
    public static (int Scale,int Bpm) Defaults(IdeaMood mood)=>mood switch{
        IdeaMood.Happy=>(1,116), IdeaMood.Sad=>(2,72), IdeaMood.Romantic=>(1,84),
        IdeaMood.Cinematic=>(2,90), IdeaMood.Dark=>(2,76), IdeaMood.Energetic=>(1,138),
        _=>throw new ArgumentException("Choose a mood preset.")
    };

    private sealed record Harmony(int Offset,int Root,int Third,string Name);
    private static readonly string[] Names=["C","C#","D","D#","E","F","F#","G","G#","A","A#","B"];

    public static ChordIdea Create(IdeaMood mood,int root,int scale,int bars,int velocity,bool melody,int seed,string? avoidSecond=null,CancellationToken cancel=default)
    {
        if(mood==IdeaMood.Free)return ChordIdeas.Create(root,scale,bars,velocity,melody,seed,avoidSecond,cancel);
        if(!Enum.IsDefined(mood)||root is <0 or >11||scale is <0 or >4||bars is <1 or >256||velocity is <1 or >127)
            throw new ArgumentException("Check mood, key, scale, bars and velocity.");
        if(scale==0)scale=1;
        bool InKey(int pitch)=>RollScore.InScale(pitch,root,scale);
        var rng=new Random(seed);
        var harmonyRandom=new Random(seed ^ 4321);
        var chords=new List<Harmony>();
        for(int offset=0;offset<12;offset++){
            int k=(root+offset)%12;
            if(!InKey(k)||!InKey(k+7))continue;
            int third=new[]{4,3,2,5}.FirstOrDefault(n=>InKey(k+n));
            if(third==0)continue;
            string suffix=third switch {4=>"",3=>"m",2=>"sus2",_=>"sus4"};
            chords.Add(new(offset,k,third,Names[k]+suffix));
        }
        int[] preferred=mood switch{
            IdeaMood.Happy=>[5,7,2],IdeaMood.Sad=>[8,3,5],IdeaMood.Romantic=>[2,9,5],
            IdeaMood.Cinematic=>[8,10,5],IdeaMood.Dark=>[7,10,8],_=>[7,9,5]
        };
        bool highEnergy=mood==IdeaMood.Energetic;
        int count=bars==1?2:bars;
        int span=RollScore.Bar*bars/count;
        int low=mood switch{IdeaMood.Dark=>55,IdeaMood.Sad=>62,IdeaMood.Happy=>70,_=>67};
        int[] leadKeys=Enumerable.Range(low,18).Where(InKey).ToArray();
        int phrase=rng.Next(2);
        int[] motif=Enumerable.Range(0,8).Select(_=>rng.Next(-2,3)).ToArray();
        var output=new List<RollNote>();
        var labels=new List<string>();
        int previous=-1,last=low+8;
        int Level(double factor)=>Math.Clamp((int)Math.Round(velocity*factor)+rng.Next(-3,4),1,127);
        for(int i=0;i<count;i++){
            cancel.ThrowIfCancellationRequested();
            bool end=i==count-1;
            int start=i*span;
            var choice=chords[0];
            if(i!=0&&!(end&&count>2)){
                var pool=chords.Where(c=>c.Root!=previous && (count<=2||i!=count-2||c.Offset!=0)).ToArray();
                if(i==1&&pool.Length>1)pool=pool.Where(c=>c.Name!=avoidSecond).ToArray();
                var weighted=pool.SelectMany(c=>Enumerable.Repeat(c,
                    1+(preferred.Contains(c.Offset)?3:0)+(i==count-2&&c.Offset==7?2:0))).ToArray();
                choice=weighted[harmonyRandom.Next(weighted.Length)];
            }
            previous=choice.Root;
            string label=choice.Name;
            int bass=48+choice.Root;
            if(mood==IdeaMood.Dark||bass+(mood==IdeaMood.Romantic?11:7)>=low)bass-=12;
            var tones=new List<int>{bass,bass+choice.Third,bass+7};
            if(mood==IdeaMood.Romantic && choice.Third is 3 or 4){
                int seventh=InKey(bass+11)?11:InKey(bass+10)?10:0;
                if(seventh!=0){
                    tones.Add(bass+seventh);
                    label+=seventh==11?(choice.Third==3?"(maj7)":"maj7"):"7";
                }
            }
            if(mood==IdeaMood.Cinematic)tones.Insert(0,bass-12);
            labels.Add(label);
            double lift=mood==IdeaMood.Cinematic?0.64+0.37*(i%4)/3.0:
                mood==IdeaMood.Sad?0.73:mood==IdeaMood.Romantic?0.81:mood==IdeaMood.Dark?0.85:1;
            int pulse=highEnergy?480:mood==IdeaMood.Happy?960:span;
            for(int t=0;t<span;t+=pulse){
                for(int j=0;j<tones.Count;j++){
                    int delay=mood==IdeaMood.Romantic?j*65:0;
                    int duration=highEnergy?305:mood==IdeaMood.Happy?725:span-delay-24;
                    double strength=lift*(melody?0.68:0.88)*(t%960==0?1:0.82);
                    output.Add(new RollNote(tones[j],start+t+delay,duration,Level(strength)){Part=RollPart.Chord,ChordSpan=span});
                }
            }
            if(!melody)continue;
            bool alt=(i+phrase)%2==0;
            int[] rhythm=mood switch{
                IdeaMood.Happy=>alt ? [0,480,720,960,1440]:[0,240,720,960,1680],
                IdeaMood.Sad=>alt ? [0,960,1440]:[0,720,1440],
                IdeaMood.Romantic=>alt ? [0,480,960,1200,1440]:[0,720,960,1440],
                IdeaMood.Cinematic=>alt ? [0,960]:[0,720,1440],
                IdeaMood.Dark=>alt ? [0,720]:[0,480,1200],
                _=>alt ? [0,240,480,720,960,1200,1440,1680]:[0,240,720,960,1200,1440]
            };
            var steps=rhythm.Where(t=>t<span&&(!end||t<=span/2)).ToArray();
            for(int j=0;j<steps.Length;j++){
                int t=steps[j];
                bool resolve=end&&j==steps.Length-1;
                int motion=mood switch{
                    IdeaMood.Happy=>j*2-3,IdeaMood.Sad=>4-j*3,IdeaMood.Romantic=>j<=2?j*2-2:6-j*2,
                    IdeaMood.Cinematic=>(i%4)*2+j*3-5,IdeaMood.Dark=>j==0?-3:-6,
                    _=>j%2==0?-2:4
                };
                int target=low+8+motion+motif[j]+rng.Next(-1,2);
                var keys=leadKeys.Where(k=>resolve?k%12==choice.Root:
                    t%960!=0 || tones.Any(v=>v%12==k%12));
                int key=keys.OrderBy(k=>3*Math.Abs(k-target)+Math.Abs(k-last)+(k==last?6:0)).First();
                int gap=(j+1==steps.Length?span:steps[j+1])-t;
                int length=resolve?gap-18:mood==IdeaMood.Dark?gap/2:highEnergy?gap*3/4:gap-24;
                output.Add(new RollNote(key,start+t,length,Level(lift*(t%960==0?1:0.91))){Part=RollPart.Melody});
                last=key;
            }
        }
        return new ChordIdea(output.OrderBy(n=>n.Tick).ToArray(),labels.ToArray());
    }
}