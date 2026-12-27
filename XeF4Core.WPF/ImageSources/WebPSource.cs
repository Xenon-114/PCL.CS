using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;

namespace XeF4Core.WPF.ImageSources;

public class WebPSource : BitmapSource
{


    public ImageSourceContent? Content
    {
        get { return GetValue(ContentProperty) as ImageSourceContent; }
        set { SetValue(ContentProperty, value); }
    }

    // Using a DependencyProperty as the backing store for Content.  This enables animation, styling, binding, etc...
    public static readonly DependencyProperty ContentProperty =
        DependencyProperty.Register(nameof(Content), typeof(ImageSourceContent), typeof(WebPSource), new PropertyMetadata(null));
    private ImageSourceContent? _content;


    protected override Freezable CreateInstanceCore() => new WebPSource();
}
