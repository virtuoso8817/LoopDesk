using System.Text;
namespace LoopDesk.Audio;

public sealed record LibraryVoice(string FileName,int Program,string Name)
{
    public override string ToString()=>Name;
    public static string Folder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"LoopDesk Instruments");
    public static LibraryVoice[] Discover(string? directory=null)
    {
        var found=new List<LibraryVoice>();
        foreach(var file in Directory.EnumerateFiles(directory??Folder,"*.sf2",SearchOption.TopDirectoryOnly).OrderBy(f=>f,StringComparer.OrdinalIgnoreCase)){
            try{
                if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)continue;
                found.AddRange(Presets(file));
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or OverflowException){}
        }
        return found.ToArray();
    }
    public static LibraryVoice? Resolve(IEnumerable<LibraryVoice> entries,string? saved,int program)
    {
        if(string.IsNullOrWhiteSpace(saved))return null;
        string name=Path.GetFileName(saved);
        return entries.FirstOrDefault(e=>program==e.Program&&string.Equals(Path.GetFileName(e.FileName),name,StringComparison.OrdinalIgnoreCase));
    }
    // Scan only the SF2 directory and bank-zero presets. Audio is opened on demand.
    public static LibraryVoice[] Presets(string file)
    {
        using var br=new BinaryReader(File.OpenRead(file));
        var f=br.BaseStream;
        string Tag()=>Encoding.ASCII.GetString(br.ReadBytes(4));
        if(Tag()!="RIFF")throw new InvalidDataException("Expected an SF2 SoundFont.");
        long end=8L+br.ReadUInt32();
        if(end>f.Length||Tag()!="sfbk")throw new InvalidDataException("Truncated SoundFont.");
        bool samples=false;
        while(f.Position+8<=end){
            string tag=Tag();long size=br.ReadUInt32(),stop=f.Position+size;
            if(stop>end)throw new InvalidDataException("Invalid SoundFont chunk.");
            if(tag=="LIST"&&size>=4){
                string kind=Tag();
                if(kind=="sdta"&&size>128)samples=true;
                if(kind=="pdta"&&samples){
                    while(f.Position+8<=stop){
                        string key=Tag();long n=br.ReadUInt32(),next=f.Position+n;
                        if(next>stop)throw new InvalidDataException("Invalid preset data.");
                        if(key=="phdr"&&n>=76&&n%38==0&&n<=38*65536){
                            var result=new List<LibraryVoice>();
                            string label=Path.GetFileNameWithoutExtension(file).Split(" - Program ")[0];
                            while(f.Position+38<next){
                                string title=Encoding.ASCII.GetString(br.ReadBytes(20)).TrimEnd('\0',' ');
                                int program=br.ReadUInt16(),bank=br.ReadUInt16();f.Position+=14;
                                if(bank==0&&program<128&&!result.Any(v=>v.Program==program))
                                    result.Add(new(file,program,n==76?label:$"{label} / {program}  {title}"));
                            }
                            if(result.Count>0)return result.ToArray();
                        }
                        f.Position=next+(n&1);
                    }
                }
            }
            f.Position=stop+(size&1);
        }
        throw new InvalidDataException("No playable bank-zero presets in this SF2.");
    }
}

public static class Performance
{
    // Index order stays identical to the score so live velocity changes address the right note.
    public static RollNote[] Shape(RollScore score,bool forMidi=false)
    {
        score.Check();
        var output=score.Notes.ToArray();
        if(score.Stroke!=0){
            int step=(int)Math.Round(score.StrumMs*score.Bpm*RollScore.Ppq/60000d);
            int number=0;
            var groups=Enumerable.Range(0,output.Length).GroupBy(i=>output[i].Tick).OrderBy(g=>g.Key).ToArray();
            for(int j=0;j<groups.Length;j++){
                var chord=groups[j].OrderBy(i=>output[i].Key).ToArray();
                if(chord.Length<2)continue;
                if(score.Stroke==2||score.Stroke==3&&number%2==1)Array.Reverse(chord);
                number++;
                int room=chord.Min(i=>output[i].Duration)-1;
                if(j+1<groups.Length)room=Math.Min(room,groups[j+1].Key-groups[j].Key-1);
                for(int i=1;i<chord.Length;i++){
                    int offset=(int)Math.Round(Math.Min(step,room/(double)(chord.Length-1))*i);
                    var note=output[chord[i]];
                    output[chord[i]]=note with{Tick=note.Tick+offset,Duration=note.Duration-offset};
                }
            }
        }
        if(forMidi&&score.Sustain){
            var until=Enumerable.Repeat(score.Length,128).ToArray();
            foreach(int i in Enumerable.Range(0,output.Length).OrderByDescending(i=>output[i].Tick)){
                var n=output[i];
                output[i]=n with{Duration=Math.Max(1,until[n.Key]-n.Tick)};
                until[n.Key]=n.Tick;
            }
        }
        return output;
    }
}