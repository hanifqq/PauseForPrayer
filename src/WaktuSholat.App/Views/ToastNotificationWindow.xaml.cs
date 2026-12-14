using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using WaktuSholat.App.Services;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;
using AutomationProperties = System.Windows.Automation.AutomationProperties;

namespace WaktuSholat.App.Views;

public partial class ToastNotificationWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const double WorkAreaMargin = 16.0;
    private const double SlideOffsetPx = 24.0;

    private static readonly TimeSpan EnterDuration = TimeSpan.FromMilliseconds(280);
    private static readonly TimeSpan AutoExitDuration = TimeSpan.FromMilliseconds(320);
    private static readonly TimeSpan QuickExitDuration = TimeSpan.FromMilliseconds(180);
    private static readonly TimeSpan HoverRecoverDuration = TimeSpan.FromMilliseconds(160);

    private static ToastNotificationWindow? _activeToast;

    private readonly Action _onClickPopup;
    private readonly Action? _onStopAudio;
    private readonly DispatcherTimer _autoCloseTimer;
    private readonly DispatcherTimer _idleWatchTimer;
    private readonly DispatcherTimer _hoverWatchTimer;
    private readonly int _durationSeconds;
    private bool _waitingForUserActivity;
    private uint _baselineInputTick;
    private bool _isClosing;
    private bool _isExiting;
    private bool _exitCancelable;
    private int _animationGeneration;

    internal Func<bool>? HoverProbeOverride { get; set; }
    internal Func<bool>? AnimationsEnabledOverride { get; set; }
    internal bool IsAnimatingExit => _isExiting;

    public ToastNotificationWindow(
        string title,
        string body,
        string closeLabel,
        bool isLightTheme,
        Action onClickPopup,
        int durationSeconds = 15,
        bool startAsIdle = false,
        string? stopAudioLabel = null,
        bool showStopAudio = false,
        Action? onStopAudio = null,
        ThemePack themePack = ThemePack.MadinahEmerald)
    {
        InitializeComponent();

        _onClickPopup = onClickPopup ?? throw new ArgumentNullException(nameof(onClickPopup));
        _onStopAudio = onStopAudio;
        _durationSeconds = durationSeconds < 0 ? 0 : durationSeconds;

        ApplyThemeResources(ThemeCatalog.GetPalette(themePack, isLightTheme));

        TitleTextBlock.Text = title ?? string.Empty;
        BodyTextBlock.Text = body ?? string.Empty;

        string effectiveCloseLabel = string.IsNullOrWhiteSpace(closeLabel) ? "Close" : closeLabel;
        CloseButton.ToolTip = effectiveCloseLabel;
        AutomationProperties.SetName(CloseButton, effectiveCloseLabel);

        string effectiveStopLabel = string.IsNullOrWhiteSpace(stopAudioLabel) ? "Stop Audio" : stopAudioLabel!;
        StopAudioButton.ToolTip = effectiveStopLabel;
        AutomationProperties.SetName(StopAudioButton, effectiveStopLabel);
        SetAudioPlaying(showStopAudio && _onStopAudio is not null);

        _autoCloseTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher)
        {
            Interval = TimeSpan.FromSeconds(_durationSeconds > 0 ? _durationSeconds : 15)
        };
        _autoCloseTimer.Tick += OnAutoCloseTick;

        _idleWatchTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _idleWatchTimer.Tick += OnIdleWatchTick;

        _hoverWatchTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(200)
        };
        _hoverWatchTimer.Tick += OnHoverWatchTick;

        if (_durationSeconds > 0 && startAsIdle)
        {
            _waitingForUserActivity = true;
            _baselineInputTick = UserIdleDetector.GetLastInputTick();
        }

        MouseEnter += OnToastMouseEnter;
        MouseLeave += OnToastMouseLeave;
        Loaded += OnToastLoaded;
        SizeChanged += OnToastSizeChanged;
        Closed += OnToastClosed;
    }

    public static void ShowToast(
        string title,
        string body,
        string closeLabel,
        bool isLightTheme,
        Action onClickPopup,
        int durationSeconds = 15,
        bool startAsIdle = false,
        string? stopAudioLabel = null,
        bool showStopAudio = false,
        Action? onStopAudio = null,
        ThemePack themePack = ThemePack.MadinahEmerald)
    {
        Dispatcher? dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(new Action(() =>
                ShowToastOnUiThread(
                    title,
                    body,
                    closeLabel,
                    isLightTheme,
                    onClickPopup,
                    durationSeconds,
                    startAsIdle,
                    stopAudioLabel,
                    showStopAudio,
                    onStopAudio,
                    themePack)));
            return;
        }

        ShowToastOnUiThread(
            title,
            body,
            closeLabel,
            isLightTheme,
            onClickPopup,
            durationSeconds,
            startAsIdle,
            stopAudioLabel,
            showStopAudio,
            onStopAudio,
            themePack);
    }

    public static void UpdateActiveTheme(ThemePalette palette)
    {
        if (palette is null)
        {
            return;
        }

        Dispatcher? dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(new Action(() => _activeToast?.ApplyThemeResources(palette)));
            return;
        }

        _activeToast?.ApplyThemeResources(palette);
    }

    public static void UpdateActiveAudioPlaying(bool isPlaying)
    {
        Dispatcher? dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(new Action(() => _activeToast?.SetAudioPlaying(isPlaying)));
            return;
        }

        _activeToast?.SetAudioPlaying(isPlaying);
    }

    public void SetAudioPlaying(bool isPlaying)
    {
        StopAudioButton.Visibility = isPlaying && _onStopAudio is not null
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        // Apply WS_EX_NOACTIVATE and WS_EX_TOOLWINDOW so the toast never steals focus or joins Alt+Tab.
        long currentStyle = GetWindowLongPtrCompat(hwnd, GwlExStyle).ToInt64();
        long updatedStyle = currentStyle | WsExToolWindow | WsExNoActivate;
        SetWindowLongPtrCompat(hwnd, GwlExStyle, new IntPtr(updatedStyle));

        PrepareEnterVisualState();
    }

    private static void ShowToastOnUiThread(
        string title,
        string body,
        string closeLabel,
        bool isLightTheme,
        Action onClickPopup,
        int durationSeconds = 15,
        bool startAsIdle = false,
        string? stopAudioLabel = null,
        bool showStopAudio = false,
        Action? onStopAudio = null,
        ThemePack themePack = ThemePack.MadinahEmerald)
    {
        if (_activeToast is not null)
        {
            ToastNotificationWindow previous = _activeToast;
            _activeToast = null;
            previous.CloseImmediately();
        }

        var toast = new ToastNotificationWindow(
            title,
            body,
            closeLabel,
            isLightTheme,
            onClickPopup,
            durationSeconds,
            startAsIdle,
            stopAudioLabel,
            showStopAudio,
            onStopAudio,
            themePack);

        _activeToast = toast;
        toast.PositionBottomRight();
        toast.Show();
        if (toast._durationSeconds > 0)
        {
            if (toast._waitingForUserActivity)
            {
                toast._idleWatchTimer.Start();
            }
            else if (toast.IsCursorOverToast())
            {
                toast.PauseAutoCloseForHover();
            }
            else
            {
                toast._autoCloseTimer.Start();
            }
        }
    }

    private void ApplyThemeResources(ThemePalette palette)
    {
        SetBrush("SurfaceBrush", palette.Surface);
        SetBrush("CardBrush", palette.Card);
        SetBrush("BorderBrush", palette.Border);
        SetBrush("AccentBrush", palette.Accent);
        SetBrush("TextPrimaryBrush", palette.TextPrimary);
        SetBrush("TextSecondaryBrush", palette.TextSecondary);
        SetBrush("CloseHoverBrush", palette.ControlHover);
        SetBrush("StopHoverBgBrush", palette.DangerHoverBg);
        SetBrush("StopHoverFgBrush", palette.Danger);
    }

    private void SetBrush(string key, string hexColor)
    {
        var color = (Color)ColorConverter.ConvertFromString(hexColor)!;
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        Resources[key] = brush;
    }

    private void PositionBottomRight()
    {
        Rect workArea = SystemParameters.WorkArea;
        double width = ActualWidth > 0 ? ActualWidth : Width;
        double height = ActualHeight > 0 ? ActualHeight : 110;

        Left = SnapToDevicePixel(workArea.Right - width, isHorizontal: true);
        Top = SnapToDevicePixel(workArea.Bottom - height - WorkAreaMargin, isHorizontal: false);
    }

    private double SnapToDevicePixel(double value, bool isHorizontal)
    {
        PresentationSource? source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is null)
        {
            return Math.Round(value);
        }

        Matrix toDevice = source.CompositionTarget.TransformToDevice;
        double scale = isHorizontal ? toDevice.M11 : toDevice.M22;
        if (scale <= 0)
        {
            return Math.Round(value);
        }

        return Math.Round(value * scale) / scale;
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        PositionBottomRight();
    }

    private void OnToastLoaded(object sender, RoutedEventArgs e)
    {
        PositionBottomRight();
        if (ShouldAnimate())
        {
            BeginEnterAnimation();
        }
    }

    private void OnToastSizeChanged(object sender, SizeChangedEventArgs e)
    {
        PositionBottomRight();
    }

    private void OnIdleWatchTick(object? sender, EventArgs e)
    {
        if (_isClosing || !_waitingForUserActivity)
        {
            _idleWatchTimer.Stop();
            return;
        }

        uint currentInputTick = UserIdleDetector.GetLastInputTick();
        if (currentInputTick != _baselineInputTick)
        {
            _waitingForUserActivity = false;
            _idleWatchTimer.Stop();

            if (_durationSeconds > 0)
            {
                if (IsCursorOverToast())
                {
                    PauseAutoCloseForHover();
                }
                else
                {
                    _autoCloseTimer.Start();
                }
            }
        }
    }

    internal bool IsCursorOverToast()
    {
        if (HoverProbeOverride is not null)
        {
            return HoverProbeOverride();
        }

        if (IsMouseOver)
        {
            return true;
        }

        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero && GetWindowRect(hwnd, out NativeRect rect) && GetCursorPos(out NativePoint pt))
        {
            return pt.X >= rect.Left && pt.X <= rect.Right && pt.Y >= rect.Top && pt.Y <= rect.Bottom;
        }

        return false;
    }

    private void PauseAutoCloseForHover()
    {
        _autoCloseTimer.Stop();
        if (_durationSeconds > 0 && !_waitingForUserActivity && !_isClosing)
        {
            _hoverWatchTimer.Start();
        }
    }

    private void ResumeAutoCloseAfterHover()
    {
        _hoverWatchTimer.Stop();
        if (_durationSeconds > 0 && !_waitingForUserActivity && !_isClosing)
        {
            _autoCloseTimer.Stop();
            _autoCloseTimer.Start();
        }
    }

    private void OnToastMouseEnter(object sender, MouseEventArgs e)
    {
        if (_isClosing)
        {
            return;
        }

        if (_isExiting && _exitCancelable)
        {
            CancelExitForHover();
            return;
        }

        if (_durationSeconds > 0 && !_waitingForUserActivity && !_isExiting)
        {
            PauseAutoCloseForHover();
        }
    }

    private void OnToastMouseLeave(object sender, MouseEventArgs e)
    {
        if (_durationSeconds > 0 && !_waitingForUserActivity && !_isClosing && !_isExiting && !IsCursorOverToast())
        {
            ResumeAutoCloseAfterHover();
        }
    }

    private void OnHoverWatchTick(object? sender, EventArgs e)
    {
        if (_isClosing || _waitingForUserActivity || _isExiting)
        {
            _hoverWatchTimer.Stop();
            return;
        }

        if (!IsCursorOverToast())
        {
            ResumeAutoCloseAfterHover();
        }
    }

    private void OnAutoCloseTick(object? sender, EventArgs e)
    {
        if (_isClosing || _isExiting)
        {
            return;
        }

        if (IsCursorOverToast())
        {
            PauseAutoCloseForHover();
            return;
        }

        BeginExit(AutoExitDuration, cancelable: true);
    }

    private void OnCardMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isClosing || (_isExiting && !_exitCancelable))
        {
            return;
        }

        if (IsInsideButton(e.OriginalSource as DependencyObject))
        {
            return;
        }

        e.Handled = true;
        BeginExit(QuickExitDuration, cancelable: false);
        _onClickPopup.Invoke();
    }

    private void OnStopAudioClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (_isExiting && _exitCancelable)
        {
            CancelExitForHover();
        }

        SetAudioPlaying(false);
        _onStopAudio?.Invoke();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        BeginExit(QuickExitDuration, cancelable: false);
    }

    private bool ShouldAnimate()
    {
        return AnimationsEnabledOverride?.Invoke() ?? SystemParameters.ClientAreaAnimation;
    }

    private void PrepareEnterVisualState()
    {
        if (ShouldAnimate())
        {
            ToastCardBorder.Opacity = 0.0;
            ToastCardTransform.X = SlideOffsetPx;
        }
        else
        {
            ToastCardBorder.Opacity = 1.0;
            ToastCardTransform.X = 0.0;
        }
    }

    private void BeginEnterAnimation()
    {
        if (_isClosing || _isExiting)
        {
            return;
        }

        int generation = ++_animationGeneration;
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };

        var opacityAnim = new DoubleAnimation
        {
            From = 0.0,
            To = 1.0,
            Duration = EnterDuration,
            EasingFunction = easing
        };

        var slideAnim = new DoubleAnimation
        {
            From = SlideOffsetPx,
            To = 0.0,
            Duration = EnterDuration,
            EasingFunction = easing
        };

        opacityAnim.Completed += (_, _) => SettleRestVisualState(generation);

        ToastCardBorder.BeginAnimation(UIElement.OpacityProperty, opacityAnim, HandoffBehavior.SnapshotAndReplace);
        ToastCardTransform.BeginAnimation(TranslateTransform.XProperty, slideAnim, HandoffBehavior.SnapshotAndReplace);
    }

    private void BeginExit(TimeSpan duration, bool cancelable)
    {
        if (_isClosing || (_isExiting && !_exitCancelable))
        {
            return;
        }

        _autoCloseTimer.Stop();
        _idleWatchTimer.Stop();

        if (!cancelable)
        {
            _hoverWatchTimer.Stop();
            IsHitTestVisible = false;
        }

        if (!ShouldAnimate())
        {
            CloseImmediately();
            return;
        }

        _isExiting = true;
        _exitCancelable = cancelable;
        int generation = ++_animationGeneration;
        var easing = new CubicEase { EasingMode = EasingMode.EaseIn };

        var opacityAnim = new DoubleAnimation
        {
            To = 0.0,
            Duration = duration,
            EasingFunction = easing
        };

        var slideAnim = new DoubleAnimation
        {
            To = SlideOffsetPx,
            Duration = duration,
            EasingFunction = easing
        };

        opacityAnim.Completed += (_, _) =>
        {
            if (generation != _animationGeneration || _isClosing)
            {
                return;
            }

            if (cancelable && IsCursorOverToast())
            {
                CancelExitForHover();
                return;
            }

            CloseImmediately();
        };

        ToastCardBorder.BeginAnimation(UIElement.OpacityProperty, opacityAnim, HandoffBehavior.SnapshotAndReplace);
        ToastCardTransform.BeginAnimation(TranslateTransform.XProperty, slideAnim, HandoffBehavior.SnapshotAndReplace);
    }

    private void CancelExitForHover()
    {
        if (_isClosing || !_isExiting || !_exitCancelable)
        {
            return;
        }

        _isExiting = false;
        _exitCancelable = false;
        int generation = ++_animationGeneration;
        PauseAutoCloseForHover();

        if (ShouldAnimate())
        {
            var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
            var opacityAnim = new DoubleAnimation
            {
                To = 1.0,
                Duration = HoverRecoverDuration,
                EasingFunction = easing
            };
            var slideAnim = new DoubleAnimation
            {
                To = 0.0,
                Duration = HoverRecoverDuration,
                EasingFunction = easing
            };

            opacityAnim.Completed += (_, _) => SettleRestVisualState(generation);

            ToastCardBorder.BeginAnimation(UIElement.OpacityProperty, opacityAnim, HandoffBehavior.SnapshotAndReplace);
            ToastCardTransform.BeginAnimation(TranslateTransform.XProperty, slideAnim, HandoffBehavior.SnapshotAndReplace);
        }
        else
        {
            ToastCardBorder.BeginAnimation(UIElement.OpacityProperty, null);
            ToastCardTransform.BeginAnimation(TranslateTransform.XProperty, null);
            ToastCardBorder.Opacity = 1.0;
            ToastCardTransform.X = 0.0;
        }
    }

    private void SettleRestVisualState(int generation)
    {
        if (generation != _animationGeneration || _isClosing || _isExiting)
        {
            return;
        }

        ToastCardBorder.Opacity = 1.0;
        ToastCardTransform.X = 0.0;
        ToastCardBorder.BeginAnimation(UIElement.OpacityProperty, null);
        ToastCardTransform.BeginAnimation(TranslateTransform.XProperty, null);
    }

    private void CloseImmediately()
    {
        if (_isClosing)
        {
            return;
        }

        _isClosing = true;
        _isExiting = false;
        _exitCancelable = false;
        ++_animationGeneration;
        _autoCloseTimer.Stop();
        _idleWatchTimer.Stop();
        _hoverWatchTimer.Stop();
        ToastCardBorder.BeginAnimation(UIElement.OpacityProperty, null);
        ToastCardTransform.BeginAnimation(TranslateTransform.XProperty, null);
        Close();
    }

    private void OnToastClosed(object? sender, EventArgs e)
    {
        ++_animationGeneration;
        _isExiting = false;
        _exitCancelable = false;
        ToastCardBorder.BeginAnimation(UIElement.OpacityProperty, null);
        ToastCardTransform.BeginAnimation(TranslateTransform.XProperty, null);
        _autoCloseTimer.Stop();
        _autoCloseTimer.Tick -= OnAutoCloseTick;
        _idleWatchTimer.Stop();
        _idleWatchTimer.Tick -= OnIdleWatchTick;
        _hoverWatchTimer.Stop();
        _hoverWatchTimer.Tick -= OnHoverWatchTick;
        MouseEnter -= OnToastMouseEnter;
        MouseLeave -= OnToastMouseLeave;

        if (ReferenceEquals(_activeToast, this))
        {
            _activeToast = null;
        }
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        DependencyObject? current = source;
        while (current is not null)
        {
            if (current is Button)
            {
                return true;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return false;
    }

    private static IntPtr GetWindowLongPtrCompat(IntPtr hwnd, int index)
    {
        return IntPtr.Size == 8 ? GetWindowLongPtr64(hwnd, index) : new IntPtr(GetWindowLong32(hwnd, index));
    }

    private static IntPtr SetWindowLongPtrCompat(IntPtr hwnd, int index, IntPtr newValue)
    {
        return IntPtr.Size == 8
            ? SetWindowLongPtr64(hwnd, index, newValue)
            : new IntPtr(SetWindowLong32(hwnd, index, newValue.ToInt32()));
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
    private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
    private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out NativePoint lpPoint);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect lpRect);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
