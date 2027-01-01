using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using LoopDesk.Audio;
using Microsoft.Win32;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using FilePath = System.IO.Path;

namespace LoopDesk;

public partial class MainWindow
{
    private void OpenStudio(object sender,RoutedEventArgs e)
    {
        if (busy) return;
        if (model?.Playing==true) Stop(sender,e);
        new StudioWindow(model?.FilePath) { Owner=this }.ShowDialog();
    }
}

public partial class RemixWindow
{
    public void SeedOverdub(string? track,string take)
    {
        if (track!=null) Seed(Remix.Load(track));
        Seed(Remix.Load(take));
        Refresh(items.Count-1);
    }
}

public partial class StudioWindow : Window
{
    public sealed record Take(string Path,string? Backing);
    private readonly List<MMDevice> devices=new();
    private readonly DispatcherTimer tick=new() { Interval=TimeSpan.FromMilliseconds(40) };
    private readonly Queue<double> history=new();
    private string? backing;
    private StudioSession? session;
    private StudioSettings? options;
    private bool working,closeAfter,clipped;
    private IWavePlayer? playback;
    private AudioFileReader? source;
    private Take? SelectedTake=>Takes.SelectedItem as Take;

    public StudioWindow(string? file)
    {
        InitializeComponent();
        SetTrack(file);
        tick.Tick+=(_,_)=>UpdateMeter();
        Loaded+=(_,_)=>Scan(this,new RoutedEventArgs());
        Closing+=(_,args)=>
        {
            if (!working) return;
            args.Cancel=true;
            if (session!=null) { closeAfter=true; session.Stop(); }
            else Notice.Text="Please wait for the backing track to load.";
        };
        Closed+=(_,_)=> { tick.Stop(); StopListening(); ReleaseInputs(); };
    }

    private void ReleaseInputs()
    {
        Inputs.ItemsSource=null;
        foreach(var d in devices) d.Dispose();
        devices.Clear();
    }
    private void Scan(object sender,RoutedEventArgs args)
    {
        try
        {
            ReleaseInputs();
            using var list=new MMDeviceEnumerator();
            foreach(var d in list.EnumerateAudioEndPoints(DataFlow.Capture,DeviceState.Active)) devices.Add(d);
            Inputs.ItemsSource=devices;
            Inputs.SelectedIndex=devices.Count>0 ? 0 : -1;
            if (devices.Count==0) Notice.Text="Connect a microphone and click Refresh inputs.";
            else Notice.Text="Choose a microphone. Record WAV saves to a new file. Takes stop after 30 minutes.";
        }
        catch(Exception ex) { Notice.Text=ex.Message; }
    }
    private void SetTrack(string? file)
    {
        backing=file;
        TrackName.Text=file==null ? "No backing track" : FilePath.GetFileName(file)+" (whole file)";
    }
    private void ChooseTrack(object sender,RoutedEventArgs e)
    {
        var dialog=new OpenFileDialog { Filter="Audio|*.wav;*.mp3" };
        if (dialog.ShowDialog(this)==true) SetTrack(dialog.FileName);
    }
    private void ClearTrack(object sender,RoutedEventArgs e)=>SetTrack(null);
    private static int Number(TextBox field) => int.TryParse(field.Text,out int n) ? n :
        throw new ArgumentException("Enter whole numbers for BPM, beats, correction and volume.");

    private void EnableControls()
    {
        Config.IsEnabled=RecordButton.IsEnabled=Takes.IsEnabled=!working;
        SendButton.IsEnabled=ListenButton.IsEnabled=!working && SelectedTake!=null;
        StopButton.IsEnabled=PauseButton.IsEnabled=session!=null;
        PauseButton.Content=session?.Paused==true ? "Resume" : "Pause";
    }

