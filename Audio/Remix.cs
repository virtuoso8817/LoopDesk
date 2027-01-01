using System.Diagnostics;
using System.Globalization;
using NAudio.Wave;

namespace LoopDesk.Audio;

public sealed record Region(string File, double From, double To, double At = 0,
    double Pitch = 0, double Tempo = 1, double FadeIn = 0, double FadeOut = 0,
    double Gain = 1, bool Reverse = false)
{
    public MixFx? Effects {get;init;}
    public double Duration => (To-From)/Tempo;
    public double End => At+Duration;
    public string Caption => FormattableString.Invariant(
        $"{At,7:0.000} - {End,7:0.000} s    {Path.GetFileName(File)}{(Reverse ? "   [rev]" : "")}");

    public Region Check()
    {
        double[] values = [From,To,At,Pitch,Tempo,FadeIn,FadeOut,Gain,End];
        if (!values.All(double.IsFinite) || From < 0 || To-From < .001 || At < 0 ||
            Math.Abs(Pitch)>12 || Tempo is < .5 or > 2 || Gain is < 0 or > 2 ||
            FadeIn < 0 || FadeOut < 0 || FadeIn+FadeOut > Duration+.000001 || End>7200)
            throw new ArgumentException("Check source bounds, tempo, pitch, gain and fades. Fades must fit the clip. Maximum mix length is two hours.");
        return this;
    }

    public (Region Left, Region Right) Split(double seconds)
    {
        Check();
        if (seconds < Math.Max(.001,FadeIn) || Duration-seconds < Math.Max(.001,FadeOut))
            throw new ArgumentException("Split inside the clip, outside its fades.");
        double cut = Reverse ? To-seconds*Tempo : From+seconds*Tempo;
        var left = this with { From=Reverse ? cut : From, To=Reverse ? To : cut, FadeOut=0 };
        var right = this with { From=Reverse ? From : cut, To=Reverse ? cut : To, At=At+seconds, FadeIn=0 };
        return (left.Check(),right.Check());
    }

    public (Region First, Region Next) Crossfade(Region next,double seconds)
    {
        if (!(seconds>0) || seconds>Math.Min(Duration,next.Duration))
            throw new ArgumentException("Overlap must fit both clips.");
        return ((this with { FadeOut=seconds }).Check(),
                (next with { At=End-seconds, FadeIn=seconds }).Check());
    }
}

public static class Remix
{
    public static Region Load(string path)
    {
        using var reader = new AudioFileReader(path);
        return new Region(path,0,reader.TotalTime.TotalSeconds).Check();
    }

    private static string N(double x) => x.ToString("0.########",CultureInfo.InvariantCulture);

    public static string Graph(IReadOnlyList<Region> tracks)
    {
        if (tracks.Count is < 1 or > 24) throw new ArgumentException("Use 1 to 24 clips.");
        var parts = new List<string>();
        for (int i=0; i<tracks.Count; i++)
        {
            var t = tracks[i].Check();
            var chain = new List<string> {
                $"atrim=start={N(t.From)}:end={N(t.To)}", "asetpts=PTS-STARTPTS",
                "aresample=48000","aformat=sample_fmts=fltp:channel_layouts=stereo"
            };
            if (t.Reverse) chain.Add("areverse");
            int rate = (int)Math.Round(48000*Math.Pow(2,t.Pitch/12));
            if (rate!=48000)
            {
                chain.Add($"asetrate={rate}");
                chain.Add("aresample=48000");
            }
            double factor = t.Tempo*48000/rate;
            while (factor<.5) { chain.Add("atempo=0.5"); factor*=2; }
            while (factor>2) { chain.Add("atempo=2"); factor/=2; }
            if (Math.Abs(factor-1)>.00000001) chain.Add("atempo="+N(factor));
            if(t.Effects!=null)chain.AddRange(t.Effects.Filters());
            long length = (long)Math.Round(t.End*48000)-(long)Math.Round(t.At*48000);
            chain.Add($"apad=whole_len={length}");
            chain.Add($"atrim=end_sample={length}");
            chain.Add("asetpts=N/SR/TB");
            if (t.FadeIn>0) chain.Add($"afade=t=in:d={N(t.FadeIn)}:curve=qsin");
            if (t.FadeOut>0) chain.Add($"afade=t=out:st={N(Math.Max(0,t.Duration-t.FadeOut))}:d={N(t.FadeOut)}:curve=qsin");
            chain.Add("volume="+N(t.Gain));
            chain.Add($"adelay={(long)Math.Round(t.At*48000)}S:all=1");
            parts.Add($"[{i}:a:0]"+string.Join(",",chain)+$"[r{i}]");
        }
        parts.Add(string.Concat(Enumerable.Range(0,tracks.Count).Select(i=>$"[r{i}]"))+
            $"amix=inputs={tracks.Count}:duration=longest:normalize=0,alimiter=limit=0.97:level=0:latency=1[m]");
        return string.Join(";",parts);
    }

    public static async Task Render(Region[] tracks,string output,CancellationToken token=default)
    { using var renderTicket96=Health96.Job();
        string graph = Graph(tracks);
        string ext = Path.GetExtension(output).ToLowerInvariant();
        if (ext is not (".mp3" or ".wav")) throw new ArgumentException("Use .wav or .mp3.");
        string temp = output+"."+Guid.NewGuid().ToString("N")+ext;
        string local = Path.Combine(AppContext.BaseDirectory,"ffmpeg.exe");
        var info = new ProcessStartInfo(File.Exists(local) ? local : "ffmpeg.exe")
            { UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true };
        void Add(params string[] items) { foreach (var item in items) info.ArgumentList.Add(item); }
        Add("-nostdin","-v","error","-xerror","-n");
        foreach (var t in tracks)
        {
            if (StringComparer.OrdinalIgnoreCase.Equals(Path.GetFullPath(t.File),Path.GetFullPath(output)))
                throw new IOException("Choose a new file. Source audio is protected.");
            if (t.To>Load(t.File).To+.00001) throw new ArgumentException("Trim end exceeds source length.");
            Add("-i",Path.GetFullPath(t.File));
        }
        string script=temp+".filters"; if(graph.Length>16000) Add("-/filter_complex",script); else Add("-filter_complex",graph); Add("-map","[m]","-ar","48000","-ac","2");
        if (ext==".mp3") Add("-c:a","libmp3lame","-b:a","256k");
        else Add("-c:a","pcm_s16le");
        Add(temp);
        token.ThrowIfCancellationRequested();
        try
        {
            if(graph.Length>16000)File.WriteAllText(script,graph); using var process = Process.Start(info) ?? throw new IOException("Cannot launch FFmpeg.");
            var errors = Health96.ReadErrors96(process.StandardError); try { await Health96.Wait96(process,token).ConfigureAwait(false); } catch { try { await errors.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false); } catch(Exception) {} throw; } string message = await errors.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (process.ExitCode!=0 || !File.Exists(temp) || new FileInfo(temp).Length<44)
                throw new IOException("Render failed. "+message);
            File.Move(temp,output,true);
        }
        finally { File.Delete(temp); if(graph.Length>16000)File.Delete(script); }
    }
}