using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Yad.Core;

namespace Yad.Views;

public partial class MainWindow : Window
{
    private readonly PadService? _service;
    private readonly List<(Button Button, Color Color)> _swatches = new();

    private static readonly string[] SwatchColors =
    {
        "#7C3AED", "#2563EB", "#06B6D4", "#10B981", "#84CC16",
        "#F59E0B", "#EF4444", "#EC4899", "#FFFFFF", "#000000",
    };

    private static readonly (OutputMode Mode, string Name, string Hint)[] Modes =
    {
        (OutputMode.PlayStation, "بلايستيشن", "يد DS4 وهمية: تطلع أزرار بلايستيشن في الألعاب اللي تدعمها."),
        (OutputMode.Xbox, "Xbox", "يد Xbox وهمية: للألعاب اللي ما تشتغل إلا مع Xbox، مثل GTA IV."),
        (OutputMode.Native, "الأصلية", "بدون يد وهمية: اللعبة تقرأ DualSense مباشرة."),
    };

    private static readonly IBrush DotOn = new SolidColorBrush(Color.Parse("#34D399"));
    private static readonly IBrush DotOff = new SolidColorBrush(Color.Parse("#5B6078"));
    private static readonly IBrush BatteryOk = new SolidColorBrush(Color.Parse("#34D399"));
    private static readonly IBrush BatteryLow = new SolidColorBrush(Color.Parse("#F87171"));

    public MainWindow() => InitializeComponent();

    public MainWindow(PadService service) : this()
    {
        _service = service;

        ModePs.Click += (_, _) => SetMode(OutputMode.PlayStation);
        ModeXbox.Click += (_, _) => SetMode(OutputMode.Xbox);
        ModeNative.Click += (_, _) => SetMode(OutputMode.Native);
        RumbleButton.Click += async (_, _) => await service.TestRumbleAsync();

        foreach (var hex in SwatchColors)
        {
            var color = Color.Parse(hex);
            var b = new Button { Background = new SolidColorBrush(color) };
            b.Classes.Add("swatch");
            ToolTip.SetTip(b, hex == "#000000" ? "طفّي اللمبة" : hex);
            b.Click += (_, _) => { service.SetLightbar(color.R, color.G, color.B); UpdateSwatches(); };
            Swatches.Children.Add(b);
            _swatches.Add((b, color));
        }
        UpdateSwatches();

        AddGameButton.Click += (_, _) =>
        {
            var exe = service.LastForegroundExe;
            if (exe == null) return;
            service.AddGame(exe, OutputMode.Xbox);
            BuildGameList();
        };
        BuildGameList();

        StartupSwitch.IsChecked = Startup.IsEnabled;
        StartupSwitch.IsCheckedChanged += (_, _) => Startup.SetEnabled(StartupSwitch.IsChecked == true);

        UpdateModeButtons();
        Refresh();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += (_, _) => Refresh();
        timer.Start();
    }

    private void SetMode(OutputMode mode)
    {
        _service!.SetMode(mode);
        UpdateModeButtons();
    }

    private void UpdateModeButtons()
    {
        var m = _service!.Settings.Mode;
        ModePs.IsChecked = m == OutputMode.PlayStation;
        ModeXbox.IsChecked = m == OutputMode.Xbox;
        ModeNative.IsChecked = m == OutputMode.Native;
        ModeHint.Text = Modes.First(x => x.Mode == m).Hint;
    }

    private void UpdateSwatches()
    {
        var set = _service!.Settings;
        foreach (var (b, c) in _swatches)
            b.Classes.Set("selected", c.R == set.Red && c.G == set.Green && c.B == set.Blue);
    }

    private void BuildGameList()
    {
        var svc = _service!;
        GameList.Children.Clear();
        List<GameRule> rules;
        lock (svc.Settings.Games) rules = svc.Settings.Games.ToList();

        if (rules.Count == 0)
        {
            GameList.Children.Add(new TextBlock { Classes = { "muted" }, Text = "ما في ألعاب للحين." });
            return;
        }

        foreach (var rule in rules)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };

            row.Children.Add(new TextBlock
            {
                Text = rule.Exe, FontSize = 13, FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Right,
            });

            var combo = new ComboBox { Margin = new Thickness(10, 0, 0, 0), MinWidth = 112, FontSize = 13 };
            foreach (var m in Modes) combo.Items.Add(m.Name);
            combo.SelectedIndex = Array.FindIndex(Modes, m => m.Mode == rule.Mode);
            combo.SelectionChanged += (_, _) =>
            {
                if (combo.SelectedIndex >= 0) svc.SetGameMode(rule, Modes[combo.SelectedIndex].Mode);
            };
            Grid.SetColumn(combo, 1);
            row.Children.Add(combo);

            var remove = new Button { Content = "✕", Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(10, 6) };
            remove.Classes.Add("soft");
            ToolTip.SetTip(remove, "شيل اللعبة");
            remove.Click += (_, _) => { svc.RemoveGame(rule); BuildGameList(); };
            Grid.SetColumn(remove, 2);
            row.Children.Add(remove);

            GameList.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#0E1017")),
                BorderBrush = new SolidColorBrush(Color.Parse("#1F2230")),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 6, 6, 6), Child = row,
            });
        }
    }

    private void Refresh()
    {
        var svc = _service!;
        var st = svc.State;
        var set = svc.Settings;

        Pad.State = st;
        Pad.Connected = svc.Connected;
        Pad.Lightbar = Color.FromRgb(set.Red, set.Green, set.Blue);
        Pad.InvalidateVisual();

        if (svc.Connected)
        {
            string name = svc.IsEdge ? "DualSense Edge" : "DualSense";
            string via = svc.Connection == ConnectionKind.Bluetooth ? "بلوتوث" : "سلك";
            ConnText.Text = $"{name} · {via}";
            ConnDot.Fill = DotOn;
            BatteryChip.IsVisible = true;
            BatteryBar.Value = st.BatteryPercent;
            BatteryBar.Foreground = st.BatteryPercent <= 20 && !st.Charging ? BatteryLow : BatteryOk;
            BatteryText.Text = st.Charging ? $"{st.BatteryPercent}% ⚡" : $"{st.BatteryPercent}%";
        }
        else
        {
            ConnText.Text = "وصّل اليد بالسلك أو البلوتوث";
            ConnDot.Fill = DotOff;
            BatteryChip.IsVisible = false;
        }

        string? warn = null;
        if (svc.DriverMissing)
            warn = "درايفر ViGEmBus مو مثبت، فما نقدر نسوي يد وهمية.";
        else if (svc.Ds4WindowsRunning)
            warn = "DS4Windows شغال ويسوي يد Xbox وهمية. سكّره (حتى من جنب الساعة) وخلك على يد.";
        else if (svc.SteamRunning && svc.ActiveMode == OutputMode.PlayStation)
            warn = "لو طلعت أزرار Xbox في لعبة من ستيم: Properties > Controller > Disable Steam Input.";
        WarnText.Text = warn;
        WarnBanner.IsVisible = warn != null;

        string mode = svc.ActiveMode switch
        {
            OutputMode.PlayStation => svc.VirtualActive ? "اللعبة تشوف: يد بلايستيشن" : "بلايستيشن · تنتظر اليد",
            OutputMode.Xbox => svc.VirtualActive ? "اللعبة تشوف: يد Xbox" : "Xbox · تنتظر اليد",
            _ => "اللعبة تقرأ اليد الأصلية",
        };
        if (svc.ActiveGame != null) mode += $"  ·  {svc.ActiveGame}";
        ModeText.Text = mode;

        var fg = svc.LastForegroundExe;
        bool listed;
        lock (set.Games) listed = fg != null && set.Games.Any(g => g.Exe.Equals(fg, StringComparison.OrdinalIgnoreCase));
        string addText = fg == null ? "افتح اللعبة وارجع هني عشان تضيفها"
            : listed ? $"{fg} موجودة في القائمة"
            : $"أضف {fg}";
        if (!Equals(AddGameButton.Content, addText)) AddGameButton.Content = addText;
        AddGameButton.IsEnabled = fg != null && !listed;
    }
}
