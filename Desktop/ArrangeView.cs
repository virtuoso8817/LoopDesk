using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using LoopDesk.Audio;

namespace LoopDesk;

public static class RulerInk
{
    public static void Label(DrawingContext dc,string text,double x,double y,double max,Brush color,double size=12)
    {
        if(max<5) return;
        var t=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),size,color,1){MaxTextWidth=max,MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
        dc.DrawText(t,new Point(x,y));
    }
    public static string Clock(double sec)=>TimeSpan.FromSeconds(Math.Max(0,sec)).ToString(@"hh\:mm\:ss\.fff");
    public static void Grid(DrawingContext dc,double left,double width,double height,double origin,double scale)
    {
        double units=90/scale;
        double order=Math.Pow(10,Math.Floor(Math.Log10(units)));
        double ratio=units/order;
        double step=(ratio<=1?1:ratio<=2?2:ratio<=5?5:10)*order;
        var pen=new Pen(StudioSkin.Paint("Button"),1);
        for(double time=Math.Ceiling(origin/step)*step;time<origin+width/scale;time+=step)
        {
            double x=left+(time-origin)*scale;
            dc.DrawLine(pen,new Point(x,20),new Point(x,height));
            Label(dc,Clock(time),x+4,3,85,StudioSkin.Paint("Muted"),11);
        }
    }
}

