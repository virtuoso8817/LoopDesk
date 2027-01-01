// LoopDesk Phase 7
using System.Text.Json;
using NAudio.Midi;

namespace LoopDesk.Audio;

public sealed record RollNote(int Key,int Tick,int Duration,int Velocity)
{
    // Selective regeneration metadata. Legacy rolls load as unassigned and unlocked.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public RollPart Part {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ChordLocked {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ChordSpan {get;init;}
    public int End=>Tick+Duration;
    public RollNote Check()
    {
        if(Key is <0 or >127 || Tick<0 || Duration<1 || (long)Tick+Duration>RollScore.Max || Velocity is <1 or >127)
            throw new ArgumentException("Notes must fit the 256-bar timeline and MIDI range.");
        return this;
    }
    public RollNote Snap(int grid)=>this with { Tick=Math.Min(RollScore.Max-grid,RollScore.Round(Tick,grid)),
        Duration=Math.Min(RollScore.Max-Math.Min(RollScore.Max-grid,RollScore.Round(Tick,grid)),Math.Max(grid,RollScore.Round(Duration,grid))) };
}

public sealed record RollScore(RollNote[] Notes,int Bpm=120,int Patch=0,int Bars=4,string? Bank=null,int Program=0)
{
    public bool Sustain {get;init;}
    public int Stroke {get;init;}
    public int StrumMs {get;init;}=18;
    public const int Ppq=480,Bar=1920,Max=Bar*256;
    public static int Round(int ticks,int unit)=>unit<=1?ticks:(int)Math.Round(ticks/(double)unit,MidpointRounding.AwayFromZero)*unit;
    public int Length=>Math.Max(Bars*Bar,Notes.Length==0?0:((Notes.Max(n=>n.End)+Bar-1)/Bar)*Bar);
    public long Frame(int tick)=>(long)Math.Round(tick*6000d/Bpm);
    public RollScore Check()
    {
        if(Stroke is <0 or >3 || StrumMs is <1 or >80)throw new ArgumentException("Invalid strum settings.");
        if(Notes==null || Notes.Length>16000 || Bpm is <30 or >300 || Bars is <1 or >256 || Patch is <0 or >19 || Program is <0 or >127)
            throw new ArgumentException("Use 30-300 BPM, 1-256 bars and up to 16,000 notes.");
        foreach(var n in Notes)(n??throw new InvalidDataException("Missing note.")).Check();
        return this;
    }
    public static int[] Intervals(int chord)=>chord switch {
        1=>[0,4,7],2=>[0,3,7],3=>[0,4,7,10],4=>[0,4,7,11],5=>[0,3,7,10],6=>[0,5,7],_=>[0]};
    public static bool InScale(int key,int root,int scale)
    {
        int n=((key-root)%12+12)%12;
        return scale switch{1=>n is 0 or 2 or 4 or 5 or 7 or 9 or 11,2=>n is 0 or 2 or 3 or 5 or 7 or 8 or 10,
            3=>n is 0 or 2 or 4 or 7 or 9,4=>n is 0 or 3 or 5 or 7 or 10,_=>false};
    }
    public static RollNote[] Paste(RollNote[] notes,int at)
    {
        if(notes.Length==0)return [];
        int start=notes.Min(x=>x.Tick);
        return notes.Select(n=>(n with {Tick=n.Tick-start+at}).Check()).ToArray();
    }
    public void Save(string path)
    {
        Check();
        if(!path.EndsWith(".ldroll",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose .ldroll.");
        var temp=path+"."+Guid.NewGuid().ToString("N");
        try{CheckedJson.Commit(this,temp,path,4000000);}
        finally{File.Delete(temp);}
    }
    public static RollScore Open(string path)
    {
        if(new FileInfo(path).Length>4000000)throw new IOException("Roll is too large.");
        return (JsonSerializer.Deserialize<RollScore>(File.ReadAllText(path))??throw new InvalidDataException("Empty roll.")).Check();
    }
    public static RollScore Import(string path)
    {
        if(new FileInfo(path).Length>16000000)throw new IOException("MIDI file too large.");
        var midi=new MidiFile(path,false);
        int ppq=midi.DeltaTicksPerQuarterNote;
        if(ppq<=0 || ppq>32767 || midi.FileFormat==2)throw new InvalidDataException("Use a type 0 or 1 MIDI file with ticks per quarter note.");
        int Tick(long n)=>checked((int)Math.Round(n*(double)Ppq/ppq));
        long first=long.MaxValue;
        int bpm=120;
        var notes=new List<RollNote>();
        foreach(var track in midi.Events)
        foreach(var ev in track)
        {
            if(ev is TempoEvent t && t.AbsoluteTime<first)
            {first=t.AbsoluteTime;bpm=Math.Clamp((int)Math.Round(t.Tempo),30,300);}
            if(ev is NoteOnEvent on && on.Velocity>0 && on.OffEvent!=null)
            {
                int a=Tick(on.AbsoluteTime);
                notes.Add(new RollNote(on.NoteNumber,a,Math.Max(1,Tick(on.OffEvent.AbsoluteTime)-a),on.Velocity).Check());
                if(notes.Count>16000)throw new InvalidDataException("Import up to 16,000 notes.");
            }
        }
        if(notes.Count==0)throw new InvalidDataException("No completed MIDI notes found.");
        return new RollScore(notes.OrderBy(n=>n.Tick).ToArray(),bpm,0,(notes.Max(n=>n.End)+Bar-1)/Bar).Check();
    }
    public void ExportMidi(string path)
    {
        Check();
        if(Path.GetExtension(path).ToLowerInvariant() is not (".mid" or ".midi"))throw new IOException("Choose .mid.");
        var events=new MidiEventCollection(0,Ppq);
        events.AddEvent(new TempoEvent((int)Math.Round(60000000d/Bpm),0),0);
        foreach(var n in Performance.Shape(this,true).OrderBy(x=>x.Tick))
        {
            var on=new NoteOnEvent(n.Tick,1,n.Key,n.Velocity,n.Duration);
            events.AddEvent(on,0);events.AddEvent(on.OffEvent!,0);
        }
        events.AddEvent(new MetaEvent(MetaEventType.EndTrack,0,Length),0);
        events.PrepareForExport();
        var temp=path+"."+Guid.NewGuid().ToString("N");
        try{MidiFile.Export(temp,events);File.Move(temp,path,true);}
        finally{File.Delete(temp);}
    }
}