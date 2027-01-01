using LoopDesk.Audio;
using Xunit;
namespace LoopDesk.Checks;
public class ListeningTests89
{
    [Fact] public void EveryExampleCanBeRenderedOffline(){
        foreach(string id in new string[]{"Start","BeatWindow","PianoWindow","Join","MainWindow","StudioWindow","Pulse","PitchBasics","Harmony","Edit","Devices","SampleLibrary7","Touch","Orchestra71","Arrange","Patterns","Timing","RemixWindow","Timeline","Pitch","RackWindow","Tone","Space","Files","Projects","Export","Silent","Diagnose","Keys","Glossary","Path88","Grid88","Kit88","Swap88","Drums88","Mood88","Lock88","Select88","Tone88","Mix88","Voice88","Finish88","Setup88","Ear88","FirstChord89"}){
            var pcm=Listen89.Example(id);
            Assert.NotEqual(Listen89.Cue("unknown"),Listen89.Cue(id));
            Assert.InRange(pcm.Length,48000,Listen89.Limit*2);
            Assert.Equal(0,pcm.Length%2);
            Assert.DoesNotContain(pcm,x=>!float.IsFinite(x));
            Assert.Contains(pcm,x=>Math.Abs(x)>.00001f);
        }
    }
    [Fact] public void BeginnerBeatMatchesTheEditor(){
        var p=new BeatProject{Bpm=100};
        foreach(var (r,c) in MusicPractice.Drums)p.Patterns[0].Hits[r*64+c]=96;
        var beat=Listen89.Capture(BeatPlan.Build(p),default);
        Assert.Equal(230400,beat.Length);
        Assert.True(beat.AsSpan().SequenceEqual(Listen89.Example("BeatWindow")));
        Assert.False(beat.AsSpan().SequenceEqual(Listen89.Example("Grid88")));
    }
    [Fact] public void PairPreservesBothSidesAndTheGap(){
        var x=Listen89.Pair([.1f,.2f],[.5f,.6f]);
        Assert.Equal(52804,x.Length);
        Assert.Equal(.1f,x[0]);Assert.Equal(.6f,x[^1]);
        Assert.DoesNotContain(x[2..^2],v=>v!=0);
    }
    [Fact] public void PreparationDoesNotChangeSource(){
        float[] a=new float[2000];a[0]=float.NaN;a[800]=.36f;
        float[] x=Listen89.Prepare(a,true);
        Assert.Equal(.36f,a[800]);Assert.InRange(x[800],.719f,.721f);Assert.Equal(0f,x[0]);
        Assert.Throws<ArgumentException>(()=>Listen89.Prepare(new float[2000],false));
    }
    [Fact] public void StopPreventsNewRenders(){
        Assert.Throws<OperationCanceledException>(()=>Listen89.Example("Tone88",new CancellationToken(true)));
    }
    [Fact] public void CanListenToAnOffsetInAnExport(){
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wav");
        try{
            var a=new float[24000];
            for(int i=12000;i<a.Length;i++)a[i]=i%4<2 ? .15f:-.15f;
            var clip=new LoopDesk.Audio.Clip(a,24000,1);
            var selected=Listen89.FromSelection(clip,12000,18000,default);
            Assert.Equal(24000,selected.Length);
            Assert.Contains(selected,v=>v>.1f);
            clip.Export(path+".source",path,0,clip.Frames,1);
            var b=Listen89.FromFile(path,.5,default);
            Assert.InRange(b.Length,47992,48008);
            Assert.Contains(b,v=>v>.1f);Assert.Equal(b[20],b[21]);
        }finally{File.Delete(path);}
    }
}