using System.IO.Compression;
using System.Text.Json;

namespace LoopDesk.Audio;

public sealed record MixState(Lane[] Lanes,int Selected,double Cursor,bool Snap,int Version=1)
{
    public void Validate()
    {
        if(Version!=1 || Lanes==null || Lanes.Length>24 || Selected< -1 || Selected>=Lanes.Length ||
           !double.IsFinite(Cursor) || Cursor<0 || Cursor>7200)
            throw new InvalidDataException("Invalid mix or unsupported project version.");
        foreach(var lane in Lanes)
        {
            if(lane?.Audio==null || string.IsNullOrWhiteSpace(lane.Audio.File))
                throw new InvalidDataException("Missing lane data.");
            lane.Audio.Check();
            lane.Audio.Effects?.Validate();
        }
    }
}

public static class MixProject
{
    public const long MaxBytes=4L*1024*1024*1024;
    private static string MediaName(int index,string filename)
    {
        string ext=Path.GetExtension(filename).ToLowerInvariant();
        if(ext is not (".mp3" or ".wav"))throw new InvalidDataException("Only WAV and MP3 tracks can be packaged.");
        string label=Path.GetFileNameWithoutExtension(filename);
        if(label.Length>80) label=label[..(char.IsHighSurrogate(label[79])?79:80)];
        if(label.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || label.Contains('/') || label.Contains('\\'))
            throw new InvalidDataException("Invalid source name.");
        return $"media/{index:00}/{label}{ext}";
    }
    private static void Transfer(Stream input,Stream output,long size,CancellationToken token)
    {
        var block=new byte[131072];
        while(size>0)
        {
            token.ThrowIfCancellationRequested();
            int n=input.Read(block,0,(int)Math.Min(block.Length,size));
            if(n==0)throw new EndOfStreamException("Incomplete project media.");
            output.Write(block,0,n);size-=n;
        }
        if(input.ReadByte()!=-1)throw new InvalidDataException("Media size changed while copying.");
    }
    public static void Save(string path,MixState state,CancellationToken token=default)
    {
        state.Validate();
        if(!path.EndsWith(".ldmix",StringComparison.OrdinalIgnoreCase))
            throw new IOException("Choose a .ldmix filename.");
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        long total=0;
        try
        {
            using(var zip=ZipFile.Open(temp,ZipArchiveMode.Create))
            {
                var packed=new List<Lane>();
                foreach(var lane in state.Lanes)
                {
                    token.ThrowIfCancellationRequested();
                    var r=lane.Audio;
                    string file=Path.GetFullPath(r.File);
                    if(!map.TryGetValue(file,out var name))
                    {
                        name=MediaName(map.Count,file);
                        using var source=File.OpenRead(file);
                        if(source.Length<1 || source.Length>MaxBytes-total)throw new IOException("Empty audio or more than 4 GiB of sources.");
                        total+=source.Length;
                        using var dest=zip.CreateEntry(name,CompressionLevel.NoCompression).Open();
                        Transfer(source,dest,source.Length,token);map.Add(file,name);
                    }
                    packed.Add(lane with {Audio=r with {File=name}});
                }
                using var manifest=zip.CreateEntry("mix.json").Open();
                JsonSerializer.Serialize(manifest,state with {Lanes=packed.ToArray()});
            }
            token.ThrowIfCancellationRequested();
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
        }
        finally{File.Delete(temp);}
    }
    public static MixState Open(string path,string folder,CancellationToken token=default)
    {
        if(Directory.Exists(folder)||File.Exists(folder))throw new IOException("A fresh working folder is required.");
        using var zip=ZipFile.OpenRead(path);
        if(zip.Entries.Count is <1 or >25)throw new InvalidDataException("Unexpected project contents.");
        var entry=zip.GetEntry("mix.json")??throw new InvalidDataException("Project manifest missing.");
        if(entry.Length>262144)throw new InvalidDataException("Manifest too large.");
        MixState data;
        using(var input=entry.Open())
        using(var json=new MemoryStream())
        {
            Transfer(input,json,entry.Length,token);
            data=JsonSerializer.Deserialize<MixState>(json.ToArray())??throw new InvalidDataException("Unreadable project.");
        }
        data.Validate();
        var map=new Dictionary<string,(string File,double Duration)>(StringComparer.Ordinal);
        var lanes=new List<Lane>();long total=0;
        Directory.CreateDirectory(folder);
        try
        {
            foreach(var lane in data.Lanes)
            {
                token.ThrowIfCancellationRequested();
                string key=lane.Audio.File;
                if(!map.TryGetValue(key,out var asset))
                {
                    if(key!=MediaName(map.Count,key))throw new InvalidDataException("Unexpected media path.");
                    var media=zip.GetEntry(key)??throw new InvalidDataException("Missing audio in project.");
                    if(media.Length<1 || media.Length>MaxBytes-total)throw new InvalidDataException("Invalid project media size.");
                    total+=media.Length;
                    string sub=Path.Combine(folder,map.Count.ToString("00"));
                    Directory.CreateDirectory(sub);
                    string dest=Path.Combine(sub,Path.GetFileName(key));
                    using(var input=media.Open())
                    using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write))
                        Transfer(input,output,media.Length,token);
                    asset=(dest,Remix.Load(dest).To);map.Add(key,asset);
                }
                if(lane.Audio.To>asset.Duration+.0001)throw new InvalidDataException("Trim exceeds the saved audio.");
                lanes.Add(lane with {Audio=lane.Audio with {File=asset.File}});
            }
            if(zip.Entries.Count!=map.Count+1)throw new InvalidDataException("Unexpected extra files.");
            return data with {Lanes=lanes.ToArray()};
        }
        catch {Directory.Delete(folder,true);throw;}
    }
}