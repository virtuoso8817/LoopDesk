using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Globalization;
using System.Windows.Automation;
using LoopDesk.Audio;
namespace LoopDesk;

public partial class BeatWindow
{
    internal BeatPlan Take89(){
        if(timer.IsEnabled&&!paused)throw new InvalidOperationException("Stop the beat loop first so it won't overlap the comparison.");
        return BeatPlan.Build(project,sounds);
    }
}
public partial class PianoWindow
{
    internal RollScore Take89(){
        if(device!=null&&!live)throw new InvalidOperationException("Stop Piano playback first so it won't overlap the comparison.");
        var score=Current();
        if(score.Notes.Length==0)throw new InvalidOperationException("Draw a few notes first or choose a recording.");
        return score with{Notes=score.Notes.ToArray()};
    }
}
public partial class MainWindow
{
    internal bool HasAudio89=>model!=null;
    internal (LoopDesk.Audio.Clip clip,int first,int end) Take89(){
        if(model==null)throw new InvalidOperationException("Open an audio file or use Choose file to select a take.");
        if(model.Playing)throw new InvalidOperationException("Stop the audio editor before comparing.");
        return (model.Track,model.Start,model.End);
    }
}

public sealed partial class StudioGuide
{
    sealed class Source89 {
        public string? File;
        public string Offset="0";
        public bool Match=true;
        public double Volume=47;
        public bool Loop;
    }
    readonly Dictionary<string,Source89> sources89=new();
    static readonly SemaphoreSlim render89=new(1,1);
    static Action? stop89;
    static void Quiet89(){var old=stop89;stop89=null;old?.Invoke();}
    FrameworkElement ListenPanel89(string id,Func<Window?> editor){
        if(!sources89.TryGetValue(id,out var settings))sources89[id]=settings=new Source89();
        var body89=new StackPanel();
        var card=new Border{Child=body89,Background=Ink("Shell"),Padding=new Thickness(10),CornerRadius=new CornerRadius(8),Margin=new Thickness(0,4,4,8)};
        string tip=Listen89.Cue(id);
        if(!Listen89.Recorded&&id is ("Kit88" or "Swap88" or "Drums88"))
            tip="Built-in substitute. Install 8.7 and rerun this update for the recorded kit. "+(id=="Kit88"?"Compare lower and higher strokes.":tip);
        if(id is "Orchestra71" or "SampleLibrary7" or "Library7" or "Tone88" or "Touch")
            tip+=" A uses built-in practice sounds. Select a sampled instrument in Piano to compare it as B.";
        body89.Children.Add(Words("LISTEN   /   COMPARE","Accent",12,true));
        body89.Children.Add(Words(tip,"Text",13));
        var buttons=new WrapPanel();body89.Children.Add(buttons);
        var meter=new ProgressBar{Minimum=0,Maximum=1,Height=4,Background=Ink("Field"),Foreground=Ink("Accent"),Margin=new Thickness(0,3,0,4)};
        body89.Children.Add(meter);
        var message=Words("","Muted",13);
        AutomationProperties.SetLiveSetting(message,AutomationLiveSetting.Polite);
        body89.Children.Add(message);
        var choices=new WrapPanel();
        var more=new Expander{Header="Your source, loop & volume",Foreground=Ink("Text"),Content=choices,ToolTip="Choose a WAV or MP3, set its start time or adjust listening options."};
        body89.Children.Add(more);
        var clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(80)};
        CancellationTokenSource? job=null;
        Transport? player=null;
        int aFrames=0,total=0,mode=0;
        string take="";
        string DefaultName()=>editor() switch{
            BeatWindow=>"current beat",PianoWindow=>"current piano roll",MainWindow { HasAudio89:true }=>"audio selection",_=>"choose a file"
        };
        string Label()=>settings.File==null?DefaultName():Path.GetFileName(settings.File)+" at "+settings.Offset+" s";
        void ResetLabel()=>message.Text="B · "+Label()+"  /  up to 12 s";
        ResetLabel();
        card.Loaded+=(_,_)=>{if(job==null&&player==null)ResetLabel();};
        void StopLocal(){
            clock.Stop();meter.Value=0;
            job?.Cancel();job=null;
            var old=player;player=null;
            try{old?.Dispose();}catch(Exception ex){message.Text=ex.Message;return;}
            ResetLabel();
        }
        Action halt=StopLocal;
        void Stop(){
            if(stop89==halt)stop89=null;
            StopLocal();
        }
        card.Unloaded+=(_,_)=>Stop();
        clock.Tick+=(_,_)=>{
            if(player==null||total<=0)return;
            int pos=player.Source.Position;
            meter.Value=Math.Clamp(pos/(double)total,0,1);
            string side=mode==1?"B · "+take:mode==0||pos<aFrames?"A · Example":pos<aFrames+26400?"Your turn next…":"B · "+take;
            message.Text=side+"   "+(pos/48000d).ToString("0.0")+" / "+(total/48000d).ToString("0.0")+" s";
        };
        void Pick(){
            Quiet89();
            var dlg=new Microsoft.Win32.OpenFileDialog{Filter="Audio files|*.wav;*.mp3",Title="Choose your take for comparison"};
            if(dlg.ShowDialog(Window.GetWindow(card))!=true)return;
            settings.File=dlg.FileName;settings.Offset="0";
            foreach(var box in choices.Children.OfType<TextBox>())box.Text="0";
            ResetLabel();
        }
        Func<CancellationToken,float[]> Snapshot(){
            if(settings.File is string path){
                if(!double.TryParse(settings.Offset,NumberStyles.Float,CultureInfo.CurrentCulture,out double start)&&
                   !double.TryParse(settings.Offset,NumberStyles.Float,CultureInfo.InvariantCulture,out start))
                    throw new ArgumentException("Enter the start in seconds, for example 2.5.");
                return token=>Listen89.FromFile(path,start,token);
            }
            switch(editor()){
                case BeatWindow beat:
                    var plan=beat.Take89();return token=>Listen89.Capture(plan,token);
                case PianoWindow piano:
                    var score=piano.Take89();return token=>Listen89.Capture(score,token);
                case MainWindow main:
                    var selection=main.Take89();
                    return token=>Listen89.FromSelection(selection.clip,selection.first,selection.end,token);
                default:throw new ArgumentException("Use Choose file for an exported WAV or MP3.");
            }
        }
        async Task Play(int which){
            Quiet89();
            if(which!=0&&settings.File==null&&editor() is not (BeatWindow or PianoWindow or MainWindow { HasAudio89:true })){
                Pick();if(settings.File==null)return;
            }
            using var request=new CancellationTokenSource();
            job=request;stop89=halt;mode=which;
            var token=request.Token;
            try{
                Func<CancellationToken,float[]>? snapshot=which==0?null:Snapshot();
                bool match=settings.Match;
                take=Label();
                message.Text="Preparing audio…";
                var result=await Task.Run(async ()=>{
                    await render89.WaitAsync(token);
                    try{
                        token.ThrowIfCancellationRequested();
                        float[] a=which==1?[]:Listen89.Prepare(Listen89.Example(id,token),match);
                        token.ThrowIfCancellationRequested();
                        float[] b=snapshot==null?[]:Listen89.Prepare(snapshot(token),match);
                        token.ThrowIfCancellationRequested();
                        var pcm=which==2?Listen89.Pair(a,b):which==1?b:a;
                        return (clip:new LoopDesk.Audio.Clip(pcm,48000,2),first:a.Length/2);
                    }finally{render89.Release();}
                },token);
                if(job!=request||token.IsCancellationRequested||!card.IsLoaded)return;
                total=result.clip.Frames;aFrames=result.first;
                var transport=new Transport(result.clip);player=transport;
                transport.Source.Gain=(float)(settings.Volume/100);
                transport.Source.SetRange(0,total,settings.Loop);
                transport.Ended+=error=>Dispatcher.BeginInvoke(new Action(()=>{
                    if(player!=transport)return;
                    Stop();
                    message.Text=error?.Message??"Finished. B · "+Label();
                }));
                transport.Play();clock.Start();
            }catch(OperationCanceledException)when(token.IsCancellationRequested){}
            catch(Exception ex){
                if(job==request){Stop();more.IsExpanded=true;message.Text=ex.Message;}
            }finally{if(job==request)job=null;}
        }
        void Add(Panel dest,string name,string hint,Action action,bool bright=false)=>dest.Children.Add(ActionLink(name,hint,action,bright));
        Add(buttons,"A  Example","Hear the target for this lesson.",()=>{_=Play(0);},true);
        Add(buttons,"B  Mine","Listen to the latest editor state or chosen recording.",()=>{_=Play(1);});
        Add(buttons,"A → B","Play the example, pause briefly, then play your take.",()=>{_=Play(2);});
        Add(buttons,"Stop","Stop this preview, including a repeating comparison.",Stop);
        Add(choices,"Choose file","Listen to an exported WAV or MP3 without changing your project.",Pick);
        Add(choices,"Use editor","Use the active beat, piano roll or loaded audio instead of the chosen file.",()=>{Stop();settings.File=null;ResetLabel();});
        choices.Children.Add(Words("File start (s) ","Muted",13));
        var offset=new TextBox{Text=settings.Offset,Width=65,Padding=new Thickness(4),Foreground=Ink("Text"),Background=Ink("Field"),
            ToolTip="For a chosen file, enter where to start listening in seconds. The original file is untouched."};
        AutomationProperties.SetName(offset,"Comparison file start in seconds");
        offset.TextChanged+=(_,_)=>{Stop();settings.Offset=offset.Text;ResetLabel();};choices.Children.Add(offset);
        void Toggle(string text,string hint,bool initial,Action<bool> change){
            var box=new CheckBox{Content=text,IsChecked=initial,ToolTip=hint,Foreground=Ink("Text"),Margin=new Thickness(5,6,8,5)};
            box.Click+=(_,_)=>{Stop();change(box.IsChecked==true);};choices.Children.Add(box);
        }
        Toggle("Loop","Repeat the whole preview, including both parts when comparing. Press play again after changing.",settings.Loop,x=>settings.Loop=x);
        Toggle("Match peaks","Adjust each preview towards the same peak, up to 8x gain. Turn off to compare actual levels.",settings.Match,x=>settings.Match=x);
        choices.Children.Add(Words("Volume ","Muted",13));
        var volume=new Slider{Minimum=0,Maximum=100,Value=settings.Volume,Width=115,ToolTip="Listening level for the examples and comparisons only. Does not change your mix."};
        AutomationProperties.SetName(volume,"Tutorial playback volume");
        volume.ValueChanged+=(_,_)=>{settings.Volume=volume.Value;if(player!=null)player.Source.Gain=(float)(volume.Value/100);};
        choices.Children.Add(volume);
        choices.Children.Add(Words("Stop other playback first. B starts at the beginning of the pattern or roll, the selected audio range, or the chosen file offset. Export a WAV to compare an effects mix. Changing a source or toggle stops this preview.","Muted",12));
        return card;
    }
    sealed record Popup89;
    internal static void OpenExample89(Window host,string id){
        var old=host.OwnedWindows.OfType<Window>().FirstOrDefault(w=>w.Tag is Popup89);
        if(old!=null){old.WindowState=WindowState.Normal;old.Activate();return;}
        var guide=new StudioGuide("Start",true);
        var window=new Window{Title="Listen and compare",Tag=new Popup89(),Width=400,Height=345,MinWidth=280,MinHeight=225,
            Owner=host,Background=guide.Ink("Shell"),ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        window.Content=new ScrollViewer{Content=guide.ListenPanel89(id,()=>host),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(12)};
        window.Show();
    }
    public void Verify89(){
        if(!testing)throw new InvalidOperationException();
        foreach(var t in Topics){
            Jump(t.Id);
            if(!article.Children.OfType<Border>().Any(x=>x.Child is StackPanel panel&&panel.Children.OfType<Expander>().Any()))
                throw new Exception("Missing listening controls for "+t.Id);
            if(Listen89.Cue(t.Id)==Listen89.Cue("__unknown__"))throw new Exception("Missing listening cue for "+t.Id);
        }
        Console.WriteLine("PASS: audio cards for "+Topics.Length+" help topics");
    }
}