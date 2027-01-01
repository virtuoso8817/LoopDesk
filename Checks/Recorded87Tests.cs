using LoopDesk.Audio;
using Xunit;
namespace LoopDesk.Checks;
public class Recorded87Tests
{
    [Fact] public void RecordedKitsHaveDistinctPlayablePads(){
        var unique=new HashSet<string>();
        for(int k=3;k<7;k++){
            Assert.Equal(8,PercussionLab.Voices(k).Length);
            for(int i=0;i<8;i++){
                var pad=PercussionLab.Voice(k,i);
                pad.Check();
                Assert.Equal(PercussionLab.Voices(k)[i],pad.Name);
                unique.Add(Convert.ToBase64String(pad.Pcm!));
                var wave=DrumSounds.Make(pad);
                Assert.InRange(wave.Max(x=>Math.Abs(x)),.01f,.85f);
                Assert.Equal(0f,wave[0]);Assert.Equal(0f,wave[^1]);
            }
        }
        Assert.Equal(32,unique.Count);
    }
    [Fact] public void SamplesArePrivateCopies(){
        var pad=PercussionLab.Voice(3,0);
        pad.Pcm![0]=123;
        Assert.Equal((byte)0,PercussionLab.Voice(3,0).Pcm![0]);
    }
    [Fact] public void InvalidPadsAreRejected(){
        Assert.Throws<ArgumentOutOfRangeException>(()=>PercussionLab.Voice(7,0));
        Assert.Throws<ArgumentOutOfRangeException>(()=>PercussionLab.Voice(4,8));
    }
    [Fact] public void RecordedKitsReopenWithTheirPattern(){
        for(int k=3;k<7;k++){
            string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".ldbeat");
            try{
                var song=new BeatProject{Pads=Enumerable.Range(0,8).Select(i=>PercussionLab.Voice(k,i)).ToArray()};
                song.Patterns[0].Hits[0]=115;
                song.Save(path);
                var loaded=BeatProject.Load(path);
                Assert.Equal((byte)115,loaded.Patterns[0].Hits[0]);
                for(int i=0;i<8;i++)Assert.Equal(song.Pads[i].Pcm!,loaded.Pads[i].Pcm!);
            }finally{File.Delete(path);}
        }
    }
}