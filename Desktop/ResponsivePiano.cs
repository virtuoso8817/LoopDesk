using LoopDesk.Audio;
using NAudio.Wave;

namespace LoopDesk;

public partial class PianoWindow
{
    // Only the dispatcher touches these fields. One worker owns each preview's device.
    private static readonly SemaphoreSlim previewGate=new(1,1);
    private CancellationTokenSource? previewRequest,ideaRequest;
    private bool generating;
    private void InterruptWork(){
        var generation=ideaRequest;
        ideaRequest=null;
        generation?.Cancel();
        var preview=previewRequest;
        previewRequest=null;
        preview?.Cancel();
    }

    private static void RetirePianoDevice(IWavePlayer? player){
        if(player==null)return;
        _=Task.Run(()=>{
            try{player.Dispose();}
            catch(Exception error){System.Diagnostics.Trace.TraceWarning(error.ToString());}
        });
    }

    private async void PreviewRoll(){
        Halt();
        using var request=new CancellationTokenSource();
        var token=request.Token;
        previewRequest=request;
        try{
            var score=Current();
            if(score.Notes.Length==0){StatusLine.Text="Draw or generate notes first.";return;}
            bool loop=LoopToggle.IsChecked==true;
            StatusLine.Text="Preparing preview... Stop or Esc cancels.";
            // Coalesce rapid regenerations before opening a SoundFont or an audio device.
            await Task.Delay(160,token);
            var ready=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Task worker=Task.Run(async ()=>{
                await previewGate.WaitAsync(token).ConfigureAwait(false);
                try{
                    token.ThrowIfCancellationRequested();
                    var stream=new RollAudio(score,false,loop);
                    token.ThrowIfCancellationRequested();
                    using var output=new WasapiPlayerBuilder().Build();
                    var stopped=new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
                    output.PlaybackStopped+=(_,args)=>stopped.TrySetResult(args.Exception);
                    output.Init(stream.ToWaveProvider());
                    token.ThrowIfCancellationRequested();
                    await Dispatcher.InvokeAsync(()=>{
                        if(previewRequest!=request||token.IsCancellationRequested)return;
                        if(!ReferenceEquals(score.Notes,Roll.Notes)||Current()!=score||LoopToggle.IsChecked!=loop){
                            Halt();StatusLine.Text="Settings changed. Press Play to preview.";return;
                        }
                        audio=stream;device=output;live=false;bpm=score.Bpm;
                        Roll.CursorTick=0;Horizontal.Value=0;
                        SendPedal();
                        timer.Start();StatusLine.Text="Playing";
                    });
                    token.ThrowIfCancellationRequested();
                    output.Play();
                    ready.TrySetResult(true);
                    var failure=await stopped.Task.WaitAsync(token).ConfigureAwait(false);
                    if(failure!=null)throw failure;
                }
                finally{previewGate.Release();}
            },token);
            var deadline=Task.Delay(TimeSpan.FromSeconds(15),token);
            var winner=await Task.WhenAny(worker,ready.Task,deadline);
            if(winner==deadline){
                if(!token.IsCancellationRequested && previewRequest==request){
                    Halt();
                    StatusLine.Text="Preview timed out. Notes kept. Try a smaller bank or turn off Auto-play.";
                }
                // Observe eventual driver completion without blocking Stop, close, or retry.
                _=worker.ContinueWith(t=>System.Diagnostics.Trace.TraceError(t.Exception!.ToString()),
                    CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted,TaskScheduler.Default);
                return;
            }
            await worker;
            if(previewRequest==request)StatusLine.Text="Finished.";
        }
        catch(OperationCanceledException)when(token.IsCancellationRequested){}
        catch(Exception ex){
            if(previewRequest==request)StatusLine.Text="Preview unavailable. Notes kept. "+ex.Message;
        }
        finally{
            if(previewRequest==request){
                previewRequest=null;device=null;audio=null;timer.Stop();Roll.CursorTick=0;Roll.InvalidateVisual();
            }
        }
    }
}