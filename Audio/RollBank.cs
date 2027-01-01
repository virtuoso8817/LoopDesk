using System.Text;
using MeltySynth;

namespace LoopDesk.Audio;

// Each patch gets a self-contained SoundFont preset. All source samples are generated here.
public static class RollBank
{
    public static readonly string[] Names=["Piano","Electric piano","Acoustic guitar","Bass guitar","Synth bass",
        "Violin","Flute","Strings","Synth pad","Electronic lead","Organ","Bells",
        "Tabla","Dhol","Dholak","Sitar","Harmonium","Bansuri","Tanpura","Manjira"];
    private static readonly object sync=new();
    public static Synthesizer Create(RollScore score)
    {
        score.Check();
        string? path=score.Bank;
        if(path==null)
        {
            var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LoopDesk","RollBank-v1");
            Directory.CreateDirectory(dir);
            path=Path.Combine(dir,score.Patch+".sf2");
            lock(sync)
            {
                if(!File.Exists(path))
                {
                    string tmp=path+"."+Guid.NewGuid().ToString("N");
                    try{File.WriteAllBytes(tmp,Generate(score.Patch));File.Move(tmp,path,true);}
                    finally{File.Delete(tmp);}
                }
            }
        }
        if(!File.Exists(path)||!path.EndsWith(".sf2",StringComparison.OrdinalIgnoreCase))throw new IOException("Select a local SF2 bank.");
        var synth=new Synthesizer(path,48000);
        if(score.Bank!=null)synth.ProcessMidiMessage(0,0xC0,score.Program,0);
        return synth;
    }
    private static double Tone(int kind,double x,double t,double noise)
    {
        double s=Math.Sin(x),h=Math.Sin(2*x),j=Math.Sin(3*x),k=Math.Sin(4*x);
        double attack=Math.Exp(-t*15),punch=Math.Exp(-t*45);
        return kind switch
        {
            0=>s+.37*Math.Sin(2.002*x)*Math.Exp(-t*2)+.21*Math.Sin(3.009*x)*attack+.08*noise*punch,
            1=>Math.Sin(x+(1.7*attack+.23)*Math.Sin(x*3)),
            2=>.73*s+.45*h+.26*j+.18*Math.Sin(5*x)*attack+.23*noise*punch,
            3=>s+.26*h+.26*j*attack+.12*noise*punch,
            4=>.78*Math.Tanh(2.8*s)+.35*h,
            5=>s+.47*h+.33*j+.27*k+.12*Math.Sin(7*x),
            6=>s+.12*h+.07*j+.025*noise,
            7=>.6*Math.Sin(x+.32*Math.Sin(x/16))+.42*Math.Sin(x-.4*Math.Sin(x/16))+.34*h+.18*j,
            8=>.8*s+.35*Math.Sin(2*x+.55*Math.Sin(x/16))+.18*Math.Sin(3*x),
            9=>.68*Math.Tanh(3*s)+.32*h+.12*k,
            10=>.8*s+.42*h+.23*j+.36*k+.14*Math.Sin(8*x),
            11=>Math.Sin(x+2.9*Math.Exp(-t*1.8)*Math.Sin(2.71*x))+.27*Math.Sin(4.2*x),
            12=>Math.Sin(x+1.6*attack)+.46*Math.Sin(2.04*x)+.23*noise*punch,
            13=>Math.Sin(x*.55+6*attack)+.56*noise*Math.Exp(-t*13)+.35*Math.Sin(x*1.13),
            14=>Math.Sin(.8*x+3*attack)+.35*Math.Sin(1.71*x)+.25*noise*attack,
            15=>.7*s+.35*h+.45*Math.Tanh(4*(s+.38*j))+.3*Math.Sin(5*x)*attack,
            16=>.72*s+.42*h+.26*j+.24*k+.13*Math.Sin(6*x),
            17=>Math.Sin(x+.1*Math.Sin(x/16))+.19*h+.055*noise,
            18=>.6*s+.32*h+.24*j+.35*Math.Tanh(4*(s+.5*k))+.15*Math.Sin(7*x),
            _=>.42*Math.Sin(5.3*x)+.34*Math.Sin(7.6*x)+.29*Math.Sin(9.37*x)+noise*.32*attack
        };
    }
    public static byte[] Generate(int patch)
    {
        using var data=new MemoryStream();
        using var w=new BinaryWriter(data,Encoding.ASCII,true);
        void Id(string id)=>w.Write(Encoding.ASCII.GetBytes(id));
        void U(int n)=>w.Write(unchecked((ushort)n));
        void Label(string text)=>Id(text.PadRight(20,'\0')[..20]);
        void Chunk(string id,Action body)
        {
            Id(id);long offset=data.Position;w.Write(0);body();long end=data.Position;
            int n=(int)(end-offset-4);data.Position=offset;w.Write(n);data.Position=end;
            if((n&1)!=0)w.Write((byte)0);
        }
        void Info(string id,string text)=>Chunk(id,()=>{Id(text);w.Write((byte)0);if(text.Length%2==0)w.Write((byte)0);});
        const int rate=32000;
        int[] keys=[33,45,57,69,81,93];
        bool sustain=patch is 4 or 5 or 6 or 7 or 8 or 9 or 10 or 16 or 17;
        var ranges=new List<(int Begin,int End,int Loop)>();
        Chunk("RIFF",()=>{
            Id("sfbk");
            Chunk("LIST",()=>{Id("INFO");Chunk("ifil",()=>{U(2);U(1);});Info("isng","EMU8000");Info("INAM","LoopDesk "+Names[patch]);});
            Chunk("LIST",()=>{
                Id("sdta");
                Chunk("smpl",()=>{
                    int cursor=0;
                    foreach(int key in keys)
                    {
                        double hz=440*Math.Pow(2,(key-69)/12d);
                        int size=sustain?(int)Math.Round(32*rate/hz):rate*2;
                        var random=new Random(1234+patch*100+key);
                        double decay=patch switch{12 or 13 or 14=>10,19=>6,18=>2.3,11=>2.6,2 or 3=>4.3,_=>3.3};
                        for(int i=0;i<size;i++)
                        {
                            double t=i/(double)rate,x=Math.Tau*(sustain?i*32d/size:hz*t);
                            double v=Tone(patch,x,t,random.NextDouble()*2-1);
                            double env=sustain?1:Math.Min(1,i/20d)*Math.Exp(-decay*t)*Math.Min(1,(size-i)/200d);
                            w.Write((short)(Math.Clamp(v*env*.59,-1,1)*32767));
                        }
                        ranges.Add((cursor,cursor+size,cursor+(sustain?size/2:16)));
                        w.Write(new byte[92]);cursor+=size+46;
                    }
                });
            });
            Chunk("LIST",()=>{
                Id("pdta");
                Chunk("phdr",()=>{Label(Names[patch]);U(0);U(0);U(0);w.Write(new byte[12]);Label("EOP");U(0);U(0);U(1);w.Write(new byte[12]);});
                Chunk("pbag",()=>{U(0);U(0);U(1);U(0);});
                Chunk("pmod",()=>w.Write(new byte[10]));
                Chunk("pgen",()=>{U(41);U(0);w.Write(0);});
                Chunk("inst",()=>{Label(Names[patch]);U(0);Label("EOI");U(keys.Length);});
                Chunk("ibag",()=>{for(int i=0;i<=keys.Length;i++){U(i*5);U(0);}});
                Chunk("imod",()=>w.Write(new byte[10]));
                Chunk("igen",()=>{
                    for(int i=0;i<keys.Length;i++)
                    {
                        U(43);w.Write((byte)(i==0?0:keys[i]-6));w.Write((byte)(i==keys.Length-1?127:keys[i]+5));
                        U(34);U(patch is 7 or 8 ? -3600 : patch is 5 or 6 or 17 ? -6000 : -11000);
                        U(38);U(patch is 7 or 8 or 11 or 18 ? -900 : -3400);
                        U(54);U(sustain?1:0);U(53);U(i);
                    }
                    w.Write(0);
                });
                Chunk("shdr",()=>{
                    for(int i=0;i<keys.Length;i++)
                    {
                        var r=ranges[i];Label("Sample"+i);w.Write(r.Begin);w.Write(r.End);w.Write(r.Loop);
                        w.Write(sustain?r.End:r.End-16);w.Write(rate);w.Write((byte)keys[i]);w.Write((byte)0);U(0);U(1);
                    }
                    Label("EOS");w.Write(new byte[26]);
                });
            });
        });
        return data.ToArray();
    }
}