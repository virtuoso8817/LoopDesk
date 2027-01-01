using System.Windows;
using System.Windows.Controls;
using LoopDesk.Audio;
using NAudio.Wave;
namespace LoopDesk;

public partial class PianoWindow
{
    private bool changingOrchestra;
    private void SetupOrchestra()
    {
        changingOrchestra=true;
        OrchestraPicker.ItemsSource=OrchestraPart.Parts;
        changingOrchestra=false;
        OrchestraPicker.SelectionChanged+=(_,_)=>{
            if(changingOrchestra||bindingLibrary||updating||OrchestraPicker.SelectedItem is not OrchestraPart part)return;
            Guard(()=>{
                var choice=part.Find(library);
                if(choice==null){
                    RefreshOrchestra();
                    StatusLine.Text="Missing "+part.Label+". Restore GeneralUser-GS.sf2 in Folder, then choose Rescan.";
                    return;
                }
                SelectSound(choice);
                StatusLine.Text=part.Label+"   /   "+part.Hint;
                Roll.Focus();
            });
        };
        ProgramField.TextChanged+=(_,_)=>{if(!updating&&!bindingLibrary)RefreshOrchestra();};
    }
    public void RefreshSoundDirectory(string directory)
    {
        library=LibraryVoice.Discover(directory);
        SyncSounds();
    }
    private void RefreshOrchestra()
    {
        changingOrchestra=true;
        try{
            OrchestraPart? active=null;
            if(bank!=null&&int.TryParse(ProgramField.Text,out int p)){
                active=OrchestraPart.Parts.FirstOrDefault(x=>x.Program==p&&x.Find(library) is {} voice
                    &&string.Equals(voice.FileName,bank,StringComparison.OrdinalIgnoreCase));
            }
            OrchestraPicker.SelectedItem=active;
            HearPart.IsEnabled=active!=null;
            int total=OrchestraPart.Parts.Count(part=>part.Find(library)!=null);
            OrchestraHint.Text=active?.Hint??(total==8?"8 instruments ready. Select one to try it.":$"{total}/8 found. Restore GeneralUser-GS.sf2 and rescan.");
        }finally{changingOrchestra=false;}
    }
    private void TestOrchestra(object sender,RoutedEventArgs e)=>Guard(()=>{
        if(OrchestraPicker.SelectedItem is not OrchestraPart part||bank==null)return;
        Halt();
        var sample=new RollAudio(part.TestScore(bank,(int)Velocity.Value));
        var player=new WasapiPlayerBuilder().Build();
        device=player;
        try{
            player.Init(sample.ToWaveProvider());
            player.PlaybackStopped+=(_,a)=>Dispatcher.InvokeAsync(()=>{
                if(device!=player)return;
                Halt();StatusLine.Text=a.Exception?.Message??part.Label+"   /   "+part.Hint;
            });
            player.Play();StatusLine.Text="Listening to "+part.Label+" · Stop ends the test.";
        }catch{Halt();throw;}
    });
}