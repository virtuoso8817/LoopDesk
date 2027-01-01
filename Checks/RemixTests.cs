using LoopDesk.Audio;
using Xunit;

namespace LoopDesk.Checks;

public class RemixTests
{
    [Fact]
    public void TempoControlsDurationIndependentlyOfPitch()
    {
        var a=new Region("a",2,10,4,12,2);
        Assert.Equal(8d,a.End);
        Assert.Equal(a.Duration,(a with {Pitch=-12}).Duration);
    }

    [Theory]
    [InlineData(false,2,4,4,10)]
    [InlineData(true,8,10,2,8)]
    public void SplitMapsPlaybackToSource(bool reverse,double a,double b,double c,double d)
    {
        var source=new Region("a",2,10,3,Tempo:2,Reverse:reverse);
        var (first,second)=source.Split(1);
        Assert.Equal((a,b,c,d),(first.From,first.To,second.From,second.To));
        Assert.Equal(first.End,second.At);
        Assert.Equal(source.End,second.End);
    }

    [Fact]
    public void CrossfadeMovesNextAndSetsMatchingFades()
    {
        var (a,b)=new Region("a",0,12,1).Crossfade(new Region("b",0,6),2);
        Assert.Equal(11d,b.At);
        Assert.Equal(2d,a.FadeOut);
        Assert.Equal(a.FadeOut,b.FadeIn);
    }

    [Fact]
    public void InvalidEditsFailBeforeRender()
    {
        var a=new Region("a",0,5);
        Assert.Throws<ArgumentException>(()=>a.Split(0));
        Assert.Throws<ArgumentException>(()=>a.Crossfade(a,6));
        Assert.Throws<ArgumentException>(()=>(a with {Tempo=double.NaN}).Check());
        Assert.Throws<ArgumentException>(()=>(a with {FadeIn=3,FadeOut=3}).Check());
    }

    [Theory]
    [InlineData(".wav")]
    [InlineData(".mp3")]
    public async Task RenderTwoSourcesAndDecodeOutput(string ext)
    {
        var dir=Directory.CreateTempSubdirectory("LoopDesk tests ");
        try
        {
            string input=Path.Combine(dir.FullName,"test source.wav");
            string output=Path.Combine(dir.FullName,"result"+ext);
            var samples=new float[96000];
            for (int i=0;i<samples.Length;i++) samples[i]=(float)(.2*Math.Sin(2*Math.PI*440*i/48000));
            new Clip(samples,48000,1).Export("original.wav",input,0,samples.Length,1);
            var r=new Region(input,0,1.5,Pitch:3,Tempo:1.5,Reverse:true);
            var (a,b)=r.Crossfade(new Region(input,0,1),.25);
            await Remix.Render([a,b],output);
            var result=Clip.Open(output);
            Assert.Equal(2,result.Channels);
            Assert.Equal(48000,result.Rate);
            Assert.InRange(result.Frames/48000d,1.65,1.85);
            Assert.True(result.Peaks.Max()>.02f);
            await Assert.ThrowsAsync<IOException>(()=>Remix.Render([a],input));
        }
        finally { dir.Delete(true); }
    }
}