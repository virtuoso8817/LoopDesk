using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LoopDesk.Audio;

namespace LoopDesk;

public partial class RackWindow:Window
{
    private readonly List<Slider> knobs=new();
    public MixFx Result {get;private set;}=new();
    public RackWindow(Region clip)
    {
        InitializeComponent();
        TrackLabel.Text=System.IO.Path.GetFileName(clip.File);
        Add("Bass   110 Hz",-12,12," dB");
        Add("Mid   1.2 kHz",-12,12," dB");
        Add("Treble   7.5 kHz",-12,12," dB");
        Add("High-pass filter",0,500," Hz",0);
        Add("Gate threshold",-70,0," dB",0);
        Add("Compressor",1,10,":1",1);
        Add("Chorus",0,60,"%",0);
        Add("Room reflections",0,60,"%",0);
        Add("Delay time",30,1200," ms");
        Add("Echo",0,70,"%",0);
        Add("Stereo balance",-100,100,"");
        Add("Output trim",-24,12," dB");
        SetRack(clip.Effects??new MixFx());
    }
    private void Add(string text,int min,int max,string unit,int? off=null)
    {
        var row=new DockPanel{Margin=new Thickness(0,8,0,8)};
        row.Children.Add(new TextBlock{Text=text,Width=146,VerticalAlignment=VerticalAlignment.Center});
        var value=new TextBlock{Width=85,TextAlignment=TextAlignment.Right,Foreground=StudioSkin.Paint("Accent"),VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(value,Dock.Right);row.Children.Add(value);
        var slider=new Slider{Minimum=min,Maximum=max,TickFrequency=1,IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center};
        System.Windows.Automation.AutomationProperties.SetName(slider,text);
        void ShowValue()=>value.Text=(int)slider.Value==off?"Off":((int)slider.Value).ToString()+unit;
        // LoopDesk effect explanations
        string explanation=text switch
        {
            "Bass   110 Hz" => "Boost for more weight in kicks and bass. Cut to reduce boominess. 0 dB leaves the low end unchanged.",
            "Mid   1.2 kHz" => "Boost to bring vocals and instruments forward. Cut if the sound feels nasal. 0 dB leaves the mids unchanged.",
            "Treble   7.5 kHz" => "Boost for brighter cymbals and clearer detail. Cut to soften hiss or sharp S sounds. 0 dB is neutral.",
            "High-pass filter" => "Raise the cutoff to reduce low rumble. Try 80 Hz for voice. Too high can make the sound thin. 0 turns the filter off.",
            "Gate threshold" => "Sounds below this level are reduced. Move from −60 toward −30 dB to suppress more background noise. Too high can cut off quiet words. 0 switches the gate off.",
            "Compressor" => "Higher ratios reduce loud peaks more strongly, making the level steadier. Try 3:1 for voice. 1:1 turns compression off.",
            "Chorus" => "Raise the amount to mix in gently detuned copies for a thicker, shimmering sound. Too much can blur the pitch. 0% is dry.",
            "Room reflections" => "Raise the amount for more short reflections and a sense of space. Lower it for a closer, clearer sound. 0% removes the room effect.",
            "Delay time" => "Set the time to the first echo in milliseconds. Short values give a quick slap and longer values separate the repeats. Raise Echo above 0% to hear it.",
            "Echo" => "Raise the amount for louder repeats or lower it for a subtle tail. Delay time sets their spacing. 0% removes the repeats.",
            "Stereo balance" => "Move left to reduce the right channel or right to reduce the left. 0 keeps both channels at their original balance.",
            "Output trim" => "Adjust level after all effects. Lower it if peaks distort or raise it if the processed clip is too quiet. 0 dB adds no gain.",
            _ => "Adjust this effect and listen to the clip in the mix."
        };
        void UpdateHelp()
        {
            ShowValue();
            var tip=$"{text}   ·   {value.Text}\n{explanation}\nChoose Apply to clip, then Play mix to listen.";
            slider.ToolTip=tip;
            row.ToolTip=tip;
            System.Windows.Automation.AutomationProperties.SetHelpText(slider,explanation);
        }
        foreach(FrameworkElement target in new FrameworkElement[]{row,slider})
        {
            ToolTipService.SetShowOnDisabled(target,true);
            ToolTipService.SetInitialShowDelay(target,400);
            ToolTipService.SetBetweenShowDelay(target,100);
            ToolTipService.SetShowDuration(target,16000);
        }
        slider.ValueChanged+=(_,_)=>UpdateHelp();
        UpdateHelp();
        row.Children.Add(slider);knobs.Add(slider);ControlsPanel.Children.Add(row);
    }
    private void SetRack(MixFx rack)
    {
        int[] values=[rack.Low,rack.Mid,rack.High,rack.Cut,rack.Gate,rack.Ratio,rack.Chorus,rack.Room,rack.Delay,rack.Echo,rack.Pan,rack.Trim];
        for(int i=0;i<values.Length;i++)knobs[i].Value=values[i];
        Off.IsChecked=rack.Bypass;
    }
    private void Voice(object s,RoutedEventArgs e)=>SetRack(MixFx.CleanVoice);
    private void Punch(object s,RoutedEventArgs e)=>SetRack(MixFx.Punch);
    private void SpacePreset(object s,RoutedEventArgs e)=>SetRack(MixFx.Space);
    private void ResetAll(object s,RoutedEventArgs e)=>SetRack(new MixFx());
    private void Accept(object s,RoutedEventArgs e)
    {
        int V(int i)=>(int)knobs[i].Value;
        Result=new MixFx(V(0),V(1),V(2),V(3),V(4),V(5),V(6),V(7),V(8),V(9),V(10),V(11),Off.IsChecked==true);
        Result.Validate(); DialogResult=true;
    }
}