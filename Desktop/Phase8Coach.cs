using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using LoopDesk.Audio;
namespace LoopDesk;

internal sealed class PracticeRing(FrameworkElement target,Rect? box,bool remove):Adorner(target)
{
    protected override void OnRender(DrawingContext dc){
        Rect r=box??new Rect(AdornedElement.RenderSize);
        if(r.Width<3||r.Height<3)return;
        r.Inflate(-1,-1);
        var ink=remove?Brushes.OrangeRed:Brushes.Gold;
        dc.DrawRoundedRectangle(null,new Pen(Brushes.Black,4),r,4,4);
        dc.DrawRoundedRectangle(null,new Pen(ink,2),r,4,4);
    }
}
internal sealed class PracticeCoach
{
    readonly TextBlock caption=StudioEight.Text("",14,"Accent",true);
    readonly DockPanel strip=new(){Margin=new Thickness(12,2,8,3)};
    readonly DispatcherTimer clock=new(){Interval=TimeSpan.FromMilliseconds(150)};
    readonly List<FrameworkElement> advanced=new();

    readonly string course;
    readonly Button toggle;
    bool compact;
    AdornerLayer? layer;PracticeRing? ring;
    FrameworkElement? previous;Rect? lastBox;bool oldRemove;
    public string Message=>caption.Text;
    public static void Prepare(Window owner,Action start){
        var original=(FrameworkElement)owner.Content;owner.Content=null;
        var panel=new DockPanel();
        panel.Children.Add(new AdornerDecorator{Child=original});owner.Content=panel;
        void Ready(object sender,RoutedEventArgs args){owner.Loaded-=Ready;start();}
        owner.Loaded+=Ready;
    }
    public PracticeCoach(Window owner,string courseId,Action<PracticeCoach> check){
        course=courseId;
        var root=(DockPanel)owner.Content;
        var original=(FrameworkElement)((AdornerDecorator)root.Children[0]).Child;
        var all=Walk(original).ToArray();
        foreach(var x in all){
            string label=x switch{Button b=>b.Content as string??"",TextBlock t=>t.Text.Trim(),_=>""};
            if(x.Name is "ProgramField" or "Inputs" or "StepIn" or "ChainBox" or "ChainText" or "SwingBox" ||
               label is "Load SF2" or "Program" or "MIDI in" or "Import MIDI" or "Export MIDI" or "Quantize" or "Swing" or "Randomize" or "Refresh")
                advanced.Add(x);
        }
        if(owner is BeatWindow && owner.FindName("PadName") is FrameworkElement pad){
            for(FrameworkElement? p=pad;p!=null;p=p.Parent as FrameworkElement)
                if(p is Border){advanced.Add(p);break;}
        }

        strip.Background=StudioEight.Ink("Panel");
        DockPanel.SetDock(strip,Dock.Top);root.Children.Insert(0,strip);
        toggle=StudioEight.Link("More tools","Show or hide advanced controls in this window",()=>Simplify(!compact));
        Right(toggle); if(course!="")Right(StudioEight.Link("Listen","Hear the target or compare your work",()=>StudioGuide.OpenExample89(owner,owner is BeatWindow?"BeatWindow":course=="chord"?"FirstChord89":"PianoWindow")));
        Right(StudioEight.Link("Help","Read the matching lesson",()=>StudioEight.Help(owner,owner is BeatWindow?"BeatWindow":course=="chord"?"Harmony":"PianoWindow")));
        if(course!=""){
            var end=StudioEight.Link("End guide","Keep editing your work without hints",()=>{Stop();strip.Visibility=Visibility.Collapsed;Simplify(false);});
            Right(end);
        }
        caption.Margin=new Thickness(10,3,10,3);caption.VerticalAlignment=VerticalAlignment.Center;strip.Children.Add(caption);
        Simplify(StudioEight.Beginner||course!="");
        if(course==""){
            caption.Text=owner is BeatWindow?"Click a square to add a drum hit. Play loop repeats your pattern.":"Click a row to draw a note. Drag the right edge to hold it longer.";
            if(!compact)strip.Visibility=Visibility.Collapsed;
        }else{
            caption.Text="Preparing guided practice…";
            clock.Tick+=(_,_)=>{if(owner.IsActive)check(this);};if(!StudioEight.Testing)clock.Start();
        }
        owner.Closed+=(_,_)=>Stop();
    }
    void Right(Button b){DockPanel.SetDock(b,Dock.Right);strip.Children.Add(b);}
    void Simplify(bool value){
        compact=value;
        foreach(var x in advanced)x.Visibility=value?Visibility.Collapsed:Visibility.Visible;
        toggle.Content=value?"More tools":"Fewer tools";
    }
    static IEnumerable<FrameworkElement> Walk(FrameworkElement root){
        yield return root;
        if(root is Control && root is not ContentControl)yield break;
        foreach(var item in LogicalTreeHelper.GetChildren(root).OfType<FrameworkElement>())
            foreach(var child in Walk(item))yield return child;
    }
    public static Button? PlayKey(Window w)=>Walk((FrameworkElement)w.Content).OfType<Button>().FirstOrDefault(b=>b.Content as string=="Play");
    public void Hint(string text,FrameworkElement? target=null,Rect? box=null,bool remove=false){
        if(caption.Text!=text)caption.Text=text;
        if(target==previous&&box==lastBox&&oldRemove==remove&&(target==null||ring!=null))return;
        Clear();previous=target;lastBox=box;oldRemove=remove;
        if(target==null||!target.IsVisible)return;
        layer=AdornerLayer.GetAdornerLayer(target);if(layer==null)return;
        ring=new PracticeRing(target,box,remove){IsHitTestVisible=false};
        layer.Add(ring);if(box==null)target.BringIntoView();
    }
    void Clear(){if(ring!=null)layer?.Remove(ring);ring=null;previous=null;}
    void Stop(){clock.Stop();Clear();}
    public void Finish(string text){
        Stop();StudioEight.Save(course+".done");
        caption.Text="✓  "+text+(StudioEight.Temporary?"  Progress could not be saved.":"");
    }
}
public partial class BeatWindow
{
    internal bool Practice8{get;set;}
    public void CheckPracticeUI8(){
        if(!StudioEight.Testing)throw new InvalidOperationException();
        var hint=new PracticeCoach(this,"beat",CheckBeats8);CheckBeats8(hint);
        BpmBox.Text="100";CheckBeats8(hint);
        if(!hint.Message.Contains("Kick"))throw new Exception("Kick prompt missing.");
        foreach(var (row,col) in MusicPractice.Drums){
            Matrix.Children.OfType<Button>().Single(x=>Grid.GetRow(x)==row+1&&Grid.GetColumn(x)==col)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            CheckBeats8(hint);
        }
        if(!hint.Message.Contains("Play loop"))throw new Exception("Drum grid did not advance.");
        if(Matrix.Children.OfType<Button>().Count()<128)throw new InvalidOperationException("Missing beat buttons.");
    }
    private void CoachBeats8(){
        if(!Practice8&&!StudioEight.Beginner)return;
        _=new PracticeCoach(this,Practice8?"beat":"",CheckBeats8);
    }
    private void CheckBeats8(PracticeCoach c){
        if(project.Active!=0){c.Hint("Choose pattern A to return to the practice bar.",Banks);return;}
        if(ChainBox.IsChecked==true){c.Hint("Choose More tools and turn Chain off for this exercise.",ChainBox);return;}
        if(Pattern.Length!=16){c.Hint("Choose 16 steps. Four steps make one beat.",SizeBox);return;}
        if(!int.TryParse(BpmBox.Text,out int tempo)||tempo!=100){c.Hint("Set BPM to 100. This sets the speed of the pulse.",BpmBox);return;}
        if(MusicPractice.CheckBeat(Pattern) is {} goal){
            var key=Matrix.Children.OfType<Button>().FirstOrDefault(b=>Grid.GetRow(b)==goal.Row+1&&Grid.GetColumn(b)==goal.Step);
            c.Hint(goal.Prompt,key,null,goal.Remove);return;
        }
        if(engine!=null&&timer.IsEnabled&&!paused&&project.Bpm==100){
            c.Finish("Beat complete. Count four pulses. Stop, then use Save beat to keep it.");return;
        }
        c.Hint(device==null?"Press Play loop to hear your rhythm.":"Stop and restart playback with the new tempo.",PlayButton);
    }
}
public partial class PianoWindow
{
    internal string Practice8{get;set;}="";
    public void CheckPracticeUI8(){
        if(!StudioEight.Testing)throw new InvalidOperationException();
        var hint=new PracticeCoach(this,"melody",CheckPiano8);CheckPiano8(hint);
        TempoField.Text="100";BarsField.Text="1";Snap.SelectedIndex=1;
        Roll.Measure(new Size(760,410));Roll.Arrange(new Rect(0,0,760,410));
        foreach(string id in new[]{"melody","chord"}){
            Practice8=id;Roll.Notes=[];CheckPiano8(hint);
            if(!hint.Message.Contains("C4"))throw new Exception("First pitch prompt missing.");
            foreach(var (key,tick) in MusicPractice.Targets(id=="chord")){
                Roll.Notes=Roll.Notes.Append(new RollNote(key,tick,480,88)).ToArray();CheckPiano8(hint);
            }
            if(!hint.Message.Contains("Press Play"))throw new Exception("Piano grid did not advance.");
        }
        if(Snap.Items.Count<2||ChordBox.Items.Count==0)throw new InvalidOperationException("Missing roll controls.");
    }
    private void CoachPiano8(){
        if(Practice8==""&&!StudioEight.Beginner)return;
        _=new PracticeCoach(this,Practice8,CheckPiano8);
    }
    private void CheckPiano8(PracticeCoach c){
        if(!int.TryParse(TempoField.Text,out int t)||t!=100){c.Hint("Type 100 in BPM to match the drum exercise.",TempoField);return;}
        if(!int.TryParse(BarsField.Text,out int bars)||bars!=1){c.Hint("Set Bars to 1 for a short four-beat exercise.",BarsField);return;}
        if(Snap.SelectedIndex!=1){c.Hint("Choose Grid 1/4. Each click will make a one-beat note.",Snap);return;}
        if(ChordBox.SelectedIndex!=0){c.Hint("Choose Note under Chord so you can place individual notes.",ChordBox);return;}
        bool chord=Practice8=="chord";
        if(MusicPractice.CheckRoll(Roll.Notes,chord) is {} goal){
            if(Roll.ActualHeight<RollView.Header+RollView.Row+2){c.Hint("Maximize this window to reveal the grid.");return;}
            double y=RollView.Header+(Roll.Highest-goal.Row)*RollView.Row;
            if(y<RollView.Header||y+RollView.Row>Roll.ActualHeight){
                Vertical.Value=Math.Max(0,127-goal.Row-(int)((Roll.ActualHeight-RollView.Header)/RollView.Row/2));
                y=RollView.Header+(Roll.Highest-goal.Row)*RollView.Row;
            }
            double x=Roll.X(goal.Step);
            if(x<RollView.Side||x+20>Roll.ActualWidth){Horizontal.Value=goal.Step;x=Roll.X(goal.Step);}
            var box=new Rect(x,y,Math.Max(4,Math.Min(24,Roll.Scale*200)),RollView.Row);
            c.Hint(goal.Prompt,Roll,box,goal.Remove);return;
        }
        if(audio!=null&&!live&&timer.IsEnabled&&audio.Position>0){
            c.Finish(chord?"C major complete. Use Save to keep the chord.":"Melody complete. Use Save to keep your roll.");return;
        }
        c.Hint("Press Play to hear your work. Listen for "+(chord?"three notes sounding together.":"four evenly spaced notes."),PracticeCoach.PlayKey(this));
    }
}
