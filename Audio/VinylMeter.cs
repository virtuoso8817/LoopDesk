using NAudio.Wave;
namespace LoopDesk.Audio;

// Single audio writer. The display may drop stale windows, but playback never waits for it.
public sealed class VinylMeter(ISampleProvider source) : ISampleProvider
{
    public WaveFormat WaveFormat {get;}=source.WaveFormat;
    const int N=2048,Capacity=16384,Mask=Capacity-1;
    public const int Bands=40;
    readonly float[] left=new float[Capacity],right=new float[Capacity];
    long position,consumed;
    int writing;
    readonly double[] real=new double[N],imag=new double[N],power=new double[Bands],history=new double[Bands];
    readonly float[] levels=new float[Bands];
    static readonly double[] window=Enumerable.Range(0,N).Select(i=>.5-.5*Math.Cos(Math.Tau*i/N)).ToArray();
    static readonly double[] cos=Enumerable.Range(0,N/2).Select(i=>Math.Cos(Math.Tau*i/N)).ToArray();
    static readonly double[] sin=Enumerable.Range(0,N/2).Select(i=>-Math.Sin(Math.Tau*i/N)).ToArray();
    public ReadOnlySpan<float> Levels=>levels;
    public float Bass {get;private set;}
    public float Attack {get;private set;}
    public int Read(Span<float> buffer){
        int n=source.Read(buffer),channels=WaveFormat.Channels;
        if(n==0||channels<1)return n;
        Interlocked.Increment(ref writing);
        long p=position;
        for(int i=0;i<=n-channels;i+=channels){
            int j=(int)(p++&Mask);
            float l=buffer[i],r=channels==1?l:buffer[i+1];
            left[j]=float.IsFinite(l)?Math.Clamp(l,-2,2):0;
            right[j]=float.IsFinite(r)?Math.Clamp(r,-2,2):0;
        }
        Volatile.Write(ref position,p);
        Interlocked.Increment(ref writing);
        return n;
    }
    // Pack left and right in the real and imaginary parts of the same transform.
    // Sum mirrored bin energies so opposite-polarity channels do not cancel.
    void Transform(){
        for(int i=1,j=0;i<N;i++){
            int bit=N>>1;
            for(;(j&bit)!=0;bit>>=1)j^=bit;
            j^=bit;
            if(i<j){(real[i],real[j])=(real[j],real[i]);(imag[i],imag[j])=(imag[j],imag[i]);}
        }
        for(int size=2;size<=N;size*=2){
            int half=size/2,stride=N/size;
            for(int start=0;start<N;start+=size)for(int j=0;j<half;j++){
                int a=start+j,b=a+half,k=j*stride;
                double u=cos[k]*real[b]-sin[k]*imag[b],v=sin[k]*real[b]+cos[k]*imag[b];
                real[b]=real[a]-u;imag[b]=imag[a]-v;real[a]+=u;imag[a]+=v;
            }
        }
    }
    static float Shape(double value)=>Math.Clamp((float)((20*Math.Log10(Math.Max(value,1e-8))+65)/61),0,1);
    // Called by the existing display timer, never by the audio callback.
    public bool Sample(){
        int stamp=Volatile.Read(ref writing);
        if((stamp&1)!=0)return false;
        long end=Volatile.Read(ref position);
        if(end==consumed)return false;
        for(int i=0;i<N;i++){
            int index=(int)((end-N+i)&Mask);
            real[i]=left[index]*window[i];imag[i]=right[index]*window[i];
        }
        Thread.MemoryBarrier();
        if(stamp!=Volatile.Read(ref writing))return false;
        consumed=end;Transform();Array.Clear(power);
        double low=0;
        for(int i=1;i<N/2;i++){
            double hz=i*(double)WaveFormat.SampleRate/N;
            if(hz>16500)break;
            int m=N-i;
            double energy=(real[i]*real[i]+imag[i]*imag[i]+real[m]*real[m]+imag[m]*imag[m])*(4d/(N*N));
            if(hz>=22&&hz<=165)low+=energy;
            int band=Math.Clamp((int)(Bands*Math.Log(1+hz/135)/Math.Log(1+16500d/135)),0,Bands-1);
            power[band]+=energy;
        }
        double rise=0;
        for(int i=0;i<Bands;i++){
            double value=Math.Sqrt(power[i]);
            rise+=Math.Max(0,value-history[i]*1.3-.002)*(i<7?1.5:.65);
            history[i]=.6*history[i]+.4*value;
            float target=Shape(value);
            levels[i]=Math.Max(target,levels[i]*.78f);
        }
        Bass=Math.Max(Shape(Math.Sqrt(low)),Bass*.82f);
        Attack=Math.Max((float)Math.Clamp(rise*1.2,0,1),Attack*.68f);
        return true;
    }
}