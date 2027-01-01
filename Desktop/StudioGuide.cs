using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
namespace LoopDesk;

public sealed partial class StudioGuide : Window
{
    public sealed record Lesson(string Id,string Group,string Name,string Summary,string[] Steps,string Check,string Fix)
    {
        public string Title=>Id switch{
            "MainWindow"=>"Audio editor","BeatWindow"=>"Beat studio","PianoWindow"=>"Piano roll",_=>Name};
        public bool Matches(string term){
            string synonyms=Id switch{
                "Silent"=>"silent silence hear hearing audio not working muted speakers headphones",
                "Timing"=>"latency delay out of sync lag",
                "StudioWindow"=>"mic vocals singing record voice",
                "BeatWindow"=>"drums drum machine rhythm how to make a beat",
                "PianoWindow"=>"tune how to play piano song melody",
                "Join"=>"how to make a song combine tracks",
                "Tone"=>"muffled muddy loud compressor equalizer",
                "Orchestra71"=>"sax wind string instruments not installed",
                "SampleLibrary7"=>"samples missing sounds instruments",
                "MainWindow"=>"trim cut song audio waveform",
                _=>""
            };
            string all=synonyms+" "+Group+" "+Title+" "+Name+" "+Summary+" "+string.Join(" ",Steps)+" "+Check+" "+Fix;
            return term.Split(' ',StringSplitOptions.RemoveEmptyEntries).All(w=>all.Contains(w,StringComparison.OrdinalIgnoreCase));
        }
    }
    static bool Has(string name)=>typeof(App).Assembly.GetType("LoopDesk."+name)!=null;
    static bool AudioHas(string name)=>typeof(LoopDesk.Audio.RollScore).Assembly.GetType("LoopDesk.Audio."+name)!=null;
    static bool Live=>typeof(LoopDesk.Audio.RollScore).Assembly.GetType("LoopDesk.Audio.LiveMix")!=null;
    static IEnumerable<Lesson> Build(){
        string apply=Live?"Valid changes update during playback. Use Check settings if a field seems wrong.":Has("ArrangeView")?"Choose Apply settings before switching clips.":"Choose Apply changes before switching clips.";
        string rack=Live?"Use Play / Pause in the rack. Move one slider slowly while listening. Done keeps the changes. Cancel restores the previous settings.":"Move one slider, choose Apply to clip and play the mix. Reopen the rack to compare another setting.";
        string theme=Has("StudioSkin")?"Press F10 in an editor for Themes. Try High contrast or Daylight for easier reading. Choose Apply theme to remember your choice. Cancel restores the previous palette.":"Use Windows display scaling if text is hard to read. Resize this guide and scroll its two panels independently.";
        yield return new Lesson("Start","First session","Start here","Pick one small result. You can make music without reading a score or owning a keyboard.",[
            "Begin with an empty practice project. If you already have work open, save it before experimenting. Turn your headphones down to a comfortable level.",
            "Want rhythm? Open Beats and follow First beat. Want a tune? Open Piano and follow First melody. Want to sing? Open Record and follow Recording studio. Already have a song? Use Open audio and follow Audio editor.",
            "Keep this guide beside your editor. Click a lesson title, try one action, then come back. F1 in a tool opens help for that tool. Ctrl+F searches while this guide has focus.",
            "For your first complete piece, follow First beat → First melody → Put them together → Save and recover → Export. Skip effects until you can hear both parts."],
            "You can name the tool where you will start and the kind of file you want at the end. Mark a lesson complete only when you can repeat it yourself.","No idea where to start? Clap and count “one, two, three, four” twice. Go to First beat and put a drum under each number.");
        if(Has("BeatWindow"))yield return new Lesson("BeatWindow","First session","First beat","Build a steady drum loop with the mouse. The picture below is a reference to copy into Beats.",[
            "Open Beats. Save any existing work first. Select pattern A, switch Chain off, set BPM to 100, Steps to 16 and Swing to 0. Use Clear on the practice pattern if it already has hits. Use Apply if shown.",
            "Each row is a sound. Each column is a moment in time. Count columns from the left starting at 1. The four groups begin on 1, 5, 9 and 13.",
            "Click Kick on 1 and 9. Click Snare on 5 and 13. Click Play loop. Say “one, two, three, four” with the alternating low thump and sharper crack.",
            "Click Closed hat on 1, 3, 5, 7, 9, 11, 13 and 15. Listen again and count “one and two and three and four and”. Click a lit cell to remove it.",
            "Stop. Save beat as Practice.ldbeat. To use four bars in Remix, set Export repeats to 4 and apply the settings before Export WAV. Save as Drums.wav."],
            "The hat ticks twice per beat while the kick and snare take turns. One bar lasts 2.4 seconds at 100 BPM. Four repeats last about 9.6 seconds.","Hearing extra drums? Check Chain, other lit cells and the selected pattern. If one row is silent, clear mute and solo before changing the volume.");
        if(Has("PianoWindow"))yield return new Lesson("PianoWindow","First session","First melody","Draw a four-beat phrase in Piano. The rows set pitch and time moves from left to right.",[
            "Save any current roll, choose New and select a piano sound. Set BPM to 100, Bars to 1, Grid to 1/4 and Chord to Note. Choose C and Major under Scale.",
            "Find C4 on the left. Click that key to hear the pitch. Click in the grid beside it at the beginning of Bar 1 to write a note. Each new note should span one beat.",
            "Moving one column right each time, draw E4 on beat 2, G4 on beat 3 and E4 on beat 4. Use + to zoom if needed. Press Play and listen with Loop enabled.",
            "Move just the last E4 down to C4. Play again. Which ending feels more settled? Use Undo to compare them. Right-click an unwanted block to erase it.",
            "Save as Practice.ldroll. To match four bars of drums, change Bars to 4, Shift-drag around the first four notes, Copy, click the ruler at Bar 2 and Paste. Repeat at bars 3 and 4 using the same copied phrase. Save, then choose WAV and name it Melody.wav."],
            "You hear four distinct notes per bar. Beat 3 is highest. With four filled bars the melody lasts about 9.6 seconds at 100 BPM.","If every click adds several notes, set Chord to Note. If the phrase has long gaps, check Bars and the note positions. If typing plays keys, click the number field first.");
        if(Has("PianoWindow")&&Has("BeatWindow"))yield return new Lesson("Join","First session","Put them together","Combine your two practice WAVs so the first notes land together.",[
            "Finish First beat and First melody. Keep both editable files. The WAVs are recordings of what those tools played. Later changes to notes or drums require a fresh WAV.",
            "Open one Remix window. Use Add tracks to bring in Drums.wav and Melody.wav. For each clip set Source in to 0, Source out to the end of the file, Timeline start to 0 and Tempo to 100%. "+apply,
            "Play the mix. Count four beats four times. Lower the louder part until you can sing the tune and still tap along with the kick. Try 70% gain on both clips as a starting point.",
            "Try delaying Melody by 2.4 seconds. The drums now get a one-bar introduction. Set Timeline start back to 0 for a simultaneous ending.",
            "Save the mix as Practice.ldmix if project saving is available. Export WAV, open it in the audio editor and listen from beginning to end."],
            "You can hear two parts at once and the fourth bar still lines up with the drums.","Off from the start? Check Timeline start and leading silence. Drifting later? Compare BPM in the two source projects, export repeats, Bars and the clip tempo percentages.");
        yield return new Lesson("MainWindow","First session","Audio editor","Find a phrase you like in an MP3 or WAV and loop it without changing the original.",[
            "Use Open audio or Ctrl+O. Select a local audio file. The waveform is a picture of sound over time. Taller areas usually indicate stronger sound.",
            "Press Space to play or pause. Click the waveform to jump. Drag across a short phrase from just before a strong beat to just before the equivalent beat in the next bar.",
            "Press L to turn Loop on. Listen across the join three times. Adjust one edge at a time. Use Set start or Set end at the current position to refine the range.",
            "Tick Export selection only, press Ctrl+E and choose a new WAV filename. Open the saved WAV to verify it. Select all restores the full range for your next export."],
            "The beat stays steady through the join. You hear the first hit once on each repeat.","A double hit means the selection may include the next downbeat. A click can mean a cut through a loud sound. Try a quieter boundary or a very short fade in Remix.");
        if(Has("StudioWindow"))yield return new Lesson("StudioWindow","First session","Recording studio","Capture a short vocal take and play it back before recording a full song.",[
            "Plug in headphones. Open Record, choose your microphone and use Refresh inputs if it was just connected. Leave Hear mic in headphones off initially to avoid echo.",
            "Set Count-in beats to 4 and Tempo to 100 BPM. A count-in gives you four beats to get ready. Set it to 0 if you want to start immediately. Try a practice take without a backing track first.",
            "Choose Record WAV and a new filename. After the count-in sing your loudest phrase for a few seconds. Watch the meter. If it hits the top repeatedly, reduce the microphone input level or move back.",
            "Click Stop and save. Select the saved take and Play take. Listen for crackling, room noise and missing beginnings. Record a second file so you can compare.",
            "For overdubbing, choose Backing track, use headphones and lower Backing volume until your voice is clear. Open in Remix to align your take with the backing audio. Check which tracks are present before adding the backing again."],
            "The loudest line stays clear and the first syllable is intact. The saved WAV opens on its own.","No input? Check Windows microphone access for desktop apps and the selected device. Hearing yourself twice? Turn off software monitoring if your interface already monitors the mic.");
        yield return new Lesson("Pulse","Music basics","Beat, bar and BPM","Feel the difference between speed and how many notes you play.",[
            "Tap your foot steadily and count 1, 2, 3, 4. Each tap is a beat. In these exercises four beats make one bar. Beat 1 is the downbeat.",
            "BPM means beats per minute. At 60 BPM each beat lasts one second. At 120 BPM each lasts half a second. The length of a four-beat bar in seconds is 240 divided by BPM.",
            "Clap once per tap for quarter notes. Now clap twice per tap for eighth notes. Keep your foot at the same speed. Sixteenth notes divide each tap into four positions.",
            "In a 16-step bar, step 5 is beat 2. Try an extra hit on step 7, halfway between beats 2 and 3. An unexpected accent between beats can make a groove bounce."],
            "You can double the number of claps without speeding up your foot.","If counting gets confusing, slow down and practise just beats 1 and 2. BPM controls the pulse. Grid controls where notes can land.");
        if(Has("PianoWindow"))yield return new Lesson("PitchBasics","Music basics","Notes, scales and keys","Learn the keyboard by ear. You only need a few keys to start.",[
            "In Piano, press C4 and then the nearest key above it, C#4. That small distance is a semitone. C4 to D4 spans two semitones, a whole step.",
            "Play C4 and C5. They share a letter but are an octave apart. The higher note vibrates twice as fast. The octave number helps you find the register.",
            "Set the scale root to C and the scale to Major. Try C D E F G A B and return to C. Highlighting is a visual guide. It still lets you draw other notes.",
            "Switch to C Natural minor and compare E with E-flat, shown as D#. Try ending a phrase on C. Notice how the other pitches change its character."],
            "You can find two versions of C and hear which is higher. You can explain why D# and E-flat share a key here.","Too many choices? Pick Major pentatonic with root C. Use only C, D, E, G and A for a minute, leaving a gap after every few notes.");
        if(Has("PianoWindow"))yield return new Lesson("Harmony","Music basics","Chords and harmony","Hear what changes when you move just one note.",[
            "A melody is a line you could hum. A chord is a group of notes played together. Start an empty practice roll, set Grid to 1/4 and choose Major under Chord.",
            "Click C4 at beat 1. The three blocks should be C4, E4 and G4. Choose Minor and click C4 on beat 3. These blocks are C4, D#4 and G4.",
            "Play the bar. Focus on the middle note. Both chords share the same low and high notes. Try describing the change in your own words.",
            "Switch back to Note before adding a melody. Try a single longer C3 beneath a chord. A low supporting note is a simple bass part."],
            "You can hear the change from major to minor and identify the one block that moved.","If the chord feels crowded, move the low supporting note down an octave or remove it. Leave some silence between chords when comparing sounds.");
        if(Has("PianoWindow"))yield return new Lesson("Edit","Music basics","Timing and expression","Fix one uneven note without flattening the whole performance.",[
            "Drag a block vertically for pitch and horizontally for timing. Drag its right edge for duration. Leave tiny gaps for separated notes or nearly touch the ends for a connected line.",
            "Shift-drag a box around the notes you intend to edit. Selected notes turn gold. Use Copy, click the ruler at the destination, then Paste. Undo if the copied part overlaps.",
            "Grid 1/4 gives four positions per bar. Try 1/8 for eight or 1/16 for sixteen. An eighth-note triplet splits a beat into three equal parts. Free allows finer placement.",
            "Quantize rounds note starts and lengths to the grid. Select notes first. With no selection it can affect the entire roll. Press Undo if a short note shifts too far.",
            "Velocity means how hard a note is struck. Select a note, move Velocity to 65 and click Set velocity. Compare it to a note at 100. A sampled instrument may change tone as well as volume."],
            "The strong note stands out without making the whole part louder.","For a stiff rhythm, leave the main beats aligned and vary the strength of the quieter notes. Change one thing per listen.");
        if(Has("PianoWindow"))yield return new Lesson("Devices","Music basics","Keyboard and MIDI","Use a computer keyboard or a connected controller to enter notes.",[
            "Click the roll away from text boxes. A W S E D F T G Y H U J K move upward in semitones. Start with A, S, D. Change Octave to move the playing range.",
            "Connect a MIDI keyboard, use Refresh and select it under MIDI in. MIDI sends information about keys and strength. LoopDesk supplies the sound.",
            "Enable Step input to write notes as you play. Start with Grid 1/4 and play one key at a time. Check where each note landed before speeding up.",
            "If a note keeps ringing, release the pedal and press Panic. Check sustain before disconnecting a controller."],
            "You can play a note without drawing it and enter a short sequence when Step input is enabled.","Keys typing into a field? Click the roll again. MIDI silent? Try the on-screen keyboard first. If that works, check the selected MIDI port and close other programs using it.");
        if(AudioHas("LibraryVoice"))yield return new Lesson("SampleLibrary7","Instruments","Choose a sound","Compare two instruments using the same notes, at a similar listening level.",[
            "Open Piano. Start with a short saved roll. Library lists the available sounds. Choose a preset, press Play and listen for how quickly each note starts and how it fades away.",
            "The built-in synth makes sound electronically. An SF2 SoundFont holds instrument sounds and playing instructions. A preset is one playable sound in that file. Program selects its number starting at 0.",
            "Choose Folder to open your LoopDesk Instruments directory. Put an uncompressed .sf2 file you have permission to use there. Choose Rescan and select the named preset from Library. Load SF2 can also open a specific bank.",
            "Save the roll under a new name. Keep the SoundFont available. Render to WAV if someone else needs to hear the same sound without installing the library."],
            "The same melody changes character when you switch sounds. The note positions stay put.","An empty list often means a different Documents folder or a zipped download. Use Folder to find the actual location. Keep a copy of the original bank before changing files.");
        if(AudioHas("LibraryVoice"))yield return new Lesson("Touch","Instruments","Sustain and strum","Learn why a piano rings and why a guitar chord feels like a sweep.",[
            "Select piano and draw short notes with gaps. Play once with Sustain off, then with it on. Released notes can continue under later notes until the pedal lifts or the loop ends.",
            "If two chords blur together, release sustain before the harmony changes. Try longer note blocks instead of holding the pedal for the entire section.",
            "Choose a guitar sound from Library. Set Chord to Major and draw one chord. Start with Strum Off. Now choose Down and set the spacing to 25 ms. The lowest note starts first.",
            "Compare Up for a high-to-low sweep and Alternate for changing directions. More milliseconds means a wider gap between notes. At 25 ms a three-note sweep spans about 50 ms from first attack to last."],
            "A chord spreads out while a single note stays in place. Shortening the spread brings the chord back together.","No strum? Check for multiple blocks starting at the same time. Choose Note and Strum Off when returning to a single-line melody.");
        if(AudioHas("OrchestraPart"))yield return new Lesson("Orchestra71","Instruments","Orchestra","Audition all eight sampled instruments. Choose the one that fits the job.",[
            "Open Piano and choose Flute under Orchestra. Set Velocity near 85 and click Test note. This stops playback to audition one note. It leaves your written notes untouched. Save a copy before changing your roll’s instrument.",
            "Compare Flute, Clarinet and Alto saxophone. Flute often feels light above piano. Clarinet has a rounded lower sound. Alto saxophone has a stronger edge. Leave short breath gaps between phrases.",
            "Compare Violin for a high line, Viola for the middle and Cello for a lower response. Test note uses a pitch suited to each sound. Play the same written phrase for a fair comparison of tone.",
            "Try Harp with a chord and Down strum around 25 ms. Turn strum off for Orchestral strings, the Fast Strings ensemble. Hold two or three notes together for a sustained background.",
            "For two sounds at once, save each part as a separate .ldroll, export each to its own WAV, then bring both into the same Remix window. Lower the background part until the melody is easy to follow."],
            "You can distinguish a plucked harp note from a sustained bowed sound and choose a lead and a backing instrument.","Test note disabled or fewer than 8 ready? Choose Folder and look for GeneralUser-GS.sf2. Restore that bank, choose Rescan and select the preset again. An empty roll can still audition a test note.");
        if(Has("PianoWindow")&&Has("BeatWindow"))yield return new Lesson("Arrange","Instruments","Arrange by ear","Give each part a job. Use the same four-bar exercise to practise contrast.",[
            "Start with drums and a melody. Count the bars out loud. In bar 1 introduce one sound. In bar 2 answer the first phrase. In bar 3 try a higher note. In bar 4 leave space for a return.",
            "Make a second roll with the same BPM and Bars. Try a low C on the first beat of each bar. Hold it for two beats. Listen with the main tune before adding more.",
            "Render that part to WAV, bring it into Remix at zero and start at low gain. Silence it temporarily. If the tune becomes clearer, try shorter bass notes or a lower register.",
            "For a question and answer, leave bars 2 and 4 empty in the first roll and put a different instrument in those bars on the second. Keep the leading silence when exporting so both parts align."],
            "You can hum the main idea and point to the exact moment another part answers it.","If everything sounds busy, remove one part for a whole bar. Silence can separate phrases more effectively than another effect.");
        if(Has("BeatWindow"))yield return new Lesson("Patterns","Rhythm and recording","Pads and variations","Turn one drum pattern into a changing groove.",[
            "Click a pad or use keys 1 to 8 away from a text field. Select a pad and Load sample to try a short percussion recording. Reset pad restores its built-in sound. Save your project first.",
            "Click a cell to add or remove a hit. Right-click a lit cell to cycle strength. Soften every other closed hat. Compare at the same BPM.",
            "Increase Swing from 0 to 15. Every second step arrives a little later. Listen for a lilt in the hat pattern. Return to 0 for evenly spaced steps.",
            "Choose pattern A, Copy, switch to B and Paste. Change the last two steps of B to make a small fill. Switch Chain on and enter A A A B. Apply if shown, then Play loop.",
            "With four 16-step patterns in the chain, Export repeats of 1 gives four bars. Save beat for editing and use Export WAV for a recording. Send to Remix also creates audio."],
            "You can hear the fill only on the fourth bar. Mute the hat row to hear how much rhythm it adds.","Unexpectedly long file? Export repeats multiplies the entire chain. Restore the selected pad with Reset pad only if you want to replace the custom sound.");
        if(Has("StudioWindow"))yield return new Lesson("Timing","Rhythm and recording","Fix a late recording","Separate a constant delay from a tempo problem.",[
            "Use headphones. Make a short practice take clapping with a steady backing beat. Save it under a new name. Compare the first and last claps with the backing.",
            "If each clap is equally late, the recording may have a fixed offset. Start with Correction at 0. A positive correction trims the beginning of a new take. Try a small value such as 20 ms and compare.",
            "A millisecond is one thousandth of a second. Too much trimming can lose a first consonant. Keep your original and test again before applying the idea to a full performance.",
            "If the gap grows over time, check backing tempo, count-in and the tempo setting on the imported clips. A fixed correction cannot repair changing timing."],
            "The first and last claps line up about equally well. You can explain whether you changed start time or speed.","If monitoring itself feels delayed, turn Hear mic in headphones off and listen to the saved result. Avoid recording a second copy of your backing through speakers.");
        yield return new Lesson("RemixWindow","Remix and effects","Remix","Make a crossfade between two clips and learn the three different time fields.",[
            "Mix Assist in Transition Studio compares tempo, key and energy. Select the first of two adjacent rows. Open How to mix and try the lessons with your clips. At 120 BPM four beats take two seconds. Compare Original cut, Preview idea and My mix. Use suggestion loads a choice. Save a copy before Keep joins both rows. Automation lanes in Transition Studio let you shape a join. Select the first of two adjacent audible rows. Check the BPM estimates, try Match B to A, then choose Mix volume and Dip. Compare Processed with Bypass. Save preset before Keep. For Transition Studio select the first of two adjacent audible rows. Check both BPM estimates and choose Match B to A to align the incoming clip. Compare Original cut and Processed. Drag a gold edge, then try Hear example. Keep joined clip merges the rows. Save a separate editable copy first. Choose Add tracks and select two recordings at least ten seconds long. Start with pitch 0, tempo 100% and Reverse off. Lower both gains to about 70% while testing.",
            "Source in and Source out refer to the original recording. Set them to 0 and 10 on each clip. Timeline start is where that chosen section begins in your mix. Start clip one at 0. "+apply,
            "Select the first clip, set overlap to 2 seconds and choose Crossfade with next. Clip two should start at 8 seconds. Clip one fades away as clip two arrives. If doing it manually, use a 2-second Fade out on one and a 2-second Fade in on two at 8 seconds.",
            "Play from before the join. Listen at seconds 8 through 10. If the middle sounds too loud lower the louder part. If the rhythms fight, try a shorter overlap or line up their strong beats."],
            "Two ten-second sections with a two-second overlap finish near 18 seconds. Both sounds are audible in the transition.","Hearing silence between songs? Check clip two’s Timeline start and whether its source begins with silence. A fade alone does not move a clip.");
        if(Has("ArrangeView"))yield return new Lesson("Timeline","Remix and effects","Timeline editing","Understand the difference between moving, trimming and splitting a clip.",[
            "Drag a clip body to move it in time. The audio content stays the same. Drag either side inward to trim what you hear. Use Fit if a clip is outside the visible area.",
            "Snap rounds placement to tenths of a second. Switch it off for finer placement. Use the mouse wheel to zoom around a difficult edit.",
            "Drag the top dots to fade the beginning or end. A very short fade can soften a click. A longer fade changes the musical entrance.",
            "Select the clip and click the ruler inside it. Press Ctrl+B to split. Try moving only the second piece. Click away from typing fields before Ctrl+Z to undo or Ctrl+Y to redo.",
            "M mutes a lane. S solos it so you can listen in isolation. Clear solo before judging the whole mix. Ctrl+C and Ctrl+V can duplicate a selected lane."],
            "You can shorten a section without changing which beat starts it, then move that section to a different time.","A split needs the cursor inside the selected clip. If a shortcut types text or edits a number, click the timeline first.");
        yield return new Lesson("Pitch","Remix and effects","Pitch, tempo and reverse","Change one property at a time to hear exactly what it does.",[
            "Play a familiar short clip in Remix. Start at Pitch 0, Tempo 100%, Reverse off. "+apply,
            "Set Pitch to +2 semitones. The tune moves up a whole step. Try −12 for an octave below the original. Return to 0. Large shifts can make voices sound unnatural.",
            "Tempo is a percentage of the clip’s original speed. At 50% a ten-second section lasts twenty seconds. At 200% it lasts five. Return to 100% and recheck the end time before making a transition.",
            "Turn Reverse on and listen to how a drum hit grows toward its attack. Turn it off again. For a rewind effect, isolate a short piece first and keep a copy of the original."],
            "You can hear the difference between a higher tune, a faster tune and a backward sound.","100% tempo means original speed, even if the recording was made at 85 BPM. To go from 100 to 110 BPM use 110% on a clip originally recorded at 100 BPM.");
        if(Has("RackWindow"))yield return new Lesson("RackWindow","Remix and effects","Clip effects","Compare processed and original sound at similar loudness.",[
            "In Remix select one clip and choose Add effects or Edit effects. Try Voice for speech, Space for depth or Punch for drums. Test a short familiar section.",
            rack,
            "Toggle Bypass rack to hear the untreated clip. Compare the same words or beats. If the new sound is much louder, reduce Output trim before deciding which version is clearer.",
            "Clear bypass to hear the effect again. Reset returns the settings to neutral. Keep an effect only if you can name what improved."],
            "You can switch between the original and processed sound and explain what changed besides loudness.","If the controls seem silent, check bypass, solo, mute, playback position and the selected clip. Room and echo tails finish at the clip edge.");
        if(Has("RackWindow"))yield return new Lesson("Tone","Remix and effects","EQ and dynamics","Clean up a recording without losing its natural sound.",[
            "EQ adjusts frequency bands. Bass at 110 Hz changes low weight. Mid at 1.2 kHz changes the body of a voice. Treble at 7.5 kHz changes brightness. Start by moving just one control 2 dB and returning it to 0.",
            "Try High-pass filter around 70 Hz on a voice to reduce low rumble. Raise it slowly until the voice thins, then back down. Start at 0 for a bass instrument.",
            "Gate threshold reduces quiet sound between words. Start with the gate off at 0. Try −55 dB and listen to the ends of words. Moving from −55 toward −35 cuts more quiet detail. Restore 0 if syllables vanish.",
            "Compressor reduces the difference between louder peaks and softer sounds. Compare 1 to 2 on the ratio control. Too much compression can flatten expression or make background noise more obvious.",
            "Output trim adjusts the final level of this clip. Reduce it if the sound distorts. Compare with bypass at a similar volume."],
            "The words remain clear, including the quiet endings. You can reduce noise without cutting out the performance.","Harsh voice? Undo a treble boost before adding more processing. A distorted original recording may need another take.");
        if(Has("RackWindow"))yield return new Lesson("Space","Remix and effects","Space and stereo","Use width, room and repeats without burying the melody.",[
            "Stereo balance moves the sound left or right. Begin in the centre at 0. Try moving one supporting part slightly left and another right. Keep checking on both headphones and speakers.",
            "Chorus adds gently shifting copies. Try 8% on a sustained sound. Reduce it if the pitch seems unsteady.",
            "Room reflections suggest a physical space. Start at 10%. Turn them down if words become hard to understand. Compare with 0%.",
            "Echo controls repeat level. Delay time controls the gap. Set Echo near 12% and Delay to 300 ms for eighth-note repeats at 100 BPM. A full beat in milliseconds equals 60000 divided by BPM.",
            "Turn Echo back to 0 and move Delay time. There should be little change without audible repeats. Listen through the clip end before exporting."],
            "You can distinguish a sense of room from a separate repeating sound.","If a phrase becomes muddy, bring the dry sound forward by reducing Room and Echo. The rack stops its tails at the clip boundary.");
        yield return new Lesson("Files","Save and share","Which file do I save?","Keep an editable copy and a listening copy. Give both the same base name.",[
            "Want to change drum hits later? Save beat creates .ldbeat. Want to move melody notes? Piano Save creates .ldroll. Retain any external SoundFont used by the roll.",
            "Want to keep the arrangement? Save a Remix project as .ldmix where available. It keeps your mixed clips and settings. Also keep your source beat and roll because rendered clips no longer contain editable note grids.",
            "MIDI stores musical instructions. Export MIDI to exchange notes and timing. The receiving instrument can sound different. Use Import MIDI on a fresh roll and check timing, chords and instrument choice.",
            "WAV stores the sound you hear and works well for further editing. MP3 uses compression to make a smaller listening copy. Repeated MP3 encoding can lose detail.",
            "Create a folder for each idea. Keep the source projects, recordings and exports together. Use names like River-v01 and River-v02 so you can compare changes later."],
            "You know which file to reopen to change a single hi-hat hit and which one to send to a friend for listening.","A WAV opened in Piano cannot recover your written notes. Reopen the original roll. Save a fresh WAV when you update the part.");
        if(Has("RackWindow"))yield return new Lesson("Projects","Save and share","Save and recover","Protect your arrangement and practise reopening it before a long session.",[
            "In Remix press Ctrl+S and save a .ldmix file. The project includes audio and can be much larger than a note file. Keep a separate backup of important recordings.",
            "Use Save as to make a second version before experimenting with cuts or effects. Keep beat and roll source files alongside it.",
            "Enable Recovery every 3 min for optional snapshots. Keep disk space free. Recovery runs when Remix is active and available between operations. Save manually after important changes.",
            "Use Open project or Ctrl+O inside Remix to reopen your saved copy. After an interruption choose Recover, check the audio and use Save as to preserve a recovered version separately."],
            "You can reopen a practice project and still move its clips, adjust gain and hear its effects.","If the wrong version opens, compare the filenames and modification times. Avoid overwriting a good save until you have listened to the recovered copy.");
        yield return new Lesson("Export","Save and share","Export WAV or MP3","Make a file someone can play without LoopDesk.",[
            "For a single recording use Export WAV in the audio editor. Check Export selection only before saving. In Piano and Beats check bar counts, blank patterns and repeats before rendering.",
            "For a finished arrangement use Remix. Clear unintended mute and solo settings. Play the quietest and loudest parts. Check the first attack, transitions and the very end.",
            "Choose Export WAV / MP3. Make a WAV master first. Use a new filename for an MP3 listening copy. Keep your editable project as well.",
            "Open the exported audio in the editor. Listen again, including the join between clips. Live preview and offline export can sound slightly different. Listen on a second device when possible."],
            "The exported file starts and ends where you expect and includes every intended part.","Too short? Check selection, source ranges, fades and repeats. If MP3 alone fails, export WAV first. In PowerShell run ffmpeg -hide_banner -encoders and look for libmp3lame. Restart LoopDesk after correcting FFmpeg.");
        yield return new Lesson("Silent","Get unstuck","No sound?","Find where silence starts. Change only one setting before each test.",[
            "At a low listening level, play a known working WAV in another app. Check the Windows output device and volume mixer. Then play that same file in LoopDesk’s audio editor and check Volume.",
            "If the editor works, try one built-in Piano key or drum pad. If it plays but your project is silent, look for empty steps, silent bars, the wrong pattern, zero gain or an inactive loop range.",
            "In Remix clear M and S on all lanes, start inside a clip, check Source in and out, and bypass effects. A high gate threshold or a very long fade can hide a quiet part.",
            "If only a sampled instrument is silent, check Library, Rescan and the sound file. For external MIDI, test the on-screen keys before reconnecting the controller."],
            "You know whether the failure affects the computer, LoopDesk, a particular project or one instrument.","Still stuck? Record the tool name, steps, file type, exact status message and whether an exported WAV plays in another app. Avoid turning every gain to maximum.");
        yield return new Lesson("Diagnose","Get unstuck","Clicks, noise or lag","Use a short comparison to diagnose distortion, crackling, delay and uneven timing.",[
            "Harsh peaks when layers overlap? Lower clip gains and Output trim. Make a test WAV. If each original is clean on its own, the combined level may have been too high.",
            "Click at a loop boundary? Move the edge slightly and listen for the join again. In Remix try a very short fade. A long fade can soften the first drum hit too much.",
            "Crackling only while playing? Close other busy programs, try fewer simultaneous effects and compare a short export. If the WAV is clean, the issue may be playback load.",
            "Echo while recording? Listen through headphones, disable duplicate monitoring and check that a microphone track has not been added twice.",
            "Muddy mix? Mute supporting layers one at a time. Reduce the busy part before raising the lead. A shorter room effect often helps more than extra treble."],
            "You can reproduce the issue in a short section and tell whether it survives export.","Keep your original project. Try one adjustment on a copy and compare at the same volume before making further changes.");
        yield return new Lesson("Keys","Get unstuck","Help and shortcuts","Use the keyboard without accidentally playing notes or editing a field.",[
            "F1 opens help for your current tool. In this guide use Ctrl+F to search, Enter in the search field to open the first match, and Escape to close. Click back in the editor to work beside the guide.",
            "Click outside a typing field before using editor shortcuts. Space plays or pauses in the audio editor, L toggles loop, Ctrl+O opens audio and Ctrl+E exports.",
            "Inside Remix, Ctrl+O opens a project where available. In Piano, Ctrl+C and Ctrl+V copy and paste notes. In Beats, keys 1 through 8 audition pads.",
            theme],
            "You can find a lesson using two words like “gate threshold” and return to your editor.","If a shortcut does the wrong thing, check which window has focus. Click the tool you intend to control first.");
        yield return new Lesson("Glossary","Get unstuck","Plain-language glossary","Search for one term with Ctrl+F. Then try it in a lesson.",[
            "Beat is the pulse. Bar is a group of beats. BPM measures pulse speed. Grid divides time. Swing delays alternating steps. Quantize rounds timing to the grid.",
            "Pitch is how high or low a sound is. An octave spans twelve semitones. Scale means a set of notes. A chord combines notes. A melody is a line of notes.",
            "Velocity is playing strength. Sustain lets released notes ring. Strum spreads chord notes over time. MIDI carries performance instructions. SF2 is a SoundFont instrument file.",
            "A sample is recorded sound used as building material. A clip places audio on a timeline. A lane holds a part of the arrangement. A loop repeats a range. A crossfade overlaps two fades.",
            "Gain changes signal level. dB measures level differences. Hz measures cycles per second. EQ changes tone by frequency. A compressor controls peaks. A gate quiets low-level sound. Bypass lets you hear the original.",
            "Latency means delay between an action and the sound. Clipping means a signal went beyond its available range and may sound distorted. Render means turn instructions and effects into audio."],
            "Explain one term aloud and point to its control in LoopDesk.","Try searching for the problem you hear, such as “late”, “quiet”, “echo” or “no sound”.");
    }
    public static readonly Lesson[] Topics=Build().Take(1).Concat(Workshops88()).Concat(Build().Skip(1)).ToArray();
    public static Lesson For(string id)=>Topics.FirstOrDefault(t=>t.Id==id)??Topics[0];
    static readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LoopDesk","Learning");
    static readonly string path=Path.Combine(folder,"progress-v1.txt");
    static readonly HashSet<string> done=new();
    static string last="Start";
    static bool read,sessionOnly;
    static void Restore(){
        if(read)return;
        read=true;
        try{
            if(!File.Exists(path))return;
            var lines=File.ReadAllLines(path);
            if(lines.Length>0)last=For(lines[0]).Id;
            foreach(var id in lines.Skip(1))if(Topics.Any(t=>t.Id==id))done.Add(id);
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){sessionOnly=true;}
    }
    static void Store(){
        try{
            Directory.CreateDirectory(folder);
            var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllLines(temp,new[]{last}.Concat(done));
            File.Move(temp,path,true);
            sessionOnly=false;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){sessionOnly=true;}
    }
    Brush Ink(string key)=>TryFindResource("LD"+key) as Brush??(key switch{
        "Shell"=>Brushes.MidnightBlue,"Field"=>Brushes.DarkSlateBlue,"Panel"=>new SolidColorBrush(Color.FromRgb(25,31,46)),
        "Accent"=>Brushes.Aquamarine,"OnAccent"=>Brushes.Black,"Muted"=>Brushes.LightSteelBlue,_=>Brushes.White});
    TextBlock Words(string text,string key="Text",double size=15,bool bold=false){
        var b=new TextBlock{Text=text,Foreground=Ink(key),FontSize=size,TextWrapping=TextWrapping.Wrap,
          FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(0,0,0,5),LineHeight=size*1.46};
        return b;
    }
    Button ActionLink(string label,string hint,Action click,bool accent=false){
        var b=new Button{Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,Foreground=Ink(accent?"OnAccent":"Text")},ToolTip=hint,Margin=new Thickness(0,2,6,4),
            HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(10,7,10,7),FontSize=14,
            Foreground=Ink(accent?"OnAccent":"Text"),Background=Ink(accent?"Accent":"Field")};
        AutomationProperties.SetName(b,label);
        b.Click+=(_,_)=>click();
        return b;
    }
    readonly TextBox search=new(){Padding=new Thickness(8,6,8,6),Margin=new Thickness(0,0,0,8),ToolTip="Search lesson titles, steps and fixes. Ctrl+F"};
    readonly StackPanel index=new(),article=new();
    readonly ScrollViewer body=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    readonly ScrollViewer nav=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Width=210};
    readonly Stack<string> history=new();
    readonly TextBlock progress;
    Lesson current=Topics[0];
    bool changing,testing;
    string resume="Start";
    public StudioGuide(string id):this(id,false){}
    public StudioGuide(string id,bool testMode){
        testing=testMode;
        if(!testing)Restore();
        resume=last;
        Title="LoopDesk   /   Learn music";Width=Math.Min(925,SystemParameters.WorkArea.Width);Height=Math.Min(735,SystemParameters.WorkArea.Height);
        MinWidth=550;MinHeight=385;FontSize=14;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=Ink("Shell");Foreground=Ink("Text");
        var layout=new DockPanel{Margin=new Thickness(14)};Content=layout;
        var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);
        var top=new DockPanel();header.Children.Add(top);
        progress=Words("","Muted",13);DockPanel.SetDock(progress,Dock.Right);top.Children.Add(progress);
        top.Children.Add(Words("Learn LoopDesk","Accent",21,true));
        var actions=new WrapPanel();header.Children.Add(actions);
        actions.Children.Add(ActionLink("Hands-on","Choose a guided exercise",()=>Go("Path88"),true)); actions.Children.Add(ActionLink("Start here","Choose your first music task",()=>Go("Start")));
        actions.Children.Add(ActionLink("Resume","Return to the last lesson from before you opened help",()=>Go(resume)));
        actions.Children.Add(ActionLink("Back","Return to the previous lesson",()=>{if(history.TryPop(out var previous))Go(previous,false);else Go("Start",false);}));
        actions.Children.Add(ActionLink("No sound?","Troubleshoot silent playback",()=>Go("Silent")));
        actions.Children.Add(ActionLink("Glossary","Look up music terms",()=>Go("Glossary")));
        header.Children.Add(Words("Search lessons   ·   Ctrl+F     Try “tabla”, “lock chords” or “no sound”","Muted",13));
        AutomationProperties.SetName(search,"Search lessons");header.Children.Add(search);
        search.Foreground=Ink("Text");search.Background=Ink("Field");search.CaretBrush=Ink("Accent");
        nav.Content=index;DockPanel.SetDock(nav,Dock.Left);layout.Children.Add(nav);
        body.Content=article;layout.Children.Add(new Border{Background=Ink("Panel"),CornerRadius=new CornerRadius(10),Padding=new Thickness(15,12,9,12),Child=body});
        search.TextChanged+=(_,_)=>{if(!changing)Draw(true);};
        search.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&Results().FirstOrDefault() is {} hit){Go(hit.Id);e.Handled=true;}};
        PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;Close();}
            else if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){search.Focus();search.SelectAll();e.Handled=true;}
        };
        SizeChanged+=(_,_)=>nav.Width=ActualWidth<715?157:210;
        Activated+=(_,_)=>UpdateCount();
        Jump(id);
    }
    void UpdateCount()=>progress.Text=$"{Topics.Count(t=>done.Contains(t.Id))} / {Topics.Length} completed"+(sessionOnly?" · session only":"");
    public void Jump(string id){
        if(IsVisible&&id=="MainWindow"&&current.Id!="Start")resume=current.Id;
        Go(id=="MainWindow"?"Start":id,false,false);
    }
    void Go(string id,bool push=true,bool remember=true){
        if(push&&current.Id!=id)history.Push(current.Id);
        current=For(id);
        changing=true;search.Clear();changing=false;
        if(remember&&!testing&&id!="Start"){last=current.Id;Store();}
        Draw(false);
    }
    Lesson[] Results()=>Topics.Where(x=>x.Matches(search.Text.Trim())).OrderByDescending(x=>x.Name.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
    void Draw(bool filtering){
        UpdateCount();var hits=Results();
        index.Children.Clear();article.Children.Clear();body.ScrollToTop();nav.ScrollToTop();
        if(hits.Length==0){
            article.Children.Add(Words("No lessons found","Accent",20,true));
            article.Children.Add(Words("Try a shorter phrase such as “fade”, “voice” or “loop”."));
            article.Children.Add(ActionLink("Show all lessons","Clear your search",()=>Go(current.Id)));return;
        }
        var view=filtering?hits[0]:current;
        string group="";
        foreach(var t in hits){
            if(group!=t.Group){group=t.Group;var heading=Words(group,"Muted",13,true);heading.Margin=new Thickness(3,10,0,3);index.Children.Add(heading);}
            var entry=ActionLink((done.Contains(t.Id)?"✓  ":"")+t.Name,t.Summary,()=>Go(t.Id),view==t);
            index.Children.Add(entry);
            if(view==t&&!filtering)entry.Loaded+=(_,_)=>entry.BringIntoView();
        }
        article.Children.Add(Words(view.Group+"   /   "+(Array.IndexOf(Topics,view)+1).ToString("00"),"Accent",13,true));
        article.Children.Add(Words(view.Name,"Text",23,true));
        article.Children.Add(Words(view.Summary,"Muted",16)); Offer88(view); Shortcuts88(view);
        if(view.Id=="BeatWindow"||view.Id=="PianoWindow")Diagram(view.Id=="BeatWindow");
        if(view.Id=="Start"){
            foreach(string key in new[]{"BeatWindow","PianoWindow","StudioWindow","MainWindow","Join","Files"}){
                var t=For(key);if(t.Id==key)article.Children.Add(ActionLink(t.Name,t.Summary,()=>Go(key)));
            }
        }
        int i=0;
        foreach(var step in view.Steps){
            var row=new DockPanel{Margin=new Thickness(0,9,7,0)};
            var number=Words((++i).ToString("00"),"Accent",15,true);number.Width=32;
            row.Children.Add(number);row.Children.Add(Words(step));article.Children.Add(row);
        }
        article.Children.Add(Words("Check your result","Accent",16,true));article.Children.Add(Words(view.Check));
        article.Children.Add(Words("If you get stuck","Accent",16,true));article.Children.Add(Words(view.Fix));
        var footer=new WrapPanel{Margin=new Thickness(0,10,0,0)};article.Children.Add(footer);
        footer.Children.Add(ActionLink(done.Contains(view.Id)?"Mark incomplete":"Mark complete","Change your private practice checklist",()=>{
            if(!done.Add(view.Id))done.Remove(view.Id);
            if(!testing){last=view.Id;Store();}Go(view.Id,true,false);
        },true));
        int next=Array.IndexOf(Topics,view)+1;
        if(view.Id=="Join")next=Array.IndexOf(Topics,For(Has("RackWindow")?"Projects":"Export"));
        if(view.Id=="Export")next=Topics.Length;
        if(next<Topics.Length)footer.Children.Add(ActionLink("Next  →  "+Topics[next].Name,"Read the next lesson",()=>Go(Topics[next].Id)));
        string[] related=view.Id switch{
            "PianoWindow"=>["Edit","Harmony","SampleLibrary7","Touch","Orchestra71","Devices"],
            "BeatWindow"=>["Pulse","Patterns","Join"],"StudioWindow"=>["Timing","RemixWindow"],
            "RemixWindow"=>["Timeline","Pitch","RackWindow","Projects","Export"],
            "RackWindow"=>["Tone","Space","Diagnose"],"Export"=>["Files","Pulse","Arrange"],
            "Orchestra71"=>["SampleLibrary7","Touch","Arrange"],_=>[]
        };
        if(related.Length>0){
            article.Children.Add(Words("Keep exploring","Accent",15,true));
            foreach(var key in related)if(For(key).Id==key)article.Children.Add(ActionLink(For(key).Name,For(key).Summary,()=>Go(key)));
        }

    }
    void Diagram(bool drums){
        article.Children.Add(Words(drums?"Copy the filled dots into Beats  ·  one bar":"Copy these blocks into Piano  ·  one bar","Accent",13,true));
        var grid=new Grid{Margin=new Thickness(0,2,6,4)};
        int count=drums?16:4;
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(45)});
        for(int j=0;j<count;j++)grid.ColumnDefinitions.Add(new ColumnDefinition());
        string[] labels=drums?["Kick","Snare","Hat"]:["G4","E4","C4"];
        for(int i=0;i<=3;i++){
            grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(23)});
            if(i>0){var name=Words(labels[i-1],"Text",12);Grid.SetRow(name,i);grid.Children.Add(name);}
            for(int j=0;j<count;j++){
                bool on=i>0&&(drums?(i==1?j%8==0:i==2?j%8==4:j%2==0):(i==1?j==2:i==2?j==1||j==3:j==0));
                var word=Words(i==0?(j+1).ToString():on?"●":"",on?"OnAccent":"Muted",drums?10:12,true);
                word.HorizontalAlignment=HorizontalAlignment.Center;word.VerticalAlignment=VerticalAlignment.Center;word.Margin=new Thickness(0);
                var cell=new Border{Background=Ink(on?"Accent":i==0?"Panel":"Field"),Child=word,CornerRadius=new CornerRadius(3),Margin=new Thickness(drums&&j%4==0?3:1,1,1,1)};
                Grid.SetRow(cell,i);Grid.SetColumn(cell,j+1);grid.Children.Add(cell);
            }
        }
        article.Children.Add(grid);
    }
    public void VerifyLessons(){
        if(!testing)throw new InvalidOperationException();
        if(Topics.Select(t=>t.Id).Distinct().Count()!=Topics.Length)throw new Exception("Duplicate lesson.");
        foreach(var t in Topics){
            if(t.Steps.Length<3||string.IsNullOrWhiteSpace(t.Fix)||string.IsNullOrWhiteSpace(t.Check))throw new Exception(t.Id);
            Go(t.Id);if(current!=t||article.Children.Count<8)throw new Exception("Missing article "+t.Id);
            foreach(var size in new[]{new Size(560,400),new Size(910,690)}){
                var host=(FrameworkElement)Content;host.Measure(size);host.Arrange(new Rect(size));host.UpdateLayout();
            }
        }
        search.Text="zz_no_results";if(Results().Length!=0)throw new Exception("Empty search");
        search.Text="crossfade";if(!Results().Any(x=>x.Id=="RemixWindow"))throw new Exception("Search");
        Jump("PianoWindow");if(current.Id!="PianoWindow"||search.Text.Length!=0)throw new Exception("Context help");
    }
}