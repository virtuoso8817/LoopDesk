namespace LoopDesk.Audio;

// The General MIDI bank and the Program field both use zero-based program numbers.
public sealed record OrchestraPart(string Label,int Program,string PresetWord,int TestKey,string Hint)
{
    public override string ToString()=>Label;
    public const string FileName="GeneralUser-GS.sf2";
    public static IReadOnlyList<OrchestraPart> Parts {get;}=Array.AsReadOnly(new OrchestraPart[]{
        new("Flute",73,"flute",72,"Try C5 and leave a breath between phrases."),
        new("Violin",40,"violin",69,"Try A4. Connect notes for a lyrical line."),
        new("Cello",42,"cello",48,"Try C3 for a warm low melody."),
        new("Viola",41,"viola",60,"Try C4 for an inner harmony."),
        new("Harp",46,"harp",64,"Try a chord with Down strum at 25 ms."),
        new("Clarinet",71,"clarinet",62,"Try D4 and vary velocity for gentle accents."),
        new("Alto saxophone",65,"sax",65,"Try F4 and leave space between phrases."),
        new("Orchestral strings",48,"strings",60,"Try sustained chords. This is the Fast Strings ensemble.")
    });
    public LibraryVoice? Find(IEnumerable<LibraryVoice> voices)=>voices.FirstOrDefault(v=>
        string.Equals(Path.GetFileName(v.FileName),FileName,StringComparison.OrdinalIgnoreCase)
        &&v.Program==Program&&v.Name.Contains(PresetWord,StringComparison.OrdinalIgnoreCase));
    public RollScore TestScore(string bank,int velocity)=>new RollScore(
        [new RollNote(TestKey,0,960,Math.Clamp(velocity,1,127))],120,0,1,bank,Program).Check();
}