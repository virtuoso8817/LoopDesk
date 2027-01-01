using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using LoopDesk.Audio;
using NAudio.Wave;
namespace LoopDesk;

internal static class StudioEight
{
    static readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LoopDesk","Practice8");
    public static bool Testing;
    public static bool Beginner=!File.Exists(Path.Combine(folder,"advanced"));
    public static bool Temporary;
    public static bool Done(string id)=>File.Exists(Path.Combine(folder,id+".done"));
    public static void Save(string name,bool on=true){
        if(Testing)return;
        try{
            Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,name);
            if(on)File.WriteAllText(path,"1");else File.Delete(path);
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){Temporary=true;}
    }
    public static Brush Ink(string key)=>Application.Current.TryFindResource("LD"+key) as Brush??new SolidColorBrush((Color)ColorConverter.ConvertFromString(key switch{
        "Shell"=>"#10131E","Panel"=>"#1B2233","Field"=>"#2B3549","Accent"=>"#92F0D8","OnAccent"=>"#102521","Detail"=>"#C3B7FF","Muted"=>"#BAC9DD",_=>"#F2F6FF"}));
    public static TextBlock Text(string value,double size=14,string role="Text",bool bold=false)=>new(){
        Text=value,Foreground=Ink(role),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,5)};
    public static Button Link(string title,string hint,Action action,bool bright=false){
        var b=new Button{Content=title,ToolTip=hint,Foreground=Ink(bright?"OnAccent":"Text"),Background=Ink(bright?"Accent":"Field"),
            Padding=new Thickness(12,8,12,8),Margin=new Thickness(0,3,7,3),FontSize=14};
        b.Click+=(_,_)=>action();return b;
    }
    public static void Help(Window host,string page){
        var g=host.OwnedWindows.OfType<StudioGuide>().FirstOrDefault()??new StudioGuide(page){Owner=host};
        g.WindowState=WindowState.Normal;g.Show();g.Activate();g.Jump(page);
    }
}
public partial class MainWindow
{
    private readonly Grid phase8Root=new();
    private readonly DockPanel phase8Editor=new();
    private readonly ScrollViewer phase8Home=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    private bool OnHome8=>phase8Home.Visibility==Visibility.Visible;
    private void InstallHome8(){
        var original=(UIElement)Content;Content=null;
        var bar=new DockPanel{Margin=new Thickness(14,3,14,3)};
        var home=StudioEight.Link("‹  Home","Stop playback and return to your dashboard",()=>ShowHome8());
        bar.Children.Add(home);
        var help=StudioEight.Link("Help   F1","Open the learning guide",()=>StudioEight.Help(this,"MainWindow"));
        DockPanel.SetDock(help,Dock.Right);bar.Children.Add(help);
        bar.Children.Add(StudioEight.Text("Audio editor    /    Drag over a phrase, then use L to loop.",14,"Muted"));
        DockPanel.SetDock(bar,Dock.Top);phase8Editor.Children.Add(bar);phase8Editor.Children.Add(original);
        phase8Root.Children.Add(phase8Editor);phase8Root.Children.Add(phase8Home);Content=phase8Root;
        ShowHome8();
    }
    private void ClassicHome95(){
        if(busy)return;
        if(model?.Playing==true)Stop(this,new RoutedEventArgs());
        Title="LoopDesk   /   Home";phase8Editor.Visibility=Visibility.Collapsed;phase8Home.Visibility=Visibility.Visible;
        phase8Home.Background=StudioEight.Ink("Shell");
        var page=new StackPanel{MaxWidth=1160,Margin=new Thickness(30,20,24,28)};
        phase8Home.Content=page;
        var head=new DockPanel();page.Children.Add(head);
        var actions=new WrapPanel();DockPanel.SetDock(actions,Dock.Right);head.Children.Add(actions);
        bool simple=StudioEight.Beginner;
        actions.Children.Add(StudioEight.Link(simple?"Switch to full mode":"Switch to Beginner Mode","Remember your layout. Full mode shows the advanced controls in Piano and Beats.",()=>{
            StudioEight.Beginner=!simple;StudioEight.Save("advanced",simple);ShowHome8();
        }));
        actions.Children.Add(StudioEight.Link("Settings","Choose, preview or mute the startup sound.",ShowStartupSettings));
        actions.Children.Add(StudioEight.Link("Guide   F1","Browse the offline learning centre",()=>StudioEight.Help(this,"Start")));
        head.Children.Add(new BrandMark(192));
        page.Children.Add(StudioEight.Text(simple?"What would you like to make?":"Studio home",29,"Text",true));
        page.Children.Add(StudioEight.Text(simple?"BEGINNER MODE    /    Follow a highlighted exercise or open a blank instrument below.":"FULL MODE    /    Choose a workspace. Your practice history is available below.",14,"Muted"));
        if(StudioEight.Temporary)page.Children.Add(StudioEight.Text("Local preferences could not be saved. Check write access to LocalAppData.",14,"Detail"));
        var lessons=new UniformGrid{Columns=3};
        var tools=new UniformGrid{Columns=3};
        void Tile(Panel parent,string tag,string title,string description,Action run,bool focus=false){
            var card=StudioEight.Link(title,description,run);
            card.HorizontalContentAlignment=HorizontalAlignment.Stretch;card.VerticalContentAlignment=VerticalAlignment.Stretch;
            card.Background=StudioEight.Ink(focus?"Accent":"Panel");card.Margin=new Thickness(0,5,10,5);card.Padding=new Thickness(15,10,15,10);
            var copy=new StackPanel{Width=210};
            copy.Children.Add(StudioEight.Text(tag,12,focus?"OnAccent":"Detail",true));
            copy.Children.Add(StudioEight.Text(title,18,focus?"OnAccent":"Text",true));
            copy.Children.Add(StudioEight.Text(description,13,focus?"OnAccent":"Muted"));
            card.Content=copy;System.Windows.Automation.AutomationProperties.SetName(card,title);
            parent.Children.Add(card);
        }
        void Launch(Window tool){
            tool.Owner=this;StudioGuide.Launch88(this,tool);ShowHome8();
        }
        string[] ids=["beat","melody","chord"];
        int count=ids.Count(StudioEight.Done);
        string Tag(int i)=>StudioEight.Done(ids[i])?"✓  COMPLETED":"LESSON  0"+(i+1);
        Tile(lessons,Tag(0),"Build a beat","Place a kick, snare and hats on a 16-step grid.",()=>Launch(new BeatWindow{Practice8=true}),simple&&count==0);
        Tile(lessons,Tag(1),"Draw a melody","Follow four targets and play your first phrase.",()=>Launch(new PianoWindow{Practice8="melody"}));
        Tile(lessons,Tag(2),"Build a chord","Stack three notes and hear C major.",()=>Launch(new PianoWindow{Practice8="chord"}));
        Tile(tools,"01   /   RHYTHM","Beats","Create patterns or open a saved beat.",()=>Launch(new BeatWindow()));
        Tile(tools,"02   /   NOTES","Piano","Explore instruments or open a piano roll.",()=>Launch(new PianoWindow()));
        Tile(tools,"03   /   VOICE","Record","Capture a microphone take with optional backing.",()=>Launch(new StudioWindow(model?.FilePath)));
        Tile(tools,"04   /   AUDIO","Audio editor",model==null?"Open audio, select a range and loop it.":"Return to your loaded audio.",()=>{
            Title="LoopDesk   /   Audio editor";phase8Home.Visibility=Visibility.Collapsed;phase8Editor.Visibility=Visibility.Visible;Focus();
        });
        Tile(tools,"05   /   ARRANGE","Remix","Combine recordings, edit effects or open a mix.",()=>Launch(new RemixWindow()));
        Tile(tools,StudioEight.Done("theory")?"✓  COMPLETED":"06   /   LISTEN","Theory trainer","Answer 12 questions with sound examples and feedback.",()=>Launch(new TheoryEight()),true);
        void Section(string name,UIElement grid){
            var label=StudioEight.Text(name,16,"Accent",true);label.Margin=new Thickness(0,14,0,3);page.Children.Add(label);page.Children.Add(grid);
        }
        page.Children.Add(StudioEight.Link("Hands-on workshops","Open the guided labs for drums, chords, recording and mixing",()=>StudioEight.Help(this,"Path88"),true)); string progress=$"Guided practice    ·    {count} of 3 complete";
        if(simple){Section(progress,lessons);Section("Open a workspace",tools);}
        else{Section("Workspaces",tools);Section(progress,lessons);}
        page.Children.Add(StudioEight.Text("Practice starts in a fresh window. Use Save or Save beat to keep your music. Lesson checkmarks are saved separately.",13,"Muted"));
    }
}

