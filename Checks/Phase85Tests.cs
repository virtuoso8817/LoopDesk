using LoopDesk.Audio;
using Xunit;

namespace LoopDesk.Checks;
public sealed class Phase85Tests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("LoopDesk85-").FullName;
    public void Dispose() => Directory.Delete(folder, true);
    private static Clip Stereo() => new Clip([0,0,.5f,-.5f,.25f,-.25f], 48000, 2);
    [Fact] public void ReplayedTransportRejectsQueuedStop()
    {
        var clock = new PlaybackEpoch();
        long first = clock.Advance();
        Action delayed = () => Assert.False(clock.IsCurrent(first));
        long next = clock.Advance();
        delayed();
        Assert.True(clock.IsCurrent(next));
    }
    [Fact] public void NewMixRejectsLateRecovery()
    {
        var slot = new RecoverySlot();
        string old = slot.Current;
        slot.Rotate();
        Assert.False(slot.Accepts(old));
        Assert.True(slot.Accepts(slot.Current));
        Assert.EndsWith(".ldmix",slot.Current);
    }
    [Fact] public void SelectionPreservesStereoPosition()
    {
        var cursor = new Cursor(Stereo());
        cursor.Seek(1);
        cursor.SetRange(0,3,false,keepPosition:true);
        float[] frame = new float[2];
        Assert.Equal(2,cursor.Read(frame));
        Assert.Equal(.5f,frame[0]);
        Assert.Equal(-.5f,frame[1]);
        cursor.SetRange(0,1,true,keepPosition:true);
        Assert.Equal(0,cursor.Position);
    }
    [Fact] public void EndOfFileRemainsAtEnd()
    {
        var cursor = new Cursor(Stereo());
        cursor.Seek(3);
        cursor.SetRange(0,3,false,keepPosition:true);
        Assert.Equal(0,cursor.Read(new float[2]));
    }
    [Fact] public void BudgetAndLengthAreExact()
    {
        string path = Path.Combine(folder,"test.wav");
        Stereo().Export(Path.Combine(folder,"original.wav"),path,0,3,1);
        var clip = ClipDecoder.Open(path,24,default,out long reserved);
        Assert.Equal(24L,reserved);
        Assert.Equal(3,clip.Frames);
        Assert.Equal(2,clip.Channels);
        Assert.Throws<InvalidDataException>(() => ClipDecoder.Open(path,23,default,out _));
        var normal = Clip.Open(path);
        Assert.Equal(3,normal.Frames);
        Assert.Equal(6,new Cursor(normal).Read(new float[100]));
    }
    [Fact] public void CancellationPrecedesFileAccess()
    {
        Assert.Throws<OperationCanceledException>(() => ClipDecoder.Open("missing.wav",100,new CancellationToken(true),out _));
    }
    [Fact] public void OverLimitWritePreservesLastGoodVersion()
    {
        string path = Path.Combine(folder,"test.json");
        CheckedJson.Commit(123,path+".tmp",path,3);
        Assert.Throws<InvalidDataException>(() => CheckedJson.Commit(1234,path+".tmp",path,3));
        Assert.Equal("123",File.ReadAllText(path));
    }
    [Fact] public void NonFiniteGainCannotReachOutput()
    {
        var cursor = new Cursor(Stereo()){ Gain = float.NaN };
        var data = new float[6];
        Assert.Equal(6,cursor.Read(data));
        Assert.All(data,x=>Assert.Equal(0f,x));
    }
}
