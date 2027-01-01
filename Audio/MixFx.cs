using System.Globalization;

namespace LoopDesk.Audio;

// Values are integers in the same units displayed by the inspector.
public sealed record MixFx(int Low=0,int Mid=0,int High=0,int Cut=0,int Gate=0,int Ratio=1,
    int Chorus=0,int Room=0,int Delay=300,int Echo=0,int Pan=0,int Trim=0,bool Bypass=false)
{
    public static MixFx CleanVoice=>new(Low:-2,Mid:2,High:2,Cut:85,Gate:-50,Ratio:3,Room:12);
    public static MixFx Space=>new(Cut:60,Chorus:25,Room:35,Delay:380,Echo:25,Trim:-3);
    public static MixFx Punch=>new(Low:3,Mid:-2,High:2,Cut:35,Ratio:4,Trim:-1);
    public void Validate()
    {
        if(Low is <-12 or >12 || Mid is <-12 or >12 || High is <-12 or >12 ||
           Cut is <0 or >500 || Gate is <-70 or >0 || Ratio is <1 or >10 ||
           Chorus is <0 or >60 || Room is <0 or >60 || Delay is <30 or >1200 ||
           Echo is <0 or >70 || Pan is <-100 or >100 || Trim is <-24 or >12)
            throw new InvalidDataException("An effect setting is outside its allowed range.");
    }
    private static string N(double x)=>x.ToString("0.######",CultureInfo.InvariantCulture);
    public List<string> Filters()
    {
        Validate();
        var fx=new List<string>();
        if(Bypass)return fx;
        if(Cut!=0)fx.Add($"highpass=f={Cut}");
        if(Gate!=0)fx.Add($"agate=threshold={N(Math.Pow(10,Gate/20d))}:ratio=5:attack=6:release=160");
        if(Low!=0)fx.Add($"bass=f=110:g={Low}");
        if(Mid!=0)fx.Add($"equalizer=f=1200:t=q:w=1:g={Mid}");
        if(High!=0)fx.Add($"treble=f=7500:g={High}");
        if(Ratio>1)fx.Add($"acompressor=threshold=0.125:ratio={Ratio}:attack=12:release=155:makeup=1.25");
        if(Chorus!=0)fx.Add($"chorus=0.85:0.9:38|53:{N(Chorus*.006)}|{N(Chorus*.004)}:0.3|0.48:1.6|2.1");
        if(Room!=0)
        {
            // Two short reflection networks in series. Keep the tail inside the clip.
            foreach(string delays in new[]{"19|31|43|59|73","23|37|53|71|97"})
            {
                string reflections=string.Join("|",new[]{.004,.003,.0024,.0016,.001}.Select(x=>N(Room*x)));
                fx.Add($"aecho=1:{N(1-Room*.003)}:{delays}:{reflections}");
            }
        }
        if(Echo!=0)fx.Add($"aecho=1:{N(1-Echo*.003)}:{Delay}|{Delay*2}:{N(Echo*.01)}|{N(Echo*.004)}");
        if(Pan!=0)fx.Add($"pan=stereo|c0={N(Math.Min(1,1-Pan*.01))}*c0|c1={N(Math.Min(1,1+Pan*.01))}*c1");
        if(Trim!=0)fx.Add($"volume={Trim}dB");
        return fx;
    }
}