#define SELECTIVE88
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using LoopDesk.Audio;
namespace LoopDesk;

internal sealed class Focus88(FrameworkElement item):Adorner(item)
{
    protected override void OnRender(DrawingContext dc){
        var r=new Rect(AdornedElement.RenderSize);
        if(r.Width<5||r.Height<5)return;
        r.Inflate(-2,-2);
        dc.DrawRoundedRectangle(null,new Pen(Brushes.Black,4),r,4,4);
        dc.DrawRoundedRectangle(null,new Pen(Brushes.Gold,2),r,4,4);
    }
}

public partial class BeatWindow
{
    internal void VerifyKit88(){
        if(Inspect88("Kit88",0,out _)==null)throw new Exception("Factory pads passed as tabla.");
        string[] labels=["Ke","Na","Te","Tun","Re","Tas","Open Na","Sharp Na"];
        for(int i=0;i<labels.Length;i++){project.Pads[i].Name=labels[i];project.Pads[i].Pcm=[0,0];}
        if(Inspect88("Kit88",0,out _)!=null)throw new Exception("Kit labels failed.");
        Pattern.Hits[0]=Pattern.Hits[8]=Pattern.Hits[68]=Pattern.Hits[76]=96;
        if(Inspect88("Kit88",1,out _)!=null||Inspect88("Kit88",3,out _)==null)throw new Exception("Kit pattern check failed.");
        project.Pads[1].Name="Open Na";
        if(Inspect88("Kit88",3,out _)!=null||Inspect88("Kit88",4,out _)==null)throw new Exception("Replacement check failed.");
        project.Pads[1].Name="Na";
        if(Inspect88("Kit88",4,out _)!=null)throw new Exception("Restored kit check failed.");
    }
    internal void ApplyTempo88()=>ApplyFields();
    internal string? Inspect88(string id,int step,out FrameworkElement? target){
        target=null;
        bool grid=id=="Grid88";
        if(project.Active!=0){target=Banks;return "Choose pattern A.";}
        if(ChainBox.IsChecked==true||project.Chain){target=ChainBox;return "Turn Chain off and choose Apply if shown. Use More tools if it is hidden.";}
        if(Pattern.Length!=16){target=SizeBox;return "Set Steps to 16.";}
        if(grid&&project.Bpm!=100){target=BpmBox;return "Set BPM to 100 and click Apply if shown.";}
        if(!grid){
            string[] names=["Ke","Na","Te","Tun","Re","Tas","Open Na","Sharp Na"];
            if(step==3)names[1]="Open Na";
            for(int i=0;i<8;i++)if(project.Pads[i].Name!=names[i]||project.Pads[i].Pcm==null){
                target=FindName(step==3?"ApplyVoice":step==4?"UndoDrumKit":"LoadDrumKit") as FrameworkElement;
                return step==3?"Select row 2, choose Open Na, then Set pad.":step==4?"Choose Undo sound to bring Na back to row 2.":"Choose Tabla (rec) and click Load kit.";
            }
        }
        int rows=grid?Math.Min(step,3):step>0?2:0;
        if(rows>0)for(int r=0;r<8;r++)for(int c=0;c<16;c++){
            bool wanted=r<rows&&(r switch{0=>c==0||c==8,1=>c==4||c==12,2=>c%4==2,_=>false});
            if((Pattern.Hits[r*64+c]!=0)==wanted)continue;
            target=Matrix.Children.OfType<Button>().FirstOrDefault(x=>Grid.GetRow(x)==r+1&&Grid.GetColumn(x)==c);
            return (wanted?"Add":"Remove")+" one hit on row "+(r+1)+", column "+(c+1)+". Count from the left.";
        }
        if(step==(grid?4:2)&&!(engine!=null&&timer.IsEnabled&&!paused)){
            target=PlayButton;return "Press Play loop and check while the pattern plays.";
        }
        return null;
    }
}

