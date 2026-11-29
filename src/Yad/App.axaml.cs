using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Yad.Core;
using Yad.Views;

namespace Yad;

public partial class App : Application
{
    private PadService? _service;
    private MainWindow? _window;
    private bool _exiting;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Keep running in the tray when the window is closed.
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _service = new PadService();
            _window = new MainWindow(_service);
            _window.Closing += (_, e) =>
            {
                if (_exiting) return;
                e.Cancel = true;
                _window.Hide();
            };
            desktop.ShutdownRequested += (_, _) => { _exiting = true; _service.Dispose(); };

            SetupTray(desktop);

            bool startHidden = desktop.Args?.Contains(Startup.TrayArg) == true;
            if (!startHidden) ShowWindow();
        }
        base.OnFrameworkInitializationCompleted();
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
        var show = new NativeMenuItem("افتح يد");
        show.Click += (_, _) => ShowWindow();
        var exit = new NativeMenuItem("اطلع");
        exit.Click += (_, _) => { _exiting = true; desktop.Shutdown(); };

        var tray = new TrayIcon
        {
            Icon = MakeIcon(),
            ToolTipText = "يد",
            Menu = new NativeMenu { Items = { show, exit } },
        };
        tray.Clicked += (_, _) => ShowWindow();
        TrayIcon.SetIcons(this, new TrayIcons { tray });
    }

    /// <summary>Small purple badge, drawn in code so no image file is needed.</summary>
    private static WindowIcon MakeIcon()
    {
        var bmp = new RenderTargetBitmap(new PixelSize(32, 32), new Vector(96, 96));
        using (var ctx = bmp.CreateDrawingContext())
        {
            ctx.DrawRectangle(new SolidColorBrush(Color.Parse("#7C3AED")), null, new RoundedRect(new Rect(0, 0, 32, 32), 8));
            ctx.DrawEllipse(Brushes.White, null, new Point(11, 16), 4, 4);
            ctx.DrawEllipse(Brushes.White, null, new Point(21, 16), 4, 4);
        }
        return new WindowIcon(bmp);
    }
}
