namespace LoopDesk.Audio;

public record PracticeTarget(int Row,int Step,string Prompt,bool Remove=false);
public record TheoryCard(string Topic,string Question,string[] Options,int Correct,string Explanation,int[] Keys,bool Together=false)
{
    public RollScore Example()=>new RollScore(Keys.Select((key,i)=>new RollNote(key,Together?0:480*i,Together?960:420,80)).ToArray(),100,0,1).Check();
}
public static class MusicPractice
{
    public static readonly (int Row,int Column)[] Drums=[(0,0),(0,8),(1,4),(1,12),(2,0),(2,2),(2,4),(2,6),(2,8),(2,10),(2,12),(2,14)];
    public static PracticeTarget? CheckBeat(DrumPattern bar){
        string[] names=["Kick","Snare","Closed hat"];
        for(int row=0;row<8;row++)for(int col=0;col<16;col++)
            if(bar.Hits[row*64+col]>0&&!Drums.Contains((row,col)))
                return new(row,col,$"Click the extra hit in row {row+1}, step {col+1} to remove it.",true);
        foreach(var (r,c) in Drums)
            if(bar.Hits[r*64+c]==0)return new(r,c,$"Click {names[r]} at step {c+1}. "+(r==0?"The low drum marks beats 1 and 3.":r==1?"The snare answers on beats 2 and 4.":"Two hat hits fit in each beat."));
        return null;
    }
    public static (int Key,int Tick)[] Targets(bool chord)=>chord?[(60,0),(64,0),(67,0)]:[(60,0),(64,480),(67,960),(64,1440)];
    public static PracticeTarget? CheckRoll(IEnumerable<RollNote> notes,bool chord){
        var missing=Targets(chord).ToList();
        foreach(var n in notes){
            if(n.Duration!=480||!missing.Remove((n.Key,n.Tick)))
                return new(n.Key,n.Tick,"Right-click this block to erase it. Each target needs one quarter note at the marked position.",true);
        }
        if(missing.Count==0)return null;
        var (key,tick)=missing[0];
        string name=key==60?"C4":key==64?"E4":"G4";
        return new(key,tick,$"Click the outlined left edge on {name}, beat {tick/480+1}. "+(chord?"Stack the notes at the same time to build a chord.":"Each new note starts one beat later."));
    }
    public static readonly TheoryCard[] Cards=[
        new("Pulse","At 60 BPM, how long is one beat?",["Half a second","One second","Four seconds"],1,"BPM counts beats in a minute. Divide 60 seconds by the BPM.",[]),
        new("Rhythm","How many sixteenth notes fill one bar of 4/4?",["16","8","4"],0,"Each of the four beats holds four sixteenths. Steps 1, 5, 9 and 13 mark the beats.",[]),
        new("Duration","At 100 BPM, how long is one bar of four beats?",["4 seconds","1 second","2.4 seconds"],2,"One beat takes 60 divided by 100 seconds. Multiply by four for a bar.",[]),
        new("Pitch","Listen to the two notes. Which direction does the pitch move?",["Down","Up","Same pitch"],1,"C4 moves up to G4. Higher rows on the piano roll represent higher pitches.",[60,67]),
        new("Intervals","How far apart are C4 and C5?",["An octave","A semitone","A whole step"],0,"An octave spans twelve semitones. Listen for the same note name at a higher pitch.",[60,72]),
        new("Intervals","Listen to C4 followed by the very next key, C sharp. What is the gap?",["A fifth","A whole tone","A semitone"],2,"A semitone is the smallest step between adjacent piano keys, including black keys.",[60,61]),
        new("Scales","Which note belongs to C major?",["F sharp","E","B flat"],1,"C major uses C, D, E, F, G, A and B. On a standard piano these are the white keys.",[60,62,64,65]),
        new("Harmony","Hear the notes played together. Which chord do you hear?",["C minor","C major","C suspended fourth"],1,"C, E and G form C major. The E is four semitones above C.",[60,64,67],true),
        new("Harmony","Which change turns C major into C minor?",["Lower E to E flat","Raise G to G sharp","Lower C to B"],0,"C, E flat and G form C minor. E flat appears as D sharp on this roll.",[60,63,67],true),
        new("Ear training","Listen to this interval. Which is it?",["Octave","Major third","Perfect fifth"],2,"C to G spans seven semitones. Compare with C to E, a major third spanning four.",[60,67]),
        new("Ear training","Do these two notes go up or down?",["Up","Down","Neither"],1,"The first note is G4 and the next is E4. Listen again and hum the descent.",[67,64]),
        new("Expression","How can you emphasize one note without raising the whole track?",["Increase its velocity","Raise BPM","Add a bar"],0,"Select the note, raise Velocity and choose Set velocity. Listen for changes in tone or loudness.",[])
    ];
}
