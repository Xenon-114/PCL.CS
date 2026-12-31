using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using XeF4Core.WPF;

namespace PCL.CS.Controls;

public partial class MyExtraButton
{
    public double Progress
    {
        get { return (double)GetValue(ProgressProperty); }
        set { SetValue(ProgressProperty, value); }
    }

    // Using a DependencyProperty as the backing store for Progress.  This enables animation, styling, binding, etc...
    public static readonly DependencyProperty ProgressProperty =
        DependencyProperty.Register(nameof(Progress), typeof(double), typeof(MyExtraButton), new PropertyMetadata((double)0));

    public Geometry Logo
    {
        get { return (Geometry)GetValue(LogoProperty); }
        set { SetValue(LogoProperty, value); }
    }

    // Using a DependencyProperty as the backing store for Logo.  This enables animation, styling, binding, etc...
    public static readonly DependencyProperty LogoProperty =
        DependencyProperty.Register(nameof(Logo), typeof(Geometry), typeof(MyExtraButton));


    private readonly ColorMixer BackColorMixer;
    private readonly ColorMixer BackFinalMixer;
    public MyExtraButton()
    {
        InitializeComponent();
        BackColorMixer = new ColorMixer();
        BackFinalMixer = new ColorMixer();
    }
    public void Init()
    {
        BackColorMixer.SetResourceReference(ColorMixer.ColorBProperty, "ColorObject3");
        BackColorMixer.ColorA = Colors.White;
        BackFinalMixer.SetBinding(ColorMixer.ColorBProperty, new Binding(nameof(ColorMixer.ColorResult)) { Source = BackColorMixer, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged, Mode = BindingMode.OneWay });
        BackFinalMixer.SetResourceReference(ColorMixer.ColorAProperty, "ColorObjectGray4");
        ProcessClip.SetBinding(RectangleGeometry.RectProperty, new Binding(nameof(Progress)) { Source = this, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged, Mode = BindingMode.OneWay ,Converter=ProgressConverter.Shared});
        PathLogo.SetBinding(Path.DataProperty, new Binding(nameof(Logo)) { Source = this, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged, Mode = BindingMode.OneWay });
    }
    private class ProgressConverter : IValueConverter
    {
        public static ProgressConverter Shared { get; } = new ProgressConverter();
        public object Convert(object value, Type targetType, object _parameter, CultureInfo _culture)
        {
            if (targetType != typeof(Rect)) throw new ArgumentException(nameof(targetType));
            if (value is not double progress) throw new ArgumentException(nameof(value));
            return new Rect(0, 40 - 40 * progress, 40, 40);
        }

        public object ConvertBack(object value, Type targetType, object _parameter, CultureInfo _culture) => Binding.DoNothing;
    }

    private bool _MouseOver = false;
    private bool _MouseDown = false;
    private bool _enabled = true;
    public event RoutedEventHandler Click
    {
        add => AddHandler(ClickEvent, value);
        remove => RemoveHandler(ClickEvent, value);
    }

    public static RoutedEvent ClickEvent = Button.ClickEvent;
    private void RefreshState()
    {
        var mOver = _MouseOver;
        var mDown = _MouseDown;
        if (!this.IsEnabled) mOver = mDown = false;
        if (mOver != IsMouseOver)
        {
            _MouseOver = IsMouseOver;
            if (mOver)
            {

            }
        }
    }
    private bool IsMouseDown = false;
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        IsMouseDown = true;
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (IsMouseDown)
        {
            RaiseEvent(new RoutedEventArgs(ClickEvent));
            IsMouseDown = false;
        }
        RefreshState();
    }
    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        RefreshState();
    }
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        IsMouseDown = false;
        RefreshState();
    }
}