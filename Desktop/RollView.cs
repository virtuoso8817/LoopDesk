using LoopDesk.Audio;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace LoopDesk;

public sealed class RollView:FrameworkElement
{
    public const int Side=68,Header=27,Row=19;
    public double Scale=.19;
    public int First=0,Highest=79,Root,Mode=1,GridUnit=120,Chord,Strength=96,CursorTick;
    public RollNote[] Notes=[];
    public readonly HashSet<int> Selected=new();
    public readonly HashSet<int> Playing=new();
    public event Action<RollNote[]>? Commit;
    public event Action<int,int>? Sound;
    public event Action? Changed;
    private Point start;
    private RollNote[]? before;
    private int held=-1,dragIndex;
    private bool resize,box;
    private Rect marquee;
    private readonly Brush dark=StudioSkin.Paint("Canvas"),keyColor=StudioSkin.Paint("Panel"),
        scaleColor=StudioSkin.Paint("Scale");
    private readonly Pen thin=new(StudioSkin.Paint("Button"),1),bold=new(StudioSkin.Paint("Muted"),1);
    private static readonly string[] names=["C","C#","D","D#","E","F","F#","G","G#","A","A#","B"];
    public static string NameOf(int k)=>names[k%12]+(k/12-1);
    public double X(int tick)=>Side+(tick-First)*Scale;
    private int Tick(double x)=>Math.Clamp(RollScore.Round((int)((x-Side)/Scale+First),GridUnit),0,RollScore.Max-1);
    private int Pitch(double y)=>Math.Clamp(Highest-(int)((y-Header)/Row),0,127);
    private Rect Bounds(RollNote n)=>new(X(n.Tick),Header+(Highest-n.Key)*Row+1,Math.Max(3,n.Duration*Scale-1),Row-2);
    private static void Text(DrawingContext d,string s,double x,double y,Brush ink)
    {
        d.DrawText(new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,ink,1),new Point(x,y));
    }
    protected override void OnRender(DrawingContext d)
    {
        double w=ActualWidth,h=ActualHeight;
        d.DrawRectangle(dark,null,new Rect(RenderSize));
        if(w<=Side||h<=Header)return;
        for(int k=Highest;k>=0;k--)
        {
            double y=Header+(Highest-k)*Row;
            if(y>h)break;
            bool black=names[k%12].Length==2;
            d.DrawRectangle(RollScore.InScale(k,Root,Mode)?scaleColor:black?dark:keyColor,null,new Rect(Side,y,w-Side,Row));
            d.DrawRectangle(Playing.Contains(k)?Brushes.Aquamarine:black?Brushes.Black:Brushes.GhostWhite,null,new Rect(0,y,Side-2,Row-1));
            Text(d,NameOf(k),20,y+2,black&&!Playing.Contains(k)?Brushes.White:Brushes.Black);
        }
        int unit=GridUnit==1?120:GridUnit;
        for(int t=(First+unit-1)/unit*unit;t<=RollScore.Max && X(t)<w;t+=unit)
        {
            double x=X(t);bool bar=t%1920==0;
            d.DrawLine(bar?bold:thin,new Point(x,bar?0:Header),new Point(x,h));
            if(bar)Text(d,"Bar "+(t/1920+1),x+5,5,StudioSkin.Paint("Muted"));
            else if(t%480==0&&Scale>.09)Text(d,(1+t%1920/480).ToString(),x+3,5,StudioSkin.Paint("Muted"));
        }
        d.PushClip(new RectangleGeometry(new Rect(Side,Header,w-Side,h-Header)));
        for(int i=0;i<Notes.Length;i++)
        {
            var n=Notes[i];var r=Bounds(n);
            if(r.Right<Side||r.Left>w||r.Bottom<Header||r.Top>h)continue;
            d.PushOpacity(.43+.57*n.Velocity/127);
            d.DrawRoundedRectangle(Selected.Contains(i)?Brushes.Gold:Brushes.MediumAquamarine,null,r,3,3);d.Pop();
            if(n.ChordLocked)d.DrawRectangle(Brushes.Gold,null,new Rect(r.X,r.Y,r.Width,3));
            if(r.Width>35)Text(d,NameOf(n.Key),r.X+4,r.Y+1,Brushes.Black);
            if(r.Width>10)d.DrawLine(thin,new Point(r.Right-4,r.Top+3),new Point(r.Right-4,r.Bottom-3));
        }
        if(box)d.DrawRectangle(null,new Pen(Brushes.White,1),marquee);
        d.Pop();
        if(X(CursorTick)>=Side)d.DrawLine(new Pen(StudioSkin.Paint("Danger"),1.5),new Point(X(CursorTick),0),new Point(X(CursorTick),h));
    }
    private int Hit(Point p)=>Array.FindLastIndex(Notes,n=>Bounds(n).Contains(p));
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();start=e.GetPosition(this);
        if(start.Y<Header){CursorTick=Tick(start.X);Changed?.Invoke();InvalidateVisual();return;}
        int k=Pitch(start.Y);
        if(start.X<Side){held=k;CaptureMouse();Sound?.Invoke(k,Strength);return;}
        dragIndex=Hit(start);
        if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            box=true;marquee=new Rect(start,start);CaptureMouse();return;
        }
        if(dragIndex<0)
        {
            int t=Tick(start.X);
            var added=RollScore.Intervals(Chord).Where(delta=>k+delta<=127).Select(delta=>
                new RollNote(k+delta,t,Math.Min(GridUnit==1?120:GridUnit,RollScore.Max-t),Strength)).ToArray();
            if(Notes.Length+added.Length>16000)return;
            Selected.Clear();for(int i=0;i<added.Length;i++)Selected.Add(Notes.Length+i);
            Commit?.Invoke(Notes.Concat(added).ToArray());
            held=k;CaptureMouse();Sound?.Invoke(k,Strength);
        }
        else
        {
            if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                if(!Selected.Add(dragIndex))Selected.Remove(dragIndex);
            }
            else
            {
                if(!Selected.Contains(dragIndex)){Selected.Clear();Selected.Add(dragIndex);}
                before=Notes;resize=Bounds(Notes[dragIndex]).Right-start.X<=Math.Min(7,Bounds(Notes[dragIndex]).Width*.4);
                CaptureMouse();
            }
        }
        Changed?.Invoke();InvalidateVisual();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p=e.GetPosition(this);
        if(box)
        {
            marquee=new Rect(start,p);Selected.Clear();
            for(int i=0;i<Notes.Length;i++)if(marquee.IntersectsWith(Bounds(Notes[i])))Selected.Add(i);
            InvalidateVisual();return;
        }
        if(before==null||Selected.Count==0)return;
        int dt=RollScore.Round((int)((p.X-start.X)/Scale),GridUnit);
        int dk=(int)Math.Round((start.Y-p.Y)/Row);
        var origin=before;
        dt=Math.Clamp(dt,resize?1-Selected.Min(i=>origin[i].Duration):-Selected.Min(i=>origin[i].Tick),
            RollScore.Max-Selected.Max(i=>origin[i].End));
        dk=Math.Clamp(dk,-Selected.Min(i=>origin[i].Key),127-Selected.Max(i=>origin[i].Key));
        Notes=(RollNote[])origin.Clone();
        foreach(int i in Selected)
        {
            var n=origin[i];
            Notes[i]=resize?n with {Duration=n.Duration+dt}:n with {Tick=n.Tick+dt,Key=n.Key+dk};
        }
        InvalidateVisual();
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if(before!=null)
        {
            var edited=Notes;Notes=before;before=null;
            if(!Notes.SequenceEqual(edited))Commit?.Invoke(edited);
        }
        ReleaseMouseCapture();Changed?.Invoke();InvalidateVisual();
    }
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        if(held>=0){Sound?.Invoke(held,0);held=-1;}
        if(before!=null){Notes=before;before=null;}
        box=false;InvalidateVisual();
    }
    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        if(IsMouseCaptured)return;
        var p=e.GetPosition(this);if(p.X<Side||p.Y<Header)return;
        int i=Hit(p);if(i<0)return;
        Selected.Clear();Commit?.Invoke(Notes.Where((_,j)=>i!=j).ToArray());
    }
}