public sealed class ArrangeView : FrameworkElement
{
    // LoopDesk lane hints
    public ArrangeView()
    {
        MouseMove+=(_,e)=>{
            var point=e.GetPosition(this);
            int i=LaneAt(point.Y);
            string? tip=null;
            if(!IsMouseCaptured && i>=0 && i<Data.Count && point.X<Side)
            {
                double local=point.Y-Y(i);
                if(local>=35 && local<=60 && point.X>=10 && point.X<=79)
                    tip=point.X<45?(Data[i].Mute?"Unmute this track.":"Mute this track without removing it."):(Data[i].Solo?"Turn off solo for this track.":"Solo this track to isolate it.");
                else if(local>=66 && local<=96)tip="Track gain. Drag left for quieter audio or right for louder audio. The midpoint is 100%. High gain can distort the mix.";
            }
            if(!Equals(ToolTip,tip))ToolTip=tip;
        };
        MouseLeave+=(_,_)=>ToolTip=null;
    }
    public const double Side=154,Top=30,Row=104;
    public IReadOnlyList<Lane> Data {get;set;}=Array.Empty<Lane>();
    public readonly Dictionary<string,PeakMap> Maps=new(StringComparer.OrdinalIgnoreCase);
    public int Chosen=-1;
    public double Origin,Scale=10,Scroll;
    public double ViewWidth=>Math.Max(1,ActualWidth-Side);
    public double TimeAt(double x)=>Math.Max(0,Origin+(x-Side)/Scale);
    public double Pixel(double time)=>Side+(time-Origin)*Scale;
    public int LaneAt(double y)=>y<Top ? -1 : (int)((y-Top+Scroll)/Row);
    public double Y(int i)=>Top+i*Row-Scroll;
    public Grip Hit(Region r,Point p,int i)
    {
        double x=Pixel(r.At),end=Pixel(r.End);
        if(p.Y-Y(i)<30)
        {
            double a=Math.Abs(p.X-Pixel(r.At+r.FadeIn)),b=Math.Abs(p.X-Pixel(r.End-r.FadeOut));
            if(Math.Min(a,b)<10) return a<=b?Grip.FadeIn:Grip.FadeOut;
        }
        if(Math.Min(Math.Abs(p.X-x),Math.Abs(p.X-end))<7)
            return Math.Abs(p.X-x)<Math.Abs(p.X-end)?Grip.Left:Grip.Right;
        return Grip.Move;
    }
    private static SolidColorBrush Ink(string hex)=>(SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
    private static readonly Brush[] colors=[Ink("#70E6CB"),Ink("#B4A1FF"),Ink("#FFA77F"),Ink("#7FC6FF"),Ink("#ED90B9")];
    protected override void OnRender(DrawingContext dc)
    {
        double w=ActualWidth,h=ActualHeight;
        dc.DrawRectangle(StudioSkin.Paint("Canvas"),null,new Rect(RenderSize));
        if(w<=Side || h<=Top) return;
        RulerInk.Grid(dc,Side,ViewWidth,h,Origin,Scale);
        if(Data.Count==0)
        {
            RulerInk.Label(dc,"Drop MP3 or WAV files here",Side+25,95,ViewWidth-30,StudioSkin.Paint("Accent"),19);
            RulerInk.Label(dc,"Each file gets its own lane.",Side+25,130,ViewWidth-30,StudioSkin.Paint("Muted"));
        }
        dc.PushClip(new RectangleGeometry(new Rect(0,Top,w,h-Top)));
        bool any=Data.Any(a=>a.Solo);
        for(int i=0;i<Data.Count;i++)
        {
            double y=Y(i);
            if(y+Row<Top || y>h) continue;
            var lane=Data[i];var r=lane.Audio;var tint=StudioSkin.Paint("Lane"+(i%colors.Length));
            var name=System.IO.Path.GetFileName(r.File);
            dc.DrawRectangle(i==Chosen?StudioSkin.Paint("Pick"):StudioSkin.Paint("Panel"),null,new Rect(0,y,Side-1,Row-2));
            RulerInk.Label(dc,$"{i+1:00}   {name}",9,y+9,136,tint);
            for(int k=0;k<2;k++)
            {
                bool on=k==0?lane.Mute:lane.Solo;
                dc.DrawRoundedRectangle(on?tint:StudioSkin.Paint("Button"),null,new Rect(10+37*k,y+35,32,24),4,4);
                RulerInk.Label(dc,k==0?"M":"S",20+37*k,y+38,18,on?StudioSkin.Paint("OnAccent"):StudioSkin.Paint("Text"));
            }
            RulerInk.Label(dc,$"{r.Gain*100:0}%",90,y+39,58,StudioSkin.Paint("Text"));
            dc.DrawRectangle(StudioSkin.Paint("Line"),null,new Rect(10,y+78,130,5));
            dc.DrawRectangle(tint,null,new Rect(10,y+78,65*r.Gain,5));
            dc.DrawEllipse(StudioSkin.Paint("Text"),null,new Point(10+65*r.Gain,y+80),4,4);
            dc.DrawLine(new Pen(StudioSkin.Paint("Button"),1),new Point(Side,y+Row-1),new Point(w,y+Row-1));
            double x=Pixel(r.At),right=Pixel(r.End),lo=Math.Max(x,Side),hi=Math.Min(right,w);
            if(hi<=lo) continue;
            dc.PushClip(new RectangleGeometry(new Rect(Side,y,ViewWidth,Row)));
            dc.PushOpacity(lane.Mute || (any&&!lane.Solo) ? .32:1);
            var rect=new Rect(x,y+5,Math.Max(1,right-x),Row-10);
            dc.PushOpacity(.19);dc.DrawRoundedRectangle(tint,null,rect,6,6);dc.Pop();
            dc.DrawRoundedRectangle(null,new Pen(i==Chosen?StudioSkin.Paint("Text"):tint,i==Chosen?1.6:1),rect,6,6);
            bool ready=Maps.TryGetValue(r.File,out var map);
            RulerInk.Label(dc,ready?name:"Reading peaks...",lo+12,y+9,hi-lo-22,tint);
            var peaks=new StreamGeometry();var curve=new StreamGeometry();
            using(var lines=peaks.Open())
            using(var edge=curve.Open())
            {
                for(double p=lo;p<hi;p+=2)
                {
                    double time=TimeAt(p),env=Arrangement.Envelope(r,time);
                    var q=new Point(p,y+95-67*env);
                    if(p==lo) edge.BeginFigure(q,false,false); else edge.LineTo(q,true,false);
                    double level=map?.Between(Arrangement.Source(r,time),Arrangement.Source(r,TimeAt(Math.Min(hi,p+2))))??0;
                    double extent=Math.Max(.5,31*env*Math.Min(1,r.Gain*level));
                    lines.BeginFigure(new Point(p,y+62-extent),false,false);
                    lines.LineTo(new Point(p,y+62+extent),true,false);
                }
            }
            dc.DrawGeometry(null,new Pen(tint,1.5),peaks);
            if(r.FadeIn+r.FadeOut>0) dc.DrawGeometry(null,new Pen(StudioSkin.Paint("Text"),.9),curve);
            foreach(double t in new[]{r.At+r.FadeIn,r.End-r.FadeOut})
                dc.DrawEllipse(StudioSkin.Paint("Text"),null,new Point(Pixel(t),y+19),5,5);
            dc.Pop();dc.Pop();
        }
        dc.Pop();
        dc.DrawRectangle(StudioSkin.Paint("Panel"),null,new Rect(0,0,Side,Top));
        RulerInk.Label(dc,"TRACKS    /    "+Data.Count,10,6,140,StudioSkin.Paint("Muted"),11);
    }
}