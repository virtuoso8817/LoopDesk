namespace LoopDesk.Audio;

public sealed record ChordIdea(RollNote[] Notes, string[] Names);

public static class ChordIdeas
{
    private sealed record Shape(int Root,int Third,string Name);
    private static readonly string[] PitchNames = ["C","C#","D","D#","E","F","F#","G","G#","A","A#","B"];

    public static ChordIdea Create(int root, int scale, int bars, int velocity, bool melody, int seed, string? avoidSecond=null,CancellationToken cancel=default)
    {
        if (root is <0 or >11 || scale is <0 or >4 || bars is <1 or >256 || velocity is <1 or >127)
            throw new ArgumentException("Choose a key, a scale, 1 to 256 bars and velocity 1 to 127.");
        if (scale==0) scale=1;
        var random=new Random(seed);
        var choices=new List<Shape>();
        // Choose only shapes whose three pitches belong to the selected scale.
        // Pentatonic scales use suspended chords when a third is unavailable.
        for(int offset=0;offset<12;offset++){
            int key=(root+offset)%12;
            if(!RollScore.InScale(key,root,scale)||!RollScore.InScale(key+7,root,scale)) continue;
            foreach(int middle in new[]{4,3,2,5}){
                if(!RollScore.InScale(key+middle,root,scale))continue;
                string suffix=middle switch{4=>"",3=>"m",2=>"sus2",_=>"sus4"};
                choices.Add(new Shape(key,middle,PitchNames[key]+suffix));
                break;
            }
        }
        var notes=new List<RollNote>();
        var names=new List<string>();
        var tonic=choices[0];
        int count=bars==1?2:bars;
        int ticks=bars==1?RollScore.Bar/2:RollScore.Bar;
        int previous=-1;
        int[] contour=Enumerable.Range(0,4).Select(_=>random.Next(-3,4)).ToArray();
        int last=71+random.Next(6);
        int rhythm=random.Next(3);
        for(int i=0;i<count;i++){
            cancel.ThrowIfCancellationRequested();
            bool finish=i==count-1;
            var pool=choices.Where(c=>c.Root!=previous && (i!=count-2 || count<=2 || c.Root!=root)).ToArray();
            if(i==1 && pool.Length>1)pool=pool.Where(c=>c.Name!=avoidSecond).ToArray();
            var chord=(i==0 || (finish && count>2))?tonic:pool[random.Next(pool.Length)];
            previous=chord.Root;
            names.Add(chord.Name);
            int start=i*ticks;
            int[] tones=[48+chord.Root,48+chord.Root+chord.Third,55+chord.Root];
            foreach(int pitch in tones)
                notes.Add(new RollNote(pitch,start,ticks-36,Math.Clamp((int)(velocity*(melody ? 0.68 : 0.91))+random.Next(-3,4),1,127)){Part=RollPart.Chord,ChordSpan=ticks});
            if(!melody)continue;
            int[] steps=ticks<RollScore.Bar ? [0,480] : (finish ? [0,480,960] : ((rhythm+i%2)%3) switch{
                0=>[0,480,720,1440],1=>[0,720,960,1440],_=>[0,480,960,1200,1440]});
            for(int j=0;j<steps.Length;j++){
                int t=steps[j];
                bool resolve=finish && j==steps.Length-1;
                var available=Enumerable.Range(67,17).Where(k=>RollScore.InScale(k,root,scale)
                    && (resolve ? k%12==chord.Root : t%960!=0 || tones.Any(p=>p%12==k%12))).ToArray();
                int target=Math.Clamp(last+contour[j%4]+random.Next(-1,2),68,82);
                int key=available.OrderBy(k=>Math.Abs(k-target)+(k==last?3:0)).First();
                int end=j+1<steps.Length?steps[j+1]:ticks;
                notes.Add(new RollNote(key,start+t,end-t-30,Math.Clamp(velocity+random.Next(-6,4),1,127)){Part=RollPart.Melody});
                last=key;
            }
        }
        return new ChordIdea(notes.ToArray(),names.ToArray());
    }
}