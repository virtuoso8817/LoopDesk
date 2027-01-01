using LoopDesk.Audio;
using Xunit;
namespace LoopDesk.Checks;
public class RhythmTests
{
    [Fact] public void EveryDrumIsDistinctAndBounded(){
        var names=new HashSet<string>();
        var samples=new HashSet<string>();
        for(int kit=0;kit<3;kit++)for(int i=0;i<8;i++){
            var p=PercussionLab.Voice(kit,i);
            p.Check();
            names.Add(p.Name);
            samples.Add(Convert.ToBase64String(p.Pcm!));
            var wave=DrumSounds.Make(p);
            Assert.InRange(wave.Max(x=>Math.Abs(x)),.55f,.92f);
            Assert.Equal(0f,wave[0]);Assert.Equal(0f,wave[^1]);
            Assert.All(wave,x=>Assert.True(float.IsFinite(x)));
        }
        Assert.Equal(24,names.Count);Assert.Equal(24,samples.Count);
    }
    [Fact] public void EmbeddedKitReopens(){
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".ldbeat");
        try{
            var song=new BeatProject{Pads=Enumerable.Range(0,8).Select(i=>PercussionLab.Voice(2,i)).ToArray()};
            song.Patterns[0].Hits[0]=115; song.Save(path);
            var loaded=BeatProject.Load(path);
            Assert.Equal((byte)115,loaded.Patterns[0].Hits[0]);
            for(int i=0;i<8;i++)Assert.Equal(song.Pads[i].Pcm!,loaded.Pads[i].Pcm!);
        }finally{File.Delete(path);}
    }
    [Fact] public void StopCancelsAllGenerators(){
        var token=new CancellationToken(true);
        foreach(var mood in Enum.GetValues<IdeaMood>())
            Assert.Throws<OperationCanceledException>(()=>MoodIdeas.Create(mood,0,1,256,87,true,11,null,token));
        Assert.Throws<OperationCanceledException>(()=>SelectiveRoll.Merge([],[],1,1,1,RegenMode.Both,0,1,[],1,token));
    }
    [Fact] public void RepeatedSelectionPreservesTiming(){
        var src=Enumerable.Range(0,16000).Select(i=>new RollNote(60,i*24,22,90)).ToArray();
        var next=SelectiveRoll.Merge(src,[],256,1,256,RegenMode.Selection,0,1,Enumerable.Range(0,src.Length),77);
        Assert.Equal(src.Length,next.Length);
        for(int i=0;i<src.Length;i++){
            Assert.Equal(src[i].Tick,next[i].Tick);
            Assert.NotEqual(src[i].Key,next[i].Key);
        }
    }
    [Fact] public async Task GeneratedRollRendersOffline(){
        await Task.Run(()=>{
            var idea=MoodIdeas.Create(IdeaMood.Energetic,0,1,4,91,true,400);
            var render=new RollAudio(new RollScore(idea.Notes,138,0,4));
            var samples=new float[48000];
            Assert.Equal(samples.Length,render.Read(samples));
            Assert.Contains(samples,v=>Math.Abs(v)>.00001f);
            Assert.DoesNotContain(samples,v=>!float.IsFinite(v));
        }).WaitAsync(TimeSpan.FromSeconds(30));
    }
}