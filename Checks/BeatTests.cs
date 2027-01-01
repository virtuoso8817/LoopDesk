using LoopDesk.Audio;
using Xunit;

namespace LoopDesk.Checks;

public sealed class BeatTests
{
    private static BeatProject Example()
    {
        var p=new BeatProject();
        p.Patterns[0].Hits[0]=127;return p;
    }
    [Theory]
    [InlineData(8,48000)]
    [InlineData(16,96000)]
    [InlineData(32,192000)]
    [InlineData(64,384000)]
    public void SixteenthLength(int length,int samples)
    {
        var p=Example();p.Patterns[0].Length=length;
        Assert.Equal((long)samples,BeatPlan.Build(p).Length(1));
    }
    [Fact] public void AbsoluteClockAvoidsRoundingDrift()
    {
        var p=Example();p.Bpm=137;
        Assert.Equal(72000000L,BeatPlan.Build(p).Frame(13700));
    }
    [Fact] public void SwingDelaysOddStepsOnly()
    {
        var p=Example();p.Swing=50;
        var plan=BeatPlan.Build(p);
        Assert.Equal(7500L,plan.Frame(1));Assert.Equal(12000L,plan.Frame(2));
    }
    [Fact] public void ChainIncludesCopiesAndDifferentLengths()
    {
        var p=Example();p.Chain=true;p.Order="A B-A";p.Patterns[1].Length=8;
        var plan=BeatPlan.Build(p);
        Assert.Equal(40,plan.Steps.Length);Assert.Equal(1,plan.Steps[16].Pattern);
        Assert.Equal(0,plan.Steps[24].Pattern);
    }
    [Fact] public void BadChainIsRejected()
    {
        var p=Example();p.Chain=true;p.Order="A Z";
        Assert.Throws<ArgumentException>(()=>p.Check());
    }
    [Fact] public void VelocityOutsideRangeRejected()
    {
        var p=Example();p.Patterns[0].Hits[0]=128;
        Assert.Throws<InvalidDataException>(()=>p.Check());
    }
    [Fact] public void CopyDoesNotShareGrid()
    {
        var p=Example();var b=p.Patterns[0].Copy();b.Hits[0]=0;
        Assert.Equal((byte)127,p.Patterns[0].Hits[0]);
    }
    [Fact] public void EightFiniteSounds()
    {
        for(int i=0;i<8;i++)
        {
            var s=DrumSounds.Make(DrumSounds.Default(i));
            Assert.True(s.All(float.IsFinite));Assert.True(s.Max()>.01f);
        }
    }
    [Fact] public void SoloAndMute()
    {
        var p=Example();p.Pads[1].Solo=true;p.Pads[1].Mute=true;
        var plan=BeatPlan.Build(p);Assert.All(plan.Pads,x=>Assert.Equal(0f,x.Left));
    }
    [Fact] public void RightPan()
    {
        var p=Example();p.Pads[0].Pan=1;
        var plan=BeatPlan.Build(p);Assert.Equal(0f,plan.Pads[0].Left);Assert.True(plan.Pads[0].Right>0);
    }
    [Fact] public void FirstHitCanLandInsideCallback()
    {
        var p=Example();p.Patterns[0].Hits[0]=0;p.Patterns[0].Hits[1]=96;
        var b=new float[12600];var engine=new BeatEngine(BeatPlan.Build(p));
        engine.Read(b);Assert.True(b.Take(12000).All(x=>x==0));Assert.Contains(b.Skip(12000), x=>x!=0);
    }
    [Fact] public void RenderIndependentOfBufferSize()
    {
        var plan=BeatPlan.Build(Example());
        var a=new BeatEngine(plan);var b=new BeatEngine(plan);
        float[] x=new float[30000],y=new float[30000];
        a.Read(x);b.Read(y.AsSpan(0,13002));b.Read(y.AsSpan(13002));
        Assert.True(x.SequenceEqual(y));
    }
    [Fact] public void LiveEditsOnNextStep()
    {
        var p=new BeatProject();var engine=new BeatEngine(BeatPlan.Build(p));
        engine.Read(new float[1000]);p.Patterns[0].Hits[1]=100;engine.Update(BeatPlan.Build(p));
        var b=new float[12000];engine.Read(b);Assert.Contains(b, x=>x!=0);
    }
    [Fact] public void StopsAtExactFrame()
    {
        var engine=new BeatEngine(BeatPlan.Build(Example()),17);
        var b=new float[64];Assert.Equal(34,engine.Read(b));Assert.Equal(0,engine.Read(b));
    }
    [Fact] public void EmbeddedSampleAndBeatSurviveSave()
    {
        var f=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".ldbeat");
        try
        {
            var p=Example();p.Pads[0].Pcm=[0,64,0,32];p.Save(f);
            var loaded=BeatProject.Load(f);
            Assert.Equal(.5f,DrumSounds.Make(loaded.Pads[0])[0]);
            Assert.Equal((byte)127,loaded.Patterns[0].Hits[0]);
        }
        finally{File.Delete(f);}
    }
    [Fact] public void ExportAndImportRoundTrip()
    {
        var f=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wav");
        try
        {
            var plan=BeatPlan.Build(Example());plan.Export(f,2);
            var c=Clip.Open(f);Assert.Equal(192000,c.Frames);Assert.Equal(2,c.Channels);
            Assert.Equal(384000,DrumSounds.Import(f).Length);
            Assert.Throws<IOException>(()=>plan.Export(f,1));
        }
        finally{File.Delete(f);}
    }
    [Fact] public void LongExportRejected()
    {
        var p=Example();p.Bpm=40;p.Chain=true;p.Order=new string('A',64);
        var plan=BeatPlan.Build(p);
        Assert.Throws<ArgumentException>(()=>plan.Export("too-long.wav",64));
    }
}