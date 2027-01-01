using LoopDesk.Audio;
using Xunit;
namespace LoopDesk.Checks;
public class ChordIdeaTests
{
    [Fact] public void EveryKeyAndScaleStaysInRange(){
        for(int key=0;key<12;key++)for(int mode=0;mode<=4;mode++){
            var idea=ChordIdeas.Create(key,mode,8,96,true,13);
            Assert.Equal(8,idea.Names.Length);
            var another=ChordIdeas.Create(key,mode,8,96,true,13,idea.Names[1]);
            Assert.NotEqual(idea.Names[1],another.Names[1]);
            Assert.Equal(idea.Names[0],idea.Names[^1]);
            foreach(var n in idea.Notes){
                n.Check();
                Assert.True(RollScore.InScale(n.Key,key,mode==0?1:mode));
                Assert.InRange(n.End,1,8*RollScore.Bar);
            }
        }
    }
    [Fact] public void OneBarHasTwoDifferentChords(){
        var idea=ChordIdeas.Create(4,4,1,1,false,2);
        Assert.Equal(6,idea.Notes.Length);
        Assert.NotEqual(idea.Names[0],idea.Names[1]);
        Assert.Equal(960,idea.Notes[3].Tick);
    }
    [Fact] public void MelodyIsOptional(){
        var plain=ChordIdeas.Create(0,1,4,80,false,23);
        Assert.Equal(12,plain.Notes.Length);
        var full=ChordIdeas.Create(0,1,4,80,true,23);
        Assert.Contains(full.Notes,n=>n.Key>=67);
        Assert.DoesNotContain(plain.Notes,n=>n.Key>=67);
    }
    [Fact] public void LongRollIsValid(){
        var idea=ChordIdeas.Create(11,2,256,127,true,57);
        new RollScore(idea.Notes,120,0,256).Check();
        Assert.All(idea.Notes,n=>Assert.InRange(n.End,1,RollScore.Max));
    }
    [Fact] public void SeedReplaysSameIdea(){
        Assert.Equal(ChordIdeas.Create(3,1,4,76,true,921).Notes,ChordIdeas.Create(3,1,4,76,true,921).Notes);
    }
    [Fact] public void RefuseInvalidBars(){
        Assert.Throws<ArgumentException>(()=>ChordIdeas.Create(0,1,0,90,true,23));
    }
    [Fact] public void MoodsRespectEveryScale(){
        foreach(var mood in Enum.GetValues<IdeaMood>().Skip(1))
        for(int key=0;key<12;key++)for(int mode=0;mode<=4;mode++){
            var idea=MoodIdeas.Create(mood,key,mode,4,95,true,key+mode);
            Assert.Equal(4,idea.Names.Length);
            foreach(var n in idea.Notes){
                Assert.True(RollScore.InScale(n.Key,key,mode==0?1:mode));
                Assert.InRange(n.End,1,4*RollScore.Bar);
            }
        }
    }
    [Fact] public void MoodBoundaries(){
        foreach(var mood in Enum.GetValues<IdeaMood>().Skip(1))
        foreach(int bars in new[]{1,2,3,256}){
            var spec=MoodIdeas.Defaults(mood);
            var idea=MoodIdeas.Create(mood,11,spec.Scale,bars,127,true,123);
            new RollScore(idea.Notes,spec.Bpm,0,bars).Check();
            Assert.All(idea.Notes,n=>Assert.InRange(n.End,1,bars*RollScore.Bar));
            Assert.Equal(Math.Max(2,bars),idea.Names.Length);
        }
    }
    [Fact] public void ChordsOnlyAndReproducible(){
        foreach(var mood in Enum.GetValues<IdeaMood>().Skip(1)){
            var harmony=MoodIdeas.Create(mood,2,3,8,80,false,714);
            var repeat=MoodIdeas.Create(mood,2,3,8,80,false,714);
            Assert.Equal(harmony.Notes,repeat.Notes);
            var full=MoodIdeas.Create(mood,2,3,8,80,true,714);
            Assert.True(full.Notes.Length>harmony.Notes.Length);
            Assert.Equal(harmony.Names,full.Names);
        }
    }
    [Fact] public void MoodChangesMoreThanTempo(){
        var ideas=Enum.GetValues<IdeaMood>().Skip(1).Select(m=>MoodIdeas.Create(m,0,1,8,96,true,5)).ToArray();
        Assert.Equal(6,ideas.Select(x=>string.Join(",",x.Notes.Select(n=>n.Tick))).Distinct().Count());
        Assert.True(ideas[5].Notes.Length>ideas[1].Notes.Length);
    }
    private static RollNote[] Take(IdeaMood mood,int seed,int bars=4)=>
        MoodIdeas.Create(mood,0,1,bars,90,true,seed).Notes;
    private static RollNote[] Merge(RollNote[] notes,RegenMode mode,int from=1,int to=4)=>
        SelectiveRoll.Merge(notes,Take(IdeaMood.Energetic,89),4,from,to,mode,0,1,[],27);

