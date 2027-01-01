using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using NAudio.Wave;
using AudioClip = LoopDesk.Audio.Clip;

namespace LoopDesk;

internal sealed record LaunchCue(bool Enabled, int Level, string Name, int Rate, int Channels, byte[] Pcm)
{
    public static readonly LaunchCue Empty = new(false,35,"No WAV chosen",48000,2,[]);
    public bool UseBuiltIn {get;init;}
    public static LaunchCue BuiltIn(int level=35,bool enabled=true)
    {
        using var stream=typeof(LaunchCue).Assembly.GetManifestResourceStream("LoopDesk.Chime.wav")
            ?? throw new InvalidDataException("The LoopDesk chime is missing.");
        using var wav=new BinaryReader(stream);
        // This resource is a fixed, validated PCM16 WAV. Custom imports use AudioFileReader.
        if(stream.Length!=307244 || wav.ReadUInt32()!=0x46464952 || wav.ReadUInt32()!=307236 ||
           wav.ReadUInt32()!=0x45564157 || wav.ReadUInt32()!=0x20746d66 || wav.ReadUInt32()!=16 ||
           wav.ReadUInt16()!=1 || wav.ReadUInt16()!=2 || wav.ReadUInt32()!=48000 ||
           wav.ReadUInt32()!=192000 || wav.ReadUInt16()!=4 || wav.ReadUInt16()!=16 ||
           wav.ReadUInt32()!=0x61746164 || wav.ReadUInt32()!=307200)
            throw new InvalidDataException("The LoopDesk chime has an unexpected format.");
        var data=new float[153600];
        for(int i=0;i<data.Length;i++)data[i]=wav.ReadInt16()/32768f;
        var bytes=new byte[data.Length*4];
        Buffer.BlockCopy(data,0,bytes,0,bytes.Length);
        return new LaunchCue(enabled,level,"LoopDesk Chime",48000,2,bytes){UseBuiltIn=true};
    }
    internal static string FileName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LoopDesk","startup-audio.json");
    public static LaunchCue Read(string file)
    {
        try {
            if(!File.Exists(file))return BuiltIn();
            if(new FileInfo(file).Length>4000000)return Empty;
            var cue=JsonSerializer.Deserialize<LaunchCue>(File.ReadAllBytes(file));
            if(cue==null || cue.Level is <0 or >100 || cue.Rate is <8000 or >192000 ||
               cue.Channels is not (1 or 2) || cue.Pcm==null || cue.Pcm.Length%(cue.Channels*4)!=0 ||
               cue.Pcm.Length>cue.Rate*cue.Channels*4L*16/10)return Empty;
            if(cue.UseBuiltIn || cue.Pcm.Length==0)return BuiltIn(cue.Level,cue.Enabled);
            return cue;
        }catch(Exception){return Empty;}
    }
    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(UseBuiltIn ? (this with { Pcm=Array.Empty<byte>() }) : this));File.Move(temp,file,true);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public static LaunchCue Import(string path,int level)
    {
        if(!string.Equals(Path.GetExtension(path),".wav",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a WAV file.");
        using var input=new AudioFileReader(path);
        ISampleProvider reader=input;
        int rate=input.WaveFormat.SampleRate, channels=input.WaveFormat.Channels;
        if(channels is not (1 or 2) || rate is <8000 or >192000)
            throw new InvalidDataException("Choose a mono or stereo WAV between 8 and 192 kHz.");
        float[] data=new float[(rate*16/10)*channels];
        int total=0;
        while(total<data.Length){
            int n=reader.Read(data.AsSpan(total));if(n<=0)break;total+=n;
        }
        int frames=total/channels;
        if(frames<rate/25)throw new InvalidDataException("The recording is too short.");
        float peak=0;
        for(int i=0;i<frames*channels;i++){
            int f=i/channels;
            float fade=Math.Min(1f,Math.Min(f/(rate*.003f),(frames-1-f)/(rate*.080f)));
            data[i]=float.IsFinite(data[i])?Math.Clamp(data[i],-1f,1f)*fade:0;
            peak=Math.Max(peak,Math.Abs(data[i]));
        }
        if(peak<0.0001f)throw new InvalidDataException("The first 1.6 seconds are silent. Trim the start in Audio editor first.");
        var pcm=new byte[frames*channels*4];
        Buffer.BlockCopy(data,0,pcm,0,pcm.Length);
        return new(true,level,Path.GetFileName(path),rate,channels,pcm);
    }
    public AudioClip Clip(){
        float[] data=new float[Pcm.Length/4];
        Buffer.BlockCopy(Pcm,0,data,0,Pcm.Length);
        if(data.Any(v=>!float.IsFinite(v)||Math.Abs(v)>1f))throw new InvalidDataException("Invalid audio data.");
        return new AudioClip(data,Rate,Channels);
    }
}
internal sealed class CuePlayer : IDisposable
{
    private IWavePlayer? output;
    public bool Ready=>output!=null;
    public void Prepare(LaunchCue cue){
        Dispose();
        if(!cue.Enabled||cue.Level==0||cue.Pcm.Length==0)return;
        var source=new LoopDesk.Audio.Cursor(cue.Clip()){Gain=cue.Level/100f};
        output=new WasapiPlayerBuilder().Build();
        try{output.Init(source.ToWaveProvider());}catch{Dispose();throw;}
    }
    public void Play()=>output?.Play();
    public void Dispose(){
        var old=output;output=null;
        try{old?.Dispose();}catch(Exception ex){System.Diagnostics.Trace.TraceWarning(ex.Message);}
    }
}
public partial class MainWindow
{
    private void StartupSettingsClick(object sender,RoutedEventArgs e)=>ShowStartupSettings();
    private void ShowStartupSettings(){
        if(busy)return;
        if(model?.Playing==true)Stop(this,new RoutedEventArgs());
        new StartupAudioSettings{Owner=this}.ShowDialog();
    }
}
public sealed class StartupAudioSettings : Window
{
    private readonly CuePlayer player=new();
    private LaunchCue current=LaunchCue.Read(LaunchCue.FileName);
    public StartupAudioSettings(){
        Title="LoopDesk  /  Settings";Width=510;SizeToContent=SizeToContent.Height;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;ResizeMode=ResizeMode.NoResize;
        Background=new SolidColorBrush(Color.FromRgb(16,19,30));Foreground=Brushes.White;
        var pane=new StackPanel{Margin=new Thickness(24)};Content=pane;
        TextBlock Label(string text,int size=14){
            var x=new TextBlock{Text=text,FontSize=size,TextWrapping=TextWrapping.Wrap,Foreground=Brushes.White,Margin=new Thickness(0,5,0,8)};
            pane.Children.Add(x);return x;
        }
        Label("Startup sound",24).Foreground=Brushes.Aquamarine;
        var enabled=new CheckBox{Content="Play sound with the LoopDesk logo",IsChecked=current.Enabled,Foreground=Brushes.White,FontSize=15,Margin=new Thickness(0,8,0,8),ToolTip="Changes only the next launch, leaving your music and exports untouched."};
        pane.Children.Add(enabled);
        Label("LoopDesk Chime plays with the logo. You can also import the first 1.6 seconds of your own WAV.");
        var name=Label(current.Name);name.Foreground=Brushes.Aquamarine;
        var volume=Label("Volume   "+current.Level+"%");
        var slider=new Slider{Minimum=0,Maximum=100,Value=current.Level,TickFrequency=1,IsSnapToTickEnabled=true,ToolTip="Changes only the startup sound."};
        System.Windows.Automation.AutomationProperties.SetName(slider,"Startup volume");
        pane.Children.Add(slider);
        var actions=new WrapPanel{Margin=new Thickness(0,14,0,0)};pane.Children.Add(actions);
        var message=Label("Preview plays once, even if automatic playback is off.");
        void Add(string title,string tip,Action click){
            var button=new Button{Content=title,Margin=new Thickness(0,4,6,4),Padding=new Thickness(10,8,10,8),ToolTip=tip};
            button.Click+=(_,_)=>{try{click();}catch(Exception ex){player.Dispose();message.Text=ex.Message;}};
            actions.Children.Add(button);
        }
        slider.ValueChanged+=(_,_)=>volume.Text="Volume   "+(int)slider.Value+"%";
        enabled.Unchecked+=(_,_)=>player.Dispose();
        Add("Use default","Restore the original LoopDesk Chime at 35%. Save to keep it.",()=>{
            player.Dispose();current=LaunchCue.BuiltIn();name.Text=current.Name;
            enabled.IsChecked=true;slider.Value=current.Level;message.Text="LoopDesk Chime selected. Click Save to keep it.";
        });
        Add("Choose WAV","Load a local sound without changing the original.",()=>{
            player.Dispose();
            var pick=new OpenFileDialog{Filter="WAV recording|*.wav"};
            if(pick.ShowDialog(this)!=true)return;
            current=LaunchCue.Import(pick.FileName,(int)slider.Value);
            name.Text=current.Name;enabled.IsChecked=true;message.Text="Ready to preview. Save to use this sound on startup.";
        });
        Add("Preview","Listen once at the selected level.",()=>{
            if(current.Pcm.Length==0){message.Text="Choose a WAV first.";return;}
            player.Prepare(current with {Enabled=true,Level=(int)slider.Value});player.Play();
            message.Text=player.Ready?"Playing preview.":"Raise the volume to hear the preview.";
        });
        Add("Stop","Stop the preview.",()=>player.Dispose());
        Add("Save","Remember these settings for your Windows account.",()=>{
            if(enabled.IsChecked==true&&current.Pcm.Length==0){message.Text="Choose a WAV first or turn off playback.";return;}
            (current with {Enabled=enabled.IsChecked==true,Level=(int)slider.Value}).Save(LaunchCue.FileName);
            Close();
        });
        Add("Cancel","Keep your previous settings.",Close);
        Closed+=(_,_)=>player.Dispose();
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)Close();};
    }

    public static void VerifySettings(){
        var check=new StartupAudioSettings();
        var ui=(FrameworkElement)check.Content;
        ui.Measure(new Size(510,520));ui.Arrange(new Rect(0,0,510,520));
        var file=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".json");
        try{
            var original=LaunchCue.Read(file);
            if(!original.Enabled||!original.UseBuiltIn||original.Level!=35||original.Clip().Frames!=76800 ||
                !original.Clip().Peaks.Any(v=>v>0.1f))throw new Exception("Missing or silent default chime.");
            (original with {Enabled=false,Level=24}).Save(file);
            var quiet=LaunchCue.Read(file);
            if(quiet.Enabled||!quiet.UseBuiltIn||quiet.Level!=24||!quiet.Pcm.SequenceEqual(original.Pcm))
                throw new Exception("Default sound settings changed.");
            LaunchCue.Empty.Save(file);
            if(LaunchCue.Read(file).Enabled)throw new Exception("Previously muted settings lost.");
            var sample=LaunchCue.Empty with{Enabled=true,Level=28,Pcm=new byte[80]};
            sample.Save(file);
            var loaded=LaunchCue.Read(file);
            if(!loaded.Enabled||loaded.Level!=28||loaded.Clip().Frames!=10)throw new Exception("Audio persistence failed.");
            (loaded with {Enabled=false}).Save(file);
            using var muted=new CuePlayer();
            muted.Prepare(LaunchCue.Read(file));if(muted.Ready)throw new Exception("Mute check failed.");
            File.WriteAllText(file,"broken");if(LaunchCue.Read(file).Enabled)throw new Exception("Invalid audio must stay silent.");
        }finally{File.Delete(file);}
    }
}