#if SELECTIVE88
public partial class PianoWindow
{
    internal void VerifyLock88(){
        RollNote[]? baseline=null;
        BarsField.Text="4";
        Roll.Notes=[new RollNote(55,0,240,80){Part=RollPart.Chord,ChordLocked=true},new RollNote(70,RollScore.Bar,240,80){Part=RollPart.Melody}];
        if(Inspect88(1,ref baseline,out _)!=null)throw new Exception("Lock recognition failed.");
        RegeneratePart.SelectedIndex=1;
        RegenFirst.Text="2";RegenLast.Text="2";
        if(Inspect88(3,ref baseline,out _)==null)throw new Exception("Unchanged melody passed.");
        Roll.Notes[1]=Roll.Notes[1] with{Key=71};
        if(Inspect88(3,ref baseline,out _)!=null)throw new Exception("Bar edit failed.");
        Roll.Notes[0]=Roll.Notes[0] with{Key=53};
        if(Inspect88(3,ref baseline,out _)==null)throw new Exception("Changed harmony passed.");
    }
    internal string? Inspect88(int step,ref RollNote[]? saved,out FrameworkElement? target){
        target=null;
        if(!RandomChordsButton.IsEnabled){target=RandomChordsButton;return "Wait for generation to finish, then check again.";}
        if(!int.TryParse(BarsField.Text,out int bars)||bars!=4){target=BarsField;return "Set the main Bars field to 4.";}
        var notes=Roll.Notes;
        if(!notes.Any(x=>x.Part==RollPart.Chord)||!notes.Any(x=>x.Part==RollPart.Melody)){
            target=RandomChordsButton;return "Choose Both layers, tick Add melody and regenerate the complete range.";
        }
        if(step==0)return null;
        if(!notes.Any(x=>x.ChordLocked&&x.Tick<RollScore.Bar)){
            target=LockHarmony;return "Select a chord note in bar 1 and choose Lock / unlock chord. Look for gold.";
        }
        if(step==1){saved=notes.ToArray();return null;}
        if(RegeneratePart.SelectedIndex!=1){target=RegeneratePart;return "Choose Melody only.";}
        if(RegenFirst.Text.Trim()!="2"||RegenLast.Text.Trim()!="2"){
            target=RegenFirst.Text.Trim()=="2"?RegenLast:RegenFirst;return "Use 2 in both range boxes.";
        }
        if(step==2)return null;
        if(saved==null)return "Go back to the lock step and check it again.";
        static bool Keep(RollNote n)=>n.ChordLocked||n.Part!=RollPart.Melody||n.Tick<RollScore.Bar||n.End>2*RollScore.Bar;
        if(!saved.Where(Keep).SequenceEqual(notes.Where(Keep)))return "Other notes changed. Undo the last edit in Piano or go back and check the lock step again.";
        if(saved.Where(x=>!Keep(x)).SequenceEqual(notes.Where(x=>!Keep(x)))){
            target=RandomChordsButton;return "No new melody in bar 2 yet. Choose another mood and regenerate once.";
        }
        return null;
    }
}
#endif

