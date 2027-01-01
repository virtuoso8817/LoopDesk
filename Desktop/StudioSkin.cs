using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
namespace LoopDesk;

public partial class App
{
    protected override void OnStartup(StartupEventArgs e)
    {
        StudioSkin.Initialize();
        base.OnStartup(e);
    }
}

public static class StudioSkin
{
    public record Palette(string Name,string Hint,string Codes)
    {
        public Color At(int index)=>(Color)ColorConverter.ConvertFromString("#"+Codes.Split(' ')[index]);
    }
    // Shell, panel, canvas, field, button, selection, line, text, muted, accent, on accent, detail, danger, scale.
    public static readonly Palette[] Choices=[
        new("Midnight","Mint & lavender","10131D 191F2E 0B0F19 212A3C 2E384F 433880 64728B F4F7FF C0CCDF 88F1D5 09251F C9BAFF FFA6B4 193E40"),
        new("Graphite","Amber & sky","191919 242426 101113 2B2D30 37393E 4C4739 797B82 FFFBF4 D7D5CF FFC266 2C1B05 9ED7FF FFAAA2 463C2B"),
        new("Ocean","Cyan & periwinkle","081522 102438 07111C 183149 203F59 284F75 5886A3 F1FAFF C2DBEF 67E1FF 062333 B4C5FF FFA8BE 124556"),
        new("Orchid","Rose & lilac","181221 261C32 120E1B 30243F 413150 593963 8C709E FFF5FF E1CDEB FFA7D9 36142A D7BBFF FFB6A6 492442"),
        new("Daylight","Teal & indigo","E9EFF4 FFFFFF F4F8FC EDF2F7 DCE5F0 C4D8F5 8295AB 112039 394D64 00685D FFFFFF 483699 9D1742 CDE9E2"),
        new("High contrast","Yellow & cyan","000000 080808 000000 111111 191919 123C54 E2E2E2 FFFFFF EAEAEA FFFF48 000000 64FFFF FFAEAA 164042")
    ];
    static readonly string[] roles="Shell Panel Canvas Field Button Pick Line Text Muted Accent OnAccent Detail Danger Scale".Split();
    static readonly Dictionary<string,Swatch> colors=new();
    static readonly string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LoopDesk","appearance.txt");
    public static Palette Current {get;private set;}=Choices[0];
    public sealed class Swatch : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        public Color Value {get;private set;}
        public SolidColorBrush Paint {get;}=new();
        public Swatch(){
            BindingOperations.SetBinding(Paint,SolidColorBrush.ColorProperty,new Binding(nameof(Value)){Source=this,Mode=BindingMode.OneWay});
        }
        public void Set(Color value){Value=value;PropertyChanged?.Invoke(this,new(nameof(Value)));}
    }
    public static SolidColorBrush Paint(string key)=>colors[key].Paint;
    public static void Initialize()
    {
        foreach(var key in roles.Concat(Enumerable.Range(0,5).Select(i=>"Lane"+i))){
            var c=colors[key]=new();
            Application.Current.Resources["LD"+key]=c.Paint;
        }
        var choice=Choices[0];
        try{if(File.Exists(file))choice=Choices.FirstOrDefault(x=>x.Name==File.ReadAllText(file).Trim())??choice;}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        Apply(choice);
    }
    public static void Apply(Palette p)
    {
        Current=p;
        var lane=p.Name switch {
            "Daylight"=>"00534A 392E8C 803000 034676 89123E",
            "High contrast"=>"FFFF48 64FFFF FFAEAA FFFFFF D6BAFF",
            _=>p.Codes.Split(' ')[9]+" "+p.Codes.Split(' ')[11]+" FFA77F 8DCFFF FFA6CE"
        };
        var tints=lane.Split(' ');
        for(int i=0;i<5;i++)colors["Lane"+i].Set((Color)ColorConverter.ConvertFromString("#"+tints[i]));
        for(int i=0;i<roles.Length;i++)colors[roles[i]].Set(p.At(i));
    }
    public static void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp=file+Guid.NewGuid().ToString("N");
        try{File.WriteAllText(temp,Current.Name);File.Move(temp,file,true);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
public sealed class StudioBar : Border
{
    Window? host;
    readonly TextBlock label=new(){FontSize=13,VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis};
    public StudioBar()
    {
        Background=StudioSkin.Paint("Panel");BorderBrush=StudioSkin.Paint("Field");BorderThickness=new Thickness(0,0,0,1);
        Padding=new Thickness(16,6,10,6);
        var row=new DockPanel();Child=row;
        void ActionButton(string name,string hint,Action act)
        {
            var b=new Button{Content=name,FontSize=12,Padding=new Thickness(11,5,11,5),Margin=new Thickness(6,0,0,0),ToolTip=hint};
            b.Click+=(_,_)=>act();DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);
        }
        ActionButton("Help   F1","Search the offline guide",Guide);
        ActionButton("Themes   F10","Preview six palettes",Themes);
        var mark=new BrandMark(108);
        row.Children.Add(mark);label.Foreground=StudioSkin.Paint("Muted");row.Children.Add(label);
        Loaded+=(_,_)=>{
            host=Window.GetWindow(this);
            if(host==null)return;
            label.Text=StudioGuide.For(host.GetType().Name).Title;
            host.PreviewKeyDown-=Shortcut;
            host.PreviewKeyDown+=Shortcut;
        };
        Unloaded+=(_,_)=>{if(host!=null)host.PreviewKeyDown-=Shortcut;};
    }
    void Shortcut(object sender,KeyEventArgs e)
    {
        var k=e.Key==Key.System?e.SystemKey:e.Key;
        if(Keyboard.Modifiers!=ModifierKeys.None||k!=Key.F1&&k!=Key.F10)return;
        e.Handled=true;if(e.IsRepeat)return;
        if(k==Key.F1)Guide();else Themes();
    }
    void Guide()
    {
        if(host==null)return;
        var g=host.OwnedWindows.OfType<StudioGuide>().FirstOrDefault();
        if(g==null)g=new StudioGuide(host.GetType().Name){Owner=host};
        if(g.WindowState==WindowState.Minimized)g.WindowState=WindowState.Normal;
        g.Show();g.Activate();g.Jump(host.GetType().Name);
    }
    void Themes(){if(host!=null)new StudioThemes{Owner=host}.ShowDialog();}
}

