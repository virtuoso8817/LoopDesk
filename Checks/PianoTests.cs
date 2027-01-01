using LoopDesk.Audio;
using Xunit;

namespace LoopDesk.Checks;
public sealed class PianoTests
{
    private static RollScore Demo()=>new([new RollNote(60,0,480,100),new RollNote(67,120,240,75)],120,0,1);
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(17)]
    [InlineData(18)]
    [InlineData(19)]
    public void InstrumentIsPlayable(int patch)
    {
        var audio=new RollAudio(Demo() with {Patch=patch});
        float[] output=new float[24000];
        Assert.Equal(output.Length,audio.Read(output));
        Assert.True(output.All(float.IsFinite));
        Assert.Contains(output, v=>Math.Abs(v)>.00001);
    }
    [Fact] public void QuantizeRoundsTiesForward()=>Assert.Equal(240,RollScore.Round(180,120));
    [Fact] public void QuantizeKeepsPositiveDuration()=>Assert.Equal(120,new RollNote(64,50,1,1).Snap(120).Duration);
    [Fact] public void PastePreservesTiming()
    {
        var a=RollScore.Paste(Demo().Notes,240);
        Assert.Equal(360,a[1].Tick);Assert.Equal(75,a[1].Velocity);
    }
    [Fact] public void BadPitchesRejected()=>Assert.Throws<ArgumentException>(()=>new RollNote(128,0,120,90).Check());
    [Fact] public void MinorChord()=>Assert.Equal(new[]{0,3,7},RollScore.Intervals(2));
    [Fact] public void ScaleTranspose()
    {
        Assert.True(RollScore.InScale(66,2,1));Assert.False(RollScore.InScale(65,2,1));
    }
    [Fact] public void MidiRoundTrip()
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".mid");
        try
        {
            var score=Demo();score.ExportMidi(path);var result=RollScore.Import(path);
            Assert.Equal(score.Bpm,result.Bpm);Assert.True(score.Notes.SequenceEqual(result.Notes));
        }
        finally{File.Delete(path);}
    }
    [Fact] public void RollRoundTrip()
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".ldroll");
        try
        {
            var a=Demo() with {Patch=17,Bars=7};
            a.Save(path);var b=RollScore.Open(path);
            Assert.True(a.Notes.SequenceEqual(b.Notes));Assert.Equal(17,b.Patch);Assert.Equal(7,b.Bars);
        }
        finally{File.Delete(path);}
    }
    [Fact] public void ExactWavDuration()
    {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wav");
        try{RollAudio.Export(Demo(),path);Assert.Equal(96000,Clip.Open(path).Frames);}
        finally{File.Delete(path);}
    }
    [Fact] public void KeyboardOn()
    {
        var audio=new RollAudio(new RollScore([]),true);
        audio.Input(60,100);
        float[] data=new float[12000];audio.Read(data);
        Assert.Contains(data, v=>v!=0);
    }
    [Fact] public void AutoExtendsForLongerPart()
    {
        Assert.Equal(3840,new RollScore([new RollNote(60,1900,120,100)],Bars:1).Length);
    }
    [Fact] public void LoopContinues()
    {
        var audio=new RollAudio(Demo(),false,true);
        Assert.Equal(192200,audio.Read(new float[192200]));Assert.Equal(100L,audio.Position);
    }
}