using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using WaktuSholat.App.Services;
using AutomationProperties = System.Windows.Automation.AutomationProperties;

namespace WaktuSholat.App.Views;

public partial class ToastNotificationWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const double WorkAreaMargin = 16.0;

    private static ToastNotificationWindow? _activeToast;

    private readonly Action _onClickPopup;
    private readonly Action _onStopAudio;
    private readonly DispatcherTimer _autoCloseTimer;
    private readonly DispatcherTimer _idleWatchTimer;
    private readonly int _durationSeconds;
    private bool _waitingForUserActivity;
    private DateTime _idleSettleUntilUtc;
    private uint _baselineInputTick;
    private bool _isClosing;

    public ToastNotificationWindow(
        string title,
        string body,
        string stopAudioLabel,
        string closeLabel,
        bool showStopAudio,
        bool isLightTheme,
        Action onClickPopup,
        Action onStopAudio,
        int durationSeconds = 15,
        bool startAsIdle = false,
        bool isSimulatedIdle = false,
        string? idleWaitingText = null)
    {
        InitializeComponent();

        _onClickPopup = onClickPopup ?? throw new ArgumentNullException(nameof(onClickPopup));
        _onStopAudio = onStopAudio ?? throw new ArgumentNullException(nameof(onStopAudio));
        _durationSeconds = durationSeconds < 0 ? 0 : durationSeconds;

        ApplyThemeResources(isLightTheme);

        TitleTextBlock.Text = title ?? string.Empty;
        BodyTextBlock.Text = body ?? string.Empty;

        string effectiveCloseLabel = string.IsNullOrWhiteSpace(closeLabel) ? "Close" : closeLabel;
        CloseButton.ToolTip = effectiveCloseLabel;
        AutomationProperties.SetName(CloseButton, effectiveCloseLabel);

        if (showStopAudio && !string.IsNullOrWhiteSpace(stopAudioLabel))
        {
            StopAudioButton.Content = stopAudioLabel;
            AutomationProperties.SetName(StopAudioButton, stopAudioLabel);
            ActionsPanel.Visibility = Visibility.Visible;
        }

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

        if (_durationSeconds > 0 && startAsIdle)
        {
            _waitingForUserActivity = true;
            _idleSettleUntilUtc = isSimulatedIdle ? DateTime.UtcNow.AddMilliseconds(350) : DateTime.MinValue;
            _baselineInputTick = UserIdleDetector.GetLastInputTick();
            IdleStatusTextBlock.Text = string.IsNullOrWhiteSpace(idleWaitingText)
                ? "Waiting for user activity..."
                : idleWaitingText!;
            IdleStatusTextBlock.Visibility = Visibility.Visible;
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
        string stopAudioLabel,
        string closeLabel,
        bool showStopAudio,
        bool isLightTheme,
        Action onClickPopup,
        Action onStopAudio,
        int durationSeconds = 15,
        bool startAsIdle = false,
        bool isSimulatedIdle = false,
        string? idleWaitingText = null)
    {
        Dispatcher? dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(new Action(() =>
                ShowToastOnUiThread(
                    title,
                    body,
                    stopAudioLabel,
                    closeLabel,
                    showStopAudio,
                    isLightTheme,
                    onClickPopup,
                    onStopAudio,
                    durationSeconds,
                    startAsIdle,
                    isSimulatedIdle,
                    idleWaitingText)));
            return;
        }

        ShowToastOnUiThread(
            title,
            body,
            stopAudioLabel,
            closeLabel,
            showStopAudio,
            isLightTheme,
            onClickPopup,
            onStopAudio,
            durationSeconds,
            startAsIdle,
            isSimulatedIdle,
            idleWaitingText);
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
    }

    private static void ShowToastOnUiThread(
        string title,
        string body,
        string stopAudioLabel,
        string closeLabel,
        bool showStopAudio,
        bool isLightTheme,
        Action onClickPopup,
        Action onStopAudio,
        int durationSeconds = 15,
        bool startAsIdle = false,
        bool isSimulatedIdle = false,
        string? idleWaitingText = null)
    {
        if (_activeToast is not null)
        {
            ToastNotificationWindow previous = _activeToast;
            _activeToast = null;
            previous.CloseSafely();
        }

        var toast = new ToastNotificationWindow(
            title,
            body,
            stopAudioLabel,
            closeLabel,
            showStopAudio,
            isLightTheme,
            onClickPopup,
            onStopAudio,
            durationSeconds,
            startAsIdle,
            isSimulatedIdle,
            idleWaitingText);

        _activeToast = toast;
        toast.PositionBottomRight();
        toast.Show();
        if (toast._durationSeconds > 0)
        {
            if (toast._waitingForUserActivity)
            {
                toast._idleWatchTimer.Start();
            }
            else
            {
                toast._autoCloseTimer.Start();
            }
        }
    }

    private void ApplyThemeResources(bool isLightTheme)
    {
        if (isLightTheme)
        {
            SetBrush("SurfaceBrush", "#F7F6F2");
            SetBrush("CardBrush", "#FFFFFF");
            SetBrush("BorderBrush", "#E2DFD7");
            SetBrush("AccentBrush", "#0F6B56");
            SetBrush("TextPrimaryBrush", "#181A18");
            SetBrush("TextSecondaryBrush", "#505854");
            SetBrush("CloseHoverBrush", "#EFECE5");
            SetBrush("StopButtonBgBrush", "#FDF3F2");
            SetBrush("StopButtonHoverBrush", "#F9E4E2");
            SetBrush("StopButtonFgBrush", "#A82A20");
            SetBrush("StopButtonBorderBrush", "#E5B8B3");
        }
        else
        {
            SetBrush("SurfaceBrush", "#141816");
            SetBrush("CardBrush", "#1C211F");
            SetBrush("BorderBrush", "#2D3532");
            SetBrush("AccentBrush", "#4CC3A1");
            SetBrush("TextPrimaryBrush", "#F2F4F2");
            SetBrush("TextSecondaryBrush", "#A9B3AE");
            SetBrush("CloseHoverBrush", "#2A312E");
            SetBrush("StopButtonBgBrush", "#2A201F");
            SetBrush("StopButtonHoverBrush", "#382826");
            SetBrush("StopButtonFgBrush", "#F28B7D");
            SetBrush("StopButtonBorderBrush", "#5A3935");
        }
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

        Left = workArea.Right - width - WorkAreaMargin;
        Top = workArea.Bottom - height - WorkAreaMargin;
    }

    private void OnToastLoaded(object sender, RoutedEventArgs e)
    {
        PositionBottomRight();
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
        if (DateTime.UtcNow < _idleSettleUntilUtc)
        {
            // Keep refreshing baseline until simulated click-release settles.
            _baselineInputTick = currentInputTick;
            return;
        }

        if (currentInputTick != _baselineInputTick)
        {
            _waitingForUserActivity = false;
            _idleWatchTimer.Stop();
            IdleStatusTextBlock.Visibility = Visibility.Collapsed;

            if (_durationSeconds > 0 && !IsMouseOver)
            {
                _autoCloseTimer.Start();
            }
        }
    }

    private void OnToastMouseEnter(object sender, MouseEventArgs e)
    {
        if (_durationSeconds > 0 && !_waitingForUserActivity)
        {
            _autoCloseTimer.Stop();
        }
    }

    private void OnToastMouseLeave(object sender, MouseEventArgs e)
    {
        if (_durationSeconds > 0 && !_waitingForUserActivity && !_isClosing)
        {
            _autoCloseTimer.Start();
        }
    }

    private void OnAutoCloseTick(object? sender, EventArgs e)
    {
        CloseSafely();
    }

    private void OnCardMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (IsInsideButton(e.OriginalSource as DependencyObject))
        {
            return;
        }

        e.Handled = true;
        CloseSafely();
        _onClickPopup.Invoke();
    }

    private void OnStopAudioClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        _onStopAudio.Invoke();
        CloseSafely();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        CloseSafely();
    }

    private void CloseSafely()
    {
        if (_isClosing)
        {
            return;
        }

        _isClosing = true;
        _autoCloseTimer.Stop();
        _idleWatchTimer.Stop();
        Close();
    }

    private void OnToastClosed(object? sender, EventArgs e)
    {
        _autoCloseTimer.Stop();
        _autoCloseTimer.Tick -= OnAutoCloseTick;
        _idleWatchTimer.Stop();
        _idleWatchTimer.Tick -= OnIdleWatchTick;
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
}
