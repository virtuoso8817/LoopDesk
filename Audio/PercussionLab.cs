namespace LoopDesk.Audio;

// Self-contained mono PCM. No samples are downloaded or required on reopening a beat.
public static class PercussionLab
{
    public static readonly string[] Kits=["Studio","Pulse","Hand percussion","Tabla (rec)","Dhol (rec)","Dholak (rec)","Acoustic (rec)"];
    private static readonly string[][] Labels=[
        ["Felt kick","Wire snare","Tight hat","Loose hat","Room clap","Floor tom","Cabasa","Rim click"],
        ["Sub kick","Snap snare","Tick hat","Air hat","Stack clap","Laser tom","Zip shake","Cowbell"],
        ["Low drum","Hand slap","Chik","Jingles","Palm clap","Clay drum","Maracas","Claves"]
    ];
    public static string[] Voices(int kit)=>kit>=3?Recorded87.Voices(kit-3):Labels[kit].ToArray();
    private static readonly double[][] Tails=[
        [.73,.43,.115,.68,.42,.77,.21,.19],
        [1.16,.34,.084,.52,.35,.55,.18,.42],
        [.63,.32,.16,.83,.31,.64,.25,.29]
    ];
    public static DrumPad Voice(int kit,int slot){
        if(kit>=3)return Recorded87.Voice(kit-3,slot);
        if((uint)kit>=3||(uint)slot>=8)throw new ArgumentOutOfRangeException();
        const int rate=48000;
        int size=(int)(rate*Tails[kit][slot]);
        var data=new double[size];
        var random=new Random(7093+kit*41+slot);
        bool club=kit==1,hand=kit==2;
        double last=0,low=0,peak=0,air=0;
        double baseHz=club?44:hand?83:53;
        static double Tone(double hz,double t)=>Math.Sin(Math.Tau*hz*t);
        static double Sweep(double f,double bend,double speed,double t)=>
            Math.Sin(Math.Tau*(f*t+bend*(1-Math.Exp(-speed*t))/speed));
        for(int i=0;i<size;i++){
            double t=i/(double)rate,u=i/(double)size;
            double noise=random.NextDouble()*2-1;
            double bright=(noise-last)*.5;last=noise;
            low+=.31*(noise-low);
            air+=.73*(noise-air);
            double band=air-low;
            double y;
            switch(slot){
                case 0:
                    double body=Sweep(baseHz,club?200:hand?67:127,club?49:35,t);
                    y=Math.Tanh(body*(club?1.55:1.08))+.24*Tone(baseHz*2.04,t)*Math.Exp(-10*t)
                        +(hand ? 0.53:.32)*band*Math.Exp(-155*t);
                    if(hand)y+=.32*Tone(152,t)*Math.Exp(-5*t);
                    break;
                case 1:
                    double center=hand?290:club?207:179;
                    y=.64*Sweep(center,72,55,t)*Math.Exp(-8*t)+.28*Tone(center*1.52,t)*Math.Exp(-12*t)
                        +(hand ? 0.97:1.5)*band*(1-.44*Math.Exp(-180*t))+.29*bright*Math.Exp(-12*t);
                    break;
                case 2:case 3:
                    double f=hand?5370:club?7120:6280;
                    double metal=Tone(f,t)+Tone(f*1.342,t)+Tone(f*1.811,t)+Tone(f*.783,t);
                    y=.87*bright+.22*band+.125*metal*(.52+.48*Math.Exp(-52*t));
                    if(hand && slot==3)y*=.46+.54*Math.Abs(Tone(25,t));
                    break;
                case 4:
                    double spread=club ? 0.009:hand ? 0.017:.012;
                    double bursts=.33;
                    for(int hit=0;hit<4;hit++){
                        double age=t-hit*spread;
                        if(age>=0)bursts+=Math.Exp(-age*225);
                    }
                    y=(band+.48*low+.22*bright)*bursts+.19*Tone(hand?870:611,t)*Math.Exp(-67*t);
                    break;
                case 5:
                    double tom=hand?179:club?90:108;
                    y=.81*Sweep(tom,club?425:52,club?21:35,t)+.31*Tone(tom*1.58,t)*Math.Exp(-5*t)
                       +.18*Tone(tom*2.18,t)*Math.Exp(-7*t)+.36*bright*Math.Exp(-103*t);
                    break;
                case 6:
                    double grains=.35+.65*Math.Abs(Tone(hand?53:club?97:69,t));
                    y=(bright+.47*band)*grains*(1-Math.Exp(-210*t))*(1+1.4*Math.Exp(-Math.Pow((t-.043)*67,2)));
                    break;
                default:
                    double bell=club?540:hand?1230:751;
                    y=Tone(bell,t)+.69*Tone(bell*(club?1.485:1.61),t)*Math.Exp(-7*t)
                        +.35*Tone(bell*2.396,t)*Math.Exp(-34*t)+.61*band*Math.Exp(-240*t);
                    if(club)y=Math.Tanh(1.6*y);
                    break;
            }
            double tail=Math.Exp(-(club&&slot==0?4.1:6.2)*u);
            double value=y*tail*Math.Min(1,i/16d)*Math.Min(1,(size-1-i)/160d);
            data[i]=value;peak=Math.Max(peak,Math.Abs(value));
        }
        var pcm=new byte[2*size];
        double gain=(slot==2||slot==3||slot==6?22500:29200)/Math.Max(.001,peak);
        for(int i=0;i<size;i++){
            short value=(short)Math.Round(data[i]*gain);
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(2*i),value);
        }
        return new DrumPad{Kind=slot,Name=Labels[kit][slot],Pcm=pcm};
    }
}