    [Fact] public void LayerIsolation(){
        var original=Take(IdeaMood.Romantic,4);
        var tune=Merge(original,RegenMode.Melody);
        var harmony=Merge(original,RegenMode.Chords);
        Assert.Equal(original.Where(n=>n.Part==RollPart.Chord).ToArray(),tune.Where(n=>n.Part==RollPart.Chord).ToArray());
        Assert.Equal(original.Where(n=>n.Part==RollPart.Melody).ToArray(),harmony.Where(n=>n.Part==RollPart.Melody).ToArray());
        Assert.False(tune.SequenceEqual(original));
    }
    [Fact] public void PreserveRangeAndCrossingNotes(){
        var cross=new RollNote(72,1800,300,100){Part=RollPart.Melody};
        var source=Take(IdeaMood.Sad,53).Append(cross).OrderBy(n=>n.Tick).ToArray();
        var result=Merge(source,RegenMode.Both,2,3);
        bool Outside(RollNote n)=>n.Tick<1920 || n.End>5760;
        Assert.Equal(source.Where(Outside).ToArray(),result.Where(Outside).ToArray());
        Assert.Contains(cross,result);
    }
    [Fact] public void LocksProtectWholePulsedChord(){
        var notes=Take(IdeaMood.Energetic,11);
        var locked=SelectiveRoll.Toggle(notes,[0]);
        Assert.Equal(12,locked.Count(n=>n.ChordLocked));
        var next=Merge(locked,RegenMode.Both);
        Assert.Equal(locked.Where(n=>n.ChordLocked).ToArray(),next.Where(n=>n.Part==RollPart.Chord && n.Tick<1920).ToArray());
        Assert.Equal(notes,SelectiveRoll.Toggle(locked,[0]));
    }
    [Fact] public void SingleBarSlotsAreSeparate(){
        var locked=SelectiveRoll.Toggle(Take(IdeaMood.Romantic,19,1),[0]);
        Assert.DoesNotContain(locked,n=>n.Tick>=960&&n.ChordLocked);
        Assert.Contains(locked,n=>n.Tick>0&&n.ChordLocked);
        var next=SelectiveRoll.Merge(locked,Take(IdeaMood.Happy,56,1),1,1,1,RegenMode.Both,0,1,[],12);
        Assert.Equal(locked.Where(n=>n.ChordLocked).ToArray(),next.Where(n=>n.ChordLocked).ToArray());
    }
    [Fact] public void VarySelectedOnly(){
        RollNote[] notes=[new(60,0,480,60),new(65,480,240,110),new RollNote(72,960,480,90){ChordLocked=true}];
        var result=SelectiveRoll.Merge(notes,[],1,1,1,RegenMode.Selection,0,1,[1,2],9);
        Assert.Equal(notes[0],result[0]);Assert.Equal(notes[2],result[2]);
        Assert.NotEqual(notes[1].Key,result[1].Key);
        Assert.Equal(notes[1],result[1] with{Key=65});
    }
    [Fact] public void OldNotesAndInvalidRange(){
        RollNote[] source=[new(60,0,480,100),new(64,0,480,99),new(77,0,240,94)];
        var marked=SelectiveRoll.Label(source,[2],RollPart.Melody);
        var locked=SelectiveRoll.Toggle(marked,[0]);
        Assert.True(locked[1].ChordLocked);Assert.False(locked[2].ChordLocked);
        Assert.Contains(source[0],Merge(source,RegenMode.Melody));
        Assert.Throws<ArgumentException>(()=>Merge(source,RegenMode.Chords,3,2));
    }
    [Fact] public void LocksSurviveSaving(){
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".ldroll");
        try{
            var score=new RollScore(SelectiveRoll.Toggle(Take(IdeaMood.Romantic,8),[0]));
            score.Save(path);
            Assert.Equal(score.Notes,RollScore.Open(path).Notes);
        }finally{File.Delete(path);}
    }
}