using System.Windows;
using System.Windows.Controls;
using LoopDesk.Audio;

namespace LoopDesk;
public partial class BeatWindow
{
    private BeatProject? kitOwner;
    private DrumPad[]? priorKit;
    private bool buildingKit;
    private int kitRevision;
    private void PickKit(object sender,SelectionChangedEventArgs e){
        if(KitPicker==null||VoicePicker==null||KitPicker.SelectedIndex<0)return;
        KitPicker.ToolTip=KitPicker.SelectedIndex switch{
            3=>"Eight recorded tabla strokes. Choose a stroke and Set pad, or Load kit for all eight.",
            4=>"Eight hits cut from a traditional dhol field recording, ordered from darker to brighter.",
            5=>"Bass and Treble are recordings. The other six pads use damping, pitch or layering.",
            6=>"Recorded acoustic drums. Load kit replaces sounds while keeping your pattern.",
            _=>"Choose a kit. Set pad changes one sound. Load kit changes all eight."
        };
        VoicePicker.ItemsSource=PercussionLab.Voices(KitPicker.SelectedIndex);
        VoicePicker.SelectedIndex=pad;
    }
    private void InstallVoices(DrumPad[] updated,float[][] prepared){
        project.Pads=updated;
        for(int i=0;i<8;i++)sounds[i]=prepared[i];
        DrawPads();DrawGrid();Inspect();Changed();
    }
    private async void ChangeKit(object sender,RoutedEventArgs e){
        if(buildingKit||writing)return;
        bool all=sender==LoadDrumKit;
        int bankIndex=KitPicker.SelectedIndex,which=VoicePicker.SelectedIndex,target=pad;
        if(bankIndex<0||(!all&&which<0)){Notice.Text="Choose a kit and a percussion sound first.";return;}
        if((all?project.Pads.Any(p=>p.Pcm!=null):Pad.Pcm!=null) &&
            MessageBox.Show(this,all?"Replace all eight sounds, including any imported samples? Patterns are kept.":"Replace the sound on the selected pad?",
                "Change percussion",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        buildingKit=true;
        ApplyVoice.IsEnabled=LoadDrumKit.IsEnabled=UndoDrumKit.IsEnabled=false;
        try{
            int revision=kitRevision;
            var owner=project;
            var previous=project.Pads.ToArray();
            var prepared=sounds.ToArray();
            var updated=previous.ToArray();
            Notice.Text="Preparing percussion...";
            await Task.Run(()=>{
                for(int i=0;i<8;i++){
                    if(!all&&target!=i)continue;
                    var voice=PercussionLab.Voice(bankIndex,all?i:which);
                    prepared[i]=DrumSounds.Make(voice);
                    updated[i]=voice;
                }
            });
            if(kitRevision!=revision||owner!=project||writing||(!all&&target!=pad)){
                Notice.Text="The pads changed. Select a sound again.";return;
            }
            for(int i=0;i<8;i++){
                if(!ReferenceEquals(previous[i],project.Pads[i])){Notice.Text="Pad changed. Try again.";return;}
                if(!all&&target!=i){prepared[i]=sounds[i];continue;}
                var p=previous[i];var v=updated[i];
                v.Volume=p.Volume;v.Pan=p.Pan;v.Mute=p.Mute;v.Solo=p.Solo;
            }
            priorKit=previous;kitOwner=owner;
            InstallVoices(updated,prepared);
            Notice.Text=all?"Kit loaded. Click a pad to listen or play your pattern.":"Applied "+Pad.Name+". Click the pad to listen.";
        }catch(Exception ex){Notice.Text=ex.Message;}
        finally{
            buildingKit=false;
            ApplyVoice.IsEnabled=LoadDrumKit.IsEnabled=UndoDrumKit.IsEnabled=true;
        }
    }
    private void UndoKit(object s,RoutedEventArgs e)=>Guard(()=>{
        if(buildingKit||kitOwner!=project||priorKit==null){Notice.Text="No kit change to undo for this project.";return;}
        var old=priorKit;
        var prepared=old.Select(DrumSounds.Make).ToArray();
        InstallVoices(old,prepared);
        priorKit=null;kitOwner=null;
        Notice.Text="Previous pad sounds restored.";
    });
}