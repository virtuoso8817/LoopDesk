using LoopDesk.Audio;
using Xunit;
namespace LoopDesk.Checks;
public sealed class Phase7Tests
{
    static RollScore Chord()=>new([new(60,0,480,86),new(67,0,480,96),new(64,0,480,77)],120,2,1);
    [Fact] public void NoStrumLeavesNotesUnchanged()
    {
        var s=Chord();Assert.Equal(s.Notes,Performance.Shape(s));
    }
    [Theory]
    [InlineData(1,60,67)]
    [InlineData(2,67,60)]
    [InlineData(3,60,67)]
    public void DirectionAndTiming(int mode,int first,int last)
    {
        var s=Chord() with {Stroke=mode,StrumMs=25};
        var notes=Performance.Shape(s).OrderBy(n=>n.Tick).ToArray();
        Assert.Equal(first,notes[0].Key);Assert.Equal(last,notes[2].Key);
        Assert.Equal(24,notes[1].Tick);Assert.Equal(48,notes[2].Tick);
        Assert.All(notes,n=>Assert.Equal(480,n.End));
        Assert.All(s.Notes,n=>Assert.Equal(0,n.Tick));
    }
    [Fact] public void AlternateReversesSecondStroke()
    {
        var s=Chord();s=s with{Stroke=3,Notes=s.Notes.Concat(s.Notes.Select(n=>n with{Tick=480})).ToArray()};
        var shaped=Performance.Shape(s);Assert.Equal(480,shaped[4].Tick);Assert.True(shaped[3].Tick>480);
    }
    [Fact] public void ShortChordFits()
    {
        var s=Chord() with{Stroke=1,StrumMs=80};
        s=s with{Notes=s.Notes.Select(n=>n with{Duration=2}).ToArray()};
        Assert.All(Performance.Shape(s),n=>Assert.InRange(n.Duration,1,2));
    }
    [Fact] public void HoldUntilNextStrike()
    {
        var s=new RollScore([new(60,0,20,80),new(60,480,20,90)],Bars:1){Sustain=true};
        var n=Performance.Shape(s,true);
        Assert.Equal(480,n[0].End);Assert.Equal(1920,n[1].End);
    }
    [Fact] public void RejectInvalidExpression()
    {
        Assert.Throws<ArgumentException>(()=>(Chord() with{Stroke=4}).Check());
        Assert.Throws<ArgumentException>(()=>(Chord() with{StrumMs=81}).Check());
    }
    [Fact] public void SaveRestoreExpression()
    {
        string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".ldroll");
        try{
            (Chord() with{Stroke=2,StrumMs=34,Sustain=true}).Save(file);
            var s=RollScore.Open(file);Assert.True(s.Sustain);Assert.Equal(2,s.Stroke);Assert.Equal(34,s.StrumMs);
        }finally{File.Delete(file);}
    }
    [Fact] public void LocalCatalogSkipsBadFilesAndRelinks()
    {
        var dir=Directory.CreateTempSubdirectory("LoopDesk7-");
        try{
            File.WriteAllBytes(Path.Combine(dir.FullName,"broken.sf2"),[1,2,3]);
            var file=Path.Combine(dir.FullName,"Piano.sf2");File.WriteAllBytes(file,RollBank.Generate(0));
            var v=LibraryVoice.Discover(dir.FullName);
            Assert.Single(v);Assert.Equal(file,LibraryVoice.Resolve(v,"old/Piano.sf2",0)?.FileName);
            Assert.Null(LibraryVoice.Resolve(v,"unknown.sf2",0));Assert.Null(LibraryVoice.Resolve(v,"Piano.sf2",1));
        }finally{dir.Delete(true);}
    }
    [Fact] public void StrumLoopRemainsInTime()
    {
        var audio=new RollAudio(Chord() with{Stroke=1,Sustain=true},loop:true);
        var buf=new float[192200];Assert.Equal(buf.Length,audio.Read(buf));Assert.Equal(100L,audio.Position);
        Assert.True(buf.All(float.IsFinite));
    }
    [Fact] public void KeyboardPedalHoldsAndReleases()
    {
        var audio=new RollAudio(new RollScore([],Patch:10),true);
        var buf=new float[48000];
        audio.Sustain(true);audio.Input(60,96);audio.Read(buf);audio.Input(60,0);audio.Read(buf);
        double held=buf.Sum(x=>Math.Abs((double)x));Assert.True(held>0);
        audio.Sustain(false);for(int i=0;i<6;i++)audio.Read(buf);
        Assert.True(buf.Sum(x=>Math.Abs((double)x))<held*.1);
    }
    [Fact] public void MidiBakesStrum()
    {
        var file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".mid");
        try{
            (Chord() with{Stroke=1,StrumMs=25}).ExportMidi(file);
            var score=RollScore.Import(file);Assert.Equal(new[]{0,24,48},score.Notes.Select(n=>n.Tick).ToArray());
        }finally{File.Delete(file);}
    }
}