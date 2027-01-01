using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LoopDesk.Audio;
using Microsoft.Win32;
using NAudio.Wave;

namespace LoopDesk;

public partial class MainWindow
{
    private void BeatStudio(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        if(model?.Playing==true)Stop(sender,e);
        new BeatWindow {Owner=this}.ShowDialog();
    }
}
public partial class RemixWindow
{
    private void BeatStudio(object sender,RoutedEventArgs e)
    {
        if(job!=null)return;
        StopPreview();
        new BeatWindow(this){Owner=this}.ShowDialog();
    }
    public void AcceptDrums(Region beat)
    {
        if(items.Count>=24)throw new ArgumentException("Remove a lane first. Maximum 24.");
        int before=items.Count;
        Seed(beat);
        if(items.Count==before)throw new InvalidOperationException("Could not add the beat. Check the Remix status.");
    }
}

public partial class BeatWindow : Window
{
    private BeatProject project=new();
    private readonly RemixWindow? destination;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(32)};
    private readonly Brush[] palette=[Brushes.Aquamarine,Brushes.SandyBrown,Brushes.LightSkyBlue,Brushes.Plum,
        Brushes.Khaki,Brushes.LightSalmon,Brushes.PaleGreen,Brushes.LightPink];
    private readonly Brush low=StudioSkin.Paint("Field");
    private readonly Brush alternate=StudioSkin.Paint("Button");
    private readonly float[][] sounds=new float[8][];
    private readonly List<(int Bank,DrumPattern Pattern)> history=new();
    private DrumPattern? clipboard;
    private DrumPattern Pattern=>project.Patterns[project.Active];
    private DrumPad Pad=>project.Pads[pad];
    private IWavePlayer? device;
    private BeatEngine? engine;
    private readonly Transport?[] auditions=new Transport?[8];
    private bool updating,dirty,writing,paused;
    private int pad,highlight=-1;
    private readonly List<TextBlock> numbers=new();
    public BeatWindow():this(null){}
    public BeatWindow(RemixWindow? target)
    {
        InitializeComponent(); KitPicker.ItemsSource=PercussionLab.Kits; KitPicker.SelectedIndex=0; Closed+=(_,_)=>kitRevision++; PracticeCoach.Prepare(this,CoachBeats8);
        destination=target;
        SizeBox.ItemsSource=new[]{8,16,32,64};
        SizeBox.SelectionChanged+=(_,_)=>{
            if(updating || SizeBox.SelectedItem is not int length || Pattern.Length==length)return;
            Remember();Pattern.Length=length;DrawGrid();Changed();
        };
        foreach(var slider in new[]{VolumeKnob,PitchKnob,DecayKnob,PanKnob})
            slider.ValueChanged+=Knob;
        timer.Tick+=(_,_)=>Tick();
        Closing+=(_,e)=>{
            if(writing){e.Cancel=true;return;}
            if(dirty && !Discard())e.Cancel=true;
        };
        Closed+=(_,_)=>StopAll();
        foreach(var box in new[]{BpmBox,SwingBox,ChainText,RepeatBox})
            box.TextChanged+=(_,_)=>{if(!updating)dirty=true;};
        ChainBox.Click+=(_,_)=>dirty=true;
        Populate();
    }
    private bool Discard()=>MessageBox.Show(this,"Discard unsaved beat changes? Save beat keeps your patterns and sounds.",
        "Beat studio",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
    private void Guard(Action action)
    {
        if(writing)return;
        try{action();}catch(Exception ex){Notice.Text=ex.Message;}
    }
    private void Populate()
    {
        updating=true;
        BpmBox.Text=project.Bpm.ToString();SwingBox.Text=project.Swing.ToString();
        ChainBox.IsChecked=project.Chain;ChainText.Text=project.Order;RepeatBox.Text=project.Repeats.ToString();
        for(int i=0;i<8;i++)sounds[i]=DrumSounds.Make(project.Pads[i]);
        updating=false;
        DrawGrid();DrawPads();Inspect();
    }
    private Button ButtonFor(string text,double width,Action action,bool on=false)
    {
        var b=new Button{Content=text,Width=width,Padding=new Thickness(3,6,3,6),VerticalAlignment=VerticalAlignment.Center,
            Background=on?StudioSkin.Paint("Pick"):low};
        // LoopDesk pad hints
        b.ToolTip=text switch {"M"=>on?"Unmute this pad.":"Mute this pad without deleting hits.","S"=>on?"Stop soloing this pad.":"Solo this pad to hear it on its own.",_=>"Select pattern "+text+" for editing."};
        b.Click+=(_,_)=>Guard(action);
        return b;
    }
    private void DrawPads()
    {
        PadsPanel.Children.Clear();
        for(int i=0;i<8;i++)
        {
            int row=i;var p=project.Pads[i];
            var strip=new StackPanel{Orientation=Orientation.Horizontal,Height=43};
            var name=p.Name.Length>11?p.Name[..10]+"…":p.Name;
            var hit=ButtonFor(name,106,()=>SelectPad(row,true),i==pad);
            hit.ToolTip=$"Play and select {p.Name}. Keyboard shortcut {row+1}.";
            if(i!=pad)hit.Foreground=palette[i];
            strip.Children.Add(hit);
            strip.Children.Add(ButtonFor("M",32,()=>{p.Mute=!p.Mute;DrawPads();Changed();},p.Mute));
            strip.Children.Add(ButtonFor("S",32,()=>{p.Solo=!p.Solo;DrawPads();Changed();},p.Solo));
            PadsPanel.Children.Add(strip);
        }
    }
    private void Inspect()
    {
        updating=true;
        PadName.Text=$"{pad+1:00}    {Pad.Name}";
        VolumeKnob.Value=Pad.Volume*100;PitchKnob.Value=Pad.Pitch;
        DecayKnob.Maximum=Pad.Pcm==null?200:100;
        DecayKnob.Value=Pad.Decay;PanKnob.Value=Pad.Pan*100;
        updating=false;Labels();
    }
    private void Labels()
    {
        VolumeLabel.Text=$"Volume   {Pad.Volume:P0}";
        PitchLabel.Text=$"Pitch   {Pad.Pitch:+0;-0;0} st";
        DecayLabel.Text=$"Decay   {Pad.Decay}%";
        PanLabel.Text=$"Pan   {Pad.Pan*100:+0;-0;0}";
    }
    private void Knob(object sender,RoutedPropertyChangedEventArgs<double> e)
    {
        if(updating)return;
        Pad.Volume=(float)(VolumeKnob.Value/100);Pad.Pan=(float)(PanKnob.Value/100);
        Pad.Pitch=(int)PitchKnob.Value;Pad.Decay=(int)DecayKnob.Value;
        if(sender==PitchKnob||sender==DecayKnob)sounds[pad]=DrumSounds.Make(Pad);
        Labels();Changed();
    }
    private void SelectPad(int i,bool play)
    {
        pad=i;DrawPads();Inspect();
        if(!play)return;
        auditions[i]?.Dispose();
        var t=new Transport(new LoopDesk.Audio.Clip(sounds[i],48000,1));
        auditions[i]=t;t.Source.Gain=Pad.Volume*.65f;
        t.Ended+=ex=>Dispatcher.InvokeAsync(()=>{
            if(auditions[i]!=t)return;
            auditions[i]=null;t.Dispose();if(ex!=null)Notice.Text=ex.Message;
        });
        t.Play();
    }
    private void Remember()
    {
        if(history.Count>=60)history.RemoveAt(0);
        history.Add((project.Active,Pattern.Copy()));
    }
    private void Changed(){kitRevision++;RefreshBeatSound();} private void RefreshBeatSound()
    {
        dirty=true;
        if(engine!=null)engine.Update(BeatPlan.Build(project,sounds));
    }
    private void SelectBank(int bank)
    {
        project.Active=bank;DrawGrid();Changed();
    }
    private void Paint(Button button,int row,int col)
    {
        byte v=Pattern.Hits[row*64+col];
        button.Background=v>0?palette[row]:(col/4%2==0?low:alternate);
        button.Opacity=v==0?1:.32+.68*v/127d;
        button.Content=v==0?"":v<80?"·":v>110?"◆":"●";
        button.ToolTip=$"{project.Pads[row].Name}   /   Step {col+1}   /   Velocity {v}\nClick to toggle a hit. Right-click to change its strength.";
    }
    private void SetHit(Button b,int row,int col,bool strength)
    {
        Remember();
        int key=row*64+col;
        byte v=Pattern.Hits[key];
        Pattern.Hits[key]=(byte)(strength?(v==0?48:v<80?96:v<110?127:48):(v==0?96:0));
        Paint(b,row,col);Changed();
        if(pad!=row)SelectPad(row,false);
    }
    private void DrawGrid()
    {
        updating=true;SizeBox.SelectedItem=Pattern.Length;updating=false;
        Banks.Children.Clear();
        for(int i=0;i<8;i++)
        {
            int k=i;Banks.Children.Add(ButtonFor(((char)('A'+i)).ToString(),30,()=>SelectBank(k),i==project.Active));
        }
        Matrix.Children.Clear();Matrix.RowDefinitions.Clear();Matrix.ColumnDefinitions.Clear();
        numbers.Clear();highlight=-1;
        for(int i=0;i<9;i++)Matrix.RowDefinitions.Add(new RowDefinition{Height=new GridLength(i==0?24:43)});
        for(int j=0;j<Pattern.Length;j++)
        {
            int col=j;
            Matrix.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(41)});
            var number=new TextBlock{Text=(j+1).ToString(),TextAlignment=TextAlignment.Center,Foreground=StudioSkin.Paint("Muted")};
            numbers.Add(number); Grid.SetColumn(number,j);Matrix.Children.Add(number);
            for(int i=0;i<8;i++)
            {
                int row=i;
                var b=new Button{Padding=new Thickness(0),Margin=new Thickness(2,3,2,3),Foreground=Brushes.Black,
                    FontSize=12,Focusable=false};
                Paint(b,row,col);
                b.Click+=(_,_)=>SetHit(b,row,col,false);
                b.PreviewMouseRightButtonDown+=(_,e)=>{e.Handled=true;SetHit(b,row,col,true);};
                Grid.SetRow(b,row+1);Grid.SetColumn(b,col);Matrix.Children.Add(b);
            }
        }
        Scroll.ScrollToLeftEnd();
        Indicator.Text=$"Pattern {(char)('A'+project.Active)}    /    {Pattern.Length} steps";
    }
    private void Tick()
    {
        int n=engine?.Position??-1;
        if(n<0||n==highlight)return;
        if(highlight>=0 && highlight%64<numbers.Count)numbers[highlight%64].Background=null;
        highlight=n;int col=n%64;
        Indicator.Text=$"Playing {(char)('A'+n/64)}   /   Step {col+1:00}";
        if(n/64==project.Active && col<numbers.Count)
        {
            numbers[col].Background=StudioSkin.Paint("Pick");
            if(col*41<Scroll.HorizontalOffset || (col+1)*41>Scroll.HorizontalOffset+Scroll.ViewportWidth)
                Scroll.ScrollToHorizontalOffset(col*41);
        }
    }
    private static int Number(TextBox box,int min,int max,string label)
    {
        if(!int.TryParse(box.Text,out int n)||n<min||n>max)throw new ArgumentException($"{label} must be {min} to {max}.");
        return n;
    }
    private void ApplyFields()
    {
        var settings=new BeatProject {Bpm=Number(BpmBox,40,240,"Tempo"),Swing=Number(SwingBox,0,75,"Swing"),
            Order=ChainText.Text,Chain=ChainBox.IsChecked==true,Repeats=Number(RepeatBox,1,64,"Repeats")};
        settings.Check();
        if(project.Bpm==settings.Bpm && project.Swing==settings.Swing && project.Order==settings.Order &&
           project.Chain==settings.Chain && project.Repeats==settings.Repeats)return;
        project.Bpm=settings.Bpm;project.Swing=settings.Swing;project.Order=settings.Order;
        project.Chain=settings.Chain;project.Repeats=settings.Repeats;Changed();
    }
    private void Apply(object s,RoutedEventArgs e)=>Guard(()=>{ApplyFields();Notice.Text="Timing and play order applied.";});
    private void Copy(object s,RoutedEventArgs e){clipboard=Pattern.Copy();Notice.Text="Pattern copied. Choose another letter and paste.";}
    private void Paste(object s,RoutedEventArgs e)
    {
        if(clipboard==null)return;
        Remember();project.Patterns[project.Active]=clipboard.Copy();DrawGrid();Changed();
    }
    private void Undo(object s,RoutedEventArgs e)
    {
        if(history.Count==0)return;
        var entry=history[^1];history.RemoveAt(history.Count-1);
        project.Patterns[entry.Bank]=entry.Pattern;SelectBank(entry.Bank);
    }
    private void ClearPattern(object s,RoutedEventArgs e)
    {
        Remember();Array.Clear(Pattern.Hits);DrawGrid();Changed();
    }
    private void Randomize(object s,RoutedEventArgs e)
    {
        Remember();Array.Clear(Pattern.Hits);
        for(int row=0;row<8;row++)
        for(int col=0;col<Pattern.Length;col++)
        {
            double chance=row switch{0=>col%4==0 ? .8 : .11,1=>col%8==4 ? .9 : .04,2=>col%2==0 ? .9 : .15,_=>.055};
            if(Random.Shared.NextDouble()<chance)Pattern.Hits[row*64+col]=(byte)Random.Shared.Next(52,128);
        }
        DrawGrid();Changed();
    }
    private void Play(object s,RoutedEventArgs e)=>Guard(()=>
    {
        ApplyFields();
        if(device!=null)
        {
            if(paused)device.Play();else device.Pause();
            paused=!paused;PlayButton.Content=paused?"Resume":"Pause";return;
        }
        var plan=BeatPlan.Build(project,sounds);
        if(!plan.Steps.Any(x=>x.Velocities.Any(v=>v>0)))Notice.Text="The pattern is empty. Click cells to add hits while playing.";
        else Notice.Text="Playing. Grid edits affect upcoming hits. Click Apply for tempo or chain changes.";
        var output=new WasapiPlayerBuilder().Build();
        device=output;engine=new BeatEngine(plan);
        try
        {
            output.Init(engine.ToWaveProvider());
            output.PlaybackStopped+=(_,args)=>Dispatcher.InvokeAsync(()=>{
                if(device!=output)return;
                StopAll();if(args.Exception!=null)Notice.Text=args.Exception.Message;
            });
            output.Play();timer.Start();PlayButton.Content="Pause";
        }
        catch{StopAll();throw;}
    });
    private void StopAll()
    {
        timer.Stop();var old=device;device=null;engine=null;paused=false;old?.Dispose();
        for(int i=0;i<8;i++){var a=auditions[i];auditions[i]=null;a?.Dispose();}
        PlayButton.Content="Play loop";
        if(highlight>=0 && highlight%64<numbers.Count)numbers[highlight%64].Background=null;
        highlight=-1;Indicator.Text="Stopped";
    }
    private void Stop(object s,RoutedEventArgs e)=>StopAll();
    private void Keys(object s,KeyEventArgs e)
    {
        if(writing||Keyboard.FocusedElement is TextBox||e.IsRepeat)return;
        if(e.Key==Key.Space)Play(s,e);
        else if(e.Key==Key.Escape)StopAll();
        else if((int)e.Key>=(int)Key.D1&&(int)e.Key<=(int)Key.D8)Guard(()=>SelectPad((int)e.Key-(int)Key.D1,true));
        else if(e.Key==Key.Z && Keyboard.Modifiers==ModifierKeys.Control)Undo(s,e);
        else return;
        e.Handled=true;
    }
    private void ResetPad(object s,RoutedEventArgs e)
    {
        project.Pads[pad]=DrumSounds.Default(pad);sounds[pad]=DrumSounds.Make(Pad);
        DrawPads();DrawGrid();Inspect();Changed();
    }
    private void Import(object s,RoutedEventArgs e)=>Guard(()=>
    {
        var d=new OpenFileDialog{Filter="Short sample|*.mp3;*.wav"};
        if(d.ShowDialog(this)!=true)return;
        byte[] pcm=DrumSounds.Import(d.FileName);
        Pad.Pcm=pcm;Pad.Name=Path.GetFileName(d.FileName);Pad.Pitch=0;Pad.Decay=100;
        sounds[pad]=DrumSounds.Make(Pad);DrawGrid();Changed();SelectPad(pad,true);
    });
    private string? PickWav(string name)
    {
        var d=new SaveFileDialog{Filter="PCM WAV|*.wav",FileName=name,DefaultExt=".wav"};
        if(d.ShowDialog(this)!=true)return null;
        if(File.Exists(d.FileName)||!d.FileName.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))
            throw new IOException("Choose a new .wav file.");
        return d.FileName;
    }
    private void PadWav(object s,RoutedEventArgs e)=>Guard(()=>
    {
        string? file=PickWav("Pad-"+(pad+1)+".wav");if(file==null)return;
        var clip=new LoopDesk.Audio.Clip(sounds[pad],48000,1);
        clip.Export(file+".source",file,0,clip.Frames,Pad.Volume);Notice.Text="Saved "+file;
    });
    private void SaveBeat(object s,RoutedEventArgs e)=>Guard(()=>
    {
        ApplyFields();
        var d=new SaveFileDialog{Filter="LoopDesk beat|*.ldbeat",DefaultExt=".ldbeat",FileName="My beat"};
        if(d.ShowDialog(this)!=true)return;
        project.Save(d.FileName);dirty=false;Notice.Text="Saved "+d.FileName;
    });
    private void LoadBeat(object s,RoutedEventArgs e)=>Guard(()=>
    {
        var d=new OpenFileDialog{Filter="LoopDesk beat|*.ldbeat"};
        if(d.ShowDialog(this)!=true || dirty&&!Discard())return;
        var next=BeatProject.Load(d.FileName);
        StopAll();project=next;history.Clear();pad=0;Populate();dirty=false;Notice.Text="Opened "+d.FileName;
    });
    private async void ExportWav(object s,RoutedEventArgs e)=>await Render(false);
    private async void SendBeat(object s,RoutedEventArgs e)=>await Render(true);
    private async Task Render(bool send)
    {
        if(writing)return;
        try
        {
            ApplyFields();var plan=BeatPlan.Build(project,sounds);
            if(!plan.Steps.Any(x=>x.Velocities.Where((v,i)=>v>0&&(plan.Pads[i].Left>0||plan.Pads[i].Right>0)).Any()))
                throw new ArgumentException("Add an unmuted hit to the selected pattern or chain first.");
            var path=PickWav("Beat-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".wav");
            if(path==null)return;
            StopAll();writing=true;IsEnabled=false;Notice.Text="Rendering beat...";
            int repeats=project.Repeats;
            await Task.Run(()=>plan.Export(path,repeats));
            Notice.Text="Saved "+path;
            IsEnabled=true;writing=false;
            if(!send)return;
            var remix=destination??new RemixWindow{Owner=this};
            remix.AcceptDrums(Remix.Load(path));
            if(destination==null)remix.ShowDialog();
            else Notice.Text="Added at zero. Save your beat and close this window to return to Remix.";
        }
        catch(Exception ex){Notice.Text=ex.Message;}
        finally{writing=false;IsEnabled=true;}
    }
}