using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using LoopDesk.Audio;
using NAudio.Wave;

namespace LoopDesk;

public partial class MainWindow
{
    private void OpenRemix(object sender,RoutedEventArgs e)
    {
        if(busy) return;
        if(model?.Playing==true) Stop(sender,e);
        var window=new RemixWindow {Owner=this};
        if(model is {} m) window.Seed(new Region(m.FilePath,(double)m.Start/m.Track.Rate,(double)m.End/m.Track.Rate));
        window.ShowDialog();
    }
}

public partial class RemixWindow : Window
{
    private readonly List<Lane> items=new();
    private EditHistory history=new();
    private readonly Dictionary<string,double> lengths=new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> loading=new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource lifetime=new();
    private readonly SemaphoreSlim workers=new(2);
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(35)};
    private CancellationTokenSource? job;
    private IWavePlayer? device;
    private AudioFileReader? stream;
    private string? preview;
    private bool paused,adjusting,fit=true;
    private int selected=-1;
    private Lane? clipboard;
    private Lane[]? original;
    private Grip grip;
    private double startX,cursor;
    private double End=>items.Count==0 ? 0 : items.Max(x=>x.Audio.End);
    private int Index=> selected>=0 && selected<items.Count ? selected : throw new ArgumentException("Select a clip first.");
    private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    private static string N(double n)=>n.ToString("G15",Inv);

    public RemixWindow()
    {
        InitializeComponent(); InstallVinyl90();
        Board.Data=items; StartProjects();
        Board.SizeChanged+=(_,_)=>LayoutTimeline();
        timer.Tick+=(_,_)=>{
            if(stream==null || paused) return;vinyl90.MeterTick();
            cursor=stream.CurrentTime.TotalSeconds;
            if(Board.Pixel(cursor)>Board.ActualWidth) Pan.Value=cursor;
            PositionLine();
        };
        Closing+=(_,e)=>{
            if(job!=null){e.Cancel=true;job.Cancel();return;}
            if(!AllowReplace()) e.Cancel=true;
        };
        Closed+=(_,_)=>{lifetime.Cancel();StopPreview();};
        Refresh(-1);
    }

    private async Task LoadMap(string file)
    {
        if(Board.Maps.ContainsKey(file)||!loading.Add(file)) return;
        var token=lifetime.Token;
        try
        {
            await workers.WaitAsync(token);
            try {
                var map=await Task.Run(()=>PeakMap.Scan(file,token),token);
                if(token.IsCancellationRequested || !items.Any(x=>string.Equals(x.Audio.File,file,StringComparison.OrdinalIgnoreCase))) return;
                Board.Maps[file]=map;
            }
            finally {workers.Release();}
            Board.InvalidateVisual();
        }
        catch(OperationCanceledException){}
        catch(Exception ex){Message.Text="Waveform unavailable: "+ex.Message;}
        finally {loading.Remove(file);}
    }

    private void Attempt(Action action)
    {
        if(job!=null || original!=null) return;
        try {action();} catch(Exception ex){Monitor96.Report("Workspace operation",ex);Message.Text=ex.Message;}
    }
    private void Commit(IEnumerable<Lane> proposed,int index)
    {
        Lane[] next=proposed.ToArray();
        if(next.Length>24) throw new ArgumentException("Maximum 24 lanes.");
        foreach(var lane in next)
        {
            var r=lane.Audio.Check();
            if(!lengths.TryGetValue(r.File,out var length)) lengths[r.File]=length=Remix.Load(r.File).To;
            if(r.To>length+.00001) throw new ArgumentException("Source out exceeds "+N(length)+" seconds.");
        }
        if(!items.SequenceEqual(next))
        {
            StopPreview();history.Save(items);
            items.Clear();items.AddRange(next);
        }
        Refresh(index);
        Message.Text="Drag middle to move, sides to trim or white dots to fade. Click the ruler to seek.";
    }
    public void Seed(Region r)=>Attempt(()=>Commit(items.Append(new Lane(r)),items.Count));
    private void Refresh(int index)
    {
        selected=items.Count==0?-1:Math.Clamp(index,0,items.Count-1);
        Board.Chosen=selected;
        UndoButton.IsEnabled=history.CanUndo;RedoButton.IsEnabled=history.CanRedo;
        cursor=Math.Min(cursor,End);
        foreach(var lane in items) _=LoadMap(lane.Audio.File);
        Inspect();
        LayoutTimeline();
        if(selected>=0 && Board.ActualHeight>ArrangeView.Row+ArrangeView.Top)
        {
            double y=Board.Y(selected);
            if(y<ArrangeView.Top) Vertical.Value=selected*ArrangeView.Row;
            else if(y+ArrangeView.Row>Board.ActualHeight) Vertical.Value+=y+ArrangeView.Row-Board.ActualHeight;
        }
    }
    private void Inspect()
    {
        Inspector.IsEnabled=selected>=0;
        if(selected<0){SourceInfo.Text="Select a lane";return;}
        var r=items[selected].Audio;
        FxButton.Content=r.Effects==null?"Add effects":r.Effects.Bypass?"Effects (bypassed)":"Edit effects"; SourceInfo.Text=$"{selected+1:00}   {Path.GetFileName(r.File)}   /   {r.Duration:0.000} s";
        InBox.Text=N(r.From);OutBox.Text=N(r.To);AtBox.Text=N(r.At);
        PitchBox.Text=N(r.Pitch);TempoBox.Text=N(r.Tempo*100);GainBox.Text=N(r.Gain*100);
        InFade.Text=N(r.FadeIn);OutFade.Text=N(r.FadeOut);ReverseBox.IsChecked=r.Reverse;
    }
    private void LayoutTimeline()
    {
        if(Board==null || Pan==null || Vertical==null || Needle==null) return;
        adjusting=true;
        double width=Board.ViewWidth;
        if(fit) Board.Scale=width/Math.Max(5,End*1.12);
        double span=width/Board.Scale;
        Pan.ViewportSize=span; Pan.Maximum=Math.Max(0,Math.Max(End*1.4,10)-span);
        Pan.SmallChange=span/12; Pan.LargeChange=span*.8;
        Pan.Value=fit?0:Board.Origin;
        Vertical.ViewportSize=Math.Max(1,Board.ActualHeight-ArrangeView.Top);
        Vertical.Maximum=Math.Max(0,items.Count*ArrangeView.Row-Vertical.ViewportSize);
        Vertical.SmallChange=ArrangeView.Row;Vertical.LargeChange=Vertical.ViewportSize;
        adjusting=false;
        SyncView();
    }
    private void PanChanged(object sender,RoutedPropertyChangedEventArgs<double> e)
    {
        if(!adjusting && IsLoaded) { if(sender==Pan) fit=false; SyncView(); }
    }
    private void SyncView()
    {
        Board.Origin=Pan.Value;Board.Scroll=Vertical.Value;Board.InvalidateVisual();PositionLine();
    }
    private void PositionLine()
    {
        vinyl90.UpdateCover(items,cursor);double x=Board.Pixel(cursor);
        NeedleOffset.X=x;
        Needle.Visibility=x>=ArrangeView.Side && x<=Board.ActualWidth ? Visibility.Visible:Visibility.Hidden;
        ClockText.Text=RulerInk.Clock(cursor)+" / "+RulerInk.Clock(End);
    }
    private void Zoom(double factor,double x)
    {
        if(original!=null) return;
        fit=false;
        double anchor=Board.TimeAt(x);
        Board.Scale=Math.Clamp(Board.Scale*factor,Math.Min(1,Board.ViewWidth/Math.Max(5,End*1.2)),3000);
        Board.Origin=Math.Max(0,anchor-(x-ArrangeView.Side)/Board.Scale);
        LayoutTimeline();
    }
    private void ZoomMore(object s,RoutedEventArgs e)=>Zoom(1.6,ArrangeView.Side+Board.ViewWidth/2);
    private void ZoomLess(object s,RoutedEventArgs e)=>Zoom(1/1.6,ArrangeView.Side+Board.ViewWidth/2);
    private void FitAll(object s,RoutedEventArgs e){fit=true;LayoutTimeline();}
    private void Wheel(object s,MouseWheelEventArgs e)
    {
        double x=e.GetPosition(Board).X;
        if(x<ArrangeView.Side || Keyboard.Modifiers==ModifierKeys.Shift) Vertical.Value-=Math.Sign(e.Delta)*ArrangeView.Row;
        else Zoom(e.Delta>0?1.35:1/1.35,x);
        e.Handled=true;
    }

    private double Snap(double t)=>SnapBox.IsChecked==true ? Math.Round(t*10)/10:t;
    private void GoToTime(object sender,RoutedEventArgs e)=>Attempt(()=>
    {
        Seek(Read(SeekBox));
        if(Board.Pixel(cursor)<ArrangeView.Side || Board.Pixel(cursor)>Board.ActualWidth)
            Pan.Value=Math.Max(0,cursor-Board.ViewWidth/Board.Scale/2);
        Board.Focus();
    });
    private void Seek(double time)
    {
        cursor=Math.Clamp(Snap(time),0,End);
        if(stream!=null) stream.CurrentTime=TimeSpan.FromSeconds(cursor);
        PositionLine();
    }
    private void ChangeLane(int i,Lane lane)
    {
        var copy=items.ToArray();copy[i]=lane;Commit(copy,i);
    }
    private void Down(object sender,MouseButtonEventArgs e)=>Attempt(()=>
    {
        Board.Focus();
        var p=e.GetPosition(Board); int i=Board.LaneAt(p.Y);
        if(i<0 || i>=items.Count){if(p.X>=ArrangeView.Side) Seek(Board.TimeAt(p.X));return;}
        selected=Board.Chosen=i;Inspect();Board.InvalidateVisual();
        var lane=items[i];var r=lane.Audio;
        if(p.X<ArrangeView.Side)
        {
            double y=p.Y-Board.Y(i);
            if(y>=35 && y<=60 && p.X>=10 && p.X<=79)
            {
                ChangeLane(i,p.X<45?lane with {Mute=!lane.Mute}:lane with {Solo=!lane.Solo});return;
            }
            if(y<66 || y>96)return;
            grip=Grip.Volume;
        }
        else
        {
            if(e.ClickCount==2 || p.X<Board.Pixel(r.At)-4 || p.X>Board.Pixel(r.End)+4)
            { Seek(Board.TimeAt(p.X));return; }
            grip=Board.Hit(r,p,i);
        }
        startX=p.X;
        if(!Board.CaptureMouse())return;
        original=items.ToArray();
        if(grip==Grip.Volume) DragTo(p.X);
    });
    private void DragTo(double x)
    {
        if(original==null)return;
        var a=original[selected].Audio;
        double delta=(x-startX)/Board.Scale;
        if(grip==Grip.Volume) delta=(x-10)/65-a.Gain;
        else if(grip==Grip.Move || grip==Grip.Left)delta=Snap(a.At+delta)-a.At;
        else if(grip==Grip.Right)delta=Snap(a.End+delta)-a.End;
        try
        {
            var changed=Arrangement.Drag(a,grip,delta,lengths[a.File]);
            items[selected]=original[selected] with {Audio=changed};
            Message.Text=$"{grip}    {changed.At:0.000} – {changed.End:0.000} s    /    fades {changed.FadeIn:0.00} + {changed.FadeOut:0.00} s    /    gain {changed.Gain:P0}";
            Board.InvalidateVisual();PositionLine();
        }
        catch(ArgumentException ex){Message.Text=ex.Message;}
    }
    private void MovePointer(object sender,MouseEventArgs e)
    {
        var p=e.GetPosition(Board);
        if(original!=null){if(grip==Grip.Volume || Math.Abs(p.X-startX)>=2 || items[selected]!=original[selected]) DragTo(p.X);return;}
        int i=Board.LaneAt(p.Y);
        Board.Cursor=Cursors.Arrow;
        if(p.X<ArrangeView.Side)return;
        Board.Cursor=Cursors.Cross;
        if(i<0 || i>=items.Count)return;
        var r=items[i].Audio;
        if(p.X<Board.Pixel(r.At)-4 || p.X>Board.Pixel(r.End)+4)return;
        Board.Cursor=Board.Hit(r,p,i) switch {Grip.Move=>Cursors.SizeAll,Grip.Left or Grip.Right=>Cursors.SizeWE,_=>Cursors.Hand};
    }
    private void Up(object sender,MouseButtonEventArgs e)
    {
        if(original==null)return;
        var old=original;original=null;
        Board.ReleaseMouseCapture();
        if(!items.SequenceEqual(old)){StopPreview();history.Save(old);}
        else if(grip==Grip.Move) Seek(Board.TimeAt(startX));
        Refresh(selected);
    }
    private void LostDrag(object sender,MouseEventArgs e)
    {
        if(original==null)return;
        items.Clear();items.AddRange(original);original=null;Refresh(selected);
    }

    private static double Read(TextBox field)=>double.TryParse(field.Text,NumberStyles.Float,Inv,out var n)&&double.IsFinite(n)
        ? n : throw new ArgumentException("Use decimal numbers in "+field.Name);
    private Region Edited()=>new Region(items[Index].Audio.File,Read(InBox),Read(OutBox),Read(AtBox),Read(PitchBox),
        Read(TempoBox)/100,Read(InFade),Read(OutFade),Read(GainBox)/100,ReverseBox.IsChecked==true){Effects=items[Index].Audio.Effects}.Check();
    private void ApplyNow()
    {
        int i=Index;var a=items[i].Audio;
        var newAudio=Edited();
        if(newAudio!=a) ChangeLane(i,items[i] with {Audio=newAudio});
    }
    private void Apply(object s,RoutedEventArgs e)=>Attempt(ApplyNow);
    private void Import(string[] files,double time)
    {
        if(items.Count+files.Length>24) throw new ArgumentException("Maximum 24 lanes.");
        var next=items.ToList();
        foreach(string file in files)
        {
            if(Path.GetExtension(file).ToLowerInvariant() is not (".wav" or ".mp3"))throw new ArgumentException("Drop WAV or MP3 files only.");
            next.Add(new Lane(Remix.Load(file) with {At=time}));
        }
        Commit(next,items.Count);
    }
    private void FilesDropped(object s,DragEventArgs e)=>Attempt(()=>
    {
        if(e.Data.GetData(DataFormats.FileDrop) is string[] files)
            Import(files,Snap(Board.TimeAt(e.GetPosition(Board).X)));
    });
    private void AddFiles(object s,RoutedEventArgs e)=>Attempt(()=>
    {
        var d=new OpenFileDialog{Filter="Audio|*.wav;*.mp3",Multiselect=true};
        if(d.ShowDialog(this)==true)Import(d.FileNames,0);
    });
    private void Remove(object s,RoutedEventArgs e)=>Attempt(()=>{int i=Index;Commit(items.Where((_,j)=>i!=j),i);});
    private void CopyLane(object s,RoutedEventArgs e)=>Attempt(()=>{clipboard=items[Index];Message.Text="Copied clip. Click the ruler to choose a paste time.";});
    private void PasteLane(object s,RoutedEventArgs e)=>Attempt(()=>
    {
        var c=clipboard??throw new ArgumentException("Copy or cut a clip first.");
        Commit(items.Append(c with {Audio=c.Audio with {At=cursor}}),items.Count);
    });
    private void Cut(object s,RoutedEventArgs e)=>Attempt(()=>
    {
        int i=Index;var r=Edited();var pair=r.Split(cursor-r.At);
        var next=items.ToList();next[i]=items[i] with {Audio=pair.Left};
        next.Insert(i+1,items[i] with {Audio=pair.Right});Commit(next,i+1);
    });
    private void Blend(object s,RoutedEventArgs e)=>Attempt(()=>
    {
        int i=Index;
        if(i+1>=items.Count)throw new ArgumentException("Select a lane with another below it.");
        var pair=Edited().Crossfade(items[i+1].Audio,Read(OverlapBox));
        var next=items.ToArray();next[i]=items[i] with {Audio=pair.First};next[i+1]=items[i+1] with {Audio=pair.Next};
        Commit(next,i);
    });
    private void Reorder(int step)=>Attempt(()=>
    {
        int i=Index,j=i+step;if(j<0||j>=items.Count)return;
        var next=items.ToArray();(next[i],next[j])=(next[j],next[i]);Commit(next,j);
    });
    private void Earlier(object s,RoutedEventArgs e)=>Reorder(-1);
    private void Later(object s,RoutedEventArgs e)=>Reorder(1);
    private void Travel(bool redo)=>Attempt(()=>
    {
        StopPreview();var next=history.Travel(items,redo);items.Clear();items.AddRange(next);Refresh(selected);
    });
    private void Undo(object s,RoutedEventArgs e)=>Travel(false);
    private void Redo(object s,RoutedEventArgs e)=>Travel(true);
    private void Keys(object s,KeyEventArgs e)
    {
        if(e.Key==Key.Escape){if(original!=null)Board.ReleaseMouseCapture();else StopMix(s,e);return;}
        if(job!=null || original!=null || e.IsRepeat || Keyboard.FocusedElement is TextBox)return;
        if(Keyboard.Modifiers==ModifierKeys.Control)
        {
            switch(e.Key)
            {
                case Key.S:SaveProject(s,e);break; case Key.O:OpenProject(s,e);break; case Key.Z:Travel(false);break;
                case Key.Y:Travel(true);break;
                case Key.C:CopyLane(s,e);break;
                case Key.X:CopyLane(s,e);Remove(s,e);break;
                case Key.V:PasteLane(s,e);break;
                case Key.B:Cut(s,e);break;
                default:return;
            }
        }
        else if(e.Key==Key.Delete)Remove(s,e);
        else if(e.Key==Key.Space)PreviewMix(s,e);
        else return;
        e.Handled=true;
    }
    private void StopPreview()
    {
        timer.Stop();paused=false;Listen.Content="Play mix";vinyl90.SetState(0);
        var old=device;device=null;try{try{old?.Stop();}finally{old?.Dispose();}}catch(Exception releaseError95){Message.Text="Output device closed with a warning. "+releaseError95.Message;}
        stream?.Dispose(); stream=null;
        if(preview!=null)
        {
            try{File.Delete(preview);}catch(IOException){}
            preview=null;
        }
    }
    private void StopMix(object s,RoutedEventArgs e)
    {
        if(job!=null){job.Cancel();return;}
        StopPreview();cursor=0;PositionLine();Message.Text="Stopped.";
    }
    private async void PreviewMix(object s,RoutedEventArgs e)
    {
        if(device!=null)
        {
            try
            {
                if(paused)device.Play();else device.Pause();
                paused=!paused;Listen.Content=paused?"Resume":"Pause";vinyl90.SetState(paused?2:1);
            }
            catch(Exception ex){Monitor96.Report("Mix playback",ex);StopPreview();Message.Text=ex.Message;}
            return;
        }
        await Run(null);
    }
    private async void SaveMix(object s,RoutedEventArgs e)
    {
        var dialog=new SaveFileDialog{Filter="PCM WAV|*.wav|MP3 256 kbps|*.mp3",FileName="LoopDesk-mix",AddExtension=true};
        if(dialog.ShowDialog(this)==true)await Run(dialog.FileName);
    }
    private async Task Run(string? target)
    {
        if(job!=null || original!=null)return;
        job=new CancellationTokenSource();Editor.IsEnabled=TransportBar.IsEnabled=false;
        try
        {
            StopPreview();ApplyNow();
            var snapshot=Arrangement.Mix(items);
            var token=job.Token;
            string path=target??Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wav");
            if(target==null)preview=path;
            Message.Text="Rendering locally… Stop / Cancel interrupts the render.";
            await Task.Run(()=>Remix.Render(snapshot,path,token),token);
            token.ThrowIfCancellationRequested();
            if(target!=null){Message.Text="Saved "+target;return;}
            stream=new AudioFileReader(path);
            if(cursor>=End-.001)cursor=0;
            stream.CurrentTime=TimeSpan.FromSeconds(cursor);
            var current=new WasapiPlayerBuilder().Build();
            device=current;
            current.Init(new global::LoopDesk.Audio.MixOutput96(vinyl90.Connect(stream)).ToWaveProvider());
            current.PlaybackStopped+=(_,args)=>Dispatcher.InvokeAsync(()=>
            {
                if(device!=current)return;
                StopPreview();cursor=0;PositionLine();Message.Text=args.Exception?.Message??"Preview finished.";
            });
            current.Play();timer.Start();Listen.Content="Pause";vinyl90.SetState(1);
            Message.Text="Playing rendered mix. Changing the mix stops the preview.";
        }
        catch(OperationCanceledException){StopPreview();Message.Text="Cancelled.";}
        catch(Exception ex){Monitor96.Report("Mix playback",ex);StopPreview();Message.Text=ex.Message;}
        finally{job.Dispose();job=null;Editor.IsEnabled=TransportBar.IsEnabled=true;}
    }
}