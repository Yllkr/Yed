using Avalonia;
using Yad.Core;

namespace Yad;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (!SingleInstance.TryClaim())
        {
            // Already running. A tray launch (start with Windows) stays quiet.
            if (!args.Contains(Startup.TrayArg)) SingleInstance.SignalRunning();
            return;
        }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}

