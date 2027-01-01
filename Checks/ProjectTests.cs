using System.IO.Compression;
using System.Text.Json;
using LoopDesk.Audio;
using Xunit;

namespace LoopDesk.Checks;

public sealed class ProjectTests:IDisposable
{
    private readonly DirectoryInfo root=Directory.CreateTempSubdirectory("LoopDesk Project ");
    private string P(string name)=>Path.Combine(root.FullName,name);
    private string Project=>P("test.ldmix");
    public void Dispose()=>root.Delete(true);
    private Region Tone()
    {
        string path=P("test sample.wav");
        var data=new float[48000];
        for(int i=0;i<data.Length;i++)data[i]=(float)(.2*Math.Sin(Math.Tau*880*i/48000));
        new Clip(data,48000,1).Export("source.wav",path,0,data.Length,1);
        return new Region(path,0,1);
    }
    private static MixState State(Region region)=>new([new Lane(region)],0,.25,true);
    [Fact] public void DefaultRackIsTransparent()=>Assert.Empty(new MixFx().Filters());
    [Fact] public void BypassSkipsProcessing()=>Assert.Empty((MixFx.Space with {Bypass=true}).Filters());
    [Theory]
    [InlineData(13,0,1)]
    [InlineData(0,101,1)]
    [InlineData(0,0,20)]
    public void RejectInvalidValues(int low,int pan,int ratio)=>
        Assert.Throws<InvalidDataException>(()=>new MixFx(Low:low,Pan:pan,Ratio:ratio).Validate());
    [Fact] public void SplitRetainsSettings()
    {
        var a=Tone() with {Effects=MixFx.Punch};
        var pair=a.Split(.5);
        Assert.Equal(a.Effects,pair.Left.Effects);Assert.Equal(a.Effects,pair.Right.Effects);
    }
    [Fact] public void CrossfadeKeepsSeparateRacks()
    {
        var a=Tone() with {Effects=MixFx.Space};
        var pair=a.Crossfade(a with {Effects=MixFx.CleanVoice},.25);
        Assert.Equal(a.Effects,pair.First.Effects);Assert.Equal(MixFx.CleanVoice,pair.Next.Effects);
    }
    [Fact] public void OneAssetForMultipleClips()
    {
        var a=Tone();
        MixProject.Save(Project,new MixState([new Lane(a),new Lane(a with {At=1})],1,1,true));
        using var zip=ZipFile.OpenRead(Project);
        Assert.Equal(2,zip.Entries.Count);
    }
    [Fact] public void CanMoveProjectWithoutSource()
    {
        var a=Tone() with {Effects=MixFx.Space,Reverse=true,Gain=.25,Tempo=1.5,At=4,FadeIn=.1};
        MixProject.Save(Project,new MixState([new Lane(a,true,true)],0,4,true));
        File.Delete(a.File);File.Move(Project,P("new.ldmix"));
        var state=MixProject.Open(P("new.ldmix"),P("assets"));
        var lane=state.Lanes.Single();
        Assert.True(File.Exists(lane.Audio.File));Assert.True(lane.Mute&&lane.Solo&&state.Snap);
        Assert.Equal(a,lane.Audio with {File=a.File});Assert.Equal(4d,state.Cursor);
    }
    [Fact] public void SavedProjectContainsNoOriginalDirectory()
    {
        MixProject.Save(Project,State(Tone()));
        using var zip=ZipFile.OpenRead(Project);
        using var reader=new StreamReader(zip.GetEntry("mix.json")!.Open());
        Assert.DoesNotContain(root.Name,reader.ReadToEnd());
    }
    [Fact] public void CorruptManifestCannotReferenceOutsideFile()
    {
        using(var zip=ZipFile.Open(Project,ZipArchiveMode.Create))
        using(var stream=zip.CreateEntry("mix.json").Open())
            JsonSerializer.Serialize(stream,State(new Region("../outside.wav",0,1)));
        Assert.Throws<InvalidDataException>(()=>MixProject.Open(Project,P("extract")));
        Assert.False(Directory.Exists(P("extract")));
    }
    [Fact] public void RejectUnknownProjectVersion()=>
        Assert.Throws<InvalidDataException>(()=>new MixState([],-1,0,false,99).Validate());
    [Fact] public void MissingSourcePreservesPreviousSave()
    {
        var a=Tone();MixProject.Save(Project,State(a));File.Delete(a.File);
        Assert.Throws<FileNotFoundException>(()=>MixProject.Save(Project,State(a)));
        Assert.Single(MixProject.Open(Project,P("extract")).Lanes);
    }
    [Fact] public void CancellationPreservesPreviousSave()
    {
        var a=Tone();MixProject.Save(Project,State(a));
        Assert.Throws<OperationCanceledException>(()=>MixProject.Save(Project,State(a),new CancellationToken(true)));
        Assert.Single(MixProject.Open(Project,P("extract")).Lanes);
    }
    [Fact] public void SecondSaveUpdatesSettings()
    {
        var a=Tone();MixProject.Save(Project,State(a));
        MixProject.Save(Project,State(a with {Effects=MixFx.CleanVoice}));
        Assert.Equal(MixFx.CleanVoice,MixProject.Open(Project,P("assets")).Lanes.Single().Audio.Effects);
    }
    [Fact] public void EmptyProjectRoundTrip()
    {
        MixProject.Save(Project,new MixState([],-1,0,false));
        Assert.Empty(MixProject.Open(Project,P("empty")).Lanes);
    }
    [Theory]
    [InlineData(".wav")]
    [InlineData(".mp3")]
    public async Task AllEffectsRenderWithinBounds(string ext)
    {
        var a=Tone() with {Effects=new MixFx(3,-2,2,85,-50,4,25,35,380,25,25,-3)};
        string output=P("mix"+ext);
        await Remix.Render([a],output);
        var result=Clip.Open(output);
        Assert.InRange(result.Frames,47000,52000);
        Assert.True(result.Peaks.Max()>.001f);
    }
    [Fact] public async Task BypassAndDryProduceSameWave()
    {
        var a=Tone();
        await Remix.Render([a],P("dry.wav"));
        await Remix.Render([a with {Effects=MixFx.Space with {Bypass=true}}],P("bypass.wav"));
        Assert.True(File.ReadAllBytes(P("dry.wav")).SequenceEqual(File.ReadAllBytes(P("bypass.wav"))));
    }
    [Fact] public void RejectAudioFilenameAsProject()
    {
        var a=Tone();
        Assert.Throws<IOException>(()=>MixProject.Save(a.File,State(a)));
        Assert.Equal(48000,Clip.Open(a.File).Frames);
    }
}