public sealed class StudioThemes : Window
{
    public StudioThemes()
    {
        Title="LoopDesk  /  Appearance";WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Width=610;Height=520;MinWidth=435;MinHeight=350;FontSize=14;
        Background=StudioSkin.Paint("Shell");Foreground=StudioSkin.Paint("Text");
        var old=StudioSkin.Current;bool saved=false;
        Closed+=(_,_)=>{if(!saved)StudioSkin.Apply(old);};
        var panel=new DockPanel{Margin=new Thickness(20)};Content=panel;
        var title=new TextBlock{Text="Choose your workspace",FontSize=23,FontWeight=FontWeights.SemiBold};
        DockPanel.SetDock(title,Dock.Top);panel.Children.Add(title);
        var preview=new TextBlock{Margin=new Thickness(0,6,0,12),Foreground=StudioSkin.Paint("Muted"),TextWrapping=TextWrapping.Wrap};
        DockPanel.SetDock(preview,Dock.Top);panel.Children.Add(preview);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};
        DockPanel.SetDock(buttons,Dock.Bottom);panel.Children.Add(buttons);
        var undo=new Button{ToolTip="Discard this preview and restore your previous theme.",Content="Cancel",IsCancel=true};

        var save=new Button{ToolTip="Save this theme for future LoopDesk sessions.",Content="Apply theme",Background=StudioSkin.Paint("Accent"),Foreground=StudioSkin.Paint("OnAccent"),IsDefault=true};
        save.Click+=(_,_)=>{
            try{StudioSkin.Save();saved=true;Close();}
            catch(Exception ex){MessageBox.Show(this,ex.Message,"Could not save appearance");}
        };
        buttons.Children.Add(undo);buttons.Children.Add(save);
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        panel.Children.Add(new ScrollViewer{Content=grid,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var labels=new Dictionary<StudioSkin.Palette,TextBlock>();
        void Select(StudioSkin.Palette item){
            StudioSkin.Apply(item);preview.Text="Previewing "+item.Name+"   ·   Cancel restores "+old.Name;
            foreach(var pair in labels)pair.Value.Text=(pair.Key==item?"✓  ":"")+pair.Key.Name;
        }
        foreach(var p in StudioSkin.Choices){
            SolidColorBrush Ink(int i)=>new(p.At(i));
            var stack=new StackPanel();
            var name=labels[p]=new TextBlock{FontSize=15,Foreground=Ink(7)};
            stack.Children.Add(name);
            stack.Children.Add(new TextBlock{Text=p.Hint,Foreground=Ink(8),FontWeight=FontWeights.Normal,Margin=new Thickness(0,1,0,6)});
            var bars=new StackPanel{Orientation=Orientation.Horizontal,Background=Ink(2),Height=26};
            int j=0;
            foreach(int h in new[]{4,8,16,10,18,22,12,6,10,20,16,8,4,6,14,22,16,10,18,22,12,8,6,4})
                bars.Children.Add(new Border{Background=Ink(++j<14?9:11),Width=3,Height=h,Margin=new Thickness(1,0,1,0)});
            stack.Children.Add(bars);
            var tile=new Button{Content=stack,Background=Ink(1),Margin=new Thickness(4),Padding=new Thickness(8),ToolTip="Preview "+p.Name+". Choose Apply theme to save it."};
            System.Windows.Automation.AutomationProperties.SetName(tile,p.Name+" theme");
            tile.Click+=(_,_)=>Select(p);grid.Children.Add(tile);
        }
        Select(old);
    }
}