public sealed partial class StudioGuide
{
    static IEnumerable<Lesson> Workshops88(){
        yield return new Lesson("Path88","Hands-on studio","Your first small project","Make a short piece in four sessions. Stop after any session and keep the editable files.",[
            "Home → Build a beat. Follow the highlighted cells. Count four steady pulses, then save the beat. Export four repeats at 100 BPM as Drums.wav.",
            "Home → Draw a melody. Use the highlighted notes. Keep the same 100 BPM. Save a roll, then export four copies of the bar as Melody.wav. See First melody for repeat settings.",
            "Home → Remix → Add tracks. Add both WAVs. Start both at zero and leave tempo at 100%. Each four-bar part should last about 9.6 seconds before instrument tails.",
            "Lower one part until you can hum the tune and still tap the beat. Save the project and export a WAV. Open the WAV in Audio editor and play it to the end."],
            "You can hear both parts together and reopen the original beat or piano roll to make changes.","If one part ends early, check bars and repeats. Re-export from the editor where you made it. Search for Put them together.");
        yield return new Lesson("Grid88","Hands-on studio","Build a pulse by ear","Learn the 16-step grid in Beats. Each group of four columns is one beat. Start with a fresh window.",[
            "In Beats, choose pattern A with 16 steps. Set BPM to 100. Turn Chain off under More tools if needed and click Apply if shown.",
            "On row 1 click columns 1 and 9. Count the columns from the left. Click a lit cell again to remove it.",
            "On row 2 add columns 5 and 13. The two rows now take turns. Leave the first row in place.",
            "On row 3 add columns 3, 7, 11 and 15. These fall halfway between the main pulses. Count “one and two and three and four and”.",
            "Press Play loop. Leave it running for the check. Hear how the third row fills the gaps."],
            "Stop playback. Mute row 3 with M and listen again. Can you still count the four main pulses? Unmute it and use Save beat to keep this version.","If the rhythm seems to skip, check pattern A, Chain off and exactly 16 columns. Extra lit cells change what you hear.");
        yield return new Lesson("Kit88","Hands-on studio","Tabla • two voices","Try a low and a bright stroke on a blank Beats pattern. Requires the recorded kits from 8.7.",[
            "Open Beats. In Kit choose Tabla (rec). Choosing a kit only fills the sound list. Choose Load kit to put its eight sounds on the pads.",
            "Click the Ke and Na pad names to hear them. On a 16-step pattern, place Ke in columns 1 and 9 and Na in columns 5 and 13.",
            "Press Play loop. Keep the pattern playing while you check. Listen to the space after each attack.",
            "Stop. Select the second pad, choose Open Na in the sound list and click Set pad. The rhythm stays in place. Play again.",
            "Stop and choose Undo sound. This restores the previous pads. Use Save beat to keep the pattern and its sounds."],
            "Can you tell which stroke rings longer? Try hearing the same four hits with the other pads muted.","If the kit is absent, check that the Phase 8.7 build is open. If the sound stays the same, use Set pad after selecting the row and the voice. A pad click auditions it.");
        yield return new Lesson("Swap88","Hands-on studio","Dhol and dholak • compare the skins","Hear how the same rhythm changes when the instrument changes. Requires the 8.7 kits.",[
            "In a fresh Beats window choose Dhol (rec) and Load kit. Audition Dhol 1, 4 and 8. These are cuts from a field recording, ordered roughly from dark to bright.",
            "Put row 1 on steps 1 and 9 and row 2 on 5 and 13. Play loop and count along. Stop before changing instruments.",
            "Choose Dholak (rec) and Load kit. Confirm replacement only in this practice project. Check that the lit cells stayed put.",
            "Compare Bass and Treble with the muted versions. Both layers the two hits together. Flam puts the second hit about 30 ms later. Try each with Set pad."],
            "Identify two sounds you would keep. Describe the attack and the tail separately. Dholak uses two recorded skins and six variations.","If a pad is silent, check its mute, solo and volume. To go back one sound change choose Undo sound. It cannot undo a whole chain of swaps.");
        yield return new Lesson("Drums88","Hands-on studio","Acoustic drums • build a fill","Use pattern B as a short answer to pattern A. Requires the recorded kits.",[
            "Choose Acoustic (rec) → Load kit in Beats. Put Kick on 1 and 9, Snare on 5 and 13 and Hat A on 3, 7, 11 and 15.",
            "Select A and click Copy. Switch to B and Paste. On B remove the last hat, then light Tom A on 15 and Tom B on 16.",
            "Use More tools if needed. Check Chain, enter A A A B with spaces, then click Apply if shown. Play loop and count four bars.",
            "Stop. In B remove one tom and play again. Keep the version that leads most clearly back to beat one."],
            "The toms answer the main beat only at the end of every fourth bar. Save beat before experimenting with another kit.","If the fill plays constantly, check Chain and Apply. If both A and B changed, repeat the copy and switch to B before editing.");
        yield return new Lesson("Mood88","Hands-on studio","Mood • make a first idea","Create four bars in Piano. A chord is a group of notes. The melody is the line you can hum. Start with a blank roll.",[
            "Set Bars to 4. Pick Happy, tick Mood BPM + scale and Add melody. Select Both layers, range 1 to end. Switch Auto-play off if you prefer to start playback yourself.",
            "Click Regenerate once. Some versions call it Randomise chords. Wait until the button is available again. Notice the stacks of notes and the higher single notes.",
            "Play the idea. Hum its first few notes, stop, then save the roll under a new name. This keeps a copy before your next experiment.",
            "Choose Sad and generate again. Listen for longer notes and the slower pulse. Try Romantic, Cinematic, Dark and Energetic one at a time. Free keeps your own tempo and scale."],
            "Can you explain a difference without using the mood names? Compare speed, pitch range, silence and the length of each note.","If the tempo stays fixed, use the complete unlocked range with Both layers and Mood BPM + scale. Partial changes preserve your tempo. Wait for a generation to finish before editing.");
        yield return new Lesson("Lock88","Hands-on studio","Lock chords • rewrite one bar","Preserve your favourite harmony while changing only the melody in bar two. Requires selective regeneration.",[
            "Start in an empty Piano. Set Bars to 4, Both layers, range 1 to end and Add melody on. Click Regenerate and wait for the notes.",
            "Select a lower note in the first chord, then click Lock / unlock chord. A gold line marks protected notes. Click Check before changing anything else.",
            "Choose Melody only. Enter 2 in both range fields. Keep the main Bars field at 4. Choose another mood for a clearer difference.",
            "Click Regenerate once and wait. Check that the notes in bar two changed and the lower chord stacks stayed put. Play it twice.",
            "Use Ctrl+Z in Piano to compare the previous notes. Save the version you prefer under a new name. The lock also helps in later chord edits."],
            "You can hear a different second bar while the first, third and fourth bars stay familiar.","If the result repeats, try another mood. Notes crossing a range boundary stay intact. For imported notes, select the upper line and click Mark melody first.");
        yield return new Lesson("Select88","Hands-on studio","Reshape only selected notes","Keep the timing of a phrase while trying new pitches.",[
            "Save a copy of your piano roll. Shift-drag a box around a short melody fragment. Avoid locked chords.",
            "Choose Selected pitches. Make sure the bar range covers your selection. Click Regenerate once and compare the vertical positions.",
            "Play it and listen to the rhythm. Use Ctrl+Z if you prefer the previous pitches. Mark melody and Mark chord label parts for later edits."],
            "Notes move up or down while their start times and lengths stay the same. Unselected notes should stay where you left them.","If nothing changes, try selecting more unlocked notes and widening the range. For older rolls, label the melody before locking chords.");
        yield return new Lesson("Tone88","Hands-on studio","Hear the instrument, keep the notes","Try the same phrase with sampled instruments so the only difference is the sound.",[
            "In Piano draw a few notes with gaps. Select a sampled piano from Library. Listen with Sustain off and on. Notice how a released note fills the gap.",
            "Draw a major chord. Try acoustic guitar with Strum Down at 25 ms and then Up. Listen for which pitch arrives first. Switch Strum off again.",
            "Return to single notes. Try flute, clarinet, saxophone and violin on the same line. Compare breath, bow and attack. Use a lower range for cello.",
            "Try viola, strings and harp. Listen for a sustained sound versus a quick pluck. Save the roll separately before exporting the performance."],
            "Name one sound with a long tail and one with a short attack. Choose which leaves more space for a singer.","If a sound is missing, search for Orchestra or Choose a sound. A listed instrument needs its installed sample bank. Check that you selected the library sound.");
        yield return new Lesson("Mix88","Hands-on studio","A live mix in three passes","Practice balancing parts before adding effects. Use copies of two short recordings you own.",[
            "Open Remix and add two tracks at the same start. Play both. Lower the louder clip in small steps until the quieter one is easy to follow.",
            "Open the effects rack for one clip. Start playback there. Move one EQ control slightly and return it to its starting point. Listen for clarity or harshness.",
            "Try a little reverb. Compare with bypass at a similar volume. If the words blur, lower the wet mix. Keep your changes with Done or use Cancel to compare.",
            "Export a short WAV, reopen it and listen quietly. Keep an editable project as well so you can adjust the effect later."],
            "You can hear the part clearly in the mix and describe what the effect changed.","If you have an earlier build with Apply, apply one change and replay. If playback crackles, stop, bypass the last effect and test a shorter section.");
        yield return new Lesson("Voice88","Hands-on studio","Record a voice over a beat","Learn the difference between a backing track and a recorded take.",[
            "Export your practice beat as WAV. Open it in Audio editor, then return Home and open Record. Choose the backing option if available. Wear headphones.",
            "Select your microphone. Speak normally and watch the meter. If the loudest words distort, reduce input level. Record a short spoken count along with the beat.",
            "Stop and save the take. Listen to the file by itself. In Remix add the take and backing separately if the take contains voice alone.",
            "Zoom in on the first count. Adjust the take’s Timeline start or trim leading silence until it lines up with the beat. Save a new project."],
            "The count lands on the pulse without an echo or doubled backing. Try a second take without overwriting the first.","If the meter never moves, check Windows microphone access and input selection. Search Fix a late recording for timing problems.");
        yield return new Lesson("Finish88","Hands-on studio","Finish a short transition","Create a crossfade and compare the editable project with the exported audio.",[
            "In Remix add two files at least ten seconds long. Trim both to their first ten seconds. Use 100% tempo. Put clip one at timeline zero and clip two at eight seconds.",
            "Set a two-second fade out on clip one and a two-second fade in on clip two. Play from before the overlap. Adjust gain if the middle surges or dips.",
            "Save the editable mix. Export WAV for a full-quality copy or MP3 for a smaller listening file. Reopen the export in Audio editor."],
            "At normal tempo the two clips cover eighteen seconds. You hear one transition without a gap. The saved project still lets you move the clips.","If you hear a gap, check Timeline start rather than Source in. If MP3 export fails, save WAV first and review the FFmpeg setup.");
        yield return new Lesson("Setup88","Hands-on studio","Make the studio comfortable","Set up a readable workspace and learn where to find hidden controls.",[
            "Home → Switch to Beginner Mode simplifies Piano and Beats. Open Beats and use More tools to see the extra settings. Switch to full mode on Home when you want everything visible.",
            "Hover over a button or slider. Read the hint, move the control a little and put it back. Use F1 while the editor has focus to open its lesson. Ctrl+F searches inside Help.",
            "If themes are installed, press F10 in an editor. Try Daylight or High contrast, then Apply theme. Inspect the grid numbers and selection colour.",
            "If Home shows Settings, open it. Try a low startup volume and Preview. Clear Play sound with the LoopDesk logo and Save for a quiet launch. This setting leaves your music unchanged."],
            "Close and reopen the editor. Can you find the additional controls and search for a lesson without leaving the app?","If a button is missing, check More tools first. Older installations may lack themes or startup settings. Use Windows display scaling if the type is too small.");
        yield return new Lesson("Ear88","Hands-on studio","Train your ear in short sessions","Use the Theory trainer to learn a useful listening habit.",[
            "Home → Theory trainer. Turn down the volume before the first example. Read the question and listen once before looking at the choices.",
            "Choose an answer. Read the feedback even if you got it right. Say the musical term aloud and describe what you heard in plain words.",
            "Finish the questions. Pick one concept to reproduce in Piano or Beats. Try a single note and then a chord, or compare 80 BPM with 120 BPM."],
            "Explain the difference to someone without using the name of a control. Try the trainer again tomorrow.","If an example is silent, test playback in Piano first. Search for No sound in Help. Guessing a question is fine if you read the explanation afterward.");
    }

