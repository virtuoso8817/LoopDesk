using LoopDesk.Audio;
using Xunit;

namespace LoopDesk.Checks;

public class ArrangementTests
{
    private static Region A=>new("demo.wav",2,10,3,Tempo:2);
    [Fact] public void MoveClampsAtZero()=>Assert.Equal(0d,Arrangement.Drag(A,Grip.Move,-8,12).At);
    [Fact] public void MoveClampsAtEnd()=>Assert.Equal(7200d,Arrangement.Drag(A,Grip.Move,9999,12).End);
    [Fact] public void LeftTrimKeepsEnd()
    {
        var b=Arrangement.Drag(A,Grip.Left,1,12);
        Assert.Equal(4d,b.From);Assert.Equal(A.End,b.End);
    }
    [Fact] public void ReverseLeftTrimChangesOut()=>Assert.Equal(8d,Arrangement.Drag(A with {Reverse=true},Grip.Left,1,12).To);
    [Fact] public void ReverseRightTrimChangesIn()=>Assert.Equal(4d,Arrangement.Drag(A with {Reverse=true},Grip.Right,-1,12).From);
    [Fact] public void CannotExtendPastFile()=>Assert.Equal(12d,Arrangement.Drag(A,Grip.Right,50,12).To);
    [Fact] public void FadesFitShorterClip()
    {
        var b=Arrangement.Drag(A with {FadeIn=2,FadeOut=2},Grip.Right,-2,12);
        Assert.Equal(1d,b.FadeIn);Assert.Equal(1d,b.FadeOut);
    }
    [Fact] public void VolumeLimit()=>Assert.Equal(2d,Arrangement.Drag(A,Grip.Volume,4,12).Gain);
    [Fact] public void EqualPowerAtMidpoint()=>Assert.Equal(Math.Sqrt(.5),Arrangement.Envelope(A with {FadeIn=2},4),6);
    [Fact] public void ReverseMapsToSource()=>Assert.Equal(8d,Arrangement.Source(A with {Reverse=true},4));
    [Fact] public void SoloPreservesSilentTiming()
    {
        var mix=Arrangement.Mix([new Lane(A),new Lane(A,Solo:true)]);
        Assert.Equal(0d,mix[0].Gain);Assert.Equal(A.End,mix[0].End);Assert.Equal(1d,mix[1].Gain);
    }
    [Fact] public void MutedSoloCannotExportSilence()=>Assert.Throws<InvalidOperationException>(()=>Arrangement.Mix([new Lane(A,true,true)]));
    [Fact] public void UndoRedoRoundTrip()
    {
        var h=new EditHistory();h.Save([new Lane(A)]);
        var old=h.Travel([new Lane(A,true)],false);
        Assert.False(old[0].Mute);Assert.True(h.Travel(old,true)[0].Mute);
    }
    [Fact] public void EditClearsRedo()
    {
        var h=new EditHistory();h.Save([]);h.Travel([new Lane(A)],false);h.Save([]);
        Assert.False(h.CanRedo);
    }
    [Fact] public void BackwardsPeakLookup()=>Assert.Equal(.8f,new PeakMap([.1f,.8f,.4f],1).Between(3,1));
    [Fact] public void PeakScanOfStereoWav()
    {
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wav");
        try
        {
            var data=new float[96000];data[48001]=-.75f;
            new Clip(data,48000,2).Export("original.wav",path,0,48000,1);
            var map=PeakMap.Scan(path,CancellationToken.None);
            Assert.InRange(map.Between(.49,.51),.749f,.751f);
            Assert.Equal(0f,map.Between(0,.2));
        }
        finally {File.Delete(path);}
    }
}