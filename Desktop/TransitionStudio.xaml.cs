#define VINYL9
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using LoopDesk.Audio;
using NAudio.Wave;
using Microsoft.Win32;
namespace LoopDesk;

public partial class RemixWindow
{
    void OpenTransitions9Click(object sender,RoutedEventArgs args)=>Attempt(()=>
    {
        int i=Index;
        if(i+1>=items.Count)throw new ArgumentException("Select the first of two consecutive rows. Add a second song if needed.");
        StopPreview();
        if(PendingInspector())ApplyNow();
        var a=items[i];var b=items[i+1];
        if(a.Mute||b.Mute||items.Any(v=>v.Solo)&&!(a.Solo&&b.Solo))
            throw new ArgumentException("Unmute both rows and clear solo or solo both.");
        var studio=new TransitionStudio(a.Audio,b.Audio){Owner=this};
        if(studio.ShowDialog()!=true)return;
        workFolders.Add(studio.Folder);
        var joined=Remix.Load(studio.ResultFile) with{At=a.Audio.At};
        var list=items.ToList();
        list[i]=new Lane(joined,false,a.Solo);
        list.RemoveAt(i+1);
        Commit(list,i);
        cursor=studio.StartTime;
        PositionLine();
        Message.Text="Joined. Preview here, Undo for separate rows, or Save Project to keep the WAV.";
    });
}
public partial class TransitionStudio : Window
{
    const int R=Join9.Rate;
    static readonly string[] Styles=["Smooth power","Bass swap","Echo out","Reverb wash","Filter sweep","Vinyl stop",
        "Reverse lift","Beat drop","Stutter","Drum fill","Riser","Silence drop"];
    static readonly string[] Hints=[
        "Start here. Listen for a steady level through the centre of the fade. Reduce intensity if vocals crowd each other.",
        "Listen to the kick. The low end switches from A to B near the middle. Align the beats first.",
        "A repeats in fading dotted echoes. Set BPM to match A and try eight beats.",
        "Short reflections soften the exit. Try a long overlap on a sustained vocal.",
        "A gets darker as the low frequencies return to B. Listen for the change in brightness.",
        "A slows and bends down in pitch. Try a one-second stop before B takes over.",
        "A reversed layer of B swells into the normal track. Listen for a backwards attack.",
        "A ducks away before B hits at three quarters. Place a strong beat of B there.",
        "The start of the overlap repeats in quarter-beat slices. Try four beats.",
        "Synthesized drum hits fill the gap every half beat. Set the song tempo manually.",
        "A rising electronic sweep builds tension. Reduce intensity to keep the vocal clear.",
        "A short pocket of silence separates the two tracks. Use full intensity to hear the pause."];
    readonly Region first,second;
    internal string Folder{get;}=Path.Combine(Path.GetTempPath(),"LoopDesk9-"+Guid.NewGuid().ToString("N"));
    internal string ResultFile=>Path.Combine(Folder,"Joined.wav");
    internal double StartTime=>Math.Max(first.At,first.End-current.Seconds-2);
    readonly CancellationTokenSource cancel=new();
    readonly DispatcherTimer pulse=new(){Interval=TimeSpan.FromMilliseconds(40)};
    readonly DispatcherTimer settle=new(){Interval=TimeSpan.FromMilliseconds(320)};
    static readonly string[] Names92=["A · Volume","B · Volume","Mix · Volume","EQ · Bass","EQ · Midrange","EQ · Treble","Filter · High-pass","Filter · Low-pass","FX · Preset depth","FX · Echo","FX · Room"];
    static readonly string[] Tips92=[
        "Level of the outgoing song, including its echo and room taps. The usual transition fade still applies.",
        "Level of the incoming song, including its reversed layer. Lower it to delay its entrance.",
        "Overall level inside the transition. Try Dip to create a short space between vocals.",
        "Cut or boost the low end below roughly 200 Hz. Lower it if the kicks clash.",
        "Shape the body of the mix between roughly 200 Hz and 3 kHz. This affects voices and guitars.",
        "Change the brightness above roughly 3 kHz. Try a gentle lift for hi-hats.",
        "Raise the cutoff to thin out bass. The bottom edge switches this filter off.",
        "Lower the cutoff to soften treble. The top edge switches this filter off.",
        "Scale the intensity slider. At zero the preset becomes a linear crossfade.",
        "Add half-beat repeats of A. FX BPM controls spacing. Try Peak on a two-second or longer join.",
        "Blend short stereo reflections from A. Use Peak to add space in the middle."];
    int laneIndex92,held92=-1;
    bool updating92;
    double Width92=>Math.Max(1,Graph92.ActualWidth-26);
    const double Height92=114;
    Curve92 Visible92(){
        double v=Automation92.Neutral(laneIndex92);
        return current.Curves[laneIndex92]??new Curve92(1,new Knot92(0,v),new Knot92(1,v));
    }
    static ComboBoxItem Item92(string title)=>new(){Content=title,Background=Brushes.White,Foreground=Brushes.Black};
    void Wire92()
    {
        foreach(string title in Names92)Lane92.Items.Add(Item92(title));
        foreach(string title in new[]{"Linear","Smooth","Ease in"})Shape92.Items.Add(Item92(title));
        Lane92.SelectedIndex=0;Shape92.SelectedIndex=1;
        Lane92.SelectionChanged+=(_,_)=>{
            if(updating92||Lane92.SelectedIndex<0)return;
            laneIndex92=Lane92.SelectedIndex;Draw92();
        };
        Shape92.SelectionChanged+=(_,_)=>{
            if(updating92||Shape92.SelectedIndex<0)return;
            var curve=Visible92();
            Replace92(new Curve92(Shape92.SelectedIndex,curve.Copy()));
        };
        Graph92.SizeChanged+=(_,_)=>Draw92();
        Graph92.IsVisibleChanged+=(_,_)=>{if(Graph92.IsVisible)Draw92();};
        Graph92.MouseLeftButtonDown+=(_,e)=>{
            if(pair==null)return;
            Flush();
            var pt=e.GetPosition(Graph92);
            var curve=Visible92();
            held92=Hit92(curve,pt);
            if(held92<0){
                double x=Math.Clamp(Time92(pt),.001,.999);
                int next=1;while(next<curve.Count-1&&curve[next].X<x)next++;
                if(x-curve[next-1].X<.002)held92=next-1;
                else if(curve[next].X-x<.002)held92=next;
                else{
                    if(curve.Count>=32){Status9.Text="This lane has 32 points. Right-click one to remove it.";return;}
                    var nodes=curve.Copy().ToList();nodes.Insert(next,new Knot92(x,Level92(pt)));
                    held92=next;
                    Set9(current with{Curves=current.Curves.Change(laneIndex92,new Curve92(curve.Shape,nodes.ToArray()))});
                }
            }
            Graph92.CaptureMouse();MovePoint92(pt);e.Handled=true;
        };
        Graph92.MouseMove+=(_,e)=>{
            var p=e.GetPosition(Graph92);
            if(held92>=0)MovePoint92(p);
            else Read92.Text=Describe92(Time92(p),Level92(p));
        };
        Graph92.MouseLeftButtonUp+=(_,_)=>Graph92.ReleaseMouseCapture();
        Graph92.LostMouseCapture+=(_,_)=>{held92=-1;Flush();Draw92();};
        Graph92.MouseRightButtonDown+=(_,e)=>{
            if(held92>=0)return;
            var curve=Visible92();int i=Hit92(curve,e.GetPosition(Graph92));
            if(i<=0||i>=curve.Count-1){Status9.Text="The two endpoints stay in place. Drag them vertically.";return;}
            var nodes=curve.Copy().ToList();nodes.RemoveAt(i);
            Replace92(new Curve92(curve.Shape,nodes.ToArray()));e.Handled=true;
        };
        Draw92();
    }
    double Time92(Point pt){
        double x=Math.Clamp((pt.X-13)/Width92,0,1);
        return Snap92.IsChecked==true?Math.Round(x*8)/8:x;
    }
    static double Level92(Point p)=>Math.Clamp(1-(p.Y-9)/Height92,0,1);
    Point Spot92(double x,double y)=>new(13+x*Width92,9+(1-y)*Height92);
    int Hit92(Curve92 curve,Point p){
        for(int i=0;i<curve.Count;i++)if((Spot92(curve[i].X,curve[i].Y)-p).Length<10)return i;
        return -1;
    }
    void MovePoint92(Point p)
    {
        var curve=Visible92();int i=held92;
        if(i<0||i>=curve.Count)return;
        var nodes=curve.Copy();
        double x=nodes[i].X;
        if(i>0&&i<nodes.Length-1&&nodes[i+1].X-nodes[i-1].X>.0004)
            x=Math.Clamp(Time92(p),nodes[i-1].X+.0002,nodes[i+1].X-.0002);
        double y=Level92(p);
        nodes[i]=new(x,y);
        Set9(current with{Curves=current.Curves.Change(laneIndex92,new Curve92(curve.Shape,nodes))});
        Read92.Text=Describe92(x,y);
    }
    string Describe92(double x,double y){
        string value=laneIndex92 switch{
            3 or 4 or 5=>$"{(y-.5)*24:+0.0;-0.0;0.0} dB",
            6 when y==0=>"Off",7 when y==1=>"Off",
            6 or 7=>$"{Bus92.Hertz(laneIndex92,y):F0} Hz",
            _=>$"{y:P0}"};
        return $"{current.Seconds*x:F3} s   {value}";
    }
    void Replace92(Curve92? curve)=>Choose(current with{Curves=current.Curves.Change(laneIndex92,curve)});
    void BypassClick92(object s,RoutedEventArgs e)=>Choose(current with{Curves=current.Curves.Toggle()});
    void Clear92(object s,RoutedEventArgs e)=>Replace92(null);
    void ClearAll92(object s,RoutedEventArgs e)=>Choose(current with{Curves=Automation92.Empty});
    void Dip92(object s,RoutedEventArgs e)=>Replace92(new Curve92(1,new(0,1),new(.5,.15),new(1,1)));
    void Rise92(object s,RoutedEventArgs e)=>Replace92(new Curve92(0,new(0,0),new(1,1)));
    void Peak92(object s,RoutedEventArgs e)=>Replace92(new Curve92(1,new(0,0),new(.5,1),new(1,0)));
    (Automation92 Curves,int Lane,int Held,double Width,bool Raw,double Seconds)? graphStamp95;
    void Draw92()
    {
        if(Lane92.Items.Count!=Names92.Length||Sections95.SelectedIndex!=3)return;
        var next95=(current.Curves,laneIndex92,held92,Graph92.ActualWidth,raw,current.Seconds);
        if(graphStamp95.HasValue&&graphStamp95.Value.Equals(next95)&&Graph92.Children.Count!=0)return;
        graphStamp95=next95;
        var a=current.Curves;var curve=Visible92();
        updating92=true;
        try{
            for(int i=0;i<Names92.Length;i++)((ComboBoxItem)Lane92.Items[i]).Content=(a[i]==null?"":"• ")+Names92[i];
            Shape92.SelectedIndex=curve.Shape;
        }finally{updating92=false;}
        Info92.Text=Tips92[laneIndex92];
        Bypass92.Content=a.Bypass?"Enable curves":"Bypass";
        Foot92.Text=(a.Bypass?"BYPASSED":$"{a.Count} edited")+"   /   Click to add • Drag to edit • Right-click to remove • "+(raw?"Choose My mix to hear changes.":"Time runs across the overlap.");
        if(held92<0)Read92.Text=Describe92(.5,curve.At(.5));
        if(Graph92.ActualWidth<40)return;
        Graph92.Children.Clear();
        var g=new DrawingGroup();
        using(var dc=g.Open()){
            var ink=a.Bypass?Brushes.LightSlateGray:Brushes.Aquamarine;
            var rule=new Pen(new SolidColorBrush(Color.FromRgb(47,65,89)),1);
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,Graph92.ActualWidth,152));
            for(int i=0;i<=8;i++)dc.DrawLine(rule,Spot92(i/8.0,0),Spot92(i/8.0,1));
            for(int i=0;i<=4;i++)dc.DrawLine(rule,Spot92(0,i/4.0),Spot92(1,i/4.0));
            double neutral=Automation92.Neutral(laneIndex92);
            dc.DrawLine(new Pen(Brushes.SlateGray,1){DashStyle=DashStyles.Dash},Spot92(0,neutral),Spot92(1,neutral));
            var path=new StreamGeometry();
            using(var context=path.Open()){
                context.BeginFigure(Spot92(0,curve.At(0)),false,false);
                for(int j=1;j<curve.Count;j++){
                    var prev=curve[j-1];var end=curve[j];
                    for(int k=1;k<=40;k++){
                        double x=prev.X+(end.X-prev.X)*k/40;
                        context.LineTo(Spot92(x,curve.At(x)),true,true);
                    }
                }
            }
            dc.DrawGeometry(null,new Pen(ink,2.6),path);
            for(int i=0;i<curve.Count;i++)dc.DrawEllipse(i==held92?Brushes.Gold:Brushes.White,new Pen(ink,2),Spot92(curve[i].X,curve[i].Y),5,5);
        }
        g.Freeze();
        Graph92.Children.Add(new Image{Source=new DrawingImage(g),Width=Graph92.ActualWidth,Height=152,Stretch=Stretch.Fill,IsHitTestVisible=false});
        for(int i=0;i<=4;i++){
            var label=new TextBlock{Text=$"{current.Seconds*i/4:F2}s",FontSize=11,IsHitTestVisible=false,Width=55,
                TextAlignment=i==0?TextAlignment.Left:i==4?TextAlignment.Right:TextAlignment.Center};
            Canvas.SetLeft(label,13+Width92*i/4-(i==0?0:i==4?55:27.5));Canvas.SetTop(label,130);Graph92.Children.Add(label);
        }
    }
    Pair9? original91;
    Pulse91 foundA=new(0,0,0),foundB=new(0,0,0),gridA=new(0,0,0),gridB=new(0,0,0);
    double ratio91=1,max91;
    Join9? baseline91;
    string? matchedFile;
    static string Label91(Pulse91 p)=>p.Bpm==0?"no pulse":$"{p.Bpm:F2} BPM ({(p.Reliable?"steady":"check")})";
    void Detect91(object? sender,RoutedEventArgs? args)
    {
        BpmA91.Text=foundA.Bpm==0?"":foundA.Bpm.ToString("F2");
        BpmB91.Text=foundB.Bpm==0?"":foundB.Bpm.ToString("F2");
        Recommend94();
        Analysis91.Text=$"Detected   A   {Label91(foundA)}     /     B   {Label91(foundB)}     •     Correct estimates before matching.";
    }
    static double Read91(string text)
    {
        if(!double.TryParse(text.Replace(',','.'),System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,out double result))throw new ArgumentException("Enter the beat rate of each clip first.");
        return Pulse91.Check(result);
    }
    static void Delete91(string? file)
    {
        if(file==null)return;
        try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    Tonality93 keyA93=Tonality93.Unknown,keyB93=Tonality93.Unknown;
    int shift93;
    bool loading93;
    static string Interval93(int d)=>d.ToString("+0;-0;0")+" st";
    void Wire93()
    {
        foreach(var box in new[]{KeyA93,KeyB93}){
            box.Items.Add(Item92("Unknown"));
            for(int i=0;i<24;i++)box.Items.Add(Item92(Harmonic93.Name(i)));
            box.SelectedIndex=0;
            box.SelectionChanged+=(_,_)=>Show93();
        }
        for(int d=-6;d<=6;d++)Steps93.Items.Add(Item92(Interval93(d)));
        Steps93.SelectedIndex=6;
        Steps93.SelectionChanged+=(_,_)=>Show93();
        Show93();
    }
    void ResetKeys93(object? sender,RoutedEventArgs? args)
    {
        loading93=true;
        KeyA93.SelectedIndex=keyA93.Key+1;KeyB93.SelectedIndex=keyB93.Key+1;
        Steps93.SelectedIndex=6+shift93;
        loading93=false;Recommend94();
        Found93.Text=$"Detected   A   {keyA93.Summary}     /     B   {keyB93.Summary}";
        Show93();
    }
    void Show93()
    {
        if(loading93)return;
        int a=KeyA93.SelectedIndex-1,b=KeyB93.SelectedIndex-1,pending=Steps93.SelectedIndex-6;
        int? proposal=Harmonic93.Suggest(a,b,second.Pitch);
        Auto93.IsEnabled=proposal!=null;
        UndoKey93.IsEnabled=shift93!=0;
        Current93.Text="Applied to B   "+Interval93(shift93)+(b<0?"":"   →   "+Harmonic93.Name(Harmonic93.Move(b,shift93)));
        string message=a<0||b<0?"Choose both original keys to get a recommendation, or adjust B manually.":
            Harmonic93.Relationship(a,Harmonic93.Move(b,shift93))+"   •   "+
            (proposal is int d?$"Suggested B   {Interval93(d)}   →   {Harmonic93.Name(Harmonic93.Move(b,d))}":"No close match within ±3 st.");
        if(pending!=shift93&&b>=0&&pending>=-6)message+="   /   Pending   "+Harmonic93.Name(Harmonic93.Move(b,pending));
        Advice93.Text=message;
    }
    async void Match93(object sender,RoutedEventArgs args)
    {
        int a=KeyA93.SelectedIndex-1,b=KeyB93.SelectedIndex-1;
        if(Harmonic93.Suggest(a,b,second.Pitch) is not int d)return;
        if((a==keyA93.Key&&!keyA93.Strong||b==keyB93.Key&&!keyB93.Strong)&&
           MessageBox.Show(this,"The estimated key is uncertain. Check the A and B labels. Preview this match anyway?",
           "Check the key",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        Steps93.SelectedIndex=d+6;
        await Pitch93(d);
    }
    async void Apply93(object sender,RoutedEventArgs args)=>await Pitch93(Steps93.SelectedIndex-6);
    async void Undo93(object sender,RoutedEventArgs args)=>await Pitch93(0);
    async Task Pitch93(int d)
    {
        if(busy||original91==null)return;
        if(d==shift93){
            Steps93.SelectedIndex=6+d;Play9(false,false);return;
        }
        await Rebuild93(d,ratio91,baseline91==null?0:gridA.Bpm,false,true);
    }
    async void Sync91(object sender,RoutedEventArgs args)
    {
        if(original91==null||busy)return;
        try{
            double a=Read91(BpmA91.Text),b=Read91(BpmB91.Text);
            double speed=Pulse91.Ratio(a,b);
            if((!foundA.Reliable||!foundB.Reliable)&&MessageBox.Show(this,
                "The pulse is uncertain. Check both BPM fields. Continue with these values and review the alignment by ear?",
                "Check the beat",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            await Rebuild93(shift93,speed,a,true,false);
        }catch(Exception ex){Monitor96.Report("Transition",ex);Status9.Text=ex.Message;}
    }
    async void Restore91(object sender,RoutedEventArgs args)
    {
        if(baseline91==null||original91==null||busy)return;
        await Rebuild93(shift93,1,0,false,false);
    }
    async Task Rebuild93(int shift,double speed,double target,bool matchBeats,bool listen)
    {
        using var adjustment96=Health96.Job();
        var clean=original91;
        if(clean==null||busy)return;
        string file=Path.Combine(Folder,Guid.NewGuid().ToString("N")+".wav");
        bool ready=false;
        try{
            var clip=Harmonic93.Prepare(second,speed,shift);
            Stop9();raw=false;Flush();Set9(current);
            busy=true;Editor9.IsEnabled=KeepButton.IsEnabled=false;
            Status9.Text="Rendering B from its source and checking beat positions…";
            var token=cancel.Token;
            var result=await Task.Run(async ()=>{
                Pair9 next=clean;
                if(shift!=0||Math.Abs(speed-1)>1e-8){
                    await Remix.Render([clip],file,token);
                    next=new Pair9(Path.Combine(Folder,"A.wav"),file,token);
                }
                var ga=target==0?foundA:next.Analyze91(true,target,token);
                var gb=target==0&&ReferenceEquals(next,clean)?foundB:next.Analyze91(false,target,token);
                return (next,ga,gb);
            },token);
            token.ThrowIfCancellationRequested();
            double limit=Math.Min(max91,Math.Min(result.next.Limit/(double)R,clip.Duration-clip.FadeOut));
            if(limit<.25)throw new ArgumentException("Extend B or shorten its fade first.");
            bool removing=target==0&&baseline91!=null;
            double duration=Math.Min(removing?baseline91!.Seconds:current.Seconds,limit);
            int bpm=removing?baseline91!.Bpm:current.Bpm;
            bool align=target>0&&result.ga.Confidence>.12&&result.gb.Confidence>.12;
            if(align){
                // Preserve the user's manual offset when re-rendering a matched clip.
                double nudge=0;
                if(!matchBeats&&baseline91!=null&&gridA.Confidence>.12&&gridB.Confidence>.12){
                    double period=gridA.Period;
                    nudge=Pulse91.Mod(duration+gridA.Phase-gridB.Phase+period/2,period)-period/2;
                }
                double snapped=Pulse91.Align(duration-nudge,limit,result.ga,result.gb);
                duration=Math.Clamp(snapped+nudge,.25,limit);
            }
            if(matchBeats)bpm=(int)Math.Round(target);
            var updated=result.next.Validate(current with{Seconds=duration,Bpm=bpm});
            if(matchBeats)baseline91??=current;
            if(removing)baseline91=null;
            var previous=matchedFile;
            matchedFile=ReferenceEquals(result.next,clean)?null:file;
            active91=result.next;gridA=result.ga;gridB=result.gb;ratio91=speed;shift93=shift;
            StartHistory91(limit,updated);
            Steps93.SelectedIndex=6+shift93;Show93();
            if(removing)Detect91(null,null);
            Delete91(previous);
            Status9.Text=removing?"Original tempo restored. Pitch setting retained.":
                target>0&&!align?"Tempo applied. Weak beat grid. Align by ear.":"Press My mix to review. Keep applies pitch and tempo to all of B.";
            Recommend94();ready=true;
        }catch(OperationCanceledException){}
        catch(Exception ex){Monitor96.Report("Transition",ex);Status9.Text="Adjustment failed. "+ex.Message;}
        finally{
            if(file!=matchedFile)Delete91(file);
            busy=false;Editor9.IsEnabled=KeepButton.IsEnabled=true;
            if(cancel.IsCancellationRequested)Close();
        }
        if(ready&&listen&&IsVisible)Play9(false,false);
    }
    void StartHistory91(double max,Join9 value)
    {
        changing=true;Duration9.Maximum=max;changing=false;
        edits=new(value);Revert91.IsEnabled=baseline91!=null;
        Set9(value);
    }
    void Earlier91(object sender,RoutedEventArgs args)=>Move91(.01);
    void Later91(object sender,RoutedEventArgs args)=>Move91(-.01);
    void Move91(double delta)
    {
        if(raw){Stop9();raw=false;}
        Choose(current with{Seconds=Math.Clamp(current.Seconds+delta,.25,Duration9.Maximum)});
    }
    void Snap91(object sender,RoutedEventArgs args)
    {
        if(baseline91==null||gridA.Confidence<=.12||gridB.Confidence<=.12){
            Status9.Text="Match clips with a clear pulse first.";return;
        }
        try{Move91(Pulse91.Align(current.Seconds,Duration9.Maximum,gridA,gridB)-current.Seconds);}
        catch(Exception ex){Monitor96.Report("Transition",ex);Status9.Text=ex.Message;}
    }
    void Show91()
    {
        if(baseline91==null){State91.Text="Original tempo   •   Match adjusts the whole B clip.";return;}
        string residual="align by ear";
        if(gridA.Confidence>.12&&gridB.Confidence>.12){
            double t=gridA.Period;
            double error=Pulse91.Mod(gridB.Phase-gridA.Phase-current.Seconds+t/2,t)-t/2;
            residual=$"{(gridA.Reliable&&gridB.Reliable?"grid":"weak grid")} {error*1000:+0;-0;0} ms";
        }
        State91.Text=$"B ×{ratio91:F4}   /   target {gridA.Bpm:F2} BPM   /   {residual}";
    }
    void Lines91(DrawingContext dc,double unit,int start,int end,int len)
    {
        void Mark(Pulse91 pulse,int origin,int left,int right,int y){
            if(pulse.Bpm<=0||pulse.Confidence<=.12)return;
            double step=pulse.Period*R;
            double x=origin+pulse.Phase*R;
            x+=Math.Ceiling((left-x)/step)*step;
            var pen=new Pen(new SolidColorBrush(Color.FromArgb(133,255,255,255)),1);
            for(;x<right;x+=step)dc.DrawLine(pen,new Point(x*unit,y),new Point(x*unit,y+74));
        }
        Mark(raw?foundA:gridA,end,0,end,5);
        Mark(raw?foundB:gridB,start,start,len,86);
    }
    Pair9? active91;
    Pair9? pair=>raw?original91:active91;
    Join9 current=new();
    JoinHistory9 edits=new(new());
    IWavePlayer? device9;
    Audition9? source;
    bool busy,changing,kept,raw,demo;
    int queued,drag;
    double leftEdge,rightEdge,origin,initial,scale;
#if VINYL9
    readonly RemixVinyl vinyl9=new();
    Lane[] covers=[];
#endif
    public TransitionStudio(Region a,Region b)
    {
        first=a;second=b;
        InitializeComponent();
        Wire92();Wire93();Wire94();
        MaxHeight=SystemParameters.WorkArea.Height;
        MaxWidth=SystemParameters.WorkArea.Width;
        NameA.Text="A    /    "+Path.GetFileName(a.File);
        NameB.Text="B    /    "+Path.GetFileName(b.File);
        Preset9.ItemsSource=Styles;
        Preset9.SelectionChanged+=(_,_)=>Changed9();
        foreach(var v in new[]{Duration9,Intensity9,Beat9})v.ValueChanged+=(_,_)=>Changed9();
        Loop9.Checked+=(_,_)=>UpdateLoop();
        Loop9.Unchecked+=(_,_)=>UpdateLoop();
        settle.Tick+=(_,_)=>Flush();
        pulse.Tick+=(_,_)=>Tick9();
        Sections95.SelectionChanged+=(_,evt)=>{
            if(evt.OriginalSource!=Sections95)return;
            if(Sections95.SelectedIndex==2)Draw();
            if(Sections95.SelectedIndex==3)Draw92();
        };
        Wave9.SizeChanged+=(_,_)=>Draw();
        Wave9.IsVisibleChanged+=(_,_)=>{if(Wave9.IsVisible)Draw();};
        Wave9.MouseLeftButtonDown+=(_,e)=>{
            if(pair==null)return;
            EndTrial94();
            double x=e.GetPosition(Wave9).X;
            drag=raw?0:Math.Abs(x-leftEdge)<10?-1:Math.Abs(x-rightEdge)<10?1:0;
            if(drag!=0){
                origin=x;initial=current.Seconds;scale=pair.Length(current.Frames,false)/(double)R/Math.Max(1,Wave9.ActualWidth);
                Wave9.CaptureMouse();
            }else{
                queued=Math.Clamp((int)(x/Math.Max(1,Wave9.ActualWidth)*pair.Length(current.Frames,raw)),0,pair.Length(current.Frames,raw)-1);
                source?.Seek(queued);Tick9();
            }
        };
        Wave9.MouseMove+=(_,e)=>{
            double x=e.GetPosition(Wave9).X;
            if(drag!=0)Duration9.Value=Math.Clamp(initial+drag*(x-origin)*scale,.25,Duration9.Maximum);
            Wave9.Cursor=!raw&&(Math.Abs(x-leftEdge)<10||Math.Abs(x-rightEdge)<10)?Cursors.SizeWE:Cursors.Hand;
        };
        Wave9.LostMouseCapture+=(_,_)=>{drag=0;Flush();};
        Wave9.MouseLeftButtonUp+=(_,_)=>Wave9.ReleaseMouseCapture();
#if VINYL9
        DiscHost.Children.Clear();DiscHost.Children.Add(vinyl9);
#endif
        Loaded+=Prepare;
        Closing+=(_,e)=>{
            if(busy){e.Cancel=true;cancel.Cancel();Status9.Text="Cancelling…";return;}
            Stop9();settle.Stop();
        };
        Closed+=(_,_)=>{
#if VINYL9
            vinyl9.CloseArt();
#endif
            cancel.Dispose();
            if(!kept){try{Directory.Delete(Folder,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
        };
    }
    async void Prepare(object sender,RoutedEventArgs args)
    {
        using var job96=Health96.Job();
        Loaded-=Prepare;busy=true;
        try{
            Directory.CreateDirectory(Folder);
            string a=Path.Combine(Folder,"A.wav"),b=Path.Combine(Folder,"B.wav");
            var token=cancel.Token;
            var prepared=await Task.Run(async ()=>{
                await Preparation95.Prepare(first with{At=0,FadeOut=0},second with{At=0,FadeIn=0},a,b,token);
                var material=new Pair9(a,b,token);
                return (material,ga:material.Analyze91(true,0,token),gb:material.Analyze91(false,0,token),
                    ka:material.Key93(true,token),kb:material.Key93(false,token));
            },token);
            token.ThrowIfCancellationRequested();
            active91=original91=prepared.material;
            keyA93=prepared.ka;keyB93=prepared.kb;ResetKeys93(null,null);
            gridA=foundA=prepared.ga;gridB=foundB=prepared.gb;
            Detect91(null,null);
            double available=max91=Math.Min(prepared.material.Limit/(double)R,Math.Min(first.Duration-first.FadeIn,second.Duration-second.FadeOut));
            if(available<.25)throw new ArgumentException("Shorten the outer fades or extend both clips to leave 0.25 seconds for overlap.");
            Duration9.Maximum=available;
            edits=new(new Join9(Seconds:Math.Min(4,available),Bpm:foundA.Reliable?(int)Math.Round(foundA.Bpm):120));
            Editor9.IsEnabled=KeepButton.IsEnabled=true;
            Set9(edits.Current);
            ready94=true;Recommend94();
            Status9.Text="Choose Preview idea or open How to mix for an exercise.";
        }catch(OperationCanceledException){}
        catch(Exception ex){Monitor96.Report("Transition",ex);Status9.Text="Preparation failed. "+ex.Message;}
        finally{busy=false;if(cancel.IsCancellationRequested)Close();}
    }
    void Changed9()
    {
        if(changing||pair==null||Preset9.SelectedIndex<0)return;
        Set9(current with{Style=Preset9.SelectedIndex,Seconds=Duration9.Value,Amount=Intensity9.Value/100,Bpm=(int)Math.Round(Beat9.Value)});
        settle.Stop();settle.Start();
    }
    void Set9(Join9 s)
    {
        if(pair==null)return;
        EndTrial94();
        changing=true;
        try{
            current=pair.Validate(s);
            Preset9.SelectedIndex=s.Style;Duration9.Value=s.Seconds;Beat9.Value=s.Bpm;Intensity9.Value=s.Amount*100;
            Strength9.Text=$"Intensity   {s.Amount:P0}";Length9.Text=$"Overlap   {s.Seconds:F2} s";Tempo9.Text=$"FX BPM   {s.Bpm}";
            Hint9.Text=Hints[s.Style];Show91();
            Undo9.IsEnabled=edits.Back||edits.Current!=s;
            Redo9.IsEnabled=edits.Forward&&edits.Current==s;
            if(source!=null){source.Settings=s;if(demo)Status9.Text="Live preview at your settings.";demo=false;}
            queued=Math.Min(queued,pair.Length(s.Frames,raw)-1);
#if VINYL9
            double overlap=raw?0:s.Seconds;
            covers=[new Lane(first with{At=0,FadeOut=overlap}),new Lane(second with{At=first.Duration-overlap,FadeIn=overlap,Tempo=second.Tempo*(raw?1:ratio91),Pitch=second.Pitch+(raw?0:shift93)})];
#endif
            if(held92<0)Draw();
            Draw92();Tick9();
        }finally{changing=false;}
    }
    void Flush(){
        settle.Stop();edits.Add(current);Undo9.IsEnabled=edits.Back;Redo9.IsEnabled=edits.Forward;
    }
    void Choose(Join9 s){
        Flush();s=s with{Seconds=Math.Min(s.Seconds,Duration9.Maximum)};edits.Add(s);Set9(s);
    }
    void UndoClick(object s,RoutedEventArgs e){Flush();Set9(edits.Step(-1));}
    void RedoClick(object s,RoutedEventArgs e){Flush();Set9(edits.Step(1));}
    void Four(object s,RoutedEventArgs e)=>Choose(current with{Seconds=240.0/current.Bpm});
    void Eight(object s,RoutedEventArgs e)=>Choose(current with{Seconds=480.0/current.Bpm});
    void Reset9(object s,RoutedEventArgs e)=>Choose(new());
    void Store(object s,RoutedEventArgs e)
    {
        try{
            var d=new SaveFileDialog{Filter="LoopDesk transition|*.ldtransition",DefaultExt=".ldtransition",FileName=Styles[current.Style]};
            if(d.ShowDialog(this)!=true)return;
            string temp=d.FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllText(temp,current.Encode());File.Move(temp,d.FileName,true);}
            finally{if(File.Exists(temp))File.Delete(temp);}
            Status9.Text="Saved "+Path.GetFileName(d.FileName);
        }catch(Exception ex){Monitor96.Report("Transition",ex);Status9.Text=ex.Message;}
    }
    void Recall(object s,RoutedEventArgs e)
    {
        try{
            var d=new OpenFileDialog{Filter="LoopDesk transition|*.ldtransition"};
            if(d.ShowDialog(this)!=true)return;
            if(new FileInfo(d.FileName).Length>98304)throw new InvalidDataException("Preset too large.");
            var value=Join9.Decode(File.ReadAllText(d.FileName));
            Choose(value);Status9.Text=value==current?"Preset loaded.":"Duration shortened to the available audio.";
        }catch(Exception ex){Monitor96.Report("Transition",ex);Status9.Text="Cannot read preset. "+ex.Message;}
    }
    (Pair9 Material,int Frames,bool Raw,double Width,Pulse91 A,Pulse91 B)? waveStamp95;
    void Draw()
    {
        if(pair==null||Wave9.ActualWidth<2||Sections95.SelectedIndex!=2)return;
        var stamp95=(pair,Display94.Frames,raw,Wave9.ActualWidth,gridA,gridB);
        if(waveStamp95.HasValue&&waveStamp95.Value.Equals(stamp95)&&Wave9.Children.Count!=0)return;
        waveStamp95=stamp95;
        Wave9.Children.Clear();
        int n=Display94.Frames,pre=pair.Before(n),len=pair.Length(n,raw),start=pre+(raw?n:0),end=pre+n;
        double unit=Wave9.ActualWidth/len;
        leftEdge=start*unit;rightEdge=end*unit;
        var visual=new DrawingGroup();
        using(var dc=visual.Open()){
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(42,151,123,255)),null,new Rect(leftEdge,0,rightEdge-leftEdge,166));
            void Trace(bool top,int lo,int hi,Color color){
                var pen=new Pen(new SolidColorBrush(color),1.45);
                int step=Math.Max(1,(int)Math.Ceiling(2/unit));
                double y=top?43:123;
                for(int f=lo;f<hi;f+=step){
                    int rel=f-(top?end:start);
                    double height=1+36*pair.Peak(top,rel,rel+Math.Min(step,hi-f));
                    dc.DrawLine(pen,new Point(f*unit,y-height),new Point(f*unit,y+height));
                }
            }
            Trace(true,0,end,Color.FromRgb(112,225,205));Trace(false,start,len,Color.FromRgb(181,154,255));
            Lines91(dc,unit,start,end,len);
            foreach(double x in new[]{leftEdge,rightEdge}){
                dc.DrawLine(new Pen(Brushes.Gold,2),new Point(x,0),new Point(x,166));
                dc.DrawEllipse(Brushes.Gold,null,new Point(x,83),5,5);
            }
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,Wave9.ActualWidth,166));
        }
        visual.Freeze();
        Wave9.Children.Add(new Image{Source=new DrawingImage(visual),Width=Wave9.ActualWidth,Height=166,Stretch=Stretch.Fill});
        Range9.Text=raw?"Original cut   /   A then B, no overlap. Play My mix to edit the gold edges.":
            $"B starts at {first.End-Display94.Seconds:F2} s   •   A ends at {first.End:F2} s   •   Joined length {pair.Total(n)/(double)R:F2} s";
    }
    void Tick9()
    {
        if(pair==null)return;
        int p=source?.Position??queued,len=pair.Length(Display94.Frames,raw);
        Canvas.SetLeft(Head9,Wave9.ActualWidth*Math.Min(1,p/(double)len));
        int progress=p-pair.Before(Display94.Frames);
        Needle92.Visibility=trial94==null&&!raw&&progress>=0&&progress<Display94.Frames?Visibility.Visible:Visibility.Collapsed;
        Canvas.SetLeft(Needle92,13+Width92*Math.Clamp(progress/(double)Display94.Frames,0,1));
        Clock9.Text=$"{(trial94!=null?"TRY":raw?"CUT":demo?"DEMO":"MIX")}   {p/(double)R:F1} / {len/(double)R:F1} s";
        if(source==null)return;
#if VINYL9
        vinyl9.MeterTick();
        vinyl9.UpdateCover(covers,first.Duration+(p-pair.Before(Display94.Frames)-(raw?0:Display94.Frames))/(double)R);
#else
        Spin.Angle=(p*180.0/R)%360;
#endif
    }
    void UpdateLoop(){if(source!=null)source.Repeat=Loop9.IsChecked==true;}
    void Stop9()
    {
        pulse.Stop();
        var old=device9;device9=null;source=null;queued=0;demo=false;
        try{try{old?.Stop();}finally{old?.Dispose();}}catch(Exception ex){Monitor96.Report("Transition",ex);Status9.Text=ex.Message;}
#if VINYL9
        vinyl9.SetState(0);
#endif
        if(trial94!=null){
            trial94=null;KeepButton.IsEnabled=!busy;Draw();Tick9();
        }
    }
    void Play9(bool originalCut,bool example,Join9? preview=null)
    {
        if(pair==null)return;
        int seek=source==null&&raw==originalCut&&!example&&preview==null?queued:0;
        Stop9();raw=originalCut;
        try{
            Set9(current);
            demo=example;
            if(preview!=null){
                trial94=pair.Validate(preview);KeepButton.IsEnabled=false;
#if VINYL9
                covers=[new Lane(first with{At=0,FadeOut=preview.Seconds}),new Lane(second with{At=first.Duration-preview.Seconds,FadeIn=preview.Seconds,Tempo=second.Tempo*ratio91,Pitch=second.Pitch+shift93})];
#endif
                Draw();Tick9();
            }
            source=new(pair,example?current with{Amount=1}:Display94,raw);
            source.Seek(seek);UpdateLoop();
            ISampleProvider audio=source;
#if VINYL9
            audio=vinyl9.Connect(source);
            vinyl9.SetState(1);
#endif
            var output=new WasapiPlayerBuilder().Build();
            device9=output;output.Init(audio.ToWaveProvider());
            output.PlaybackStopped+=(_,args)=>Dispatcher.InvokeAsync(()=>{
                if(device9!=output)return;
                Stop9();Tick9();Status9.Text=args.Exception?.Message??"Preview finished.";
            });
            output.Play();pulse.Start();
            Status9.Text=trial94!=null?"Preview only. Use suggestion or Load example to edit. Stop restores your view.":demo?"Example at 100%. Move any control to hear your settings.":raw?"Original cut. Press My mix to compare.":"Live preview. Move intensity while listening.";
        }catch(Exception ex){Monitor96.Report("Transition preview",ex);Stop9();Status9.Text="Playback unavailable. "+ex.Message;}
    }
    void PlayWet(object s,RoutedEventArgs e)=>Play9(false,false);
    void PlayRaw(object s,RoutedEventArgs e)=>Play9(true,false);
    void Example(object s,RoutedEventArgs e)=>Play9(false,true);
    void Halt(object s,RoutedEventArgs e){Stop9();raw=false;Set9(current);Status9.Text="Stopped.";}
    void ExitStudio(object s,RoutedEventArgs e)=>Close();
    async void Keep(object s,RoutedEventArgs e)
    {
        using var commit96=Health96.Job();
        var material=active91;
        if(material==null||busy)return;
        Stop9();
        var settings=current;
        if(first.At+material.Total(settings.Frames)/(double)R>7200){Status9.Text="Shorten the arrangement to two hours.";return;}
        busy=true;Editor9.IsEnabled=KeepButton.IsEnabled=false;Status9.Text="Writing the selected settings…";
        try{
            await Task.Run(()=>material.Write(ResultFile,settings,cancel.Token));
            cancel.Token.ThrowIfCancellationRequested();
            foreach(string f in new[]{"A.wav","B.wav"})Delete91(Path.Combine(Folder,f));
            Delete91(matchedFile);
            kept=true;
        }catch(OperationCanceledException){}
        catch(Exception ex){
            Status9.Text="Could not join. Close and reopen this pair. "+ex.Message;
        }finally{busy=false;}
        if(kept)DialogResult=true;
        else if(cancel.IsCancellationRequested)Close();
    }
    sealed record Lesson94(string Title,string Reason,string Practice,string Listen,string Fix,int Style,double Seconds,double Strength,int Lane=-1);
    static readonly Lesson94[] Lessons94=[
        new("Start with a clean handoff",
            "An overlap lets the ending of A and the start of B play together.",
            "In Remix, trim both clips to useful audio. Put A above B and select A. For practice, use two ten-second clips. Compare Original cut with Hear example. A two-second overlap gives 18 seconds in total.",
            "Can you follow the rhythm across the join without a sudden jump in volume?",
            "If two singers compete, finish the first vocal before the next starts. Try a shorter overlap or an instrumental intro.",0,2,1),
        new("Read the recommendations",
            "A suggestion is a starting point. Your ears decide which song should lead.",
            "Compare Balanced with Build energy. Select the first and third ideas and play each. Choose Use suggestion for the one you prefer. The example here is a gentle sweep for comparison. Energy combines average level, sudden attacks and bass over up to 12 seconds at each edge.",
            "Which version makes it easiest to hear B arrive? A high score can simply mean a louder recording.",
            "If one clip dominates, reduce its gain in Remix and reopen the pair. Suggestions respect your curves, so check Bypass if a fade sounds unexpected.",4,3,.65),
        new("Count beats and phrases",
            "Tempo is the speed of the beat. A phrase is a musical thought that spans several beats.",
            "Count 1, 2, 3, 4 twice. At 120 BPM that takes four seconds. Trim B to a strong first beat and start it where A begins its last eight beats. Use 8 beats in the editor for your actual FX BPM.",
            "Does the next section start on the expected count of one?",
            "If every kick lines up but the chorus feels late, move the source trim by a full bar. Beat markers do not identify the start of a phrase.",0,4,.9),
        new("Beatmatch and stop drift",
            "Matching speed prevents two steady beats from gradually pulling apart.",
            "For A at 120 BPM and B at 110, Match B to A makes B about 9.1% faster. Check a displayed 60 against a possible 120 before matching. Use Snap beats, then B earlier or B later in 10 ms steps. This example adds a short rhythmic stutter after you match.",
            "One solid kick should replace a double tap. Check both ends of the overlap.",
            "A constant gap needs a nudge. A widening gap needs a better BPM estimate. For live drumming, shorten the join. Unmatch restores the original tempo.",8,2,.5),
        new("Swap the bass",
            "Two deep kicks at once can overwhelm the mix. Bass swap trades the low end near the centre.",
            "Choose two steady passages. Match their beats, load this example and loop it. Start at 85% intensity. Compare with Smooth power at the same duration.",
            "Does the bass move from one song to the other without a boom or a hollow gap?",
            "If the centre still booms, draw a small dip on EQ · Bass. If it sounds thin, ease the dip and check timing.",1,4,.85),
        new("Choose compatible keys",
            "Keys describe the tonal centre. On the wheel, 8B is C major, 8A is A minor and 9B is G major.",
            "Check the detected keys. Matching numbers with opposite letters are relatives. Adjacent numbers with the same letter are neighbors. Match key previews a small shift on B. Try the longer blend here after checking the match.",
            "Do held notes fit together? If voices sound strained, compare with Reset pitch.",
            "A compatible key cannot guarantee every chord fits. If the tune changes key near the join, shorten the melodic overlap or use Silence drop.",0,5,.95),
        new("Bridge a large tempo jump",
            "A short pause can sound more deliberate than stretching a song too far.",
            "Moving B from 90 to 128 BPM would require about 42% more speed, beyond the 20% limit. Leave the tempo alone. Trim A to a final accent, cue B at a clear entrance and compare Silence drop with Vinyl stop.",
            "Does the first beat of B sound intentional after the pause?",
            "If the pause resembles a playback fault, shorten it. With a busy vocal, try Echo out on the last word instead.",11,1,1),
        new("Make room with an echo",
            "A fading repeat can carry the last syllable into a quieter introduction.",
            "Check FX BPM against A. Load Echo out, then lower intensity until the first repeat is audible but the next vocal stays clear. Compare with Reverb wash for a softer, less rhythmic tail.",
            "Can you still understand the first word of B?",
            "If repeated words distract, reduce the intensity. A very short overlap may end before the first delayed tap.",2,3,.65),
        new("Draw a filter sweep",
            "A low-pass filter softens treble. Raising its cutoff gradually reveals the detail.",
            "Load example, select Filter · Low-pass under Automation and drag the middle point. Click to add a point. Right-click an interior point to remove it. Compare with Bypass, then enable curves again.",
            "Listen for the hi-hats becoming clearer as B arrives.",
            "If the whole join sounds muffled, raise the middle point. Bypass affects the saved audio too.",4,4,.6,7),
        new("Build into a drop",
            "An increase in energy feels stronger if the preceding moment leaves some space.",
            "Try a quieter verse into a loud chorus. Load this Riser example with a Mix · Volume dip. Compare Beat drop for a sharper entrance or Reverse lift for a swelling lead-in. Drum fill works best on a steady grid.",
            "Can you hear the chorus arrive without losing the last words of A?",
            "Move the dip earlier if it hides B. Reduce the riser if the build masks the melody. A louder mix is not always a better one.",10,4,.7,2),
        new("Check and save the mix",
            "A final pass catches small timing and level problems that looping can hide.",
            "Turn Loop off. Compare Original cut, this short room example and My mix at the same listening volume. Save preset to keep your curves. Save a separate editable Remix project before joining. Keep joined clip prints A and B into one WAV.",
            "Listen once in the full arrangement with other tracks playing, then export WAV or MP3 and reopen the export.",
            "If the balance changes, Undo in Remix before closing. The studio auditions only the pair. Song-specific pitch and tempo matches are not stored in an effect preset.",3,2.5,.45)
    ];
    Advice94? advice94;
    Join9? trial94;
    Join9 Display94=>trial94??current;
    bool building94,ready94;
    void Wire94()
    {
        foreach(string title in new[]{"Balanced","Gentle blend","Build energy","Sharp contrast"})Goal94.Items.Add(Item92(title));
        Goal94.SelectedIndex=0;
        for(int i=0;i<Lessons94.Length;i++)Topic94.Items.Add(Item92($"{i+1:00}   {Lessons94[i].Title}"));
        Topic94.SelectedIndex=0;
        Manual94.Text=Reference94+"\n\nListen for these details in the 12 presets\n\n"+
            string.Join("\n\n",Styles.Select((name,i)=>name+"   /   "+Hints[i]));
        Goal94.SelectionChanged+=(_,_)=>Recommend94();
        Picks94.SelectionChanged+=(_,_)=>{if(!building94){EndTrial94();Describe94();}};
        Topic94.SelectionChanged+=(_,_)=>{EndTrial94();LessonText94();};
        KeyA93.SelectionChanged+=(_,_)=>Recommend94();
        KeyB93.SelectionChanged+=(_,_)=>Recommend94();
        BpmA91.LostKeyboardFocus+=(_,_)=>Recommend94();
        BpmB91.LostKeyboardFocus+=(_,_)=>Recommend94();
        LessonText94();
    }
    void EndTrial94(){
        if(trial94!=null){Stop9();Tick9();Status9.Text="Preview ended. Your settings are unchanged.";}
    }
    static double Rate94(string text){
        if(double.TryParse(text.Replace(',','.'),System.Globalization.NumberStyles.Float,
          System.Globalization.CultureInfo.InvariantCulture,out double value)&&value is >=40 and <=220)return value;
        return 0;
    }
    void Refresh94(object s,RoutedEventArgs e)=>Recommend94();
    void Recommend94()
    {
        var pair94=active91;
        if(!ready94||pair94==null||loading93||Goal94.SelectedIndex<0)return;
        EndTrial94();
        bool matched=baseline91!=null;
        double a=matched?gridA.Bpm:Rate94(BpmA91.Text),b=matched?gridB.Bpm:Rate94(BpmB91.Text);
        bool pulse=matched?gridA.Reliable&&gridB.Reliable:
            (foundA.Reliable||Math.Abs(a-foundA.Bpm)>.01)&&(foundB.Reliable||Math.Abs(b-foundB.Bpm)>.01);
        int ka=KeyA93.SelectedIndex-1,kb=KeyB93.SelectedIndex-1;
        bool trusted=(keyA93.Strong||ka!=keyA93.Key)&&(keyB93.Strong||kb!=keyB93.Key);
        if(kb>=0)kb=Harmonic93.Move(kb,shift93);
        advice94=Mixer94.Rank(pair94.Out94,pair94.In94,a,b,pulse,ka,kb,trusted,Goal94.SelectedIndex,Duration9.Maximum,current.Bpm);
        Summary94.Text=advice94.Summary;
        AdviceText94.Text=advice94.Action;
        building94=true;
        try{
            Picks94.Items.Clear();
            for(int i=0;i<advice94.Picks.Length;i++){
                var pick=advice94.Picks[i];
                var fitted=Fit94(pick.Settings);
                advice94.Picks[i]=pick with{Settings=fitted};
                Picks94.Items.Add(Item92($"{i+1}   {Styles[fitted.Style]}    {fitted.Seconds:F2} s    {fitted.Amount:P0}"));
            }
            Picks94.SelectedIndex=0;
        }finally{building94=false;}
        Describe94();LessonText94();
    }
    Join9 Fit94(Join9 settings)
    {
        double length=Math.Min(settings.Seconds,Duration9.Maximum);
        if(baseline91!=null&&gridA.Reliable&&gridB.Reliable){
            try{length=Pulse91.Align(length,Duration9.Maximum,gridA,gridB);}
            catch(ArgumentException){ /* A very short pair may not fit an aligned beat. */ }
        }
        return settings with{Seconds=Math.Clamp(length,.25,Duration9.Maximum)};
    }
    Pick94? Selected94=>advice94!=null&&Picks94.SelectedIndex is >=0 and <3?advice94.Picks[Picks94.SelectedIndex]:null;
    void Describe94()
    {
        if(Selected94 is not {} pick)return;
        Why94.Text=pick.Why+$"   FX BPM {pick.Settings.Bpm}.";
        CurveNote94.Text="Suggestions retain your curves and current pitch and tempo. Preview ideas first. Use suggestion changes settings in one undoable step.";
    }
    void Try94(object s,RoutedEventArgs e){
        if(Selected94 is {} pick)Play9(false,false,pick.Settings with{Curves=current.Curves});
    }
    void LoadSettings94(Join9 settings){
        Stop9();raw=false;Choose(settings);
        Status9.Text=$"Loaded {Styles[settings.Style]}. Press My mix to listen, or Undo to restore your edit.";
    }
    void Apply94(object s,RoutedEventArgs e){
        if(Selected94 is {} pick)LoadSettings94(pick.Settings with{Curves=current.Curves});
    }
    Lesson94 LessonNow94=>Lessons94[Math.Max(0,Topic94.SelectedIndex)];
    Join9 ExampleSettings94(){
        var lesson=LessonNow94;
        var curves=Automation92.Empty;
        if(lesson.Lane==7)curves=curves.Change(7,new Curve92(1,new Knot92(0,.14),new Knot92(.55,.56),new Knot92(1,1)));
        if(lesson.Lane==2)curves=curves.Change(2,new Curve92(1,new Knot92(0,1),new Knot92(.62,.62),new Knot92(.82,1),new Knot92(1,1)));
        return new Join9(lesson.Style,Math.Min(lesson.Seconds,Duration9.Maximum),lesson.Strength,current.Bpm){Curves=curves};
    }
    void LessonText94(){
        var lesson=LessonNow94;var demo94=ExampleSettings94();
        Reason94.Text=lesson.Reason;
        Practice94.Text=lesson.Practice;
        Recipe94.Text=$"Your clips   /   {Styles[lesson.Style]}    {demo94.Seconds:F2} s    {lesson.Strength:P0}"+
            (demo94.Seconds<lesson.Seconds?"   •   Shortened for this pair":"")+(lesson.Lane>=0?"   •   "+Names92[lesson.Lane]:"");
        ListenFor94.Text="Listen for this   /   "+lesson.Listen;
        Repair94.Text="Try this   /   "+lesson.Fix;
    }
    void Guide(object s,RoutedEventArgs e){
        Sections95.SelectedIndex=4;LessonText94();
        School94.UpdateLayout();School94.BringIntoView();
    }
    void Hide94(object s,RoutedEventArgs e){EndTrial94();Sections95.SelectedIndex=0;}
    void Back94(object s,RoutedEventArgs e)=>Topic94.SelectedIndex=Math.Max(0,Topic94.SelectedIndex-1);
    void Next94(object s,RoutedEventArgs e)=>Topic94.SelectedIndex=Math.Min(Lessons94.Length-1,Topic94.SelectedIndex+1);
    void Listen94(object s,RoutedEventArgs e)=>Play9(false,false,ExampleSettings94());
    void Load94(object s,RoutedEventArgs e){
        LoadSettings94(ExampleSettings94());
        if(LessonNow94.Lane>=0)Lane92.SelectedIndex=LessonNow94.Lane;
        Sections95.SelectedIndex=LessonNow94.Lane>=0?3:2;
    }
    const string Reference94=
        "1   Listen to Original cut. A plays to the end, then B starts. Trim in Remix first to avoid two overlapping vocals.\n\n"+
        "2   Choose Smooth power and press My mix. Drag a gold edge. A longer fade brings B in earlier. Click a waveform to seek. Loop repeats only the preview.\n\n"+
        "3   Choose a style and Hear example. This uses your clips at 100%. Press My mix for your own intensity. Zero gives a linear crossfade. The soft limiter controls loud peaks inside the overlap.\n\n"+
        "4   Check the BPM boxes. A uses its last 27 seconds and B its first 27 seconds, or less for shorter clips. White lines estimate beats. Correct half or double tempos. Match B to A stretches all of B with pitch preservation and moves its start to line up the grids. Original cut uses the original tempo.\n\n5   Check the kicks by ear. Nudge B in 10 ms steps. Snap beats restores grid timing after you change duration. FX BPM only controls effects. Unmatch removes matching. Matching starts a fresh settings history. Presets store effect settings and curves.\n\n6   Try Automation. Pick Mix · Volume and click Dip, then play My mix. Drag the middle point up to soften the dip. Click to add points and right-click inside points to remove them. Undo restores the previous edit.\n\n7   Choose Filter · Low-pass and click Rise. Listen as the mix brightens. Bypass compares all curves on or off and also changes the joined WAV. The first and last 5 ms blend into the source. Save preset before Keep to reuse your curves. Matching and audio stay outside the preset.\n\n"+
        "8   Harmonic mix estimates the end of A and the start of B. Check uncertain keys by ear. A and B in the wheel codes mean minor and major. Same number with opposite letters gives relative keys. Adjacent numbers with one letter are neighbors.\n\n"+
        "9   Match key previews a small compatible shift of B. The two key menus describe the original clips. For a manual shift choose semitones and Apply pitch. This affects all of B. Reset pitch retains tempo. Changing pitch starts a new undo history. The preset saves curves, not song-specific pitch and tempo matches.\n\n"+
        "Keep joined clip prints your current settings, even during Original or Example. B moves and both rows become a single WAV. Other rows stay put. Undo in Remix restores the rows during this session. Save a separate project before joining to keep an editable version.";
}