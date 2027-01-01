// LoopDesk Phase 7
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using LoopDesk.Audio;
using Microsoft.Win32;
using NAudio.Midi;
using NAudio.Wave;

namespace LoopDesk;

public partial class MainWindow
{
    private void PianoStudio(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        if(model?.Playing==true)Stop(sender,e);
        new PianoWindow{Owner=this}.ShowDialog();
    }
}
public partial class RemixWindow
{
    private void PianoStudio(object sender,RoutedEventArgs e)
    {
        if(job!=null)return;
        StopPreview();new PianoWindow(this){Owner=this}.ShowDialog();
    }
    public void AddRollAudio(string path)
    {
        if(items.Count>=24)throw new ArgumentException("No free lanes. The WAV was saved.");
        int count=items.Count;
        Seed(Remix.Load(path));
        if(count==items.Count)throw new IOException("WAV saved but could not add the lane.");
    }
}

public partial class PianoWindow:Window
{
    private readonly RemixWindow? destination;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(35)};
    private readonly List<RollNote[]> past=new(),future=new();
    private readonly Dictionary<Key,int> held=new();
    private readonly Key[] pianoKeys=[Key.A,Key.W,Key.S,Key.E,Key.D,Key.F,Key.T,Key.G,Key.Y,Key.H,Key.U,Key.J,Key.K];
    private RollNote[] copied=[];
    private string? bank;
    private IWavePlayer? device;
    private RollAudio? audio;
    private MidiIn? input;
    private bool live,dirty,updating,writing;
    private int bpm;
    public PianoWindow():this(null){}
    public PianoWindow(RemixWindow? host)
    {
        InitializeComponent(); PracticeCoach.Prepare(this,CoachPiano8);destination=host;
        Instrument.ItemsSource=RollBank.Names;Instrument.SelectedIndex=0;
        Snap.ItemsSource=new[]{"Free","1/4","1/8","1/16","1/32","1/8 triplet"};Snap.SelectedIndex=3;
        ChordBox.ItemsSource=new[]{"Note","Major","Minor","Dominant 7","Major 7","Minor 7","Sus4"};ChordBox.SelectedIndex=0;
        RootBox.ItemsSource=new[]{"C","C#","D","D#","E","F","F#","G","G#","A","A#","B"};RootBox.SelectedIndex=0;
        ScaleBox.ItemsSource=new[]{"Off","Major","Natural minor","Major pentatonic","Minor pentatonic"};ScaleBox.SelectedIndex=1;
        Octaves.ItemsSource=Enumerable.Range(0,8).ToArray();Octaves.SelectedIndex=4;
        Snap.SelectionChanged+=(_,_)=>Roll.GridUnit=new[]{1,480,240,120,60,160}[Snap.SelectedIndex];
        ChordBox.SelectionChanged+=(_,_)=>Roll.Chord=ChordBox.SelectedIndex;
        RootBox.SelectionChanged+=(_,_)=>{Roll.Root=RootBox.SelectedIndex;Roll.InvalidateVisual();};
        ScaleBox.SelectionChanged+=(_,_)=>{Roll.Mode=ScaleBox.SelectedIndex;Roll.InvalidateVisual();};
        Velocity.ValueChanged+=(_,_)=>{Roll.Strength=(int)Velocity.Value;VelocityText.Text="Velocity "+Roll.Strength;};
        VelocityText.Text="Velocity 96";
        Roll.Commit+=Edit;
        Roll.Changed+=Describe;
        Roll.Sound+=Note;
        Roll.SizeChanged+=(_,_)=>LayoutRoll();
        Roll.MouseWheel+=(_,e)=>{
            if(Keyboard.Modifiers==ModifierKeys.Control)Zoom(e.Delta>0?1.3:1/1.3);
            else if(Keyboard.Modifiers==ModifierKeys.Shift)Horizontal.Value-=Math.Sign(e.Delta)*480;
            else Vertical.Value-=Math.Sign(e.Delta)*3;
            e.Handled=true;
        };
        Horizontal.ValueChanged+=(_,_)=>{Roll.First=(int)Horizontal.Value;Roll.InvalidateVisual();};
        Vertical.ValueChanged+=(_,_)=>{Roll.Highest=127-(int)Vertical.Value;Roll.InvalidateVisual();};
        Instrument.SelectionChanged+=(_,_)=>{if(!updating){bank=null;ProgramField.Text="0";Changed();Describe();}};
        foreach(var field in new[]{TempoField,ProgramField,BarsField})field.TextChanged+=(_,_)=>{if(!updating){Changed();LayoutRoll();}};
        timer.Tick+=(_,_)=>{
            if(audio==null||live)return;
            Roll.CursorTick=(int)(audio.Position*bpm/6000d);
            if(Roll.X(Roll.CursorTick)>=Roll.ActualWidth||Roll.CursorTick<Roll.First)Horizontal.Value=Roll.CursorTick;
            Roll.InvalidateVisual();
        };
        Inputs.SelectionChanged+=(_,_)=>{if(!updating)Connect();};
        Loaded+=(_,_)=>{Scan(this,new RoutedEventArgs());LayoutRoll();Describe();Roll.Focus();};
        Deactivated+=(_,_)=>{hardwarePedal=false;SendPedal();if(live)Halt();};
        Closing+=(_,e)=>{if(writing||!Discard())e.Cancel=true;};
        Closed+=(_,_)=>{Disconnect();Halt();};
        InitLibrary();
    }
    private bool Discard()=>!dirty||MessageBox.Show(this,"Discard unsaved piano roll edits?","LoopDesk",MessageBoxButton.YesNo)==MessageBoxResult.Yes;
    private void Guard(Action a)
    {
        if(writing)return;
        try{a();}catch(Exception ex){StatusLine.Text=ex.Message;}
    }
    private void Describe()
    {
        StatusLine.Text=$"{Roll.Notes.Length} notes   /   {Roll.Selected.Count} selected   /   Tick {Roll.CursorTick}   /   "+
            (bank==null?"Built-in sound: "+Instrument.SelectedItem:"SF2: "+Path.GetFileName(bank));
    }
    private void Changed(){dirty=true;Halt();}
    private void LayoutRoll()
    {
        int bars=int.TryParse(BarsField.Text,out int n)?Math.Clamp(n,1,256):4;
        double visible=Math.Max(1,Roll.ActualWidth-RollView.Side)/Roll.Scale;
        int end=Roll.Notes.Length==0?0:Roll.Notes.Max(x=>x.End);
        Horizontal.ViewportSize=visible;
        Horizontal.Maximum=Math.Max(0,Math.Min(RollScore.Max,Math.Max(bars*1920,end)+1920)-visible);
        Vertical.ViewportSize=Math.Max(1,Roll.ActualHeight/RollView.Row);
        Vertical.Maximum=Math.Max(0,128-Math.Max(1,Math.Floor((Roll.ActualHeight-27)/19)));
        Roll.InvalidateVisual();
    }
    private void Zoom(double factor){Roll.Scale=Math.Clamp(Roll.Scale*factor,.038,.6);LayoutRoll();}
    private void ZoomIn(object s,RoutedEventArgs e)=>Zoom(1.25);
    private void ZoomOut(object s,RoutedEventArgs e)=>Zoom(.8);
    private RollScore Current()
    {
        if(!int.TryParse(TempoField.Text,out int tempo)||!int.TryParse(BarsField.Text,out int bars)||!int.TryParse(ProgramField.Text,out int program))
            throw new ArgumentException("Use whole numbers for BPM, bars and program.");
        return new RollScore(Roll.Notes,tempo,Instrument.SelectedIndex,bars,bank,program){
            Sustain=HoldPedal.IsChecked==true,Stroke=StrokeBox.SelectedIndex,StrumMs=(int)Spread.Value
        }.Check();
    }
    private void Edit(RollNote[] notes)
    {
        if(notes.Length>16000){Roll.Selected.Clear();StatusLine.Text="Limit: 16,000 notes.";return;}
        if(Roll.Notes.SequenceEqual(notes))return;
        if(!live)Halt();
        if(past.Count>=60)past.RemoveAt(0);
        past.Add(Roll.Notes);future.Clear();Roll.Notes=notes;
        Roll.Selected.RemoveWhere(x=>x>=notes.Length);dirty=true;LayoutRoll();Describe();
    }
    private void Travel(bool redo)
    {
        var from=redo?future:past;if(from.Count==0)return;
        Changed();(redo?past:future).Add(Roll.Notes);Roll.Notes=from[^1];from.RemoveAt(from.Count-1);
        Roll.Selected.Clear();LayoutRoll();Describe();
    }
    private void Undo(object s,RoutedEventArgs e)=>Travel(false);
    private void Redo(object s,RoutedEventArgs e)=>Travel(true);
    private void Quantize(object s,RoutedEventArgs e)
    {
        Edit(Roll.Notes.Select((n,i)=>Roll.Selected.Count==0||Roll.Selected.Contains(i)?n.Snap(Roll.GridUnit):n).ToArray());
    }
    private void ChangeVelocity(object s,RoutedEventArgs e)
    {
        Edit(Roll.Notes.Select((n,i)=>Roll.Selected.Contains(i)?n with {Velocity=Roll.Strength}:n).ToArray());
    }
    private void Delete()
    {
        var notes=Roll.Notes.Where((_,i)=>!Roll.Selected.Contains(i)).ToArray();Roll.Selected.Clear();Edit(notes);
    }
    private void CopyNotes(object s,RoutedEventArgs e)
    {
        copied=Roll.Notes.Where((_,i)=>Roll.Selected.Contains(i)).ToArray();
        StatusLine.Text=$"Copied {copied.Length} notes. Click the ruler to choose a paste position.";
    }
    private void PasteNotes(object s,RoutedEventArgs e)=>Guard(()=>{
        var add=RollScore.Paste(copied,Roll.CursorTick);
        Roll.Selected.Clear();Roll.Selected.UnionWith(Enumerable.Range(Roll.Notes.Length,add.Length));
        Edit(Roll.Notes.Concat(add).ToArray());
    });
    private void KeyPress(object s,KeyEventArgs e)
    {
        if(writing || Keyboard.FocusedElement is TextBox || Roll.IsMouseCaptured || Keyboard.FocusedElement is ComboBox { IsDropDownOpen:true })return;
        if(e.IsRepeat){e.Handled=true;return;}
        if(Keyboard.Modifiers==ModifierKeys.Control)
        {
            switch(e.Key)
            {
                case Key.A:Roll.Selected.UnionWith(Enumerable.Range(0,Roll.Notes.Length));Roll.InvalidateVisual();Describe();break;
                case Key.C:case Key.X:CopyNotes(s,e);if(e.Key==Key.X)Delete();break;
                case Key.V:PasteNotes(s,e);break;
                case Key.Z:Travel(false);break;
                case Key.Y:Travel(true);break;
                case Key.S:SaveRoll(s,e);break;
                default:return;
            }
        }
        else if(e.Key==Key.Delete)Delete();
        else if(e.Key==Key.Escape)Halt();
        else if(e.Key==Key.Space){if(previewRequest!=null||ideaRequest!=null||(device!=null&&!live))Halt();else PlayRoll(s,e);}
        else
        {
            int index=Array.IndexOf(pianoKeys,e.Key);if(index<0)return;
            int key=12*(Octaves.SelectedIndex+1)+index;
            Note(key,Roll.Strength);held[e.Key]=key;
            if(StepIn.IsChecked==true)Step(key,Roll.Strength);
        }
        e.Handled=true;
    }
    private void KeyRelease(object s,KeyEventArgs e){if(held.Remove(e.Key,out int k))Note(k,0);}
    private void Step(int k,int v)
    {
        int duration=Roll.GridUnit==1?120:Roll.GridUnit;
        if(Roll.CursorTick+duration>RollScore.Max || Roll.IsMouseCaptured)return;
        var notes=RollScore.Intervals(Roll.Chord).Where(n=>n+k<=127).Select(n=>new RollNote(k+n,Roll.CursorTick,duration,v));
        Roll.Selected.Clear();Edit(Roll.Notes.Concat(notes).ToArray());
        Roll.CursorTick=Math.Min(RollScore.Max-1,Roll.CursorTick+duration);
        if(Roll.X(Roll.CursorTick)>Roll.ActualWidth)Horizontal.Value=Roll.CursorTick;
        Describe();Roll.InvalidateVisual();
    }
    private void Halt()
    {
        bool workerOwnsOutput=previewRequest!=null; InterruptWork(); timer.Stop();var old=device;device=null;audio=null;live=false;
        if(!workerOwnsOutput)RetirePianoDevice(old);held.Clear();strummed.Clear();liveDirection=0;Roll.Playing.Clear();Roll.InvalidateVisual();
    }
    private void Start(bool keys)
    {
        if(!keys){PreviewRoll();return;} Halt();var score=Current();
        bpm=score.Bpm;
        audio=new RollAudio(score,keys,LoopToggle.IsChecked==true);SendPedal();
        var output=new WasapiPlayerBuilder().Build();device=output;live=keys;
        try
        {
            output.Init(audio.ToWaveProvider());
            output.PlaybackStopped+=(_,args)=>Dispatcher.InvokeAsync(()=>{
                if(device!=output)return;
                Halt();Roll.CursorTick=0;StatusLine.Text=args.Exception?.Message??"Finished.";
            });
            output.Play();
            if(!live){Roll.CursorTick=0;Horizontal.Value=0;timer.Start();}
        }
        catch{Halt();throw;}
    }
    private void Note(int key,int v)=>Guard(()=>{
        if(!live && v==0)return;
        if(!live)Start(true);
        PlayGesture(key,v);
        if(v==0)Roll.Playing.Remove(key);else Roll.Playing.Add(key);
        Roll.InvalidateVisual();
    });
    private void PlayRoll(object s,RoutedEventArgs e)=>Guard(()=>Start(false));
    private void StopRoll(object s,RoutedEventArgs e){Halt();Roll.CursorTick=0;Horizontal.Value=0;Describe();}
    private void Disconnect(){hardwarePedal=false;SendPedal();var old=input;input=null;old?.Dispose();}
    private void Scan(object s,RoutedEventArgs e)=>Guard(()=>{
        Disconnect();Halt();updating=true;
        try
        {
            Inputs.Items.Clear();Inputs.Items.Add("Off");Inputs.SelectedIndex=0;
            for(int i=0;i<MidiIn.NumberOfDevices;i++)Inputs.Items.Add(MidiIn.DeviceInfo(i).ProductName);
        }
        finally{updating=false;}
    });
    private void Connect()=>Guard(()=>{
        Disconnect();Halt();if(Inputs.SelectedIndex<1)return;
        var port=new MidiIn(Inputs.SelectedIndex-1);input=port;
        port.MessageReceived+=(_,args)=>{
            int message=args.RawMessage,status=message&240,key=(message>>8)&127,v=status==144?(message>>16)&127:0;
            if(status==176&&key==64){
                bool down=((message>>16)&127)>=64;
                Dispatcher.InvokeAsync(()=>{if(input==port&&(!down||IsActive)){hardwarePedal=down;SendPedal();}});
                return;
            }
            if(status!=128&&status!=144)return;
            Dispatcher.InvokeAsync(()=>{
                if(input!=port||!IsActive||writing)return;
                Note(key,v);if(v>0&&StepIn.IsChecked==true)Step(key,v);
            });
        };
        try{port.Start();}catch{Disconnect();throw;}
    });
    private void LoadFont(object s,RoutedEventArgs e)=>Guard(()=>{
        var d=new OpenFileDialog{Filter="SoundFont 2|*.sf2"};if(d.ShowDialog(this)!=true)return;
        var choices=LibraryVoice.Presets(d.FileName);
        var voice=choices[0];
        _=RollBank.Create(Current() with {Bank=d.FileName,Program=voice.Program});
        SelectSound(voice);
    });
    private void ResetBank(object s,RoutedEventArgs e)=>SelectSound(null);
    private void Replace(RollScore score)
    {
        Halt();updating=true;
        Roll.Notes=score.Notes;Roll.Selected.Clear();Roll.CursorTick=0;past.Clear();future.Clear();
        Instrument.SelectedIndex=score.Patch;TempoField.Text=score.Bpm.ToString();BarsField.Text=score.Bars.ToString();
        ProgramField.Text=score.Program.ToString();bank=score.Bank;RestoreExpression(score);Horizontal.Value=0;
        if(score.Notes.Length>0)Vertical.Value=Math.Clamp(127-score.Notes[0].Key-8,0,127);
        updating=false;dirty=false;LayoutRoll();Describe();
    }
    private void NewRoll(object s,RoutedEventArgs e){if(Discard()){Replace(new RollScore([]));UseDefault();}}
    private void OpenRoll(object s,RoutedEventArgs e)=>Guard(()=>{
        var d=new OpenFileDialog{Filter="LoopDesk roll|*.ldroll"};
        if(d.ShowDialog(this)!=true||!Discard())return;
        var score=RollScore.Open(d.FileName);
        if(score.Bank!=null)
        {
            ScanSounds();
            var match=LibraryVoice.Resolve(library,score.Bank,score.Program);
            Replace(score with {Bank=match?.FileName});
            if(match==null)StatusLine.Text="SoundFont unavailable. Using synth until you choose a library sound or Load SF2.";
        }
        else Replace(score);
    });
    private void SaveRoll(object s,RoutedEventArgs e)=>Guard(()=>{
        var d=new SaveFileDialog{Filter="LoopDesk roll|*.ldroll",DefaultExt=".ldroll",FileName="Melody.ldroll"};
        if(d.ShowDialog(this)!=true)return;
        Current().Save(d.FileName);dirty=false;StatusLine.Text="Saved "+d.FileName;
    });
    private void ImportMidi(object s,RoutedEventArgs e)=>Guard(()=>{
        var d=new OpenFileDialog{Filter="Standard MIDI|*.mid;*.midi"};
        if(d.ShowDialog(this)!=true||!Discard())return;
        Replace(RollScore.Import(d.FileName));UseDefault();dirty=true;StatusLine.Text="Imported as one part, first tempo, 4/4 grid.";
    });
    private void ExportMidi(object s,RoutedEventArgs e)=>Guard(()=>{
        var d=new SaveFileDialog{Filter="MIDI|*.mid",DefaultExt=".mid",FileName="Melody.mid"};
        if(d.ShowDialog(this)!=true)return;
        Current().ExportMidi(d.FileName);StatusLine.Text="Saved "+d.FileName;
    });
    private async void Wav(object s,RoutedEventArgs e)=>await Render(false);
    private async void Send(object s,RoutedEventArgs e)=>await Render(true);
    private async Task Render(bool send)
    {
        try
        {
            if(writing)return;
            var score=Current();if(score.Notes.Length==0)throw new ArgumentException("Draw at least one note.");
            var d=new SaveFileDialog{Filter="PCM WAV|*.wav",DefaultExt=".wav",FileName="Roll-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".wav"};
            if(d.ShowDialog(this)!=true)return;
            string path=d.FileName;Halt();writing=true;IsEnabled=false;StatusLine.Text="Rendering...";
            await Task.Run(()=>RollAudio.Export(score,path));
            writing=false;IsEnabled=true;StatusLine.Text="Saved "+path;
            if(!send)return;
            var mix=destination??new RemixWindow{Owner=this};mix.AddRollAudio(path);
            if(destination==null)mix.ShowDialog();else StatusLine.Text="Added at zero. Save your roll and close to return to Remix.";
        }
        catch(Exception ex){StatusLine.Text=ex.Message;}
        finally{writing=false;IsEnabled=true;}
    }
}