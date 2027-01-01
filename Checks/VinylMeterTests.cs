using LoopDesk.Audio;
using NAudio.Wave;
using Xunit;
namespace LoopDesk.Checks;
public sealed class VinylMeterTests
{
    sealed class Signal(int channels=2,int rate=48000):ISampleProvider
    {
        public WaveFormat WaveFormat {get;}=NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(rate,channels);
        public double Hz=70;
        public int Read(Span<float> data){
            for(int i=0;i<data.Length;i+=channels){
                data[i]=Value(i/channels);
                if(channels==2)data[i+1]=-data[i];
            }
            return data.Length;
        }
        public float Value(int frame)=>(float)(.6*Math.Sin(Math.Tau*frame*Hz/rate));
    }
    [Fact] public void DoesNotAlterStereoSamples(){
        var signal=new Signal();var tap=new VinylMeter(signal);float[] data=new float[4096];
        Assert.Equal(data.Length,tap.Read(data));
        for(int i=0;i<data.Length;i+=2){Assert.Equal(signal.Value(i/2),data[i]);Assert.Equal(-data[i],data[i+1]);}
        Assert.True(tap.Sample());Assert.False(tap.Sample());
    }
    [Fact] public void BassIsolatesLowEnergyEvenInOppositeChannels(){
        var bass=new VinylMeter(new Signal());var high=new VinylMeter(new Signal{Hz=4500});
        float[] data=new float[4096];
        bass.Read(data);high.Read(data);bass.Sample();high.Sample();
        Assert.InRange(bass.Bass,.8f,1f);Assert.InRange(high.Bass,0f,.1f);
        Assert.Contains(high.Levels.ToArray(),v=>v>.7f);
    }
    [Fact] public void SilenceAndPauseDoNotInventBeats(){
        var s=new Signal(1,44100){Hz=0};var m=new VinylMeter(s);float[] data=new float[2048];
        m.Read(data);m.Sample();Assert.Equal(0f,m.Attack);Assert.Equal(0f,m.Bass);
        s.Hz=86;m.Read(data);m.Sample();Assert.InRange(m.Attack,.5f,1f);
        for(int i=0;i<15;i++){m.Read(data);m.Sample();}
        Assert.InRange(m.Attack,0f,.05f);
        s.Hz=0;
        for(int i=0;i<40;i++){m.Read(data);m.Sample();}
        Assert.InRange(m.Bass,0f,.005f);Assert.InRange(m.Attack,0f,.005f);
    }
    [Fact] public void LargeReadKeepsTheLastWindow(){
        var tap=new VinylMeter(new Signal());
        float[] data=new float[65536];tap.Read(data);
        Assert.True(tap.Sample());Assert.InRange(tap.Bass,.8f,1f);
        Assert.All(tap.Levels.ToArray(),x=>Assert.InRange(x,0f,1f));
    }
}