using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using LoopDesk.Audio;

namespace LoopDesk;

public sealed class WaveView : FrameworkElement
{
    private Clip? clip;
    private int start,end,anchor;
    private double origin,zoom=1,down;
    private bool resizing;
    public event Action<int>? SeekRequested;
    public event Action<int,int>? Selected;
    private double Span=>(clip?.Frames??1)/zoom;
    public double Pixel(int frame)=>(frame-origin)*ActualWidth/Span;
    private int Frame(double x)=>(int)Math.Round(Math.Clamp(origin+Span*x/Math.Max(1,ActualWidth),0,clip!.Frames));
    public void Show(Clip audio,int a,int b)
    {
        if(clip!=audio){origin=0;zoom=1;}
        (clip,start,end)=(audio,a,b);InvalidateVisual();
    }
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if(clip==null || IsMouseCaptured)return;
        double fraction=e.GetPosition(this).X/Math.Max(1,ActualWidth);
        double t=origin+fraction*Span;
        if(Keyboard.Modifiers==ModifierKeys.Shift)origin-=Math.Sign(e.Delta)*Span*.15;
        else
        {
            zoom=Math.Clamp(zoom*(e.Delta>0?1.4:1/1.4),1,64);
            origin=t-Span*fraction;
        }
        origin=Math.Clamp(origin,0,clip.Frames-Span);
        InvalidateVisual();e.Handled=true;
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if(clip==null)return;
        if(e.ClickCount==2){origin=0;zoom=1;InvalidateVisual();return;}
        down=e.GetPosition(this).X;
        double a=Math.Abs(Pixel(start)-down),b=Math.Abs(Pixel(end)-down);
        resizing=Math.Min(a,b)<=8;
        anchor=resizing?(a<b?end:start):Frame(down);
        CaptureMouse();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if(clip==null)return;
        double x=e.GetPosition(this).X;
        Cursor=Math.Min(Math.Abs(Pixel(start)-x),Math.Abs(Pixel(end)-x))<=8?Cursors.SizeWE:Cursors.Cross;
        if(!IsMouseCaptured || Math.Abs(x-down)<3)return;
        int other=Frame(x);
        start=Math.Min(anchor,other);end=Math.Max(anchor,other);
        InvalidateVisual();
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if(!IsMouseCaptured)return;
        ReleaseMouseCapture();
        double x=e.GetPosition(this).X;
        int other=Frame(x);
        if(Math.Abs(x-down)<3 || anchor==other)SeekRequested?.Invoke(other);
        else Selected?.Invoke(Math.Min(anchor,other),Math.Max(anchor,other));
    }
    protected override void OnRender(DrawingContext dc)
    {
        double w=ActualWidth,h=ActualHeight;
        dc.DrawRectangle(StudioSkin.Paint("Canvas"),null,new Rect(RenderSize));
        if(clip==null || w<1 || h<36)return;
        RulerInk.Grid(dc,0,w,h,origin/clip.Rate,w*clip.Rate/Span);
        double a=Pixel(start),b=Pixel(end),mid=(h+26)/2;
        var tint=StudioSkin.Paint("Accent");
        if(start!=0 || end!=clip.Frames)dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(48,149,120,255)),null,new Rect(a,25,b-a,h-25));
        var live=new Pen(tint,1.6);var muted=new Pen(StudioSkin.Paint("Muted"),1.6);
        var peaks=clip.Peaks;
        for(double x=0;x<w;x+=2.5)
        {
            int j=Math.Min(peaks.Count-1,(int)((origin+x*Span/w)/clip.Frames*peaks.Count));
            int k=Math.Min(peaks.Count,(int)Math.Ceiling((origin+(x+2.5)*Span/w)/clip.Frames*peaks.Count));
            double peak=peaks[j];
            for(;j<k;j++)peak=Math.Max(peak,peaks[j]);
            double d=Math.Max(1,peak*(h-30)*.47);
            dc.DrawLine(x>=a && x<=b?live:muted,new Point(x,mid-d),new Point(x,mid+d));
        }
        foreach(var x in new[]{a,b})
        {
            dc.DrawLine(live,new Point(x,24),new Point(x,h));
            dc.DrawRoundedRectangle(tint,null,new Rect(x-5,24,10,14),3,3);
        }
    }
}