public sealed class TheoryEight : Window
{
    readonly StackPanel body=new(){Margin=new Thickness(30)};
    int index,score;bool missed,answered;
    IWavePlayer? player;
    public static void BeginChecks(){StudioEight.Testing=true;StudioEight.Beginner=true;}
    public TheoryEight(){
        Title="LoopDesk  /  Theory trainer";Width=690;Height=620;MinWidth=475;MinHeight=365;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=StudioEight.Ink("Shell");
        Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        Closed+=(_,_)=>Silence();Draw();
    }
    void Silence(){var old=player;player=null;old?.Dispose();}
    void Listen(TheoryCard q,TextBlock status){
        try{
            Silence();var sample=new RollAudio(q.Example());var output=new WasapiPlayerBuilder().Build();player=output;
            output.Init(sample.ToWaveProvider());
            output.PlaybackStopped+=(_,e)=>Dispatcher.InvokeAsync(()=>{
                if(output!=player)return;
                Silence();status.Text=e.Exception?.Message??"Listen again whenever you like.";
            });
            output.Play();status.Text="Playing the example…";
        }catch(Exception ex){Silence();status.Text="Playback unavailable. "+ex.Message;}
    }
    void Draw(){
        Silence();body.Children.Clear();missed=answered=false;
        var cards=MusicPractice.Cards;
        if(index==cards.Length){
            StudioEight.Save("theory.done");
            body.Children.Add(StudioEight.Text("Practice complete",28,"Accent",true));
            body.Children.Add(StudioEight.Text($"{score} of {cards.Length} correct on the first try. You solved every question.",18));
            body.Children.Add(StudioEight.Text("Try building C major in Piano. Then move E4 one row down to compare C minor.",16,"Muted"));
            body.Children.Add(StudioEight.Link("Practise again","Reset this round",()=>{score=index=0;Draw();},true));
            body.Children.Add(StudioEight.Link("Back home","Close the trainer",Close));return;
        }
        var q=cards[index];
        body.Children.Add(StudioEight.Text($"QUESTION {index+1} / {cards.Length}    ·    {score} first try",14,"Accent",true));
        body.Children.Add(StudioEight.Text(q.Topic,27,"Text",true));
        body.Children.Add(StudioEight.Text(q.Question,19));
        var status=StudioEight.Text("",13,"Muted");
        if(q.Keys.Length>0){
            body.Children.Add(StudioEight.Link("▶  Hear example","Play the example on the built-in piano",()=>Listen(q,status)));
            body.Children.Add(status);
        }
        var feedback=StudioEight.Text("Choose an answer. You can retry every question.",16,"Detail");
        var next=StudioEight.Link(index==cards.Length-1?"See results":"Next question","Continue after solving this question",()=>{index++;Draw();},true);
        next.IsEnabled=false;
        foreach(var i in Enumerable.Range(0,3)){
            var choice=StudioEight.Link(q.Options[i],"Check this answer",()=>{
                if(answered)return;
                if(i!=q.Correct){missed=true;feedback.Text="Try again. "+q.Explanation;return;}
                answered=true;if(!missed)score++;next.IsEnabled=true;feedback.Text="Correct. "+q.Explanation;
            });
            body.Children.Add(choice);
        }
        body.Children.Add(feedback);body.Children.Add(next);
        body.Children.Add(StudioEight.Link("Read the lesson","Open the related help topic",()=>StudioEight.Help(this,index<3?"Pulse":index<7?"PitchBasics":index==11?"Edit":"Harmony")));
    }
}
