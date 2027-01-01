using LoopDesk.Audio;
using System.Runtime.InteropServices;
using Xunit;

namespace LoopDesk.Checks;

public sealed class StudioTests
{
    private static readonly StudioSettings Basic = new(120,0,0,false,false,1);
    [Fact]
    public void CountAndBeatPositionsUseAbsoluteFrames()
    {
        var s=Basic with {Bpm=137,CountBeats=4};
        Assert.Equal((int)Math.Round(4*60d*48000/137),s.Lead);
        Assert.Equal(2880000,s.BeatFrame(137));
    }
    [Theory]
    [InlineData(29,0,0)]
    [InlineData(120,17,0)]
    [InlineData(100,0,501)]
    public void InvalidSettingsRejected(int bpm,int count,int correction)=>
        Assert.Throws<ArgumentException>(()=>new StudioSettings(bpm,count,correction,false,false,1).Check());

    [Fact]
    public void PeakIncludesNegativeFullScale() =>
        Assert.Equal(32768,TakeSink.Peak(new short[]{1,0,short.MinValue,32000}));

    [Fact]
    public void MonitorOffProducesSilence()
    {
        var g=new StudioGuide(Basic,null);
        g.MonitorInput(new short[]{12345});
        float[] b=new float[64];
        Assert.Equal(b.Length,g.Read(b));
        Assert.All(b,x=>Assert.Equal(0f,x));
    }
    [Fact]
    public void MonitorOnDuplicatesMono()
    {
        var g=new StudioGuide(Basic with {Monitor=true},null);
        g.MonitorInput(new short[]{16384});
        var b=new float[2];
        g.Read(b);
        Assert.Equal(.16f,b[0]);
        Assert.Equal(b[0],b[1]);
    }
    [Fact]
    public void CountInIsAudibleThenBackingStarts()
    {
        var g=new StudioGuide(Basic with {CountBeats=1},new Clip([.25f,-.5f],48000,2));
        float[] b=new float[48000];
        g.Read(b);
        Assert.True(b.Max()>.1f);
        Assert.Equal(0f,b[^1]);
        g.Read(b);
        Assert.Equal(.25f,b[0]);
        Assert.Equal(-.5f,b[1]);
        Assert.Equal(0f,b[2]);
    }
    [Fact]
    public void PauseFreezesGuide()
    {
        var g=new StudioGuide(Basic,new Clip([.2f,.8f],48000,1));
        var b=new float[2];
        g.Read(b);
        g.Paused=true; g.Read(b);
        Assert.Equal(0f,b[0]);
        g.Paused=false; g.Read(b);
        Assert.Equal(.8f,b[0]);
    }
    [Fact]
    public void MetronomeContinuesAcrossBuffers()
    {
        var g=new StudioGuide(Basic with {Click=true},null);
        g.Read(new float[47998]);
        var b=new float[8];
        g.Read(b);
        Assert.Equal(0f,b[0]);
        Assert.True(b[4]>0);
    }
    [Theory]
    [InlineData(0,0,48000)]
    [InlineData(1,10,23520)]
    [InlineData(0,-10,48480)]
    public void RecordingRoundTripAcrossPacketBoundaries(int count,int correction,int expected)
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wav");
        try
        {
            using(var sink=new TakeSink(path,Basic with {CountBeats=count,CorrectionMs=correction}))
            {
                short[] samples=Enumerable.Repeat((short)8192,48000).ToArray();
                for(int i=0;i<samples.Length;i+=400)
                    sink.Append(MemoryMarshal.AsBytes(samples.AsSpan(i,400)));
                Assert.Equal((long)expected,sink.Frames);
            }
            var clip=Clip.Open(path);
            Assert.Equal(expected,clip.Frames);
            Assert.Equal(1,clip.Channels);
            Assert.Equal(48000,clip.Rate);
            Assert.Equal(correction<0 ? 0f : .25f,clip.Peaks[0]);
            Assert.Equal(.25f,clip.Peaks[^1]);
        }
        finally { File.Delete(path); }
    }
}