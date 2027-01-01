using System.IO;
using System.Windows;
using System.Windows.Controls;
using LoopDesk.Audio;
namespace LoopDesk;

public partial class PianoWindow
{
    private LibraryVoice[] library=[];
    private bool bindingLibrary,hardwarePedal;
    private int liveDirection;
    private readonly Dictionary<int,int[]> strummed=new();
    private readonly System.Windows.Threading.DispatcherTimer strokeDelay=new(){Interval=TimeSpan.FromMilliseconds(50)};
    private void InitLibrary()
    {
        SetupOrchestra();
        StrokeBox.ItemsSource=new[]{"Off","Down ↓","Up ↑","Alternate"};
        StrokeBox.SelectedIndex=0;
        SpreadReadout.Text="18 ms";
        LibraryBox.SelectionChanged+=(_,_)=>{
            if(bindingLibrary||updating)return;
            if(LibraryBox.SelectedItem is LibraryVoice choice)SelectSound(choice);
            else if(LibraryBox.SelectedIndex==0)SelectSound(null);
        };
        HoldPedal.Click+=(_,_)=>{
            if(updating)return;
            dirty=true;SendPedal();
        };
        strokeDelay.Tick+=(_,_)=>{
            strokeDelay.Stop();
            if(!live)audio?.UpdateStroke(StrokeBox.SelectedIndex,(int)Spread.Value);
        };
        void EditStroke(){
            SpreadReadout.Text=((int)Spread.Value)+" ms";
            if(updating)return;
            dirty=true;liveDirection=0;
            if(audio!=null&&!live&&!strokeDelay.IsEnabled)strokeDelay.Start();
        }
        StrokeBox.SelectionChanged+=(_,_)=>EditStroke();
        Spread.ValueChanged+=(_,_)=>EditStroke();
        Closed+=(_,_)=>strokeDelay.Stop();
        Guard(()=>{ScanSounds();UseDefault();});
    }
    private void ShowLibrary(object sender,RoutedEventArgs e)=>Guard(()=>{
        Directory.CreateDirectory(LibraryVoice.Folder);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(LibraryVoice.Folder){UseShellExecute=true});
    });
    private void RescanLibrary(object sender,RoutedEventArgs e)=>Guard(()=>{
        ScanSounds();
        StatusLine.Text=$"{library.Length} presets found in {LibraryVoice.Folder}. Choose a sound in Library.";
    });
    private void ScanSounds()
    {
        Directory.CreateDirectory(LibraryVoice.Folder);
        library=LibraryVoice.Discover();
        SyncSounds();
    }
    private void SyncSounds()
    {
        bindingLibrary=true;
        try{
            int.TryParse(ProgramField.Text,out int number);
            LibraryBox.Items.Clear();LibraryBox.Items.Add("Synth · built-in sounds");
            foreach(var entry in library)LibraryBox.Items.Add(entry);
            int index=Array.FindIndex(library,e=>string.Equals(e.FileName,bank,StringComparison.OrdinalIgnoreCase)&&e.Program==number);
            if(bank!=null&&index<0){
                LibraryBox.Items.Add("External · "+Path.GetFileName(bank));
                LibraryBox.SelectedIndex=LibraryBox.Items.Count-1;
            }else LibraryBox.SelectedIndex=index+1;
            Instrument.IsEnabled=bank==null;
            RefreshOrchestra();
        }finally{bindingLibrary=false;}
    }
    private void SelectSound(LibraryVoice? entry,bool clean=false)
    {
        Halt();updating=true;
        try{
            bank=entry?.FileName;
            ProgramField.Text=(entry?.Program??0).ToString();
            SyncSounds();
        }finally{updating=false;}
        dirty=!clean;Describe();
    }
    private void UseDefault()
    {
        var best=library.FirstOrDefault(v=>v.Name.StartsWith("Salamander Yamaha C5",StringComparison.OrdinalIgnoreCase))
            ??library.FirstOrDefault(v=>v.Name.StartsWith("Kawai Upright",StringComparison.OrdinalIgnoreCase));
        if(best!=null)SelectSound(best,true);
    }
    private void RestoreExpression(RollScore score)
    {
        HoldPedal.IsChecked=score.Sustain;StrokeBox.SelectedIndex=score.Stroke;
        Spread.Value=score.StrumMs;SpreadReadout.Text=score.StrumMs+" ms";
        SyncSounds();
    }
    private void SendPedal()=>audio?.Sustain(hardwarePedal||HoldPedal.IsChecked==true);
    private void PlayGesture(int key,int velocity)
    {
        if(audio==null)return;
        if(velocity==0){
            if(strummed.Remove(key,out var previous))foreach(int tone in previous)audio.Input(tone,0);
            else audio.Input(key,0);
            return;
        }
        if(strummed.Remove(key,out var prior))foreach(int tone in prior)audio.Input(tone,0);
        var tones=StrokeBox.SelectedIndex>0?RollScore.Intervals(Roll.Chord).Select(d=>d+key).Where(k=>k<128).ToArray():new[]{key};
        if(tones.Length>1){
            bool up=StrokeBox.SelectedIndex==2||StrokeBox.SelectedIndex==3&&liveDirection%2==1;
            liveDirection++;
            if(up)Array.Reverse(tones);
        }
        strummed[key]=tones;
        for(int i=0;i<tones.Length;i++)audio.QueueString(tones[i],velocity,i*(int)Spread.Value);
    }
}