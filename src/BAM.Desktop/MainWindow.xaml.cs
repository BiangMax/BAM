using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using BAM.Desktop.Controls;
using BAM.Desktop.Data;
using BAM.Desktop.Settings;
using BAM.Desktop.ViewModels;
using Wpf.Ui.Controls;

namespace BAM.Desktop;

public partial class MainWindow : FluentWindow
{
    public static readonly DependencyProperty LabelsVisibilityProperty = DependencyProperty.Register(
        nameof(LabelsVisibility), typeof(Visibility), typeof(MainWindow), new PropertyMetadata(Visibility.Visible));
    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(
        nameof(IsCompact), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

    public Visibility LabelsVisibility => (Visibility)GetValue(LabelsVisibilityProperty);
    public bool IsCompact => (bool)GetValue(IsCompactProperty);

    private readonly ShellViewModel _shell;
    private readonly SettingsViewModel _settings;
    private readonly ThemeController _theme;
    private readonly LiveDesktopData? _live;
    private readonly OverviewState? _state;
    private readonly Func<Task> _prepareExit;
    private HwndSource? _windowSource;
    private TrayIcon? _tray;
    private bool _exiting;
    private bool _exitPrepared;
    private WindowState _restoreState = WindowState.Normal;
#if BAM_DEMO || BAM_VERIFICATION
    private string? _captureDirectory;
    private DemoCapture? _capture;

    internal void EnableCapture(string directory) => _captureDirectory = directory;
#endif

    internal MainWindow(ShellViewModel shell, SettingsViewModel settings, ThemeController theme,
        LiveDesktopData? live, Func<Task> prepareExit, OverviewState? state = null)
    {
        _shell = shell;
        _settings = settings;
        _theme = theme;
        _live = live;
        _prepareExit = prepareExit;
        _state = state;
        InitializeComponent();
        // 恢复上次的窗口尺寸；最大化留到 OnSourceInitialized，等尺寸被工作区夹取之后再设。
        // 关闭「记住窗口大小」时忽略已存尺寸，直接使用 XAML 中的默认大小。
        if (_settings.RememberWindowSize && state?.WindowWidth is { } width && state.WindowHeight is { } height)
        {
            Width = width;
            Height = height;
        }
        DataContext = _shell;
        IsVisibleChanged += (_, _) => ConfigureMonitoring();
        _settings.PropertyChanged += SettingsChanged;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _windowSource = PresentationSource.FromVisual(this) as HwndSource;
        _windowSource?.AddHook(ShowKeyboardSystemMenu);
        _theme.Attach(this);

        var (areaWidth, areaHeight) = WorkingAreaSize();
        MinWidth = Math.Min(MinWidth, areaWidth);
        MinHeight = Math.Min(MinHeight, areaHeight);
        Width = Math.Min(Width, areaWidth);
        Height = Math.Min(Height, areaHeight);
        if (_settings.RememberWindowSize && _state?.WindowMaximized == true) WindowState = WindowState.Maximized;
        _tray = new TrayIcon(Restore, OpenOverview, ExitFromTray, _shell.MonitoringStatus);
        if (_live is not null) _live.BatchCompleted += ShowBatchResult;
#if BAM_DEMO || BAM_VERIFICATION
        if (_captureDirectory is not null) _capture = new DemoCapture(this, Shell, _captureDirectory);
#endif
    }

    private IntPtr ShowKeyboardSystemMenu(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int systemCommand = 0x0112;
        const int keyboardMenu = 0xF100;
        const int space = 0x20;
        if (message != systemCommand || (wParam.ToInt64() & 0xFFF0) != keyboardMenu || lParam.ToInt64() != space ||
            !IsVisible || WindowState == WindowState.Minimized || _windowSource?.CompositionTarget is not { } target)
            return IntPtr.Zero;

        handled = true;
        var anchor = Shell.PointToScreen(new Point(0, Shell.RowDefinitions[0].ActualHeight));
        SystemCommands.ShowSystemMenu(this, target.TransformFromDevice.Transform(anchor));
        return IntPtr.Zero;
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (RailColumn is null || !sizeInfo.WidthChanged) return;
        var collapsed = ActualWidth < (double)FindResource("Bam.RailThreshold");
        RailColumn.Width = new GridLength((double)FindResource(collapsed ? "Bam.RailCollapsedWidth" : "Bam.RailWidth"));
        SetValue(LabelsVisibilityProperty, collapsed ? Visibility.Collapsed : Visibility.Visible);
        SetValue(IsCompactProperty, ActualWidth < (double)FindResource("Bam.CompactThreshold"));
    }

    private void OnPageLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is FrameworkElement page) Motion.ShowPage(page);
    }

    internal void Restore()
    {
        if (_exiting) return;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = _restoreState;
        Activate();
    }

    protected override void OnStateChanged(EventArgs e)
    {
        if (WindowState != WindowState.Minimized) _restoreState = WindowState;
        base.OnStateChanged(e);
        ConfigureMonitoring();
    }

    private void OpenOverview()
    {
        _shell.OpenOverview();
        Restore();
    }

    private void ShowBatchResult(object? sender, BatchReport report)
    {
        var rows = string.Join(Environment.NewLine, report.Rows.Select(row => $"{row.Name} · {row.Status}"));
        _tray?.ShowResult("BAM · 批量启动", $"{report.Summary}{Environment.NewLine}{rows}", report.NeedsAttention);
    }

    internal void AllowSessionEnd() => _exitPrepared = true;

    private void ExitFromTray() => BeginExit();

    private async void BeginExit()
    {
        if (_exiting) return;
        _exiting = true;
        await Task.Yield();
        await _prepareExit();
        _exitPrepared = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        RememberWindow();
        if (e.Cancel || _exitPrepared) return;
        e.Cancel = true;
        if (!_exiting && _settings.CloseToTray && _tray is not null)
        {
            Hide();
            if (_settings.MarkTrayIntroSeen()) _tray.ShowIntro();
        }
        else BeginExit();
    }

    /// <summary>记住窗口尺寸与最大化状态。收起到托盘和真正退出都会走到这里。</summary>
    private void RememberWindow()
    {
        if (!_settings.RememberWindowSize || _state is not { } state) return;
        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, ActualWidth, ActualHeight)
            : RestoreBounds;
        if (bounds.IsEmpty || bounds.Width <= 0 || bounds.Height <= 0) return;
        state.SetWindowSize(Math.Round(bounds.Width), Math.Round(bounds.Height),
            WindowState == WindowState.Minimized ? state.WindowMaximized : WindowState == WindowState.Maximized);
    }

    /// <summary>按当前 DPI 换算的工作区逻辑尺寸。窗口句柄未就绪时退回主屏。</summary>
    private (double Width, double Height) WorkingAreaSize()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var area = handle == IntPtr.Zero || System.Windows.Forms.Screen.FromHandle(handle) is not { } screen
            ? System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea
            : screen.WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        return (area.Width / dpi.DpiScaleX, area.Height / dpi.DpiScaleY);
    }

    /// <summary>关闭「记住窗口大小」时立刻回到默认大小，并同步记录，之后重新开启从这个尺寸起步。</summary>
    private void ResetWindowSize()
    {
        if (WindowState != WindowState.Normal) WindowState = WindowState.Normal;
        var (areaWidth, areaHeight) = WorkingAreaSize();
        var width = Math.Min((double)FindResource("Bam.DefaultWindowWidth"), areaWidth);
        var height = Math.Min((double)FindResource("Bam.DefaultWindowHeight"), areaHeight);
        Width = width;
        Height = height;
        _state?.SetWindowSize(Math.Round(width), Math.Round(height), false);
    }

    private void SettingsChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SettingsViewModel.RememberWindowSize))
        {
            if (!_settings.RememberWindowSize) ResetWindowSize();
            return;
        }

        if (args.PropertyName != nameof(SettingsViewModel.CollectResources)) return;
        ConfigureMonitoring();
        _tray?.SetStatus(_shell.MonitoringStatus);
    }

    private void ConfigureMonitoring() => _live?.Configure(_settings.CollectResources,
        TimeSpan.FromSeconds(!IsVisible ? 10 : WindowState == WindowState.Minimized ? 5 : 1));

    protected override void OnClosed(EventArgs e)
    {
        _settings.PropertyChanged -= SettingsChanged;
        if (_live is not null) _live.BatchCompleted -= ShowBatchResult;
        _windowSource?.RemoveHook(ShowKeyboardSystemMenu);
        _windowSource = null;
#if BAM_DEMO || BAM_VERIFICATION
        _capture?.Dispose();
#endif
        _tray?.Dispose();
        _tray = null;
        base.OnClosed(e);
    }
}
