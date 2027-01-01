using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using LoopDesk.Audio;

namespace LoopDesk;

public partial class RemixWindow
{
    private string? projectFile;
    private Lane[] savedLanes=[];
    private Lane[] recovered=[];
    private readonly List<string> workFolders=new();
    private readonly DispatcherTimer autosave=new(){Interval=TimeSpan.FromMinutes(3)};
    private readonly RecoverySlot recovery = new();
    private string recoveryFile => recovery.Current;
    private bool recoveredSnap;
    private bool writingRecovery;
    private bool savedSnap;
    private bool Unsaved=>!items.SequenceEqual(savedLanes) || savedSnap!=(SnapBox.IsChecked==true);
    private bool PendingInspector()
    {
        if(selected<0 || selected>=items.Count)return false;
        var r=items[selected].Audio;
        return InBox.Text!=N(r.From) || OutBox.Text!=N(r.To) || AtBox.Text!=N(r.At) ||
            PitchBox.Text!=N(r.Pitch) || TempoBox.Text!=N(r.Tempo*100) ||
            GainBox.Text!=N(r.Gain*100) || InFade.Text!=N(r.FadeIn) ||
            OutFade.Text!=N(r.FadeOut) || (ReverseBox.IsChecked==true)!=r.Reverse;
    }
    private void StartProjects()
    {
        autosave.Tick+=async (_,_)=>{
            if(RecoverBox.IsChecked!=true || !IsActive || writingRecovery || job!=null || original!=null ||
                !Unsaved || items.Count==0 || (items.SequenceEqual(recovered) && recoveredSnap==(SnapBox.IsChecked==true)))return;
            writingRecovery=true;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(recoveryFile)!);
                var copy=CaptureMix();
                string destination = recoveryFile;
                var cancel = lifetime.Token;
                await Task.Run(()=>MixProject.Save(destination,copy,cancel));
                if (cancel.IsCancellationRequested || !recovery.Accepts(destination)) return;
                recoveredSnap = copy.Snap;
                recovered=copy.Lanes;
                if(job==null)Message.Text="Recovery snapshot saved at "+DateTime.Now.ToShortTimeString();
            }
            catch(OperationCanceledException){}
            catch(Exception ex){Monitor96.Report("Recovery save",ex);Message.Text="Recovery save failed: "+ex.Message;}
            finally{writingRecovery=false;}
        };
        autosave.Start();
        Closed+=(_,_)=>{
            autosave.Stop();
            foreach(string folder in workFolders)
            {
                try{Directory.Delete(folder,true);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        };
    }
    private MixState CaptureMix()=>new(items.ToArray(),selected,cursor,SnapBox.IsChecked==true);
    private void EditFx(object sender,RoutedEventArgs e)=>Attempt(()=>
    {
        ApplyNow();
        int i=Index;
        StopPreview();
        var window=new RackWindow(items[i].Audio){Owner=this};
        if(window.ShowDialog()==true)
        {
            var lane=items[i];
            ChangeLane(i,lane with {Audio=lane.Audio with {Effects=window.Result}});
            Message.Text=window.Result.Bypass?"Rack bypassed.":"Rack applied. Play the mix to preview.";
        }
    });
    private bool AllowReplace()
    {
        return (!Unsaved && !PendingInspector()) || MessageBox.Show(this,"Discard changes to this arrangement? Save Project first to keep them.",
            "LoopDesk",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
    }
    private void ProjectTitle()=>Title="LoopDesk  /  "+(projectFile==null?"Untitled mix":Path.GetFileName(projectFile));
    private void ReplaceMix(MixState state,string? name)
    {
        var durations=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
        foreach(var lane in state.Lanes)
            if(!durations.ContainsKey(lane.Audio.File)) durations[lane.Audio.File]=Remix.Load(lane.Audio.File).To;
        StopPreview();history=new EditHistory();clipboard=null;
        items.Clear();items.AddRange(state.Lanes);savedLanes=name==null?[]:items.ToArray();
        recovery.Rotate(); recovered=[];lengths.Clear();Board.Maps.Clear();
        foreach(var asset in durations)lengths[asset.Key]=asset.Value;
        savedSnap=state.Snap;
        SnapBox.IsChecked=state.Snap;cursor=state.Cursor;fit=true;projectFile=name;
        ProjectTitle();if(projectFile!=null)Recent95.Update(projectFile);Refresh(state.Selected);
    }
    private void NewProject(object s,RoutedEventArgs e)=>Attempt(()=>
    {
        if(!AllowReplace())return;
        ReplaceMix(new MixState([],-1,0,false),null);Message.Text="New mix.";
    });
    private async void OpenProject(object s,RoutedEventArgs e)=>await ReadProject(false);
    private async void RecoverProject(object s,RoutedEventArgs e)=>await ReadProject(true);
    private async Task ReadProject(bool recovery)
    {
        if(job!=null || original!=null)return;
        var d=new OpenFileDialog{Filter="LoopDesk mix|*.ldmix"};
        if(recovery)
        {
            string folder=Path.GetDirectoryName(recoveryFile)!;
            if(!Directory.Exists(folder)){Message.Text="No recovery snapshots yet.";return;}
            d.InitialDirectory=folder;
        }
        if(d.ShowDialog(this)!=true || !AllowReplace())return;
        string file=d.FileName;
        string dir=Path.Combine(Path.GetTempPath(),"LoopDesk-"+Guid.NewGuid().ToString("N"));
        await ProjectWork("Opening and validating embedded audio...",async token=>
        {
            var state=await Task.Run(()=>MixProject.Open(file,dir,token),token);
            workFolders.Add(dir);
            ReplaceMix(state,recovery?null:file);
            Message.Text=recovery?"Recovered. Choose Save as to keep this mix.":"Opened "+file;
        });
    }
    private async void SaveProject(object s,RoutedEventArgs e)=>await WriteProject(false);
    private async void SaveProjectAs(object s,RoutedEventArgs e)=>await WriteProject(true);
    private async Task WriteProject(bool ask)
    {
        if(job!=null||original!=null)return;
        string? file=projectFile;
        if(ask||file==null)
        {
            var d=new SaveFileDialog{Filter="LoopDesk mix|*.ldmix",DefaultExt=".ldmix",FileName=file==null?"My mix.ldmix":Path.GetFileName(file)};
            if(d.ShowDialog(this)!=true)return;
            file=d.FileName;
        }
        await ProjectWork("Packing source files...",async token=>
        {
            if(PendingInspector())ApplyNow();
            var copy=CaptureMix();
            await Task.Run(()=>MixProject.Save(file,copy,token),token);
            savedLanes=copy.Lanes;savedSnap=copy.Snap;projectFile=file;ProjectTitle();if(projectFile!=null)Recent95.Update(projectFile);Message.Text="Saved "+file;
        });
    }
    private async Task ProjectWork(string label,Func<CancellationToken,Task> action)
    {
        using var cancel=new CancellationTokenSource();
        job=cancel;Editor.IsEnabled=TransportBar.IsEnabled=false;
        try{StopPreview();Message.Text=label;await action(cancel.Token);}
        catch(OperationCanceledException){Message.Text="Cancelled.";}
        catch(Exception ex){Monitor96.Report("Workspace operation",ex);Message.Text=ex.Message;}
        finally{job=null;Editor.IsEnabled=TransportBar.IsEnabled=true;}
    }
}