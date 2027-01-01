namespace LoopDesk.Audio;

internal static class Recorded87
{
    private static readonly string[][] Names=[
        ["Ke","Na","Te","Tun","Re","Tas","Open Na","Sharp Na"],
        ["Dhol 1","Dhol 2","Dhol 3","Dhol 4","Dhol 5","Dhol 6","Dhol 7","Dhol 8"],
        ["Bass","Treble","Bass muted","Treble muted","Low bass","High treble","Both","Flam"],
        ["Kick","Snare","Hat A","Hat B","Snare B","Tom A","Tom B","Cymbal"]
    ];
    private static readonly Lazy<byte[][]> Samples=new(Read);
    private static byte[][] Read(){
        using var stream=typeof(Recorded87).Assembly.GetManifestResourceStream("LoopDesk.Recorded87")
            ??throw new InvalidDataException("Recorded percussion is missing.");
        using var reader=new BinaryReader(stream);
        if(reader.ReadInt32()!=0x4C443837)throw new InvalidDataException("Unsupported percussion bank.");
        var sounds=new byte[32][];
        for(int i=0;i<sounds.Length;i++){
            int n=reader.ReadInt32();
            if(n<960||n>480000||n%2!=0)throw new InvalidDataException("Invalid recorded hit length.");
            sounds[i]=reader.ReadBytes(n);
            if(sounds[i].Length!=n)throw new EndOfStreamException();
        }
        if(stream.Position!=stream.Length)throw new InvalidDataException("Unexpected trailing percussion data.");
        return sounds;
    }
    public static string[] Voices(int kit){
        if((uint)kit>=4)throw new ArgumentOutOfRangeException(nameof(kit));
        return Names[kit].ToArray();
    }
    public static DrumPad Voice(int kit,int slot){
        if((uint)kit>=4||(uint)slot>=8)throw new ArgumentOutOfRangeException();
        return new DrumPad{Kind=slot,Name=Names[kit][slot],Pcm=Samples.Value[kit*8+slot].ToArray()};
    }
}