    private async void StartTake(object sender,RoutedEventArgs e)
    {
        if(working) return;
        try
        {
            StopListening();
            if (Inputs.SelectedItem is not MMDevice input) throw new ArgumentException("Select a microphone.");
            options=new StudioSettings(Number(Tempo),Number(Lead),Number(OffsetBox),ClickBox.IsChecked==true,
                MonitorBox.IsChecked==true,Number(LevelBox)/100f).Check();
            var save=new SaveFileDialog { Title="Choose a NEW recording file",Filter="PCM WAV|*.wav",
                FileName="Take-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".wav",DefaultExt=".wav" };
            if (save.ShowDialog(this)!=true) return;
            if (File.Exists(save.FileName) || !save.FileName.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose a new .wav filename. Existing takes cannot be overwritten.");
            working=true;
            EnableControls();
            Notice.Text="Preparing track...";
            string? file=backing;
            var audio=file==null ? null : await Task.Run(()=>LoopDesk.Audio.Clip.Open(file));
            session=new StudioSession(options,audio);
            history.Clear(); clipped=false;
            EnableControls();
            tick.Start();
            await session.RecordAsync(input,save.FileName);
            var take=new Take(save.FileName,file);
            Takes.Items.Add(take);
            Takes.SelectedItem=take;
            Takes.ScrollIntoView(take);
            Notice.Text="Saved "+take.Path+(clipped ? "  |  Input peaked. Reduce hardware gain if distorted." : "");
        }
        catch(Exception ex)
        {
            closeAfter=false;
            Notice.Text=ex.Message+"  Check your input and Windows microphone permissions.";
        }
        finally
        {
            tick.Stop();
            session=null;
            working=false;
            Meter.Value=0;
            PeakLabel.Text=clipped ? "Peak reached" : "Input idle";
            EnableControls();
            if (closeAfter && !Dispatcher.HasShutdownStarted)
            {
                try { await Dispatcher.InvokeAsync(() => { if (IsLoaded && !working) Close(); }); }
                catch (OperationCanceledException) when (Dispatcher.HasShutdownStarted) { }
            }
        }
    }

    private void UpdateMeter()
    {
        if(session==null || options==null) return;
        int peak=session.TakePeak();
        long frames=session.Frames;
        clipped|=peak>=32767;
        Meter.Value=peak;
        Meter.Foreground=peak>32000 ? StudioSkin.Paint("Danger") : StudioSkin.Paint("Accent");
        PeakLabel.Text=peak>=32767 ? "CLIP" : peak==0 ? "Silence" : $"{20*Math.Log10(peak/32768d):0.0} dBFS";
        Elapsed.Text=TimeSpan.FromSeconds(Math.Max(0,frames-options.Skip+options.Pad)/48000d).ToString(@"mm\:ss\.f");
        Notice.Text=session.Paused ? "Paused. Mic open, samples discarded." :
            frames<options.Lead ? $"Count-in   {(options.Lead-frames)/48000d:0.0} s" : "Recording microphone   /   Stop and save to finish";
        if(session.Paused) return;
        history.Enqueue(peak/32768d);
        if(history.Count>180) history.Dequeue();
        Scope.Children.Clear();
        var geometry=new StreamGeometry();
        using(var pen=geometry.Open())
        {
            double x=0,step=Scope.ActualWidth/180,mid=Scope.Height/2;
            foreach(double amp in history)
            {
                double h=Math.Max(.65,mid*amp);
                pen.BeginFigure(new Point(x,mid-h),false,false);
                pen.LineTo(new Point(x,mid+h),true,false);
                x+=step;
            }
        }
        geometry.Freeze();
        Scope.Children.Add(new System.Windows.Shapes.Path { Data=geometry,Stroke=StudioSkin.Paint("Accent"),StrokeThickness=2 });
    }

    private void PauseTake(object sender,RoutedEventArgs e)
    {
        if(session==null) return;
        session.Paused=!session.Paused;
        EnableControls();
    }
    private void EndTake(object sender,RoutedEventArgs e)
    {
        PauseButton.IsEnabled=StopButton.IsEnabled=false;
        session?.Stop();
    }
    private void PickTake(object sender,SelectionChangedEventArgs e) { StopListening(); EnableControls(); }
    private void StopListening()
    {
        var old=playback;
        playback=null;
        old?.Dispose();
        source?.Dispose(); source=null;
        ListenButton.Content="Play take";
    }
    private void Listen(object sender,RoutedEventArgs e)
    {
        try
        {
            if(playback!=null) { StopListening(); return; }
            if(SelectedTake is not Take take) return;
            source=new AudioFileReader(take.Path);
            var current=new WasapiPlayerBuilder().Build();
            playback=current;
            current.Init((IWaveProvider)source);
            current.PlaybackStopped+=(_,args)=>Dispatcher.InvokeAsync(()=>
            {
                if(playback!=current) return;
                StopListening();
                if(args.Exception!=null) Notice.Text=args.Exception.Message;
            });
            ListenButton.Content="Stop preview";
            current.Play();
        }
        catch(Exception ex) { StopListening(); Notice.Text=ex.Message; }
    }
    private void SendMix(object sender,RoutedEventArgs e)
    {
        if(SelectedTake is not Take take) return;
        try
        {
            StopListening();
            var remix=new RemixWindow {Owner=this};
            remix.SeedOverdub(take.Backing,take.Path);
            remix.ShowDialog();
        }
        catch(Exception ex) { Notice.Text=ex.Message; }
    }
}