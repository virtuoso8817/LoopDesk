using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using LoopDesk.Audio;

namespace LoopDesk;

public partial class MainWindow : Window
{
    private EditorModel? model;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private bool busy;

    public MainWindow()
    {
        InitializeComponent(); InstallHome8();
        timer.Tick += (_, _) => RefreshClock();
        Wave.SizeChanged += (_, _) => RefreshClock();
        Wave.SeekRequested += frame => { model?.Seek(frame); RefreshControls(); };
        Wave.Selected += (a,b) => Select(a,b);
        Level.ValueChanged += (_, _) =>
        {
            Percent.Text = $"{Level.Value:0}%";
            if (model != null) model.Gain = (float)(Level.Value/100);
        };
    }

    private static string Time(int frame, int rate) =>
        TimeSpan.FromSeconds((double)frame/rate).ToString(@"hh\:mm\:ss\.fff");

    private void RefreshClock()
    {
        if (model is not { } m) return;
        int pos = m.Position;
        Clock.Text = $"{Time(pos,m.Track.Rate)}  /  {Time(m.Track.Frames,m.Track.Rate)}";
        Offset.X = Wave.Pixel(pos);
    }

    private void RefreshControls()
    {
        if (model is not { } m) return;
        timer.IsEnabled = m.Playing;
        Controls.IsEnabled = Save.IsEnabled = true;
        Head.Visibility = Visibility.Visible;
        Wave.Show(m.Track,m.Start,m.End);
        RangeLabel.Text = $"{Time(m.Start,m.Track.Rate)}  →  {Time(m.End,m.Track.Rate)}   /   {Time(m.End-m.Start,m.Track.Rate)}";
        Toggle.Content = m.Playing ? "Ⅱ  Pause" : "▶  Play";
        Repeat.Content = m.Looping ? "Loop on" : "Loop off";
        Repeat.Background = m.Looping ? StudioSkin.Paint("Pick") : StudioSkin.Paint("Button");
        RefreshClock();
    }

    private void Error(Exception ex)
    {
        Monitor96.Report("Editor",ex);Status.Text = ex.Message;
        MessageBox.Show(this,ex.Message,"LoopDesk",MessageBoxButton.OK,MessageBoxImage.Warning);
    }

    private async Task Work(string label, Func<Task> action)
    {
        if (busy) return;
        busy = true;
        IsEnabled = false;
        Status.Text = label;
        try { await action(); }
        catch (Exception ex) { Error(ex); }
        finally { busy = false; IsEnabled = true; RefreshControls(); }
    }

    private async void OpenFile(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Audio files|*.mp3;*.wav" };
        if (dialog.ShowDialog(this) != true) return;
        string path = dialog.FileName;
        await Work("Decoding audio…",async () =>
        {
            model?.Stop();
            timer.Stop();
            var clip = await Task.Run(() => LoopDesk.Audio.Clip.Open(path));
            model?.Dispose();
            var editor = new EditorModel(clip,path) { Gain = (float)(Level.Value/100) };
            model = editor;
            editor.Finished += (epoch, error) => Dispatcher.InvokeAsync(() =>
            {
                if (editor != model || !IsLoaded || !editor.IsCurrent(epoch)) return;
                Stop(this,new RoutedEventArgs());
                if (error != null) Error(error);
            });
            TitleText.Text = Path.GetFileName(path);
            Info.Text = $"{clip.Rate:N0} Hz   ·   {(clip.Channels == 1 ? "Mono" : "Stereo")}   ·   {Path.GetExtension(path)[1..].ToUpperInvariant()}";
            Partial.IsChecked = false;
            Status.Text = "Loaded   ·   Space to play or pause   /   L to loop   /   Ctrl+E to export";
        });
    }

    private async void Export(object sender, RoutedEventArgs e)
    {
        if (model is not { } m) return;
        var dialog = new SaveFileDialog
        {
            Filter = "PCM WAV|*.wav", DefaultExt = ".wav",
            FileName = Path.GetFileNameWithoutExtension(m.FilePath) + "-edit.wav"
        };
        if (dialog.ShowDialog(this) != true) return;
        string path = dialog.FileName;
        if (!path.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))
        {
            Status.Text = "Use the .wav extension.";
            return;
        }
        bool selection = Partial.IsChecked == true;
        int a = selection ? m.Start : 0, b = selection ? m.End : m.Track.Frames;
        float gain = m.Gain;
        await Work("Writing 16-bit WAV…",async () =>
        {
            await Task.Run(() => m.Track.Export(m.FilePath,path,a,b,gain));
            Status.Text = "Saved  •  " + path;
        });
    }

    private void Select(int a,int b,bool? loop = null)
    {
        if (model is not { } m) return;
        try { m.Select(a,b,loop ?? m.Looping); }
        catch (ArgumentException ex) { Monitor96.Report("Editor",ex);Status.Text = ex.Message; }
        RefreshControls();
    }

    private void Play(object sender,RoutedEventArgs e)
    {
        if (model is not { } m) return;
        try { m.Toggle(); Status.Text = m.Playing ? "Playing" : "Paused"; }
        catch (Exception ex) { Stop(sender,e); Error(ex); }
        RefreshControls();
    }

    private void Stop(object sender,RoutedEventArgs e)
    {
        model?.Stop();
        Status.Text = "Stopped";
        RefreshControls();
    }

    private void Back(object s,RoutedEventArgs e) { model?.Seek(model.Position - 5L*model.Track.Rate); RefreshClock(); }
    private void Forward(object s,RoutedEventArgs e) { model?.Seek(model.Position + 5L*model.Track.Rate); RefreshClock(); }
    private void All(object s,RoutedEventArgs e) => Select(0,model!.Track.Frames);
    private void MarkIn(object s,RoutedEventArgs e) => Select(model!.Position,model.End);
    private void MarkOut(object s,RoutedEventArgs e) => Select(model!.Start,model.Position);
    private void Loop(object s,RoutedEventArgs e) => Select(model!.Start,model.End,!model.Looping);

    private void Shortcut(object sender,KeyEventArgs e)
    { if(OnHome8)return;
        if (busy || e.IsRepeat) return;
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.O) OpenFile(sender,e);
        else if (model == null) return;
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.E) Export(sender,e);
        else if (e.Key == Key.Space && !Partial.IsKeyboardFocused) Play(sender,e);
        else if (e.Key == Key.L) Loop(sender,e);
        else return;
        e.Handled = true;
    }

    private void ClosingEditor(object? sender,CancelEventArgs e)
    {
        if (busy) { e.Cancel = true; return; }
        timer.Stop();
        model?.Dispose();
        model = null;
    }
}
