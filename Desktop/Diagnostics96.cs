using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Media;
using LoopDesk.Audio;
using Microsoft.Win32;
using NAudio.CoreAudioApi;
namespace LoopDesk;

internal static class Monitor96
{
    public static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LoopDesk","Diagnostics");
    static readonly object gate=new();
    static readonly Queue<string> entries=new();
    static long heartbeat,stalls;
    static int started,waiting;
    static DispatcherTimer? beat;
    static System.Threading.Timer? watch;
    static Dashboard96? panel;
    public static long Stalls=>Interlocked.Read(ref stalls);
    public static string LogText(){lock(gate)return string.Join(Environment.NewLine,entries);}
    public static void Report(string label,Exception? error=null){
        try{
            string line=$"{DateTime.Now:yyyy-MM-dd HH:mm:ss}   {label}";
            if(error!=null){
                var ex=error.GetBaseException();
                line+=$"   {ex.GetType().Name}  0x{ex.HResult:X8}   {ex.TargetSite?.DeclaringType?.Name}.{ex.TargetSite?.Name}";
            }
            lock(gate){
                entries.Enqueue(line);while(entries.Count>50)entries.Dequeue();
                Directory.CreateDirectory(Folder);
                string f=Path.Combine(Folder,"Events.log");
                if(File.Exists(f)&&new FileInfo(f).Length>512*1024)File.Move(f,f+".old",true);
                File.AppendAllText(f,line+Environment.NewLine);
            }
        }catch(Exception){/* Diagnostics must not mask a failure in the application. */}
    }
    public static void Install(){
        if(StudioEight.Testing||Interlocked.Exchange(ref started,1)!=0)return;
        var app=Application.Current;
        app.DispatcherUnhandledException+=(_,e)=>Report("UI exception",e.Exception);
        AppDomain.CurrentDomain.UnhandledException+=(_,e)=>Report("Unhandled exception",e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException+=(_,e)=>Report("Unobserved task",e.Exception);
        EventManager.RegisterClassHandler(typeof(Window),Keyboard.PreviewKeyDownEvent,new KeyEventHandler((s,e)=>{
            if(e.Key==Key.F12&&!e.IsRepeat&&s is Window owner){e.Handled=true;Show(owner);}
        }),true);
        heartbeat=Environment.TickCount64;
        beat=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(500)};
        beat.Tick+=(_,_)=>{Interlocked.Exchange(ref heartbeat,Environment.TickCount64);Interlocked.Exchange(ref waiting,0);};
        beat.Start();
        watch=new System.Threading.Timer(_=>{
            long ms=Environment.TickCount64-Interlocked.Read(ref heartbeat);
            if(ms>=4000&&Interlocked.Exchange(ref waiting,1)==0){
                Interlocked.Increment(ref stalls);Report($"Dispatcher heartbeat delayed {ms} ms. Check sleep, dialogs or a busy UI.");
            }
        },null,1000,1000);
        app.Exit+=(_,_)=>{beat?.Stop();watch?.Dispose();Report("Normal shutdown");};
        _=Task.Run(()=>Report("Session started"));
    }
    public static void Show(Window owner){
        try{
            if(owner is Dashboard96)return;
            if(panel!=null&&panel.Owner!=owner)panel.Close();
            if(panel==null){
                panel=new Dashboard96{Owner=owner};panel.Closed+=(_,_)=>panel=null;
            }
            panel.WindowState=WindowState.Normal;panel.Show();panel.Activate();
        }catch(Exception ex){Report("Dashboard",ex);MessageBox.Show(owner,ex.Message,"LoopDesk diagnostics");}
    }
}
public sealed class Dashboard96:Window
{
    readonly Process proc=Process.GetCurrentProcess();
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    readonly TextBlock resources,usage,engine,device,events,feedback;
    readonly long[] history=new long[90];
    int samples;
    TimeSpan previousCpu;
    long previousStamp;
    bool closed,scanning;
    readonly CheckBox include=new(){Content="Include device names in export",Margin=new Thickness(8),VerticalAlignment=VerticalAlignment.Center};
    public Dashboard96(){
        Title="LoopDesk   /   Performance & diagnostics";Width=820;Height=745;MinWidth=550;MinHeight=420;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=StudioEight.Ink("Shell");
        var page=new StackPanel{Margin=new Thickness(22)};
        Content=new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        page.Children.Add(StudioEight.Text("Performance & diagnostics",24,"Accent",true));
        page.Children.Add(StudioEight.Text("Updates every second   /   F12 opens this view in the active workspace.",13,"Muted"));
        TextBlock Card(string title){
            page.Children.Add(StudioEight.Text(title,15,"Detail",true));
            var text=StudioEight.Text("Collecting…",14);
            page.Children.Add(new Border{Child=text,CornerRadius=new CornerRadius(9),Padding=new Thickness(12,6,12,6),Background=StudioEight.Ink("Panel"),Margin=new Thickness(0,1,0,9)});
            return text;
        }
        resources=Card("Process");usage=Card("Runtime and work");engine=Card("Audio processing   /   current session");
        page.Children.Add(StudioEight.Text("Read time relative to the requested audio duration. Overruns flag slow processing, not measured device latency or confirmed audio dropouts.",12,"Muted"));
        device=Card("Active Windows endpoints");events=Card("Recent session events");
        feedback=StudioEight.Text("",13,"Muted");
        var actions=new WrapPanel();include.Foreground=StudioEight.Ink("Text");
        actions.Children.Add(StudioEight.Link("Export report","Save the current readings and session events.",Export,true));
        actions.Children.Add(StudioEight.Link("Refresh devices","List active audio endpoints without opening the microphone.",Scan));
        actions.Children.Add(StudioEight.Link("Open logs","Show the local, size-limited event logs.",()=>{
            try{Directory.CreateDirectory(Monitor96.Folder);Process.Start(new ProcessStartInfo(Monitor96.Folder){UseShellExecute=true});}
            catch(Exception ex){feedback.Text=ex.Message;}
        }));
        actions.Children.Add(include);page.Children.Add(actions);
        page.Children.Add(feedback);
        timer.Tick+=(_,_)=>Update96();
        Loaded+=(_,_)=>{Update96();timer.Start();if(!StudioEight.Testing)Scan();};
        Closed+=(_,_)=>{closed=true;timer.Stop();proc.Dispose();};
    }
    static string Row(string label,Meter96 meter){
        if(meter.Count==0)return label+"   /   No buffers yet";
        double budget=meter.Budget,cost=meter.Cost;
        return $"{label}   {(meter.Recent?"live":"last")}   {cost:F3} / {budget:F2} ms   {100*cost/Math.Max(.001,budget):F1}%   •   peak {meter.Peak:F2} ms   •   {meter.Late:N0} over budget / {meter.Count:N0}";
    }
    void Update96(){
        if(closed)return;
        try{
            proc.Refresh();var cpu=proc.TotalProcessorTime;long now=Stopwatch.GetTimestamp();
            double elapsed=previousStamp==0?0:Stopwatch.GetElapsedTime(previousStamp,now).TotalSeconds;
            string load=elapsed<=0?"sampling":Math.Clamp((cpu-previousCpu).TotalSeconds*100/elapsed/Environment.ProcessorCount,0,100).ToString("F1")+"%";
            previousStamp=now;previousCpu=cpu;
            long ram=proc.WorkingSet64;int slot=samples%history.Length;
            long old=samples<history.Length?history[0]:history[slot];
            history[slot]=ram;samples++;
            string trend=samples<2?"waiting":$"{(ram-old)/1048576d:+0.0;-0.0;0.0} MiB over {Math.Min(90,samples-1)} samples";
            resources.Text=$"CPU   {load}   •   RAM   {ram/1048576d:F1} MiB   •   Peak   {proc.PeakWorkingSet64/1048576d:F1} MiB\nMemory change   {trend}   •   Managed heap   {GC.GetTotalMemory(false)/1048576d:F1} MiB";
            usage.Text=$"Uptime   {(DateTime.Now-proc.StartTime):g}   •   Threads   {proc.Threads.Count}   •   Handles   {proc.HandleCount}   •   .NET {Environment.Version}\nGC collections (0 / 1 / 2)   {GC.CollectionCount(0)} / {GC.CollectionCount(1)} / {GC.CollectionCount(2)}   •   UI delays ≥4 s   {Monitor96.Stalls}\nTracked operations   {Health96.Jobs}   •   FFmpeg renders in progress   {Health96.Children}";
            engine.Text=Row("Editor",Health96.Edit)+"\n"+Row("Remix",Health96.Mix)+"\n"+Row("Transition",Health96.Transition);
            string lines=Monitor96.LogText();events.Text=lines.Length==0?"No events recorded.":string.Join("\n",lines.Split('\n').TakeLast(4));
        }catch(Exception ex){feedback.Text=ex.Message;}
    }
    async void Scan(){
        if(scanning||closed)return;
        scanning=true;
        try{
            string info=await Task.Run(()=>{
                using var list=new MMDeviceEnumerator();
                var rows=new List<string>();
                foreach(var direction in new[]{DataFlow.Render,DataFlow.Capture}){
                    foreach(var d in list.EnumerateAudioEndPoints(direction,DeviceState.Active)){
                        using(d)rows.Add((direction==DataFlow.Render?"Output   ":"Input   ")+d.FriendlyName);
                    }
                }
                return rows.Count==0?"No active endpoints.":string.Join("\n",rows);
            });
            if(!closed)device.Text=info;
        }catch(Exception ex){if(!closed)device.Text="Device query unavailable. "+ex.GetType().Name;}
        finally{scanning=false;}
    }
    async void Export(){
        try{
            var dialog=new SaveFileDialog{Filter="Text report|*.txt",FileName=$"LoopDesk-{DateTime.Now:yyyyMMdd-HHmmss}.txt"};
            if(dialog.ShowDialog(this)!=true)return;
            string body=string.Join(Environment.NewLine+Environment.NewLine,"LoopDesk 9.6   "+DateTimeOffset.Now.ToString("O"),resources.Text,usage.Text,engine.Text,include.IsChecked==true?device.Text:"Device names omitted",Monitor96.LogText());
            await File.WriteAllTextAsync(dialog.FileName,body);if(!closed)feedback.Text="Report saved.";
        }catch(Exception ex){if(!closed)feedback.Text=ex.Message;}
    }
}