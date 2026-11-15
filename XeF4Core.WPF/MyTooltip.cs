﻿using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using System.Xml.Linq;

namespace XeF4Core.WPF;

/// <summary>
/// 自定义ToolTip
/// </summary>
public sealed class MyTooltip : DependencyObject
{
    #region 样式画刷
    public Brush Background
    {
        get => (Brush)GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    public static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(nameof(Background), typeof(Brush), typeof(MyTooltip), new PropertyMetadata(SystemColors.WindowBrush));


    public Brush BorderBrush
    {
        get => (Brush)GetValue(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(nameof(BorderBrush), typeof(Brush), typeof(MyTooltip), new PropertyMetadata(SystemColors.WindowFrameBrush));


#pragma warning restore

    #endregion

    #region 常量值

    private const double ScaleClosed = 0.9;
    private const double ShadowBlur = 18;
    private const double ShadowAlpha = 0.15;
    private const int MaxContentWidth = 676;
    private const double TipFontSize = 12.5;
    private const double TipLineHeight = 17;
    private const int AnimLength = 100;
    private const int AnimExit = 80;

    private readonly Thickness _innerPad = new(12, 10, 12, 10);
    private readonly DropShadowEffect _shadow = new()
    {
        Opacity = ShadowAlpha,
        BlurRadius = ShadowBlur,
        ShadowDepth = 0,
        Color = Colors.Black
    };
    private readonly object locker = new();

    #endregion

    #region 元素附加属性

    /// <summary>
    /// 获取或设置<see cref="MyTooltip"/>获取ToolTip内容所依赖的属性。默认为<see cref="ToolTipService.ToolTipProperty"/>。
    /// </summary>
    public DependencyProperty ToolTipContentProperty
    {
        get;
        set
        {
            field = value;
            _dpd = null;
        }
    } = ToolTipService.ToolTipProperty;

    #endregion

    #region 实例状态与字段

    private readonly FrameworkElement _root;
    private Popup? _flyout;
    private Border? _shell;
    private ScaleTransform? _scaler;
    private Storyboard? OpenStory;
    private Storyboard? CloseStory;
    private DispatcherTimer? _latch;
    private HwndSourceHook? _transparentHook;

    #endregion

    #region 构建函数
    /// <summary>
    /// 自定义ToolTip
    /// </summary>
    /// <param name="root"></param>
    /// <exception cref="ArgumentNullException"></exception>
    public MyTooltip(FrameworkElement root)
    {
        _root = root ?? throw new ArgumentNullException(nameof(root));

        _OnMoveHandler = OnMouseMove;
        _OnLeaveHandler = OnMouseLeave;
        _OnUnloadedHandler = OnUnload;

        _shadow.Freeze();
        // 预建 Storyboard
        _BuildUi();
        _PrebuildStoryboards();

        // 挂载事件（仅当前根元素范围内）
        _AttachRootEvents();

        if (root is Window Wnd)
        {
            Wnd.Deactivated += (s, e) => CloseToolTip();
        }

        _roots.Add(root, this);

        _followLoop = new DispatcherTimer(
            TimeSpan.FromMilliseconds(16),
            DispatcherPriority.Render,
            (_, _) => OnFollowTick(),
            root.Dispatcher);
        // _followLoop.Start();
    }
    private DispatcherTimer _followLoop;
    #endregion

    #region 事件注册

    private static readonly ConditionalWeakTable<FrameworkElement, MyTooltip> _roots = new();


    static MyTooltip()
    {
        // 全局只注册一次
        EventManager.RegisterClassHandler(typeof(FrameworkElement),
            UIElement.MouseEnterEvent, new MouseEventHandler(OnGlobalMouseEnter), true);
        EventManager.RegisterClassHandler(typeof(FrameworkElement),
            UIElement.MouseLeaveEvent, new MouseEventHandler(OnGlobalMouseLeave), true);
        EventManager.RegisterClassHandler(typeof(FrameworkElement),
            FrameworkElement.ToolTipOpeningEvent, new RoutedEventHandler(OnTooltipOpening), true);
    }
    private static void OnGlobalMouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is not FrameworkElement fElement) return;
        SendToHost(fElement, tooltip => { tooltip.OnMouseEnter(sender, e); });
    }
    private static void OnGlobalMouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is not FrameworkElement fElement) return;
        SendToHost(fElement, tooltip => { tooltip.OnMouseLeave(sender, e); });
    }
    private static void OnTooltipOpening(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fElement) return;
        for (FrameworkElement? cur = fElement; cur is not null; cur = _GetTreeParent(cur) as FrameworkElement)
            if (_roots.TryGetValue(cur, out _))
            {
                e.Handled = true;
                return;
            }
    }
    private static void SendToHost(FrameworkElement fElement, Action<MyTooltip> action)
    {
        if (action is null) throw new ArgumentNullException(nameof(action));
        for (FrameworkElement? cur = fElement; cur is not null; cur = _GetTreeParent(cur) as FrameworkElement)
            if (_roots.TryGetValue(cur, out var tooltip))
                action.Invoke(tooltip);
    }
    private readonly MouseEventHandler _OnMoveHandler;
    private readonly MouseEventHandler _OnLeaveHandler;
    private readonly RoutedEventHandler _OnUnloadedHandler;

    private void _AttachRootEvents()
    {
        // 在根元素上拦截事件（handledEventsToo = true）
        _root.AddHandler(UIElement.MouseMoveEvent, _OnMoveHandler, true);
        _root.AddHandler(UIElement.MouseLeaveEvent, _OnLeaveHandler, true);
        _root.AddHandler(FrameworkElement.UnloadedEvent, _OnUnloadedHandler, true);
    }

    #endregion

    #region 事件处理

    private bool Moved = false;

    private void OnFollowTick()
    {
        if (Moved)
        {
            Moved = false;
            return;
        }
        if (_flyout is not { IsOpen: true }) return;
        if (Target is null) return;
        _PlaceNear();
        Moved = false;
    }
    private void OnMouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is not FrameworkElement FElement) return;
        FElement.Dispatcher.BeginInvoke(() => TryShow(FElement));
    }
    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (sender is not FrameworkElement) return;
        var Over = _SeekOwner(_Over());
        if (Over is not null)
            TryShow(Over);
        else CloseToolTip();
    }
    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        lock (locker)
        {
            if (sender is Window)
            {
                CloseToolTip();
                return;
            }
            if (sender is not FrameworkElement fe || !ReferenceEquals(fe, UsingTarget)) return;

            //if (_PointInside(fe, Mouse.GetPosition(fe)))
            //{
            //    // e.Handled = true;
            //    return;
            //}

            var next = _SeekOwner(_Over());
            if (next is not null && !ReferenceEquals(next, Target))
            {
                TryShow(next);
                return;
            }
            else
            {
                CloseToolTip();
            }
        }
    }
    private void OnUnload(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement FElement) return;
        FElement.Dispatcher.BeginInvoke(() =>
        {
            if (ReferenceEquals(FElement, Target))
                CloseToolTip();
        });
    }
    private FrameworkElement? UsingTarget => (State is ToolTipState.ChangingOrClosing || State is ToolTipState.Waiting) ? NewTarget : Target;
    #endregion

    #region 设置Storyboard

    private void _PrebuildStoryboards()
    {
        OpenStory = new Storyboard();
        CloseStory = new Storyboard();

        // 打开动画：透明度 0→1，缩放 0.97→1
        void AddOpenAnim(double to, string prop, IEasingFunction? ease = null)
        {
            var anim = new DoubleAnimation(to, new Duration(TimeSpan.FromMilliseconds(AnimLength)))
            {
                EasingFunction = ease ?? new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            // 显式设置目标，避免依赖隐式传递
            Storyboard.SetTarget(anim, _shell);
            Storyboard.SetTargetProperty(anim, new PropertyPath(prop));
            OpenStory.Children.Add(anim);
        }

        // 关闭动画：透明度 1→0，缩放 1→0.97
        void AddCloseAnim(double to, string prop)
        {
            var anim = new DoubleAnimation(to, new Duration(TimeSpan.FromMilliseconds(AnimExit)))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            Storyboard.SetTarget(anim, _shell);
            Storyboard.SetTargetProperty(anim, new PropertyPath(prop));
            CloseStory.Children.Add(anim);
        }


        AddOpenAnim(1, nameof(UIElement.Opacity));

        AddCloseAnim(0, nameof(UIElement.Opacity));
        CloseStory.Completed += (s, e) => OnToolTipClosed();
    }

    #endregion

    #region 所有者解析

    private void TryShow(FrameworkElement Over)
    {
        lock (locker)
        {
            //Debug.WriteLine("尝试显示ToolTip");
            // 获取鼠标下方实际元素
            var leaf = Over;
            var owner = _SeekOwner(leaf);
            if (owner is null)
            {
                //Debug.WriteLine("没有找到ToolTip");
                if (UsingTarget is not null) CloseToolTip();
                return;
            }

            // 提取内容
            var content = _FetchContentObject(owner);
            bool empty = content is null || (content is string s && string.IsNullOrEmpty(s));

            if (empty)
            {
                //Debug.WriteLine("ToolTip为空");
                if (UsingTarget is not null) CloseToolTip();
                return;
            }

            bool targetChanged = !ReferenceEquals(owner, UsingTarget);

            if (targetChanged)
            {
                //Debug.WriteLine("ToolTip开始改变");
                ChangeToolTip(owner);
            }
            else
            {
                if (_flyout is { IsOpen: true })
                    _PlaceNear();
                //应对ToolTip意外关闭
                else if (Target is not null) _ShowToolTip();
            }
        }
    }

    private DependencyObject? _Over() => Mouse.DirectlyOver as DependencyObject;

    private FrameworkElement? _SeekOwner(DependencyObject? leaf)
    {
        for (var cur = leaf; cur is not null; cur = _GetTreeParent(cur))
        {
            if (cur is FrameworkElement fe && _Eligible(fe) && _FetchContent(fe))
                return fe;
        }
        return null;
    }

    private static DependencyObject? _GetTreeParent(DependencyObject current)
    {
        // 优先 VisualTree，失败则 LogicalTree（支持 ContentElement）
        var visualParent = VisualTreeHelper.GetParent(current);
        if (visualParent is not null)
            return visualParent;
        return LogicalTreeHelper.GetParent(current);
    }

    private bool _Eligible(FrameworkElement fe) =>
        ToolTipService.GetIsEnabled(fe) &&
        (fe.IsEnabled || ToolTipService.GetShowOnDisabled(fe));

    private bool _FetchContent(FrameworkElement src)
    {
        return _FetchContentObject(src) is not null;
    }

    private object? _FetchContentObject(FrameworkElement src)
    {
        var raw = src.GetValue(ToolTipContentProperty);
        if (raw is null) return null;
        var payload = raw is ToolTip tip ? tip.Content : raw;
        return payload;
    }

    private bool _PointInside(FrameworkElement el, Point p) =>
        p.X >= 0 && p.Y >= 0 && p.X <= el.ActualWidth && p.Y <= el.ActualHeight;

    #endregion

    #region 运行周期

    private void CloseToolTip()
    {
        lock (locker)
        {
            if (State is ToolTipState.ChangingOrClosing)
                NewTarget = null;
            if (State is ToolTipState.Waiting)
            {
                StopShowAfter();
                NewTarget = null;
            }
            if (State is ToolTipState.Showing)
            {
                NewTarget = null;
                State = ToolTipState.ChangingOrClosing;
                CloseStory?.Begin();
            }
        }
    }
    private void ChangeToolTip(FrameworkElement element)
    {
        lock (locker)
        {
            //if (element == NewTarget) return;
            //Debug.WriteLine($"改变ToolTip，当前状态{State}");
            if (State is ToolTipState.ChangingOrClosing)
                NewTarget = element;
            if (State is ToolTipState.Waiting || State is ToolTipState.Nothing)
                ShowAfter(element);
            if (State is ToolTipState.Showing)
            {
                //Debug.WriteLine("关闭已有的ToolTip");
                NewTarget = element;
                State = ToolTipState.ChangingOrClosing;
                CloseStory?.Begin();
            }
        }
    }
    private void OnToolTipClosed()
    {
        lock (locker)
        {
            State = ToolTipState.Nothing;
            if (NewTarget is not null)
                _ShowToolTip();
            else
            {
                _flyout!.IsOpen = false;
                Target = null;
                _followLoop.Stop();
                _RemoveBindContent();
            }
        }
    }

    private enum ToolTipState
    {
        Nothing,
        Waiting,
        ChangingOrClosing,
        Showing
    }
    private FrameworkElement? Target { get; set; }
    private FrameworkElement? NewTarget { get; set; }
    private ToolTipState State { get; set; } = ToolTipState.Nothing;
    private void _ShowToolTip()
    {
        lock (locker)
        {

            Target = NewTarget;
            //Debug.WriteLine("ToolTip已显示");
            if (Target is not null)
            {
                _followLoop.Start();
                State = ToolTipState.Showing;
                //_RenderInside(Target);
                _BindContent(Target);
                _PlaceNear();
                _flyout!.IsOpen = true;
                OpenStory?.Begin();
            }
        }
    }
    private int watchgen = 0;
    private void StopShowAfter()
    {
        lock (locker)
        {
            watchgen++;
            _latch?.Stop();
            State = ToolTipState.Nothing;
            NewTarget = null;
            Target = null;
        }
    }
    private void ShowAfter(FrameworkElement target)
    {
        lock (locker)
        {
            if (NewTarget == target) return;
            int gen = ++watchgen;
            NewTarget = target;
            _latch?.Stop();
            var ms = Math.Max(0, ToolTipService.GetInitialShowDelay(NewTarget));
            State = ToolTipState.Waiting;
            _latch = new DispatcherTimer(
            TimeSpan.FromMilliseconds(ms),
            DispatcherPriority.Normal,
            (_, _) =>
            {
                lock (locker)
                {
                    _latch?.Stop();
                    if (gen == watchgen && NewTarget is not null)
                        _ShowToolTip();
                }
            },
            NewTarget!.Dispatcher);
        }
    }

    #endregion

    #region 构建UI

    private void _BuildUi()
    {
        _scaler = new ScaleTransform(ScaleClosed, ScaleClosed);
        _shell = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            MaxWidth = 700,
            SnapsToDevicePixels = true,
            UseLayoutRounding = true,
            RenderTransform = _scaler,
            RenderTransformOrigin = new Point(0, 0),
            Effect = _shadow
        };

        _shell.SetBinding(Border.BackgroundProperty, new Binding(nameof(Background)) { Source = this });
        _shell.SetBinding(Border.BorderBrushProperty, new Binding(nameof(BorderBrush)) { Source = this });

        var wrap = new Grid
        {
            Margin = new Thickness(ShadowBlur + 1),
            SnapsToDevicePixels = true,
            UseLayoutRounding = true
        };
        wrap.Children.Add(_shell);

        _flyout = new Popup
        {
            AllowsTransparency = true,
            IsHitTestVisible = false,
            StaysOpen = true,
            PopupAnimation = PopupAnimation.None,
            Placement = PlacementMode.Relative,
            Child = wrap
        };

        // 鼠标穿透钩子
        const int WM_NCHITTEST = 0x0084;
        const int HTTRANSPARENT = -1;

        static nint transparentHook(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
        {
            if (msg == WM_NCHITTEST)
            {
                handled = true;
                return HTTRANSPARENT;
            }
            return 0;
        }
        _transparentHook = transparentHook;

        // 强制打开以创建 HwndSource，挂钩子后关闭
        _flyout.IsOpen = true;
        _AttachTransparentHook();
        _flyout.IsOpen = false;
        _flyout.Opened += (_, _) => _AttachTransparentHook();
    }

    private void _AttachTransparentHook()
    {
        if (_transparentHook is null || _flyout?.Child is not UIElement child) return;
        var src = PresentationSource.FromVisual(child) as HwndSource;
        if (src is not null)
        {
            src.RemoveHook(_transparentHook);
            src.AddHook(_transparentHook);
        }
    }

    #endregion

    #region 内容渲染
    private DependencyPropertyDescriptor? _dpd;
    private FrameworkElement? _dpdTarget;

    private void _BindContent(FrameworkElement owner)
    {
        _RemoveBindContent();
        _dpdTarget = owner;
        _dpd!.AddValueChanged(owner, _OnContentChanged);
        _RenderInside(owner);
    }
    private void _RemoveBindContent()
    {
        _dpd ??= DependencyPropertyDescriptor.FromProperty(ToolTipContentProperty, typeof(FrameworkElement));
        if (_dpdTarget is not null)
            _dpd.RemoveValueChanged(_dpdTarget, _OnContentChanged);
    }

    private void _OnContentChanged(object sender, EventArgs e)
    {
        _RenderInside(_dpdTarget!);
    }

    private void _RenderInside(FrameworkElement owner)
    {
        _shell!.Child = null;

        var raw = owner.GetValue(ToolTipContentProperty);
        var tip = raw as ToolTip;
        var content = tip?.Content ?? raw;

        if (content is null || content is string { Length: 0 })
            return;

        var hasTpl = tip?.ContentTemplate is not null || tip?.ContentTemplateSelector is not null;
        var tipW = tip is { Width: > 0 } && !double.IsNaN(tip.Width) ? tip.Width : MaxContentWidth;

        if (content is string text && !hasTpl)
        {
            var tb = InnerBlock;

            InnerBlock.Text = text;
            InnerBlock.TextWrapping = TextWrapping.Wrap;
            InnerBlock.Margin = _innerPad;
            InnerBlock.FontSize = TipFontSize;
            InnerBlock.LineHeight = TipLineHeight;
            InnerBlock.MaxWidth = tipW;
            InnerBlock.Foreground = SystemColors.ControlTextBrush;

            _shell.Child = tb;
        }
        else
        {
            _shell.Child = new ContentPresenter
            {
                Content = content,
                ContentTemplate = tip?.ContentTemplate,
                ContentTemplateSelector = tip?.ContentTemplateSelector,
                ContentStringFormat = tip?.ContentStringFormat,
                Margin = _innerPad,
                MaxWidth = tipW
            };
        }
    }

    private TextBlock InnerBlock => field ??= new();

    #endregion

    #region 定位

    private PlacementMode LastPlctMode;
    private double LastHorizontalOffset;
    private double LastVerticalOffset;

    private void _PlaceNear()
    {
        Moved = true;
        if (!_root.IsLoaded && !_root.IsVisible) return;
        if (_flyout is null) return;
        var target = Target;
        PlacementMode mode;
        if (Target is not null)
        {
            mode = ToolTipService.GetPlacement(target);
            if (LastPlctMode != mode) LastPlctMode = mode;
        }
        else mode = LastPlctMode;

        if (mode == PlacementMode.Mouse)
        {
            _flyout.Placement = PlacementMode.Relative;
            _flyout.PlacementTarget = _root;
            if (!Windows.GetCursorPos(out var pts)) return;
            var pt = _root.PointFromScreen(new Point(pts.X, pts.Y));
            _flyout.PlacementRectangle = default;
            if (target is not null)
            {
                LastHorizontalOffset = ToolTipService.GetHorizontalOffset(target);
                LastVerticalOffset = ToolTipService.GetVerticalOffset(target);
            }
            _flyout.HorizontalOffset = Math.Round(pt.X + 15 + LastHorizontalOffset);
            _flyout.VerticalOffset = Math.Round(pt.Y + 25 + LastVerticalOffset);
        }
        else if (mode == PlacementMode.MousePoint)
        {
            _flyout.Placement = PlacementMode.Relative;
            _flyout.PlacementTarget = _root;
            if (!Windows.GetCursorPos(out var pts)) return;
            var pt = _root.PointFromScreen(new Point(pts.X, pts.Y));
            _flyout.PlacementRectangle = default;
            if (target is not null)
            {
                LastHorizontalOffset = ToolTipService.GetHorizontalOffset(target);
                LastVerticalOffset = ToolTipService.GetVerticalOffset(target);
            }
            _flyout.HorizontalOffset = Math.Round(pt.X + LastHorizontalOffset);
            _flyout.VerticalOffset = Math.Round(pt.Y + LastVerticalOffset);
        }
        else
        {
            if (target is null) return;
            _flyout.PlacementTarget = target;
            _flyout.Placement = mode;
            _flyout.HorizontalOffset = ToolTipService.GetHorizontalOffset(target);
            _flyout.VerticalOffset = ToolTipService.GetVerticalOffset(target);
            _flyout.PlacementRectangle = ToolTipService.GetPlacementRectangle(target);

            double offset = _flyout.HorizontalOffset;
            if (___hasAdded)
                _flyout.HorizontalOffset = offset + 0.000001;
            else
                _flyout.HorizontalOffset = offset;
            ___hasAdded = !___hasAdded;
        }
    }
    private bool ___hasAdded = false;

    #endregion

}