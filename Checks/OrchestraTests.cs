using LoopDesk.Audio;
using Xunit;
namespace LoopDesk.Checks;
public sealed class OrchestraTests
{
    [Theory]
    [InlineData("Flute",73,"Flute")]
    [InlineData("Violin",40,"Violin")]
    [InlineData("Cello",42,"Cello")]
    [InlineData("Viola",41,"Viola")]
    [InlineData("Harp",46,"Orchestral Harp")]
    [InlineData("Clarinet",71,"Clarinet")]
    [InlineData("Alto saxophone",65,"Alto Sax")]
    [InlineData("Orchestral strings",48,"Fast Strings")]
    public void CorrectProgramSelected(string name,int program,string preset)
    {
        var part=OrchestraPart.Parts.Single(p=>p.Label==name);
        var voice=new LibraryVoice(OrchestraPart.FileName,program,preset);
        Assert.Same(voice,part.Find([voice with{FileName="Wrong.sf2"},voice with{Program=0},voice]));
        var score=part.TestScore(voice.FileName,96);
        Assert.Equal(program,score.Program);Assert.Equal(voice.FileName,score.Bank);
        Assert.Equal(96,Assert.Single(score.Notes).Velocity);
        Assert.Equal(96000L,score.Frame(score.Length));
    }
    [Fact] public void NoSilentFallbackToOtherBanks()
    {
        foreach(var part in OrchestraPart.Parts){
            Assert.Null(part.Find([new LibraryVoice("another.sf2",part.Program,part.PresetWord)]));
            Assert.Null(part.Find([new LibraryVoice(OrchestraPart.FileName,part.Program,"Unrelated")]));
        }
    }
    [Fact] public void EightDistinctChoices()
    {
        Assert.Equal(8,OrchestraPart.Parts.Count);
        Assert.Equal(8,OrchestraPart.Parts.Select(p=>p.Program).Distinct().Count());
    }
    [Fact] public void ProjectKeepsVoiceAndRelinksAfterMoving()
    {
        var dir=Directory.CreateTempSubdirectory("LD71-");
        try{
            var file=Path.Combine(dir.FullName,"part.ldroll");
            var choice=OrchestraPart.Parts.Single(p=>p.Label=="Cello");
            var local=new LibraryVoice(Path.Combine(dir.FullName,OrchestraPart.FileName),42,"Cello");
            choice.TestScore(Path.Combine("old",OrchestraPart.FileName),95).Save(file);
            var saved=RollScore.Open(file);
            Assert.Same(local,LibraryVoice.Resolve([local],saved.Bank,saved.Program));
        }finally{dir.Delete(true);}
    }
    [Fact] public void TestVelocityStaysInMidiRange()
    {
        var part=OrchestraPart.Parts[0];
        Assert.Equal(1,part.TestScore(OrchestraPart.FileName,0).Notes[0].Velocity);
        Assert.Equal(127,part.TestScore(OrchestraPart.FileName,200).Notes[0].Velocity);
    }
}