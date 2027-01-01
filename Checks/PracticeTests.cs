using LoopDesk.Audio;
using Xunit;
namespace LoopDesk.Checks;
public sealed class PracticeTests
{
    [Fact] public void FirstHitIsKick(){Assert.Equal(0,MusicPractice.CheckBeat(new DrumPattern())!.Row);}
    [Fact] public void TwelveHitsFinish(){
        var bar=new DrumPattern();
        foreach(var (r,c) in MusicPractice.Drums){
            var next=MusicPractice.CheckBeat(bar)!;
            Assert.Equal((r,c),(next.Row,next.Step));bar.Hits[r*64+c]=75;
        }
        Assert.Null(MusicPractice.CheckBeat(bar));
        bar.Hits[7*64+15]=1;Assert.True(MusicPractice.CheckBeat(bar)!.Remove);
    }
    [Theory][InlineData(false,4)][InlineData(true,3)]
    public void NotesMustMatch(bool chord,int count){
        var notes=MusicPractice.Targets(chord).Select(n=>new RollNote(n.Key,n.Tick,480,88)).ToArray();
        Assert.Equal(count,notes.Length);
        Assert.Null(MusicPractice.CheckRoll(notes.Reverse(),chord));
        Assert.True(MusicPractice.CheckRoll(notes.Append(notes[0]),chord)!.Remove);
        Assert.NotNull(MusicPractice.CheckRoll(notes.Skip(1),chord));
        Assert.True(MusicPractice.CheckRoll([notes[0] with{Duration=120}],chord)!.Remove);
        Assert.True(MusicPractice.CheckRoll([notes[0] with{Tick=10}],chord)!.Remove);
    }
    [Fact] public void TheoryExamplesArePlayable(){
        Assert.Equal(12,MusicPractice.Cards.Length);
        foreach(var q in MusicPractice.Cards){
            Assert.InRange(q.Correct,0,q.Options.Length-1);
            Assert.Equal(3,q.Options.Distinct().Count());
            Assert.False(string.IsNullOrWhiteSpace(q.Explanation));
            if(q.Keys.Length>0)Assert.Equal(q.Keys.Length,q.Example().Notes.Length);
        }
    }
    [Fact] public void ChordStartsTogether(){
        Assert.All(MusicPractice.Targets(true),n=>Assert.Equal(0,n.Tick));
        Assert.Equal(new[]{0,480,960,1440},MusicPractice.Targets(false).Select(n=>n.Tick).ToArray());
    }
}
