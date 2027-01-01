using LoopDesk.Audio;
using Xunit;

namespace LoopDesk.Checks;

public class AudioTests
{
    private static Clip Mono() => new([0f, .25f, -.5f, 1f], 48000, 1);

    [Fact]
    public void ReadStopsAtEndWithoutChangingTail()
    {
        var c = new Cursor(Mono());
        float[] b = [0,0,0,0,9];
        Assert.Equal(4, c.Read(b));
        Assert.Equal(9f,b[4]);
        Assert.Equal(0,c.Read(b));
    }

    [Fact]
    public void LoopWrapsAcrossMultipleReads()
    {
        var c = new Cursor(Mono());
        c.SetRange(1,3,true);
        float[] b = new float[5];
        Assert.Equal(5,c.Read(b));
        Assert.Equal(new float[]{.25f,-.5f,.25f,-.5f,.25f}, b);
        Assert.Equal(5,c.Read(b));
        Assert.Equal(-.5f,b[0]);
    }

    [Fact]
    public void StereoLoopsOnlyCompleteFrames()
    {
        var c = new Cursor(new Clip([0,0,.5f,-.5f],44100,2));
        c.SetRange(1,2,true);
        float[] b = new float[5];
        Assert.Equal(4,c.Read(b));
        Assert.Equal(new float[]{.5f,-.5f,.5f,-.5f,0}, b);
    }

    [Fact]
    public void SeekStaysInsideLoop()
    {
        var c = new Cursor(Mono());
        c.SetRange(1,3,true);
        c.Seek(long.MaxValue);
        Assert.Equal(2,c.Position);
        c.Seek(-5);
        Assert.Equal(1,c.Position);
    }

    [Theory]
    [InlineData(1,1)]
    [InlineData(-1,2)]
    [InlineData(0,5)]
    [InlineData(3,1)]
    public void RejectsBadIntervals(int a,int b) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Cursor(Mono()).SetRange(a,b,true));

    [Theory]
    [InlineData(-1f,0f)]
    [InlineData(.5f,.5f)]
    [InlineData(3f,1f)]
    public void GainIsBounded(float level,float expected)
    {
        var c = new Cursor(Mono()) { Gain = level };
        float[] b = new float[4];
        c.Read(b);
        Assert.Equal(expected,b[3]);
    }

    [Fact]
    public void PeakIncludesBothChannels()
    {
        var clip = new Clip([0,-.75f,.5f,.25f],48000,2);
        Assert.Equal(.75f,clip.Peaks[0]);
        Assert.Equal(.5f,clip.Peaks[1]);
    }

    [Fact]
    public void OriginalCannotBeExportTarget() =>
        Assert.Throws<IOException>(() => Mono().Export("source.wav","source.wav",0,4,1));

    [Fact]
    public void WavRoundTripPreservesSelectedFramesAndGain()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid()+".wav");
        try
        {
            var data = new float[48000];
            Array.Fill(data,.5f,12000,24000);
            new Clip(data,48000,1).Export("source.wav",path,12000,36000,.5f);
            var clip = Clip.Open(path);
            Assert.Equal(24000,clip.Frames);
            Assert.Equal(48000,clip.Rate);
            Assert.Equal(1,clip.Channels);
            Assert.InRange(clip.Peaks[0],.249f,.251f);
        }
        finally { File.Delete(path); }
    }
}