    static bool Checked88(string id)=>id is "Grid88" or "Kit88" or "Lock88";
    static bool Beats88(string id)=>id=="Kit88"||id=="Grid88";
    static bool Available88(string id){
        if(id=="Kit88")return typeof(RollScore).Assembly.GetType("LoopDesk.Audio.Recorded87")!=null;
#if !SELECTIVE88
        if(id=="Lock88")return false;
#endif
        return true;
    }
    static readonly Dictionary<string,int> cursors88=new();
    int Position88(Lesson t){
        if(testing||Checked88(t.Id))return 0;
        if(cursors88.TryGetValue(t.Id,out int step))return step;
        try{
            string p=Path.Combine(folder,"step-"+t.Id+".txt");
            if(File.Exists(p)&&int.TryParse(File.ReadAllText(p),out int n)&&n>=0&&n<=t.Steps.Length)return n;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){sessionOnly=true;}
        return 0;
    }
    void Remember88(Lesson t,int n){
        if(testing)return;
        last=t.Id;Store();
        if(Checked88(t.Id))return;
        cursors88[t.Id]=n;
        try{File.WriteAllText(Path.Combine(folder,"step-"+t.Id+".txt"),n.ToString());}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){sessionOnly=true;}
    }
    void Shortcuts88(Lesson t){
        string[] links=t.Id switch{
            "Path88" or "Start"=>["Grid88","Kit88","Mood88","Lock88","Voice88","Finish88"],
            "BeatWindow" or "Grid88"=>["Kit88","Swap88","Drums88"],
            "PianoWindow" or "Harmony"=>["Mood88","Lock88","Select88","Tone88"],
            "StudioWindow"=>["Voice88","Timing"],
            "RemixWindow" or "RackWindow"=>["Mix88","Finish88"],
            "Kit88"=>["Swap88","Drums88"],
            "Mood88"=>["Lock88","Select88"],
            _=>[]
        };
        if(links.Length==0)return;
        var wrap=new WrapPanel();article.Children.Add(wrap);
        foreach(string id in links){
            var item=For(id);
            if(item.Id==id)wrap.Children.Add(ActionLink(item.Name,item.Summary,()=>Go(id)));
        }
    }
    void Offer88(Lesson t){
        article.Children.Add(ListenPanel89(t.Id,()=>Owner));
        bool live=Checked88(t.Id);
        if(live&&!Available88(t.Id)){
            article.Children.Add(Words(t.Id=="Kit88"?"Install the 8.7 recordings to try this lab. Start with Build a pulse by ear today.":"Install selective regeneration to try this lab. You can still practise drawing chords.","Detail"));
            return;
        }
        bool fresh=live&&(Beats88(t.Id)?Owner is not BeatWindow:Owner is not PianoWindow);
        if(!live)article.Children.Add(Words("Self-guided. Close the card any time. Open this lesson again to continue at your saved step.","Muted",13));
        if(live)article.Children.Add(Words(fresh?"Opens a fresh practice editor. Check each step there. Save your work before closing it.":"Uses this editor. Save your work first. Start with a blank pattern or roll. Live checks restart at step one.","Muted",13));
        article.Children.Add(ActionLink(live?(fresh?"Open practice editor":"Coach me in this editor"):"Follow one step at a time",
            "Open a small movable guide. Only checks labelled Check are automatic.",()=>{
                if(testing)return;
                Quiet89();
                if(fresh){
                    Window tool=Beats88(t.Id)?new BeatWindow():new PianoWindow();
                    tool.Owner=this;
                    tool.ContentRendered+=Ready;
                    void Ready(object? s,EventArgs e){tool.ContentRendered-=Ready;Coach88(t,tool);}
                    tool.ShowDialog();Go(t.Id);
                }else if(Owner is Window host){
                    Coach88(t,host);Close();
                }else Coach88(t,this);
            },true));
    }
    sealed record GuideCard88(StudioGuide Guide,Lesson Topic);
    internal static void Launch88(Window home,Window tool){
        var card=home.OwnedWindows.OfType<Window>().FirstOrDefault(x=>x.Tag is GuideCard88);
        if(card?.Tag is not GuideCard88 info||Checked88(info.Topic.Id)){tool.ShowDialog();return;}
        bool resume=false;
        void Ready(object? s,EventArgs e){
            tool.ContentRendered-=Ready;
            if(!card.IsVisible)return;
            card.Close();
            info.Guide.Coach88(info.Topic,tool);
            resume=true;
        }
        tool.ContentRendered+=Ready;
        try{tool.ShowDialog();}
        finally{tool.ContentRendered-=Ready;}
        if(resume&&home.IsVisible&&last==info.Topic.Id&&!done.Contains(info.Topic.Id))
            info.Guide.Coach88(info.Topic,home);
    }
    void Coach88(Lesson t,Window tool){
        foreach(var old in tool.OwnedWindows.OfType<Window>().Where(x=>x.Tag is GuideCard88).ToArray())old.Close();
        var w=new Window{Owner=tool,Tag=new GuideCard88(this,t),Title="Practice  /  "+t.Name,Width=395,Height=Math.Min(660,SystemParameters.WorkArea.Height-55),MinWidth=285,MinHeight=245,
            ShowInTaskbar=false,Background=Ink("Shell"),Foreground=Ink("Text"),WindowStartupLocation=WindowStartupLocation.Manual};
        var area=SystemParameters.WorkArea;
        w.Left=Math.Max(area.Left,area.Right-w.Width-15);w.Top=area.Top+25;
        var panel=new StackPanel{Margin=new Thickness(15)};
        var scroll=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        w.Content=scroll;
        int step=Position88(t);
        bool live=Checked88(t.Id);
        Focus88? mark=null;AdornerLayer? layer=null;
#if SELECTIVE88
        RollNote[]? snapshot=null;
#endif
        void ClearMark(){
            if(mark!=null)layer?.Remove(mark);
            mark=null;layer=null;
        }
        void Mark(FrameworkElement? field){
            ClearMark();
            if(field==null||!field.IsVisible)return;
            field.BringIntoView();
            layer=AdornerLayer.GetAdornerLayer(field);
            if(layer!=null){mark=new Focus88(field){IsHitTestVisible=false};layer.Add(mark);}
        }
        void Paint(){
            ClearMark();panel.Children.Clear();scroll.ScrollToTop();
            Remember88(t,step);
            bool end=step==t.Steps.Length;
            panel.Children.Add(Words(end?"LISTEN & REFLECT":$"{(live?"CHECKED PRACTICE":"SELF-GUIDED")}    {step+1} / {t.Steps.Length}","Accent",13,true));
            panel.Children.Add(new ProgressBar{Maximum=t.Steps.Length,Value=step,Height=5,Foreground=Ink("Accent"),Background=Ink("Field"),Margin=new Thickness(0,2,0,10)});
            panel.Children.Add(Words(t.Name,"Text",19,true));
            panel.Children.Add(Words(end?t.Check:t.Steps[step],"Text",16));
            panel.Children.Add(ListenPanel89(t.Id,()=>tool));
            var feedback=Words(end?"Save your work separately. Finish records this lesson only.":live?"Try the action, then check it. A gold outline points to the next fix.":"Try this action, then click Next. Drag this window aside to see the editor.","Muted",13);
            panel.Children.Add(feedback);
            var controls=new WrapPanel();panel.Children.Add(controls);
            if(step>0)controls.Children.Add(ActionLink("Back","Review the previous instruction without undoing edits",()=>{step--;Paint();}));
            controls.Children.Add(ActionLink(end?"Finish":live?"Check":"Next",end?"Mark this lesson complete":live?"Inspect this step in your editor":"Continue when you have tried this step",()=>{
                if(end){
                    if(!testing){done.Add(t.Id);Remember88(t,0);}
                    w.Close();return;
                }
                if(live){
                    FrameworkElement? target=null;string? why="Use the matching practice editor.";
                    if(tool is BeatWindow beat)why=beat.Inspect88(t.Id,step,out target);
#if SELECTIVE88
                    if(tool is PianoWindow piano)why=piano.Inspect88(step,ref snapshot,out target);
#endif
                    if(why!=null){feedback.Text=why;feedback.Foreground=Ink("Accent");Mark(target);feedback.BringIntoView();return;}
                }
                step++;Paint();
            },true));
            controls.Children.Add(ActionLink("Hint","Show a troubleshooting tip",()=>{feedback.Text=t.Fix;feedback.BringIntoView();}));
            controls.Children.Add(ActionLink("Restart","Return to step one without clearing your music",()=>{step=0;Paint();}));
            if(sessionOnly)panel.Children.Add(Words("Progress may last only until you quit.","Muted",12));
        }
        w.Closed+=(_,_)=>ClearMark();
        Paint();w.Show();
    }
    public void Verify88(){
        if(!testing)throw new InvalidOperationException();
        VerifyLessons();
        foreach(var t in Workshops88()){
            Go(t.Id);
            if(current.Id!=t.Id||!Results().Contains(current))throw new Exception("Missing workshop "+t.Id);
        }
        foreach(string term in new[]{"dholak","tabla","selected pitches","reverb","crossfade"}){
            search.Text=term;if(Results().Length==0)throw new Exception("Missing search term "+term);
        }
        new BeatWindow().VerifyKit88();
        var beat=new BeatWindow();
        if(beat.Inspect88("Grid88",0,out _) == null && beat.Inspect88("Grid88",1,out _) == null)throw new Exception("Unexpected initial grid.");
        ((TextBox)beat.FindName("BpmBox")).Text="100";
        beat.ApplyTempo88();
        if(beat.Inspect88("Grid88",0,out _)!=null)throw new Exception("Tempo test failed.");
        for(int i=1;i<=3;i++){
            for(int j=0;j<8;j++){
                var error=beat.Inspect88("Grid88",i,out var target);
                if(error==null)break;
                if(target is not Button key)throw new Exception(error);
                key.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,key));
            }
            if(beat.Inspect88("Grid88",i,out _)!=null)throw new Exception("Grid check "+i);
        }
        if(beat.Inspect88("Grid88",4,out _) == null)throw new Exception("False playback pass.");
#if SELECTIVE88
        new PianoWindow().VerifyLock88();
#endif
        Console.WriteLine("PASS: workshops, guided grid and offline search");
    }
}