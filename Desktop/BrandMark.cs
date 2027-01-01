using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LoopDesk;

public sealed class BrandMark : Border
{
    public BrandMark() : this(130) { }

    public BrandMark(double width)
    {
        // The transparent white lettering needs the same contrast on every theme.
        Background = new SolidColorBrush(Color.FromRgb(15, 19, 33));
        CornerRadius = new CornerRadius(8);
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Center;
        Margin = new Thickness(0, 0, 12, 0);
        var image = new Image
        {
            Source = new BitmapImage(new Uri("pack://application:,,,/LoopDesk;component/Brand/LoopDesk-Logo.png", UriKind.Absolute)),
            Width = width, Height = width / 3, Stretch = Stretch.Uniform,
            SnapsToDevicePixels = true
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        AutomationProperties.SetName(image, "LoopDesk");
        Child = image;
    }
}