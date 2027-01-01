using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LoopDesk.Audio;
using Microsoft.Win32;
namespace LoopDesk;

internal static class Recent95
{
    static readonly string File95=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LoopDesk","recent95.txt");
    public static string[] Read(){
        try{
            if(!File.Exists(File95)||new FileInfo(File95).Length>32768)return [];
            return File.ReadLines(File95).Where(p=>Path.IsPathFullyQualified(p)&&p.EndsWith(".ldmix",StringComparison.OrdinalIgnoreCase)).Take(5).ToArray();
        }catch(Exception){return [];}
    }
    public static void Update(string? file){
        if(StudioEight.Testing)return;
        string temp=File95+"."+Guid.NewGuid().ToString("N");
        try{
            if(file==null){File.Delete(File95);return;}
            var lines=Read().Prepend(file).Distinct(StringComparer.OrdinalIgnoreCase).Take(5);
            Directory.CreateDirectory(Path.GetDirectoryName(File95)!);
            File.WriteAllLines(temp,lines);File.Move(temp,File95,true);
        }catch(IOException){}catch(UnauthorizedAccessException){}
        finally{try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
public partial class MainWindow
{
    int section95;
    private void ShowHome8(){
        Monitor96.Install();
        if(busy)return;
        if(model?.Playing==true)Stop(this,new RoutedEventArgs());
        Title="LoopDesk   /   Home";
        phase8Editor.Visibility=Visibility.Collapsed;phase8Home.Visibility=Visibility.Visible;
        phase8Home.Background=StudioEight.Ink("Shell");
        var root=new Grid{Margin=new Thickness(22,18,22,22),MaxWidth=1260,Tag="Home95"};
        root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(186)});
        root.ColumnDefinitions.Add(new ColumnDefinition());
        var rail=new StackPanel{Margin=new Thickness(0,0,20,0)};
        var page=new StackPanel{Margin=new Thickness(12,0,0,0)};
        Grid.SetColumn(page,1);root.Children.Add(rail);root.Children.Add(page);
        phase8Home.Content=root;
        rail.Children.Add(StudioEight.Text("◇ LoopDesk",23,"Accent",true));
        rail.Children.Add(StudioEight.Text("WORKSPACES",12,"Muted"));
        string[] names=["Home","Record","Edit","Arrange","Compose","Beats","Mix","Transition","Master","Learn","Perform"];
        string[] descriptions=[
            "Start a session or reopen a recent arrangement.",
            "Capture a microphone take. Audio loaded in Edit can be your backing track.",
            "Trim a waveform, loop a selection and export WAV.",
            "Place clips on the timeline, move and trim them, or open a saved mix.",
            "Draw notes, change instruments and shape a melody in the piano roll.",
            "Sequence percussion, build variations and chain patterns.",
            "Choose stems to place at the same start time. Adjust gain, mute and solo, then open effects on a selected track.",
            "Choose two files for the transition editor. Check the A and B labels before joining. Use Arrange for clips that need trimming first.",
            "Choose a stereo mixdown. Use the existing effects rack and gain controls to finish the file. Export a separate copy.",
            "Open guided practice, theory training or the complete studio guide.",
            "Choose a track to play in a full-screen arrangement. Use the vinyl controls if installed. Esc restores the window."
        ];
        void Tool(Window w){w.Owner=this;w.ShowDialog();ShowHome8();}
        void Run(int n,string? path=null){
            try{
                switch(n){
                    case 0:case 9:section95=n;ShowHome8();break;
                    case 1:Tool(new StudioWindow(model?.FilePath));break;
                    case 2:Title="LoopDesk   /   Edit";phase8Home.Visibility=Visibility.Collapsed;phase8Editor.Visibility=Visibility.Visible;Focus();break;
                    case 4:Tool(new PianoWindow());break;
                    case 5:Tool(new BeatWindow());break;
                    default:
                        var remix=new RemixWindow();
                        remix.Enter95(names[n],path);Tool(remix);break;
                }
            }catch(Exception ex){MessageBox.Show(this,ex.Message,"LoopDesk",MessageBoxButton.OK,MessageBoxImage.Warning);}
        }
        for(int i=0;i<names.Length;i++){
            int n=i;
            var b=StudioEight.Link(names[n],descriptions[n],()=>Run(n),section95==n);
            b.Tag="Workspace95";b.HorizontalContentAlignment=HorizontalAlignment.Left;
            b.Padding=new Thickness(14,7,10,7);rail.Children.Add(b);
        }
        rail.Children.Add(StudioEight.Link("Diagnostics   F12","CPU, memory, audio timing and event reports.",()=>Monitor96.Show(this)));
        rail.Children.Add(StudioEight.Link("Classic home","Open the original dashboard, settings and additional tools.",ClassicHome95));
        var top=new WrapPanel();
        bool simple=StudioEight.Beginner;
        top.Children.Add(StudioEight.Link(simple?"Beginner mode  ·  Switch to full":"Full mode  ·  Switch to beginner",
            "Change the level of detail in supported editors.",()=>{StudioEight.Beginner=!simple;StudioEight.Save("advanced",simple);ShowHome8();}));
        top.Children.Add(StudioEight.Link("Guide   F1","Read the offline guide.",()=>StudioEight.Help(this,"Start")));
        page.Children.Add(top);
        void Header(string name)=>page.Children.Add(StudioEight.Text(name,21,"Text",true));
        void Card(string title,string hint,Action action,bool bright=false){
            var card=StudioEight.Link(title,hint,action);
            card.Background=StudioEight.Ink(bright?"Field":"Panel");card.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            var copy=new StackPanel();
            copy.Children.Add(StudioEight.Text(title,17,"Accent",true));copy.Children.Add(StudioEight.Text(hint,13,"Muted"));
            card.Content=copy;page.Children.Add(card);
        }
        if(section95==9){
            Header("Learn by doing");
            Card("Build a beat","Place kick, snare and hi-hat steps.",()=>Tool(new BeatWindow{Practice8=true}));
            Card("Draw a melody","Follow the four highlighted notes.",()=>Tool(new PianoWindow{Practice8="melody"}));
            Card("Build a chord","Stack notes and listen to the result.",()=>Tool(new PianoWindow{Practice8="chord"}));
            Card("Theory trainer","Practice with listening questions.",()=>Tool(new TheoryEight()));
            Card("Mixing lab","Choose two songs, then open Lessons to practice 11 techniques.",()=>Run(7));
        }else{
            Header(simple?"What would you like to do?":"Studio home");
            if(simple)Card("Take a guided lesson","Learn beats, melodies, chords or mixing with your own songs.",()=>Run(9),true);
            Card("Create an arrangement",descriptions[3],()=>Run(3));
            Card("Blend two songs",descriptions[7],()=>Run(7));
            if(model!=null)Card("Resume editing",Path.GetFileName(model.FilePath),()=>Run(2));
            Header("Recent mixes");
            page.Children.Add(StudioEight.Link("Open project…","Choose an .ldmix project.",()=>{
                var d=new OpenFileDialog{Filter="LoopDesk mix|*.ldmix"};
                if(d.ShowDialog(this)==true)Run(3,d.FileName);
            }));
            string[] recent=StudioEight.Testing?[]:Recent95.Read();
            foreach(string path in recent){
                var button=StudioEight.Link(Path.GetFileName(path),path,()=>Run(3,path));
                button.HorizontalContentAlignment=HorizontalAlignment.Left;page.Children.Add(button);
            }
            if(recent.Length==0)page.Children.Add(StudioEight.Text("The next mix you open or save will appear here.",13,"Muted"));
            else page.Children.Add(StudioEight.Link("Clear list","Forget recent paths on this PC. Your projects stay on disk.",()=>{Recent95.Update(null);ShowHome8();}));
        }
        phase8Home.ScrollToTop();
    }
}
public partial class RemixWindow
{
    internal void Enter95(string mode,string? project)
    {
        Loaded+=Start95;
        async void Start95(object sender,RoutedEventArgs e){
            Loaded-=Start95;
            try{
                if(project!=null){
                    string dir=Path.Combine(Path.GetTempPath(),"LoopDesk-"+Guid.NewGuid().ToString("N"));
                    await ProjectWork("Opening project…",async token=>{
                        var state=await Task.Run(()=>MixProject.Open(project,dir,token),token);
                        workFolders.Add(dir);token.ThrowIfCancellationRequested();
                        ReplaceMix(state,project);Recent95.Update(project);
                        Message.Text="Opened "+Path.GetFileName(project);
                    });
                    return;
                }
                if(mode=="Arrange")return;
                var picker=new OpenFileDialog{Title=mode=="Transition"?"Choose two clips":mode+"   /   Choose audio",Filter="Audio|*.wav;*.mp3",Multiselect=mode=="Mix"||mode=="Transition"};
                if(picker.ShowDialog(this)!=true){Close();return;}
                var files=picker.FileNames;
                if(mode=="Transition"&&files.Length!=2){Message.Text="Choose two clips using Add tracks, then select the first and open Transition Studio.";return;}
                if(files.Length>24){Message.Text="Choose up to 24 tracks.";return;}
                Lane[]? loaded=null;
                await ProjectWork("Reading audio headers…",async token=>{
                    loaded=await Task.Run(()=>files.Select(file=>{
                        token.ThrowIfCancellationRequested();return new Lane(Remix.Load(file));
                    }).ToArray(),token);
                    token.ThrowIfCancellationRequested();
                    foreach(var lane in loaded)lengths[lane.Audio.File]=lane.Audio.To;
                    Commit(loaded,0);
                });
                if(!IsLoaded||items.Count==0||loaded==null)return;
                Title="LoopDesk   /   "+mode;
                if(mode=="Transition")OpenTransitions9Click(this,new RoutedEventArgs());
                if(mode=="Master")EditFx(this,new RoutedEventArgs());
                if(mode=="Mix")Message.Text="Set each row's gain and effects. Use Solo to audition a row and Export to save the mix.";
                if(mode=="Perform"){
                    WindowState=WindowState.Normal;WindowStyle=WindowStyle.None;WindowState=WindowState.Maximized;
                    PreviewKeyDown+=(_,key)=>{
                        if(key.Key!=Key.Escape)return;
                        WindowState=WindowState.Normal;WindowStyle=WindowStyle.SingleBorderWindow;key.Handled=true;
                    };
                    savedLanes=items.ToArray();savedSnap=SnapBox.IsChecked==true;
                    await Run(null);
                }
            }catch(Exception ex){Message.Text=ex.Message;}
        }
    }
}