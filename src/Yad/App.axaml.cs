using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Yad.Core;
using Yad.Views;

namespace Yad;

public partial class App : Application
{
    private PadService? _service;
    private MainWindow? _window;
    private NativeMenuItem? _trayOpen, _trayExit;
    private bool _exiting;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Keep running in the tray when the window is closed.
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Startup.MigrateOldName();
            _service = new PadService();
            _window = new MainWindow(_service);
            _window.Closing += (_, e) =>
            {
                if (_exiting) return;
                e.Cancel = true;
                _window.Hide();
            };
            _window.LanguageChanged += UpdateTrayText;
            desktop.ShutdownRequested += (_, _) => { _exiting = true; _service.Dispose(); }; // Windows sign-out
            SingleInstance.OnQuitRequested(() => Avalonia.Threading.Dispatcher.UIThread.Post(() => Exit(desktop)));

            SetupTray(desktop);
            _service.BatteryLow += (player, pct) => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                Notifier.Show(_window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero, 
                    _service.Pads.Count > 1 ? L.F("battery.titlePlayer", player) : L.T("battery.title"), L.F("battery.body", pct)));
            SingleInstance.OnShowRequested(() => Avalonia.Threading.Dispatcher.UIThread.Post(ShowWindow));

            var updates = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromHours(1) };
            updates.Tick += (_, _) => _ = _window.AutoCheckUpdatesAsync();
            updates.Start();
            _ = _window.AutoCheckUpdatesAsync();

            bool startHidden = desktop.Args?.Contains(Startup.TrayArg) == true;
            if (!startHidden) ShowWindow();
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Closes for real: first resets rumble and the adaptive triggers and removes the virtual pad.</summary>
    private void Exit(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _exiting = true;
        _service?.Dispose();
        desktop.Shutdown();
    }

    private void ShowWindow()
    {
        if (_window == null) return;
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    private void SetupTray(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _trayOpen = new NativeMenuItem();
        _trayOpen.Click += (_, _) => ShowWindow();
        _trayExit = new NativeMenuItem();
        _trayExit.Click += (_, _) => Exit(desktop);
        UpdateTrayText();

        var tray = new TrayIcon
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Yad/Assets/yed.ico"))),
            ToolTipText = "Yed",
            Menu = new NativeMenu { Items = { _trayOpen, _trayExit } },
        };
        tray.Clicked += (_, _) => ShowWindow();
        TrayIcon.SetIcons(this, new TrayIcons { tray });
    }

    private void UpdateTrayText()
    {
        if (_trayOpen != null) _trayOpen.Header = L.T("tray.open");
        if (_trayExit != null) _trayExit.Header = L.T("tray.exit");
    }
}
