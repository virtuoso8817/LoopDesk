using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace LoopDesk;

public partial class App
{
    // Raised by App.xaml after the existing theme / help startup hooks.
    private async void OpenStudioWithSplash(object sender, StartupEventArgs args)
    {
        StudioSplash? intro = null;
        try
        {
            if (!args.Args.Any(a => string.Equals(a, "--no-splash", StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    intro = new StudioSplash();
                    intro.Show();
                    await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);
                }
                catch (Exception ex)
                {
                    Trace.TraceWarning("Startup artwork unavailable: " + ex.Message);
                    if (intro != null && !intro.IsVisible) intro = null;
                }
            }
            if (intro?.WasClosed == true || Dispatcher.HasShutdownStarted) return;
            // Build the editor while the introduction is on screen. Never wait for audio devices.
            var studio = new global::LoopDesk.MainWindow();
            if (intro != null) await intro.WaitForReveal();
            if (intro?.WasClosed == true || Dispatcher.HasShutdownStarted) return;
            MainWindow = studio;
            studio.Show();
            intro?.Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not open LoopDesk.\n\n" + ex.GetBaseException().Message,
                "LoopDesk", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}

internal sealed class StudioSplash : Window
{
    private readonly CuePlayer startupAudio = new();
    private bool hasSound;
    private void SkipSound()
    {
        startupAudio.Dispose();
        skip.TrySetResult(true);
    }
    private readonly Stopwatch watch = new();
    private readonly TaskCompletionSource<bool> skip = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly bool motion = SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
    private readonly SplashArtwork art = new();
    public bool WasClosed { get; private set; }

    public StudioSplash()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Title = "LoopDesk";
        Background = Brushes.Transparent;
        Width = 600; Height = 344;
        Content = art;
        art.Time = motion ? 0 : 1.1;
        PreviewMouseLeftButtonDown += (_, _) => SkipSound();
        PreviewKeyDown += (_, e) => {
            if (e.Key is Key.Escape or Key.Space or Key.Enter) {
                e.Handled = true; SkipSound();
            }
        };
        Loaded += (_, _) => {
            if (!skip.Task.IsCompleted)
            {
                try
                {
                    startupAudio.Prepare(LaunchCue.Read(LaunchCue.FileName));
                    hasSound = startupAudio.Ready;
                }
                catch (Exception ex)
                {
                    startupAudio.Dispose();
                    Trace.TraceWarning("Starting silently: " + ex.Message);
                }
            }
            watch.Start();
            try { startupAudio.Play(); }
            catch (Exception ex) { startupAudio.Dispose(); hasSound=false; Trace.TraceWarning(ex.Message); }
            if (motion) CompositionTarget.Rendering += Animate;
        };
        Closed += (_, _) => {
            WasClosed = true;
            startupAudio.Dispose();
            CompositionTarget.Rendering -= Animate;
            skip.TrySetResult(true);
            // A constructed but not yet shown editor must not keep an Alt+F4 session alive.
            if (Application.Current?.MainWindow == this && !Dispatcher.HasShutdownStarted)
                Application.Current.Shutdown();
        };
    }
    private void Animate(object? sender, EventArgs e) => art.Time = watch.Elapsed.TotalSeconds;
    public async Task WaitForReveal()
    {
        int left = (motion || hasSound ? 1650 : 250) - (int)watch.ElapsedMilliseconds;
        if (left > 0) await Task.WhenAny(skip.Task, Task.Delay(left));
    }
}

public sealed class SplashArtwork : FrameworkElement
{
    private readonly BitmapImage logo = new(new Uri("pack://application:,,,/LoopDesk;component/Brand/LoopDesk-Logo.png"));
    private static readonly Brush background = new LinearGradientBrush(Color.FromRgb(21,28,48), Color.FromRgb(10,13,26), 72);
    private static readonly Pen outline = new(new SolidColorBrush(Color.FromRgb(55,65,93)), 1);
    private static readonly Brush glow = new RadialGradientBrush(Color.FromArgb(38,73,115,187),Colors.Transparent);
    private static readonly Brush[] ink = Enumerable.Range(0,75).Select(i => {
        var b = new SolidColorBrush(Color.FromRgb((byte)(115+37*i/74),(byte)(242-124*i/74),(byte)(207+48*i/74)));
        b.Freeze(); return (Brush)b;
    }).ToArray();
    private double time;
    public double Time {get=>time; set{time=value;InvalidateVisual();}}
    public SplashArtwork()
    {
        RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
        System.Windows.Automation.AutomationProperties.SetName(this,"Opening LoopDesk. Press Escape to skip.");
    }
    private static double Ease(double t)=>1-Math.Pow(1-Math.Clamp(t,0,1),3);
    protected override void OnRender(DrawingContext dc)
    {
        double t=time, arrival=Ease(t/.60), settle=Ease((t-1.28)/.37);
        dc.DrawRoundedRectangle(background,outline,new Rect(.5,.5,599,343),22,22);
        dc.DrawEllipse(glow,null,new Point(300,137),295,135);
        double width=332+18*arrival;
        dc.PushOpacity(.12+.88*arrival);
        dc.DrawImage(logo,new Rect(300-width/2,119-width/6+10*(1-arrival),width,width/3));
        dc.Pop();
        for(int i=0;i<75;i++){
            double x=i/74.0;
            double envelope=Math.Pow(Math.Sin(Math.PI*x),1.4);
            double pulse=.30+.70*Math.Pow(Math.Sin(i*.61-t*4.1)*Math.Cos(i*.17+t*2.3),2);
            double onset=Ease((t-.09-.53*x)/.32);
            double h=3+envelope*(7+58*pulse)*onset*(1-.88*settle);
            dc.PushOpacity(.18+.82*onset);
            dc.DrawRoundedRectangle(ink[i],null,new Rect(76.25+i*6,218-h/2,3.5,h),1.75,1.75);
            dc.Pop();
        }
        var status=new FormattedText("Opening studio",CultureInfo.CurrentUICulture,System.Windows.FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),13,new SolidColorBrush(Color.FromRgb(176,190,215)),VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(status,new Point(300-status.Width/2,281));
    }
}