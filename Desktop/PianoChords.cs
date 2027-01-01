using System.Windows;
using LoopDesk.Audio;

namespace LoopDesk;
public partial class PianoWindow
{
    private RollNote[]? lastChordIdea;
    private string? lastSecondChord;
    private void CommitTags(RollNote[] updated){
        bool generated=ReferenceEquals(lastChordIdea,Roll.Notes);
        if(updated.SequenceEqual(Roll.Notes)){StatusLine.Text="No changes. Check your selection and unlock protected notes first.";return;}
        Halt();
        Edit(updated);
        if(generated)lastChordIdea=Roll.Notes;
        StatusLine.Text=$"{updated.Count(n=>n.ChordLocked)} locked notes, {updated.Count(n=>n.Part==RollPart.Melody)} melody notes. Ctrl+Z to undo.";
    }
    private void ToggleHarmony(object s,RoutedEventArgs e)=>Guard(()=>CommitTags(SelectiveRoll.Toggle(Roll.Notes,Roll.Selected)));
    private void ClearHarmonyLocks(object s,RoutedEventArgs e)=>Guard(()=>CommitTags(Roll.Notes.Select(n=>n.ChordLocked?n with{ChordLocked=false}:n).ToArray()));
    private void LabelMelody(object s,RoutedEventArgs e)=>Guard(()=>CommitTags(SelectiveRoll.Label(Roll.Notes,Roll.Selected,RollPart.Melody)));
    private void LabelHarmony(object s,RoutedEventArgs e)=>Guard(()=>CommitTags(SelectiveRoll.Label(Roll.Notes,Roll.Selected,RollPart.Chord)));
    private async void RandomiseChords(object sender,RoutedEventArgs e){
        if(writing || generating || Roll.IsMouseCaptured)return;
        generating=true;
        RandomChordsButton.IsEnabled=false;
        using var job=new CancellationTokenSource();
        try{
        
        var score=Current();
        int bars=score.Length/RollScore.Bar;
        if(!int.TryParse(RegenFirst.Text,out int first))throw new ArgumentException("Enter the first bar number.");
        string end=RegenLast.Text.Trim();
        int last=bars;
        if(end!=""&&!end.Equals("end",StringComparison.OrdinalIgnoreCase)&&!int.TryParse(end,out last))
            throw new ArgumentException("Enter the last bar number or end.");
        if(first<1 || last<first || last>bars)throw new ArgumentException($"Choose a range from 1 to {bars}.");
        var mode=(RegenMode)RegeneratePart.SelectedIndex;
        bool full=first==1 && last==bars && mode==RegenMode.Both && !score.Notes.Any(n=>n.ChordLocked);
        if(mode==RegenMode.Both && score.Notes.Length>0 && !ReferenceEquals(lastChordIdea,score.Notes)){
            if(MessageBox.Show(this,$"Regenerate unlocked notes in bars {first} to {last}? This includes unmarked notes. Ctrl+Z restores the previous notes.",
                "Regenerate",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        }
        var mood=(IdeaMood)MoodPicker.SelectedIndex;
        bool preset=full && mood!=IdeaMood.Free && MoodDefaults.IsChecked==true;
        int scale=ScaleBox.SelectedIndex,tempo=score.Bpm;
        if(preset)(scale,tempo)=MoodIdeas.Defaults(mood);
        int seed=Random.Shared.Next();
        bool melody=mode==RegenMode.Melody || (mode==RegenMode.Both && AddChordMelody.IsChecked==true);
        int key=RootBox.SelectedIndex, strength=(int)Velocity.Value;
        var selected=Roll.Selected.ToArray();
        var avoid=lastSecondChord;
        var originalScale=ScaleBox.SelectedIndex;
        string firstText=RegenFirst.Text,lastText=RegenLast.Text;
        bool presets=MoodDefaults.IsChecked==true,add=AddChordMelody.IsChecked==true;
        Halt();
        ideaRequest=job;
        var cancel=job.Token;
        StatusLine.Text="Making a new idea... Stop or Esc cancels.";
        await Task.Yield();
        var (idea,notes)=await Task.Run(()=>{
            cancel.ThrowIfCancellationRequested();
            var draft=mode==RegenMode.Selection?new ChordIdea([],[]):MoodIdeas.Create(mood,key,scale,bars,
                strength,melody,seed,avoid,cancel);
            cancel.ThrowIfCancellationRequested();
            var result=full?draft.Notes:SelectiveRoll.Merge(score.Notes,draft.Notes,bars,first,last,mode,
                key,scale,selected,seed,cancel);
            (score with {Notes=result}).Check();
            return (draft,result);
        },cancel);
        if(job.IsCancellationRequested || ideaRequest!=job || writing)return;
        ideaRequest=null;
        if(!ReferenceEquals(score.Notes,Roll.Notes)||Roll.IsMouseCaptured||Current()!=score||
           RootBox.SelectedIndex!=key||ScaleBox.SelectedIndex!=originalScale||MoodPicker.SelectedIndex!=(int)mood||
           RegeneratePart.SelectedIndex!=(int)mode||firstText!=RegenFirst.Text||lastText!=RegenLast.Text||
           (int)Velocity.Value!=strength||(MoodDefaults.IsChecked==true)!=presets||(AddChordMelody.IsChecked==true)!=add||
           !Roll.Selected.SetEquals(selected)){
            StatusLine.Text="The roll changed. Your edits were kept. Generate again.";return;
        }
        if(notes.SequenceEqual(score.Notes)){StatusLine.Text="Nothing changed. Check locks, selected notes and bar range.";return;}
        Halt();
        if(preset){TempoField.Text=tempo.ToString();ScaleBox.SelectedIndex=scale;}
        if(mode!=RegenMode.Selection)Roll.Selected.Clear();
        Roll.CursorTick=(first-1)*RollScore.Bar;
        Horizontal.Value=Roll.CursorTick;
        Edit(notes);
        if(full || ReferenceEquals(lastChordIdea,score.Notes))lastChordIdea=Roll.Notes;
        if(idea.Names.Length>1)lastSecondChord=idea.Names[1];
        string summary=full?string.Join("  ·  ",idea.Names):$"{mode}   /   bars {first} to {last}   /   {notes.Count(n=>n.ChordLocked)} locked notes";
        ChordSummary.Text=(mode==RegenMode.Selection?"Pitch variation":mood.ToString())+"   ·   "+tempo+" BPM   ·   "+summary;
        ChordSummary.ToolTip=summary+Environment.NewLine+"Ctrl+Z restores the previous notes.";
        if(HearChordIdea.IsChecked==true)Start(false);
        }
        catch(OperationCanceledException)when(job.IsCancellationRequested){}
        catch(Exception ex){if(!job.IsCancellationRequested)StatusLine.Text="Could not generate. "+ex.Message;}
        finally{
            if(ideaRequest==job)ideaRequest=null;
            generating=false;
            RandomChordsButton.IsEnabled=true;
        }
    }
}