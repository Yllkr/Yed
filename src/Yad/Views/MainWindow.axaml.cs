using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Yad.Core;

namespace Yad.Views;

public enum Page { Home, Buttons, Sticks, Gyro, Profiles, Settings, Help }

public partial class MainWindow : Window
{
    private readonly PadService? _service;
    private Page _page = Page.Home;

    private static readonly (string Hex, string Name)[] LightColors =
    {
        ("#4C8DFF", "Accent"), ("#8B5CF6", "Purple"), ("#2F54EB", "Blue"),
        ("#22C55E", "Green"), ("#EF4444", "Red"), ("#FFFFFF", "White"),
    };

    private static readonly (OutputMode Mode, string Key)[] Modes =
    {
        (OutputMode.PlayStation, "mode.ps"), (OutputMode.Xbox, "mode.xbox"), (OutputMode.Native, "mode.native"),
    };

    // Shell parts refreshed every frame.
    private Ellipse? _connDot;
    private TextBlock? _connText;
    private Border? _batteryChip;
    private Border? _batteryFill;
    private TextBlock? _batteryText;
    private ToggleSwitch? _sidebarStartup;
    private StackPanel? _padPicker;
    private string _padPickerShows = "";
    private string? _builtFor; // controller + profile the current page was built for
    private TextBlock? _chipPlayer;

    // Home parts (null on other pages).
    private Border? _warnBanner;
    private TextBlock? _warnText;
    private Button? _warnLink;
    private CheckBox? _lightBattery;
    private TextBlock? _importStatus;
    private TextBlock? _heroTitle, _heroBody;
    private TextBlock? _chipConnText;
    private StackPanel? _heroChips;
    private Button? _rumble;
    private TextBlock? _profileChipText;
    // Buttons page parts.
    private ControllerView? _mapPad;
    private readonly List<(PadButton Button, Border Row)> _mapRows = new();
    // Sticks page parts.
    private StickTuneView? _tuneLeft, _tuneRight;
    private BarView? _l2TuneBar, _r2TuneBar;
    private TextBlock? _l2TuneText, _r2TuneText;
    private ControllerView? _pad;
    private readonly List<(Button Row, OutputMode Mode, Ellipse Ring, Ellipse Dot, TextBlock Title, TextBlock Hint)> _modeRows = new();
    private readonly List<(Button Button, Color Color)> _swatches = new();
    private StickView? _leftStick, _rightStick;
    private TextBlock? _leftValues, _rightValues;
    private BarView? _l2Bar, _r2Bar;
    private TextBlock? _l2Text, _r2Text;
    private TextBlock? _lastButtonText;

    // Profiles parts.
    private StackPanel? _gameList;
    private Button? _addGame;
    private StackPanel? _profileList;

    private PadState _prev = PadState.Neutral;
    private string? _lastButtonKey;

    public event Action? LanguageChanged;

    public MainWindow() => InitializeComponent();

    public MainWindow(PadService service) : this()
    {
        _service = service;
        L.Lang = service.Settings.Language == "ar" ? "ar" : "en";
        try { Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Yad/Assets/yed.ico"))); } catch { }
        Background = Ui.Background;
        Build();

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += (_, _) => Refresh();
        timer.Start();
    }

    /// <summary>Opens a page (also used by UI previews).</summary>
    internal void ShowPage(Page page)
    {
        _page = page;
        Build();
    }

    // ===================================================================== shell

    private void Build()
    {
        FlowDirection = L.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        FontFamily = L.Rtl ? new FontFamily("Segoe UI") : new FontFamily("fonts:Inter#Inter, Segoe UI");
        Title = "Yed";
        ClearPageRefs();
        if (_service != null) _builtFor = PageKey(_service);

        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("232,*") };
        root.Children.Add(BuildSidebar());

        // Content is capped and centered so large or maximized windows keep their proportions.
        var main = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"), Margin = new Thickness(32, 24, 32, 28),
            MaxWidth = 1440, HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        Grid.SetColumn(main, 1);
        main.Children.Add(BuildTopBar());
        var page = BuildPage();
        Grid.SetRow(page, 1);
        main.Children.Add(page);
        root.Children.Add(main);

        Content = root;
        Refresh();
    }

    private void ClearPageRefs()
    {
        _warnBanner = null; _warnText = null; _warnLink = null; _lightBattery = null; _importStatus = null; _heroTitle = null; _heroBody = null; _chipConnText = null; _heroChips = null;
        _pad = null; _modeRows.Clear(); _swatches.Clear();
        _leftStick = _rightStick = null; _leftValues = _rightValues = null;
        _l2Bar = _r2Bar = null; _l2Text = _r2Text = null; _lastButtonText = null;
        _gameList = null; _addGame = null; _profileList = null;
        _mapPad = null; _mapRows.Clear(); _profileChipText = null; _rumble = null;
        _gyroView = null; _gyroStatus = null; _touchView = null;
        _tuneLeft = _tuneRight = null; _l2TuneBar = _r2TuneBar = null; _l2TuneText = _r2TuneText = null;
    }

    private Control BuildSidebar()
    {
        var logo = new Image
        {
            Width = 36, Height = 36,
            Source = new Bitmap(AssetLoader.Open(new Uri("avares://Yad/Assets/yed-128.png"))),
        };
        var brand = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(6, 0, 0, 28),
            Children = { logo, new TextBlock { Text = "Yed", FontSize = 20, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center } },
        };

        var top = new StackPanel { Spacing = 4 };
        top.Children.Add(brand);
        top.Children.Add(NavItem(Page.Home, "nav.home", Ui.IconHome));
        top.Children.Add(NavItem(Page.Buttons, "nav.buttons", Ui.IconButtons));
        top.Children.Add(NavItem(Page.Sticks, "nav.sticks", Ui.IconSticks));
        top.Children.Add(NavItem(Page.Gyro, "nav.gyro", Ui.IconGyro));
        top.Children.Add(NavItem(Page.Profiles, "nav.profiles", Ui.IconProfiles));

        _sidebarStartup = new ToggleSwitch { OnContent = "", OffContent = "", IsChecked = Startup.IsEnabled, MinWidth = 0 };
        _sidebarStartup.IsCheckedChanged += (_, _) => Startup.SetEnabled(_sidebarStartup.IsChecked == true);
        var startupRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(12, 8, 4, 0),
            Children = { new TextBlock { Text = L.T("startup"), FontSize = 13, Foreground = Ui.TextSecondaryBrush, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap } },
        };
        Grid.SetColumn(_sidebarStartup, 1);
        startupRow.Children.Add(_sidebarStartup);

        var bottom = new StackPanel { Spacing = 4 };
        bottom.Children.Add(NavItem(Page.Settings, "nav.settings", Ui.IconSettings));
        bottom.Children.Add(NavItem(Page.Help, "nav.help", Ui.IconHelp));
        bottom.Children.Add(new Border { Height = 1, Background = Ui.LineBrush, Margin = new Thickness(8, 8, 8, 0) });
        bottom.Children.Add(startupRow);

        var dock = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        dock.Children.Add(top);
        dock.Children.Add(bottom);

        return new Border
        {
            Background = new SolidColorBrush(Color.Parse("#0C1019"), 0.6),
            BorderBrush = Ui.LineBrush,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(16, 24, 16, 20),
            Child = dock,
        };
    }

    private Button NavItem(Page page, string key, string icon)
    {
        bool active = _page == page;
        var fg = active ? Ui.TextBrush : Ui.TextSecondaryBrush;
        var bar = new Border
        {
            Width = 3, Height = 18, CornerRadius = new CornerRadius(2), Background = Ui.AccentBrush,
            Margin = new Thickness(-12, 0, 9, 0), IsVisible = active, VerticalAlignment = VerticalAlignment.Center,
        };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*") };
        grid.Children.Add(bar);
        var ic = Ui.Icon(icon, active ? Ui.AccentBrush : fg, 20, active ? 2 : 1.75);
        ic.Margin = new Thickness(active ? 0 : 12, 0, 12, 0);
        Grid.SetColumn(ic, 1);
        grid.Children.Add(ic);
        var text = new TextBlock { Text = L.T(key), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        Grid.SetColumn(text, 2);
        grid.Children.Add(text);

        if (page == Page.Settings)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            _updateDot = new Ellipse { Width = 8, Height = 8, Fill = Ui.AccentBrush, VerticalAlignment = VerticalAlignment.Center, IsVisible = UpdateAvailable != null };
            ToolTip.SetTip(_updateDot, L.T("update.dotTip"));
            Grid.SetColumn(_updateDot, 3);
            grid.Children.Add(_updateDot);
        }

        var b = new Button { Content = grid };
        b.Classes.Add("nav");
        if (active) b.Classes.Add("active");
        b.Click += (_, _) => { if (_page != page) ShowPage(page); };
        return b;
    }

    private Control BuildTopBar()
    {
        string titleKey = _page switch
        {
            Page.Home => "nav.home", Page.Buttons => "nav.buttons", Page.Sticks => "nav.sticks", Page.Gyro => "nav.gyro",
            Page.Profiles => "nav.profiles", Page.Settings => "nav.settings", _ => "nav.help",
        };
        var title = new TextBlock { Text = L.T(titleKey), FontSize = 26, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };

        _connDot = new Ellipse { Width = 8, Height = 8, Fill = Ui.TextSecondaryBrush, VerticalAlignment = VerticalAlignment.Center };
        _connText = new TextBlock { FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
        var conn = new Border
        {
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _connDot, _connText } },
        };
        conn.Classes.Add("chip");

        _batteryFill = new Border { Background = Ui.SuccessBrush, CornerRadius = new CornerRadius(1.5), HorizontalAlignment = HorizontalAlignment.Left };
        var battery = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto"), VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight,
            Children =
            {
                new Border
                {
                    Width = 22, Height = 11, BorderBrush = Ui.TextSecondaryBrush, BorderThickness = new Thickness(1.5),
                    CornerRadius = new CornerRadius(3), Padding = new Thickness(1.5), Child = _batteryFill,
                },
            },
        };
        var nub = new Border { Width = 2, Height = 5, Background = Ui.TextSecondaryBrush, CornerRadius = new CornerRadius(0, 1, 1, 0), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(nub, 1);
        battery.Children.Add(nub);
        _batteryText = new TextBlock { FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
        Tabular(_batteryText);
        _batteryChip = new Border { Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { battery, _batteryText } } };
        _batteryChip.Classes.Add("chip");

        // One button per controller, shown only when there are several.
        _padPicker = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        _padPickerShows = "";
        var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Children = { _padPicker, conn, _batteryChip } };
        Grid.SetColumn(chips, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 20), Children = { title, chips } };
    }

    private Control BuildPage() => _page switch
    {
        Page.Home => BuildHome(),
        Page.Profiles => Scroll(BuildProfiles()),
        Page.Buttons => BuildButtons(),
        Page.Sticks => BuildSticks(),
        Page.Gyro => BuildGyro(),
        Page.Settings => Scroll(BuildSettings()),
        Page.Help => Scroll(BuildHelp()),
        _ => BuildComingSoon(),
    };

    private static ScrollViewer Scroll(Control c)
    {
        c.Margin = new Thickness(0, 0, 16, 0); // room for the scrollbar
        return new() { Content = c, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    }

    // ===================================================================== home

    private Control BuildHome()
    {
        // Fills the page up to 860px tall; past that it stays top-aligned instead of stretching the hero.
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), VerticalAlignment = VerticalAlignment.Top };
        var host = new Panel { Children = { grid } };
        host.SizeChanged += (_, e) => grid.Height = Math.Min(e.NewSize.Height, 860);

        // Warning banner (only shown when needed).
        _warnText = new TextBlock { FontSize = 13, Foreground = new SolidColorBrush(Color.Parse("#F8DC9A")), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        var warnIcon = Ui.Icon(Ui.IconWarning, new SolidColorBrush(Ui.Warning), 18);
        warnIcon.Margin = new Thickness(0, 0, 10, 0);
        _warnLink = SmallButton(L.T("warn.learn"), () => _ = Launcher.LaunchUriAsync(new Uri("https://docs.nefarius.at/projects/HidHide/")));
        _warnLink.Margin = new Thickness(12, 0, 0, 0);
        _warnLink.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(_warnLink, Dock.Right);
        _warnBanner = new Border
        {
            IsVisible = false, Margin = new Thickness(0, 0, 0, 16), Padding = new Thickness(14, 10),
            CornerRadius = new CornerRadius(Ui.ControlRadius), Background = new SolidColorBrush(Color.Parse("#2A2412")),
            BorderBrush = new SolidColorBrush(Color.Parse("#4A3D17")), BorderThickness = new Thickness(1),
            Child = new DockPanel { Children = { warnIcon, _warnLink, _warnText } },
        };
        DockPanel.SetDock(warnIcon, Dock.Left);
        grid.Children.Add(_warnBanner);

        // Hero + right column.
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,20,300") };
        Grid.SetRow(top, 1);
        top.Children.Add(BuildHero());
        var right = new StackPanel { Spacing = 16 };
        right.Children.Add(BuildModesCard());
        right.Children.Add(BuildLightCard());
        Grid.SetColumn(right, 2);
        top.Children.Add(right);
        grid.Children.Add(top);

        var live = BuildLiveInput();
        Grid.SetRow(live, 2);
        grid.Children.Add(live);
        return host;
    }

    private Control BuildHero()
    {
        _chipConnText = new TextBlock { FontSize = 12, FontWeight = FontWeight.SemiBold };
        var c1 = new Border { Child = _chipConnText };
        c1.Classes.Add("chip"); c1.Classes.Add("onHero");
        _chipPlayer = new TextBlock { FontSize = 12, FontWeight = FontWeight.SemiBold };
        var c2 = new Border { Child = _chipPlayer };
        c2.Classes.Add("chip"); c2.Classes.Add("onHero");
        _profileChipText = new TextBlock { FontSize = 12, FontWeight = FontWeight.SemiBold, MaxWidth = 140, TextTrimming = TextTrimming.CharacterEllipsis };
        var c3 = new Border { Child = _profileChipText };
        c3.Classes.Add("chip"); c3.Classes.Add("onHero");
        ToolTip.SetTip(c3, L.T("profile.chipTip"));
        _heroChips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { c1, c2, c3 } };

        _heroTitle = new TextBlock { FontSize = 30, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap, LineHeight = 36 };
        _heroBody = new TextBlock { FontSize = 15, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap, LineHeight = 22, HorizontalAlignment = HorizontalAlignment.Left };

        var customize = new Button { Content = L.T("btn.customize") };
        customize.Classes.Add("primary");
        customize.Click += (_, _) => ShowPage(Page.Buttons);
        var rumble = _rumble = new Button { Content = L.T("btn.rumble") };
        rumble.Classes.Add("secondary");
        rumble.Click += async (_, _) => await _service!.TestRumbleAsync();

        var text = new StackPanel
        {
            Spacing = 14, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                _heroChips,
                _heroTitle,
                _heroBody,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 6, 0, 0), Children = { customize, rumble } },
            },
        };

        _pad = new ControllerView { FlowDirection = FlowDirection.LeftToRight, Accent = Ui.Accent, MinHeight = 150 };
        var g = new Grid();
        g.Children.Add(text);
        g.Children.Add(_pad);

        // Side by side when the card is wide; text above the controller when it is narrow.
        void Arrange(double width)
        {
            bool wide = width >= 600;
            g.ColumnDefinitions = wide ? new ColumnDefinitions("300,*") : new ColumnDefinitions("*");
            g.RowDefinitions = wide ? new RowDefinitions("*") : new RowDefinitions("Auto,*");
            Grid.SetColumn(_pad, wide ? 1 : 0);
            Grid.SetRow(_pad, wide ? 0 : 1);
            text.VerticalAlignment = wide ? VerticalAlignment.Center : VerticalAlignment.Top;
            _pad.Margin = wide ? new Thickness(0) : new Thickness(0, 16, 0, 0);
        }
        Arrange(1000);

        var hero = new Border
        {
            Background = Ui.Hero, BorderBrush = new SolidColorBrush(Color.Parse("#1E2B4A")), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(24), Padding = new Thickness(28, 24, 12, 24), ClipToBounds = true, Child = g,
        };
        hero.SizeChanged += (_, e) => { if ((e.PreviousSize.Width >= 600) != (e.NewSize.Width >= 600) || e.PreviousSize.Width == 0) Arrange(e.NewSize.Width); };
        return hero;
    }

    private Control BuildModesCard()
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock
        {
            Text = L.T("modes.title"), FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = Ui.OnAccentBrush, Margin = new Thickness(4, 0, 0, 6),
        });
        foreach (var (mode, key) in Modes)
        {
            var ring = new Ellipse { Width = 18, Height = 18, StrokeThickness = 2, VerticalAlignment = VerticalAlignment.Center };
            var dot = new Ellipse { Width = 8, Height = 8, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var radio = new Grid { Width = 18, Height = 18, Margin = new Thickness(0, 0, 12, 0), Children = { ring, dot } };
            var t = new TextBlock { Text = L.T(key), FontSize = 14, FontWeight = FontWeight.SemiBold };
            var h = new TextBlock { Text = L.T(key + ".hint"), FontSize = 12, TextWrapping = TextWrapping.Wrap };
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            row.Children.Add(radio);
            var texts = new StackPanel { Spacing = 1, Children = { t, h } };
            Grid.SetColumn(texts, 1);
            row.Children.Add(texts);

            var b = new Button { Content = row };
            b.Classes.Add("modeRow");
            var m = mode;
            b.Click += (_, _) => { _service!.SetMode(m); UpdateModeRows(); };
            panel.Children.Add(b);
            _modeRows.Add((b, mode, ring, dot, t, h));
        }
        UpdateModeRows();
        return new Border { Background = Ui.AccentGradient, CornerRadius = new CornerRadius(Ui.CardRadius), Padding = new Thickness(14, 18, 14, 14), Child = panel };
    }

    private void UpdateModeRows()
    {
        var current = _service!.ActiveProfile.Mode;
        foreach (var (row, mode, ring, dot, title, hint) in _modeRows)
        {
            bool sel = mode == current;
            row.Classes.Set("selected", sel);
            var fg = sel ? Ui.OnAccentBrush : Brushes.White;
            title.Foreground = fg;
            hint.Foreground = sel ? new SolidColorBrush(Ui.OnAccent, 0.7) : new SolidColorBrush(Colors.White, 0.72);
            ring.Stroke = sel ? new SolidColorBrush(Ui.AccentDeep) : new SolidColorBrush(Colors.White, 0.6);
            ring.Fill = sel ? new SolidColorBrush(Ui.AccentDeep) : Brushes.Transparent;
            dot.IsVisible = sel;
        }
    }

    private Control BuildLightCard()
    {
        var swatches = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        foreach (var (hex, name) in LightColors)
        {
            var color = Color.Parse(hex);
            var b = new Button { Background = new SolidColorBrush(color) };
            b.Classes.Add("swatch");
            ToolTip.SetTip(b, name);
            b.Click += (_, _) => { _service!.SetLightbar(color.R, color.G, color.B); UpdateSwatches(); };
            swatches.Children.Add(b);
            _swatches.Add((b, color));
        }
        _lightBattery = new CheckBox { Content = new TextBlock { Text = L.T("light.battery"), FontSize = 13, TextWrapping = TextWrapping.Wrap } };
        ToolTip.SetTip(_lightBattery, L.T("light.batteryTip"));
        UpdateSwatches();
        _lightBattery.IsCheckedChanged += (_, _) => { _service!.SetLightShowsBattery(_lightBattery?.IsChecked == true); UpdateSwatches(); };
        return Ui.Card(new StackPanel
        {
            Spacing = 14,
            Children = { new TextBlock { Text = L.T("light.title"), FontSize = 15, FontWeight = FontWeight.SemiBold }, swatches, _lightBattery },
        }, 18);
    }

    private void UpdateSwatches()
    {
        var s = _service!.ActiveProfile;
        foreach (var (b, c) in _swatches) b.Classes.Set("selected", !s.LightShowsBattery && c.R == s.Red && c.G == s.Green && c.B == s.Blue);
        if (_lightBattery != null) _lightBattery.IsChecked = s.LightShowsBattery;
    }

    private Control BuildLiveInput()
    {
        var tiles = new Grid { ColumnDefinitions = new ColumnDefinitions("*,16,*,16,*,16,*"), Height = 132 };

        _leftStick = new StickView { Width = 84, Height = 84, FlowDirection = FlowDirection.LeftToRight };
        _leftValues = new TextBlock { FontSize = 13, Foreground = Ui.TextSecondaryBrush, LineHeight = 20 };
        Tabular(_leftValues);
        AddTile(tiles, 0, StickTile("live.left", _leftStick, _leftValues));

        _rightStick = new StickView { Width = 84, Height = 84, FlowDirection = FlowDirection.LeftToRight };
        _rightValues = new TextBlock { FontSize = 13, Foreground = Ui.TextSecondaryBrush, LineHeight = 20 };
        Tabular(_rightValues);
        AddTile(tiles, 2, StickTile("live.right", _rightStick, _rightValues));

        _l2Bar = new BarView { Height = 8, VerticalAlignment = VerticalAlignment.Center };
        _r2Bar = new BarView { Height = 8, VerticalAlignment = VerticalAlignment.Center };
        _l2Text = new TextBlock { FontSize = 13, Width = 40, TextAlignment = TextAlignment.Right, Foreground = Ui.TextSecondaryBrush };
        _r2Text = new TextBlock { FontSize = 13, Width = 40, TextAlignment = TextAlignment.Right, Foreground = Ui.TextSecondaryBrush };
        Tabular(_l2Text); Tabular(_r2Text);
        var trig = new StackPanel
        {
            Spacing = 14,
            Children = { TileLabel("live.triggers"), TriggerRow("L2", _l2Bar, _l2Text), TriggerRow("R2", _r2Bar, _r2Text) },
        };
        AddTile(tiles, 4, trig);

        _lastButtonText = new TextBlock { FontSize = 22, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        AddTile(tiles, 6, new StackPanel { Spacing = 14, Children = { TileLabel("live.last"), _lastButtonText } });

        return new StackPanel
        {
            Margin = new Thickness(0, 20, 0, 0), Spacing = 12,
            Children = { new TextBlock { Text = L.T("live.title"), FontSize = 15, FontWeight = FontWeight.SemiBold }, tiles },
        };
    }

    private static void AddTile(Grid grid, int col, Control content)
    {
        var card = Ui.Card(content, 16);
        Grid.SetColumn(card, col);
        grid.Children.Add(card);
    }

    private static TextBlock TileLabel(string key) =>
        new() { Text = L.T(key), FontSize = 13, Foreground = Ui.TextSecondaryBrush };

    private static Control StickTile(string key, StickView stick, TextBlock values)
    {
        var info = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0), Children = { TileLabel(key), values } };
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Children = { stick } };
        Grid.SetColumn(info, 1);
        g.Children.Add(info);
        // Shrink the stick on narrow tiles so the label keeps its room.
        g.SizeChanged += (_, e) => { double s = Math.Clamp(e.NewSize.Width - 110, 56, 84); stick.Width = s; stick.Height = s; };
        return g;
    }

    private static Control TriggerRow(string name, BarView bar, TextBlock pct)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("28,*,Auto") };
        g.Children.Add(new TextBlock { Text = name, FontSize = 13, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(bar, 1);
        g.Children.Add(bar);
        Grid.SetColumn(pct, 2);
        g.Children.Add(pct);
        return g;
    }

    private static void Tabular(TextBlock t) => t.FontFeatures = new FontFeatureCollection { FontFeature.Parse("tnum") };

    // ===================================================================== other pages

    private Control BuildComingSoon()
    {
        string icon = _page switch { Page.Buttons => Ui.IconButtons, Page.Sticks => Ui.IconSticks, _ => Ui.IconGyro };
        var ic = Ui.Icon(icon, Ui.AccentBrush, 40, 1.5);
        ic.HorizontalAlignment = HorizontalAlignment.Center;
        var card = Ui.Card(new StackPanel
        {
            Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                ic,
                new TextBlock { Text = L.T("soon"), FontSize = 20, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
                new TextBlock { Text = L.T("soon.body"), FontSize = 14, Foreground = Ui.TextSecondaryBrush, HorizontalAlignment = HorizontalAlignment.Center },
            },
        }, 40);
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.VerticalAlignment = VerticalAlignment.Center;
        card.MinWidth = 420;
        return card;
    }

    // ===================================================================== profiles page

    private Control BuildProfiles()
    {
        var svc = _service!;
        _profileList = new StackPanel { Spacing = 8 };
        FillProfileList();

        var create = new Button { Content = L.T("profiles.new") };
        create.Classes.Add("primary");
        create.Click += (_, _) =>
        {
            int n = svc.Profiles.Count + 1;
            while (svc.Profiles.Any(p => p.Name == L.F("profiles.newName", n))) n++;
            svc.CreateProfile(L.F("profiles.newName", n));
            FillProfileList();
        };
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Children.Add(new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = L.T("profiles.listTitle"), FontSize = 17, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = L.T("profiles.listBody"), FontSize = 14, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap },
            },
        });
        var import = new Button { Content = L.T("profiles.import") };
        import.Classes.Add("secondary");
        import.Click += async (_, _) => await ImportProfileAsync();
        var headerButtons = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(16, 0, 0, 0), Children = { import, create },
        };
        Grid.SetColumn(headerButtons, 1);
        header.Children.Add(headerButtons);
        _importStatus = new TextBlock { FontSize = 13, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap, IsVisible = false };
        var profilesCard = Ui.Card(new StackPanel { Spacing = 16, Children = { header, _importStatus, _profileList } }, 24);

        _gameList = new StackPanel { Spacing = 8 };
        _addGame = new Button { HorizontalAlignment = HorizontalAlignment.Left };
        _addGame.Classes.Add("secondary");
        _addGame.Click += (_, _) =>
        {
            var exe = svc.LastForegroundExe;
            if (exe == null) return;
            svc.AddGame(exe);
            FillGameList();
        };
        FillGameList();
        var gamesCard = Ui.Card(new StackPanel
        {
            Spacing = 16,
            Children =
            {
                new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        new TextBlock { Text = L.T("profiles.title"), FontSize = 17, FontWeight = FontWeight.SemiBold },
                        new TextBlock { Text = L.T("profiles.body"), FontSize = 14, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap },
                    },
                },
                _gameList,
                _addGame,
            },
        }, 24);

        return new StackPanel
        {
            Spacing = 16, MaxWidth = 820, HorizontalAlignment = HorizontalAlignment.Left,
            Children = { profilesCard, gamesCard },
        };
    }

    private static string ModeName(OutputMode m) => L.T(m switch { OutputMode.Xbox => "mode.xbox", OutputMode.Native => "mode.native", _ => "mode.ps" });

    private static Avalonia.Platform.Storage.FilePickerFileType YedFiles =>
        new(L.T("profiles.fileType")) { Patterns = new[] { "*." + ProfileFile.Extension } };

    private void ShowFileStatus(string text)
    {
        if (_importStatus == null) return;
        _importStatus.Text = text;
        _importStatus.IsVisible = true;
    }

    private async Task ExportProfileAsync(Profile p)
    {
        try
        {
            string safe = string.Concat(p.Name.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            var file = await StorageProvider.SaveFilePickerAsync(new() { SuggestedFileName = safe, DefaultExtension = ProfileFile.Extension, FileTypeChoices = new[] { YedFiles } });
            if (file == null) return;
            await using var stream = await file.OpenWriteAsync();
            stream.SetLength(0);
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(ProfileFile.Write(p));
            ShowFileStatus(L.F("profiles.exported", p.Name, file.Name));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ShowFileStatus(L.T("profiles.exportFailed")); }
    }

    private async Task ImportProfileAsync()
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new() { FileTypeFilter = new[] { YedFiles } });
            if (files.Count == 0) return;
            await using var stream = await files[0].OpenReadAsync();
            var p = stream.Length > 1_000_000 ? null : ProfileFile.Read(await new StreamReader(stream).ReadToEndAsync());
            if (p == null) { ShowFileStatus(L.F("profiles.importFailed", files[0].Name)); return; }
            _service!.ImportProfile(p);
            if (_profileList == null) return;
            FillProfileList();
            FillGameList();
            ShowFileStatus(L.F("profiles.imported", p.Name));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ShowFileStatus(L.T("profiles.readFailed")); }
    }

    private void FillProfileList()
    {
        var svc = _service!;
        _profileList!.Children.Clear();
        var active = svc.ActiveProfile;
        foreach (var p in svc.Profiles)
        {
            bool isActive = p.Id == active.Id;
            var name = new TextBox
            {
                Text = p.Name, FontSize = 14, FontWeight = FontWeight.SemiBold, MinWidth = 160, MaxLength = 40,
                VerticalAlignment = VerticalAlignment.Center, Watermark = L.T("profiles.namePlaceholder"),
            };
            ToolTip.SetTip(name, L.T("profiles.renameTip"));
            void Commit() { if (name.Text != p.Name) svc.Rename(p, name.Text ?? ""); name.Text = p.Name; }
            name.LostFocus += (_, _) => Commit();
            name.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) { Commit(); Focus(); } };

            var meta = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            if (p.Name != ModeName(p.Mode)) meta.Children.Add(Chip(ModeName(p.Mode)));
            if (p.IsDefault && p.Name != L.T("profiles.default")) meta.Children.Add(Chip(L.T("profiles.default")));

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            if (isActive)
            {
                var badge = new Border
                {
                    Background = new SolidColorBrush(Ui.Accent, 0.16), BorderBrush = new SolidColorBrush(Ui.Accent, 0.5), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(999), Padding = new Thickness(12, 7), VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = L.T("profiles.active"), FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Color.Parse("#9CC0FF")) },
                };
                actions.Children.Add(badge);
            }
            else
            {
                actions.Children.Add(SmallButton(L.T("profiles.setActive"), () => { svc.SetActive(p); FillProfileList(); }));
            }
            actions.Children.Add(SmallButton(L.T("profiles.duplicate"), () => { svc.Duplicate(p, L.F("profiles.copyName", p.Name)); FillProfileList(); FillGameList(); }));
            actions.Children.Add(SmallButton(L.T("profiles.export"), () => _ = ExportProfileAsync(p)));
            var del = SmallButton(L.T("profiles.delete"), () => { svc.Delete(p); FillProfileList(); FillGameList(); });
            del.IsEnabled = !p.IsDefault;
            if (p.IsDefault) ToolTip.SetTip(del, L.T("profiles.cantDelete"));
            actions.Children.Add(del);

            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
            g.Children.Add(name);
            Grid.SetColumn(meta, 1);
            g.Children.Add(meta);
            Grid.SetColumn(actions, 2);
            g.Children.Add(actions);
            _profileList.Children.Add(Row(g, isActive));
        }
    }

    private void FillGameList()
    {
        var svc = _service!;
        if (_gameList == null) return;
        _gameList.Children.Clear();
        var rules = svc.Games;
        if (rules.Count == 0)
        {
            _gameList.Children.Add(new TextBlock { Text = L.T("profiles.empty"), FontSize = 14, Foreground = Ui.TextSecondaryBrush });
            return;
        }
        var profiles = svc.Profiles;
        foreach (var rule in rules)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
            g.Children.Add(new TextBlock
            {
                Text = rule.Exe, FontSize = 14, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            var combo = new ComboBox { MinWidth = 200, Margin = new Thickness(12, 0, 0, 0) };
            foreach (var p in profiles) combo.Items.Add(p.Name == ModeName(p.Mode) ? p.Name : $"{p.Name}  ·  {ModeName(p.Mode)}");
            combo.SelectedIndex = Math.Max(0, profiles.ToList().FindIndex(p => p.Id == rule.ProfileId));
            combo.SelectionChanged += (_, _) => { if (combo.SelectedIndex >= 0) svc.SetGameProfile(rule, profiles[combo.SelectedIndex]); };
            Grid.SetColumn(combo, 1);
            g.Children.Add(combo);
            var remove = SmallButton(L.T("profiles.remove"), () => { svc.RemoveGame(rule); FillGameList(); });
            remove.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(remove, 2);
            g.Children.Add(remove);
            _gameList.Children.Add(Row(g, false));
        }
    }

    private static Border Row(Control child, bool highlighted) => new()
    {
        Background = highlighted ? new SolidColorBrush(Color.Parse("#14203A")) : Ui.SurfaceSunkenBrush,
        BorderBrush = highlighted ? new SolidColorBrush(Ui.Accent, 0.45) : Ui.LineBrush,
        BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(10, 8, 8, 8), Child = child,
    };

    private static Border Chip(string text)
    {
        var b = new Border { Child = new TextBlock { Text = text, FontSize = 12, Foreground = Ui.TextSecondaryBrush }, Padding = new Thickness(10, 4) };
        b.Classes.Add("chip");
        return b;
    }

    private static Button SmallButton(string text, Action onClick)
    {
        var b = new Button { Content = text, Padding = new Thickness(12, 7), FontSize = 13 };
        b.Classes.Add("secondary");
        b.Click += (_, _) => onClick();
        return b;
    }

    // ===================================================================== buttons page

    private static readonly PadButton[] MapOrder =
    {
        PadButton.Cross, PadButton.Circle, PadButton.Square, PadButton.Triangle,
        PadButton.Up, PadButton.Down, PadButton.Left, PadButton.Right,
        PadButton.L1, PadButton.R1, PadButton.L2, PadButton.R2, PadButton.L3, PadButton.R3,
        PadButton.Create, PadButton.Options, PadButton.PS, PadButton.Touchpad, PadButton.Mute,
    };

    private static string ButtonName(PadButton b) => b switch
    {
        PadButton.Cross => L.T("btn.cross"), PadButton.Circle => L.T("btn.circle"), PadButton.Square => L.T("btn.square"), PadButton.Triangle => L.T("btn.triangle"),
        PadButton.Up => L.T("btn.up"), PadButton.Down => L.T("btn.down"), PadButton.Left => L.T("btn.left"), PadButton.Right => L.T("btn.right"),
        PadButton.Create => L.T("btn.create"), PadButton.Options => L.T("btn.options"), PadButton.PS => L.T("btn.ps"),
        PadButton.Touchpad => L.T("btn.touchpadClick"), PadButton.Mute => L.T("btn.mute"),
        _ => b.ToString(),
    };

    private static readonly (int Vk, string Name)[] Keys = BuildKeys();

    private static (int, string)[] BuildKeys()
    {
        var k = new List<(int, string)>();
        for (int c = 'A'; c <= 'Z'; c++) k.Add((c, ((char)c).ToString()));
        for (int c = '0'; c <= '9'; c++) k.Add((c, ((char)c).ToString()));
        for (int f = 1; f <= 12; f++) k.Add((0x6F + f, "F" + f));
        k.AddRange(new (int, string)[]
        {
            (0x20, "Space"), (0x0D, "Enter"), (0x1B, "Esc"), (0x09, "Tab"), (0x08, "Backspace"),
            (0xA0, "Shift"), (0xA2, "Ctrl"), (0xA4, "Alt"), (0x14, "Caps Lock"),
            (0x26, "Arrow Up"), (0x28, "Arrow Down"), (0x25, "Arrow Left"), (0x27, "Arrow Right"),
            (0x2D, "Insert"), (0x2E, "Delete"), (0x24, "Home"), (0x23, "End"), (0x21, "Page Up"), (0x22, "Page Down"),
            (0x2C, "Print Screen"), (0x5B, "Windows"),
            (0xB3, "Media: Play/Pause"), (0xB0, "Media: Next"), (0xB1, "Media: Previous"),
            (0xAF, "Volume Up"), (0xAE, "Volume Down"), (0xAD, "Volume Mute"),
        });
        return k.ToArray();
    }

    /// <summary>Dropdown entries; a null target is a group heading.</summary>
    private static List<(MapTarget? Target, string Text)> TargetChoices()
    {
        var list = new List<(MapTarget?, string)>
        {
            (MapTarget.Same, L.T("map.same")),
            (MapTarget.Off, L.T("map.off")),
            (null, L.T("map.groupPad")),
        };
        foreach (var b in MapOrder) list.Add((MapTarget.Pad(b), ButtonName(b)));
        list.Add((null, L.T("map.groupMouse")));
        foreach (var m in Enum.GetValues<MouseButton>()) list.Add((MapTarget.Mouse(m), L.T("mouse." + m)));
        list.Add((null, L.T("map.groupKeys")));
        foreach (var (vk, name) in Keys) list.Add((MapTarget.Key(vk), name));
        return list;
    }

    private Control BuildButtons()
    {
        var svc = _service!;
        var profile = svc.ActiveProfile;

        // Live controller on the left.
        _mapPad = new ControllerView { FlowDirection = FlowDirection.LeftToRight, Accent = Ui.Accent, MinHeight = 200 };
        var left = new Border
        {
            Background = Ui.Hero, BorderBrush = new SolidColorBrush(Color.Parse("#1E2B4A")), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(24), Padding = new Thickness(24),
            Child = new DockPanel
            {
                Children =
                {
                    new TextBlock { Text = L.T("map.hint"), FontSize = 14, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) },
                    _mapPad,
                },
            },
        };
        DockPanel.SetDock(((DockPanel)left.Child).Children[0], Dock.Top);

        // Profile picker + reset.
        var profiles = svc.Profiles;
        var picker = new ComboBox { MinWidth = 200 };
        foreach (var p in profiles) picker.Items.Add(p.Name);
        picker.SelectedIndex = profiles.ToList().FindIndex(p => p.Id == profile.Id);
        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedIndex < 0 || profiles[picker.SelectedIndex].Id == svc.ActiveProfile.Id) return;
            svc.SetActive(profiles[picker.SelectedIndex]);
            Dispatcher.UIThread.Post(() => ShowPage(Page.Buttons));
        };
        var reset = SmallButton(L.T("map.reset"), () => { svc.ResetMapping(svc.ActiveProfile); ShowPage(Page.Buttons); });
        reset.IsEnabled = profile.Map.Count > 0;
        // Title on top; profile picker and reset on the row below it.
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto") };
        header.Children.Add(new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = L.T("map.title"), FontSize = 17, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = L.T("map.editing"), FontSize = 13, Foreground = Ui.TextSecondaryBrush },
            },
        });
        Grid.SetColumnSpan(header.Children[0], 2);
        Grid.SetRow(picker, 1);
        picker.Margin = new Thickness(0, 12, 8, 0);
        picker.HorizontalAlignment = HorizontalAlignment.Stretch;
        header.Children.Add(picker);
        Grid.SetRow(reset, 1);
        Grid.SetColumn(reset, 1);
        reset.Margin = new Thickness(0, 12, 0, 0);
        reset.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(reset);

        // One row per input.
        var choices = TargetChoices();
        var rows = new StackPanel { Spacing = 6 };
        _mapRows.Clear();
        foreach (var b in MapOrder)
        {
            var current = profile.Map.TryGetValue(b.ToString(), out var code) ? MapTarget.Decode(code) : MapTarget.Same;
            var combo = new ComboBox { MinWidth = 210, MaxDropDownHeight = 360, HorizontalAlignment = HorizontalAlignment.Right };
            int selected = 0;
            for (int i = 0; i < choices.Count; i++)
            {
                var (target, text) = choices[i];
                if (target == null)
                {
                    combo.Items.Add(new ComboBoxItem
                    {
                        Content = text, IsEnabled = false, FontSize = 11, FontWeight = FontWeight.SemiBold,
                        Foreground = Ui.TextSecondaryBrush, Padding = new Thickness(12, 10, 12, 2),
                    });
                    continue;
                }
                combo.Items.Add(new ComboBoxItem { Content = text });
                if (target.Value == current) selected = i;
            }
            combo.SelectedIndex = selected;
            var button = b;
            combo.SelectionChanged += (_, _) =>
            {
                int i = combo.SelectedIndex;
                if (i < 0 || choices[i].Target is not { } t) return;
                svc.SetMapping(svc.ActiveProfile, button, t);
                reset.IsEnabled = svc.ActiveProfile.Map.Count > 0;
            };

            bool changed = current != MapTarget.Same;
            var name = new TextBlock
            {
                Text = ButtonName(b), FontSize = 14, FontWeight = changed ? FontWeight.SemiBold : FontWeight.Normal,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { name } };
            Grid.SetColumn(combo, 1);
            g.Children.Add(combo);
            var row = new Border
            {
                Background = Ui.SurfaceSunkenBrush, BorderBrush = Ui.LineBrush, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 6, 6, 6), Child = g,
            };
            rows.Children.Add(row);
            _mapRows.Add((b, row));
        }

        var listCard = new Border
        {
            Background = Ui.SurfaceBrush, BorderBrush = Ui.LineBrush, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(Ui.CardRadius), Padding = new Thickness(20, 20, 8, 20),
            Child = new DockPanel
            {
                Children =
                {
                    header,
                    new ScrollViewer { Content = rows, Margin = new Thickness(0, 16, 0, 0), Padding = new Thickness(0, 0, 12, 0) },
                },
            },
        };
        header.Margin = new Thickness(0, 0, 12, 0);
        DockPanel.SetDock(header, Dock.Top);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,20,420"), MaxHeight = 760, VerticalAlignment = VerticalAlignment.Top };
        grid.Children.Add(left);
        Grid.SetColumn(listCard, 2);
        grid.Children.Add(listCard);
        return grid;
    }

    private static readonly IBrush RowPressed = new SolidColorBrush(Color.Parse("#16264A"));
    private static readonly IBrush RowPressedLine = new SolidColorBrush(Color.Parse("#4C8DFF"));

    private void RefreshButtons(PadService svc, PadState st)
    {
        var p = svc.ActiveProfile;
        _mapPad!.State = st;
        _mapPad.Connected = svc.Connected;
        var light = svc.LightColor;
        _mapPad.Lightbar = Color.FromRgb(light.R, light.G, light.B);
        _mapPad.InvalidateVisual();
        foreach (var (b, row) in _mapRows)
        {
            bool on = Remapper.IsPressed(st, b);
            row.Background = on ? RowPressed : Ui.SurfaceSunkenBrush;
            row.BorderBrush = on ? RowPressedLine : Ui.LineBrush;
        }
    }

    // ===================================================================== sticks & triggers page

    private Control BuildSticks()
    {
        var svc = _service!;
        var profile = svc.ActiveProfile;

        var profiles = svc.Profiles;
        var picker = new ComboBox { MinWidth = 200, VerticalAlignment = VerticalAlignment.Center };
        foreach (var p in profiles) picker.Items.Add(p.Name);
        picker.SelectedIndex = profiles.ToList().FindIndex(p => p.Id == profile.Id);
        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedIndex < 0 || profiles[picker.SelectedIndex].Id == svc.ActiveProfile.Id) return;
            svc.SetActive(profiles[picker.SelectedIndex]);
            Dispatcher.UIThread.Post(() => ShowPage(Page.Sticks));
        };
        var reset = SmallButton(L.T("map.reset"), () => { svc.ResetTuning(svc.ActiveProfile); ShowPage(Page.Sticks); });
        reset.VerticalAlignment = VerticalAlignment.Center;
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), Margin = new Thickness(0, 0, 0, 16) };
        header.Children.Add(new TextBlock { Text = L.T("tune.editing"), FontSize = 14, Foreground = Ui.TextSecondaryBrush, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(picker, 1);
        picker.Margin = new Thickness(12, 0, 8, 0);
        header.Children.Add(picker);
        Grid.SetColumn(reset, 2);
        header.Children.Add(reset);

        _tuneLeft = new StickTuneView { Width = 196, Height = 196, FlowDirection = FlowDirection.LeftToRight, Settings = profile.Tuning.Left };
        _tuneRight = new StickTuneView { Width = 196, Height = 196, FlowDirection = FlowDirection.LeftToRight, Settings = profile.Tuning.Right };

        // Capped width keeps the sliders a comfortable length on wide windows.
        var page = new StackPanel { Spacing = 16, MaxWidth = 1100, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(header);
        page.Children.Add(BuildDriftCard());
        page.Children.Add(StickCard("tune.left", _tuneLeft, profile, t => t.Left));
        page.Children.Add(StickCard("tune.right", _tuneRight, profile, t => t.Right));
        page.Children.Add(TriggersCard(profile));
        page.Children.Add(AdaptiveCard(profile));
        return Scroll(page);
    }

    // ---- Fix drift: measure both sticks at rest, then center them and set the inner deadzone ----

    private Button? _driftButton, _driftReset;
    private TextBlock? _driftStatus;
    private Border? _driftWarn;
    private DispatcherTimer? _driftTimer;

    private Control BuildDriftCard()
    {
        var svc = _service!;
        _driftButton = new Button { Content = L.T("drift.fix") };
        _driftButton.Classes.Add("primary");
        _driftButton.Click += (_, _) => StartDriftFix();
        _driftReset = SmallButton(L.T("drift.reset"), () => { svc.ResetCalibration(); UpdateDriftStatus(null); });
        _driftStatus = new TextBlock { FontSize = 14, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap };
        Tabular(_driftStatus);
        var warnText = new TextBlock { Text = L.T("drift.tooStrong"), FontSize = 13, Foreground = new SolidColorBrush(Color.Parse("#F8DC9A")), TextWrapping = TextWrapping.Wrap };
        _driftWarn = new Border
        {
            IsVisible = false, Padding = new Thickness(12, 8), CornerRadius = new CornerRadius(Ui.ControlRadius),
            Background = new SolidColorBrush(Color.Parse("#2A2412")), BorderBrush = new SolidColorBrush(Color.Parse("#4A3D17")), BorderThickness = new Thickness(1),
            Child = warnText,
        };
        UpdateDriftStatus(null);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Children = { _driftButton, _driftReset } };
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        top.Children.Add(new StackPanel
        {
            Spacing = 4, Margin = new Thickness(0, 0, 16, 0),
            Children =
            {
                new TextBlock { Text = L.T("drift.title"), FontSize = 17, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = L.T("drift.body"), FontSize = 13, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap },
            },
        });
        Grid.SetColumn(buttons, 1);
        top.Children.Add(buttons);
        return Ui.Card(new StackPanel { Spacing = 12, Children = { top, _driftStatus, _driftWarn } }, 24);
    }

    private void UpdateDriftStatus(string? text)
    {
        var svc = _service!;
        var cal = svc.Calibration;
        if (_driftStatus == null) return;
        _driftStatus.Text = text ?? (cal == null || cal.IsZero
            ? L.T("drift.none")
            : L.F("drift.saved", Pct(Math.Sqrt(cal.LX * cal.LX + cal.LY * cal.LY)), Pct(Math.Sqrt(cal.RX * cal.RX + cal.RY * cal.RY))));
        _driftReset!.IsEnabled = cal != null && _driftTimer == null;
        _driftButton!.IsEnabled = svc.Connected && _driftTimer == null;
    }

    private void StartDriftFix()
    {
        var svc = _service!;
        if (!svc.Connected || _driftTimer != null) return;
        string? pad = svc.DeviceId; // the result is only valid if this controller stays selected
        var samples = new List<PadState>();
        var started = DateTime.UtcNow;
        const double countdown = 3, sampling = 2.5;
        _driftWarn!.IsVisible = false;
        _driftTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _driftTimer.Tick += (_, _) =>
        {
            double t = (DateTime.UtcNow - started).TotalSeconds;
            if (t < countdown)
            {
                UpdateDriftStatus(L.F("drift.countdown", (int)Math.Ceiling(countdown - t)));
                return;
            }
            if (t < countdown + sampling)
            {
                samples.Add(svc.State);
                UpdateDriftStatus(L.T("drift.measuring"));
                return;
            }
            _driftTimer!.Stop();
            _driftTimer = null;
            FinishDriftFix(svc.DeviceId == pad ? samples : new());
        };
        _driftTimer.Start();
        UpdateDriftStatus(L.F("drift.countdown", 3));
    }

    private void FinishDriftFix(List<PadState> samples)
    {
        var svc = _service!;
        if (samples.Count < 10 || !svc.Connected) { UpdateDriftStatus(L.T("drift.failed")); return; }

        static (double Mx, double My, double Noise) Measure(IEnumerable<(double X, double Y)> pts)
        {
            var list = pts.ToList();
            double mx = list.Average(p => p.X), my = list.Average(p => p.Y);
            double noise = list.Max(p => Math.Sqrt((p.X - mx) * (p.X - mx) + (p.Y - my) * (p.Y - my)));
            return (mx, my, noise);
        }
        var left = Measure(samples.Select(s => (Shaper.ToUnit(s.LX), Shaper.ToUnit(s.LY))));
        var right = Measure(samples.Select(s => (Shaper.ToUnit(s.RX), Shaper.ToUnit(s.RY))));

        svc.SaveCalibration(new StickCalibration
        {
            LX = left.Mx, LY = left.My, RX = right.Mx, RY = right.My,
            LeftNoise = left.Noise, RightNoise = right.Noise, MeasuredAt = DateTime.Now,
        });

        // Inner deadzone just above the jitter (scaled like the centering does), capped at 20%.
        const double margin = 0.03, cap = 0.20;
        static double Needed(double noise, double mx, double my) => noise / (1 - Math.Min(0.5, Math.Max(Math.Abs(mx), Math.Abs(my)))) + margin;
        double needL = Needed(left.Noise, left.Mx, left.My), needR = Needed(right.Noise, right.Mx, right.My);
        double innerL = Math.Min(needL, cap), innerR = Math.Min(needR, cap);
        svc.EditTuning(svc.ActiveProfile, t => { t.Left.Inner = innerL; t.Right.Inner = innerR; });

        // Drift that needs more than the cap (or a far-off center) can't be hidden well.
        bool tooStrong = needL > cap || needR > cap || Math.Max(Math.Abs(left.Mx), Math.Abs(left.My)) > 0.25 || Math.Max(Math.Abs(right.Mx), Math.Abs(right.My)) > 0.25;
        if (_page != Page.Sticks) return;
        ShowPage(Page.Sticks); // refresh sliders with the new deadzones
        UpdateDriftStatus(L.F("drift.done", Pct(Math.Sqrt(left.Mx * left.Mx + left.My * left.My)), Pct(innerL),
                                             Pct(Math.Sqrt(right.Mx * right.Mx + right.My * right.My)), Pct(innerR)));
        _driftWarn!.IsVisible = tooStrong;
    }

    private Control StickCard(string titleKey, StickTuneView preview, Profile profile, Func<ProfileTuning, StickSettings> pick)
    {
        var svc = _service!;
        var s = pick(profile.Tuning);
        void Edit(Action<StickSettings> a) => svc.EditTuning(profile, t => a(pick(t)));

        var exponent = SliderRow("tune.exponent", 0.3, 3.0, s.Exponent, v => v.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture), v => Edit(x => x.Exponent = v));
        exponent.IsVisible = s.Curve == StickCurve.Custom;
        var curve = Segmented(new[] { L.T("tune.linear"), L.T("tune.smooth"), L.T("tune.aggressive"), L.T("tune.custom") }, (int)s.Curve, i =>
        {
            Edit(x => x.Curve = (StickCurve)i);
            exponent.IsVisible = i == (int)StickCurve.Custom;
        });
        var shape = Segmented(new[] { L.T("tune.radial"), L.T("tune.axial") }, s.Radial ? 0 : 1, i => Edit(x => x.Radial = i == 0));

        var invX = new CheckBox { Content = L.T("tune.invertX"), IsChecked = s.InvertX };
        invX.IsCheckedChanged += (_, _) => Edit(x => x.InvertX = invX.IsChecked == true);
        var invY = new CheckBox { Content = L.T("tune.invertY"), IsChecked = s.InvertY };
        invY.IsCheckedChanged += (_, _) => Edit(x => x.InvertY = invY.IsChecked == true);

        var col1 = new StackPanel
        {
            Spacing = 14,
            Children =
            {
                SliderRow("tune.inner", 0, 0.5, s.Inner, Pct, v => Edit(x => x.Inner = v)),
                SliderRow("tune.outer", 0.5, 1, s.Outer, Pct, v => Edit(x => x.Outer = v)),
                SliderRow("tune.anti", 0, 0.4, s.AntiDeadzone, Pct, v => Edit(x => x.AntiDeadzone = v)),
                SliderRow("tune.sens", 0.5, 2, s.Sensitivity, Pct, v => Edit(x => x.Sensitivity = v)),
            },
        };
        var col2 = new StackPanel
        {
            Spacing = 14,
            Children =
            {
                Labeled("tune.curve", curve),
                exponent,
                Labeled("tune.shape", shape),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 20, Children = { invX, invY } },
            },
        };

        var previewCol = new StackPanel
        {
            Spacing = 10, Margin = new Thickness(0, 0, 28, 0),
            Children =
            {
                preview,
                Legend(),
            },
        };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,24,*") };
        grid.Children.Add(previewCol);
        Grid.SetColumn(col1, 1);
        grid.Children.Add(col1);
        Grid.SetColumn(col2, 3);
        grid.Children.Add(col2);

        return Ui.Card(new StackPanel
        {
            Spacing = 16,
            Children = { new TextBlock { Text = L.T(titleKey), FontSize = 17, FontWeight = FontWeight.SemiBold }, grid },
        }, 24);
    }

    private static Control Legend()
    {
        static Control Item(Control mark, string text) => new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6,
            Children = { mark, new TextBlock { Text = text, FontSize = 12, Foreground = Ui.TextSecondaryBrush, VerticalAlignment = VerticalAlignment.Center } },
        };
        return new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 14, HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                Item(new Ellipse { Width = 10, Height = 10, Stroke = Ui.TextSecondaryBrush, StrokeThickness = 1.5, VerticalAlignment = VerticalAlignment.Center }, L.T("tune.raw")),
                Item(new Ellipse { Width = 10, Height = 10, Fill = Ui.AccentBrush, VerticalAlignment = VerticalAlignment.Center }, L.T("tune.out")),
            },
        };
    }

    private Control TriggersCard(Profile profile)
    {
        var svc = _service!;
        Control One(string name, Func<ProfileTuning, TriggerSettings> pick, out BarView bar, out TextBlock text)
        {
            var s = pick(profile.Tuning);
            void Edit(Action<TriggerSettings> a) => svc.EditTuning(profile, t => a(pick(t)));
            bar = new BarView { Height = 12, FlowDirection = FlowDirection.LeftToRight };
            text = new TextBlock { FontSize = 13, Foreground = Ui.TextSecondaryBrush, MinWidth = 110, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            Tabular(text);
            var at = SliderRow("tune.digitalAt", 0.05, 1, s.DigitalAt, Pct, v => Edit(x => x.DigitalAt = v));
            at.IsVisible = s.Digital;
            var start = SliderRow("tune.start", 0, 0.5, s.Start, Pct, v => Edit(x => x.Start = v));
            var end = SliderRow("tune.end", 0.5, 1, s.End, Pct, v => Edit(x => x.End = v));
            start.IsEnabled = end.IsEnabled = !s.Digital;
            var digital = new CheckBox { Content = L.T("tune.digital"), IsChecked = s.Digital };
            digital.IsCheckedChanged += (_, _) =>
            {
                bool on = digital.IsChecked == true;
                Edit(x => x.Digital = on);
                at.IsVisible = on;
                start.IsEnabled = end.IsEnabled = !on;
            };
            var barRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            bar.VerticalAlignment = VerticalAlignment.Center;
            barRow.Children.Add(bar);
            Grid.SetColumn(text, 1);
            text.Margin = new Thickness(12, 0, 0, 0);
            barRow.Children.Add(text);
            return new StackPanel
            {
                Spacing = 14,
                Children = { new TextBlock { Text = name, FontSize = 15, FontWeight = FontWeight.SemiBold }, barRow, start, end, digital, at },
            };
        }

        var l2 = One("L2", t => t.L2, out _l2TuneBar, out _l2TuneText);
        var r2 = One("R2", t => t.R2, out _r2TuneBar, out _r2TuneText);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,40,*") };
        grid.Children.Add(l2);
        Grid.SetColumn(r2, 2);
        grid.Children.Add(r2);
        return Ui.Card(new StackPanel
        {
            Spacing = 16,
            Children =
            {
                new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        new TextBlock { Text = L.T("tune.triggers"), FontSize = 17, FontWeight = FontWeight.SemiBold },
                        new TextBlock { Text = L.T("tune.triggersHint"), FontSize = 13, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap },
                    },
                },
                grid,
            },
        }, 24);
    }

    private static string Pct(double v) => $"{Math.Round(v * 100)}%";

    private static Control SliderRow(string key, double min, double max, double value, Func<double, string> fmt, Action<double> set)
    {
        // Values like "1.0°/s" and "45%" stay left-to-right in Arabic too.
        var valueText = new TextBlock { FontSize = 13, Foreground = Ui.TextSecondaryBrush, Text = fmt(value), VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
        Tabular(valueText);
        var slider = new Slider
        {
            Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max), SmallChange = (max - min) / 100, LargeChange = (max - min) / 10,
            Margin = new Thickness(0, -6, 0, -6),
        };
        Avalonia.Automation.AutomationProperties.SetName(slider, L.T(key));
        slider.ValueChanged += (_, e) => { valueText.Text = fmt(e.NewValue); set(e.NewValue); };
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        top.Children.Add(new TextBlock { Text = L.T(key), FontSize = 14, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(valueText, 1);
        top.Children.Add(valueText);
        return new StackPanel { Spacing = 2, Children = { top, slider } };
    }

    private static Control Labeled(string key, Control c) => new StackPanel
    {
        Spacing = 8, Children = { new TextBlock { Text = L.T(key), FontSize = 14 }, c },
    };

    private static Control Segmented(string[] labels, int selected, Action<int> onPick)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        var buttons = new List<ToggleButton>();
        for (int i = 0; i < labels.Length; i++)
        {
            var b = new ToggleButton { Content = labels[i], IsChecked = i == selected, FontSize = 13, Padding = new Thickness(12, 7) };
            b.Classes.Add("seg");
            int index = i;
            b.Click += (_, _) =>
            {
                foreach (var other in buttons) other.IsChecked = other == b;
                onPick(index);
            };
            buttons.Add(b);
            panel.Children.Add(b);
        }
        return new Border
        {
            Background = Ui.SurfaceSunkenBrush, BorderBrush = Ui.LineBrush, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Left, Child = panel,
        };
    }

    private void RefreshSticks(PadService svc, PadState st)
    {
        var t = svc.ActiveProfile.Tuning;
        var cal = svc.Calibration;
        _tuneLeft!.RawX = st.LX; _tuneLeft.RawY = st.LY; _tuneLeft.Settings = t.Left;
        _tuneLeft.OffX = cal?.LX ?? 0; _tuneLeft.OffY = cal?.LY ?? 0; _tuneLeft.InvalidateVisual();
        _tuneRight!.RawX = st.RX; _tuneRight.RawY = st.RY; _tuneRight.Settings = t.Right;
        _tuneRight.OffX = cal?.RX ?? 0; _tuneRight.OffY = cal?.RY ?? 0; _tuneRight.InvalidateVisual();
        if (_driftButton != null && _driftTimer == null) _driftButton.IsEnabled = svc.Connected;
        RefreshTrigger(_l2TuneBar!, _l2TuneText!, st.L2, t.L2);
        RefreshTrigger(_r2TuneBar!, _r2TuneText!, st.R2, t.R2);
    }

    private static void RefreshTrigger(BarView bar, TextBlock text, byte raw, TriggerSettings s)
    {
        byte output = Shaper.Trigger(raw, s);
        bar.Ghost = raw;
        bar.Value = output;
        bar.Marks = s.Digital ? new[] { s.DigitalAt } : s.Start > 0 || s.End < 1 ? new[] { s.Start, s.End } : null;
        bar.InvalidateVisual();
        text.Text = $"{raw * 100 / 255}% → {output * 100 / 255}%";
    }

    // ===================================================================== gyro & touchpad page

    private GyroView? _gyroView;
    private TextBlock? _gyroStatus;
    private TouchView? _touchView;

    private Control BuildGyro()
    {
        var svc = _service!;
        var profile = svc.ActiveProfile;
        var m = profile.Motion;
        void Edit(Action<MotionSettings> a, bool rebuild = false)
        {
            svc.EditMotion(profile, a);
            if (rebuild) Dispatcher.UIThread.Post(() => ShowPage(Page.Gyro));
        }

        // Header: which profile, reset.
        var profiles = svc.Profiles;
        var picker = new ComboBox { MinWidth = 200, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 8, 0) };
        foreach (var p in profiles) picker.Items.Add(p.Name);
        picker.SelectedIndex = profiles.ToList().FindIndex(p => p.Id == profile.Id);
        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedIndex < 0 || profiles[picker.SelectedIndex].Id == svc.ActiveProfile.Id) return;
            svc.SetActive(profiles[picker.SelectedIndex]);
            Dispatcher.UIThread.Post(() => ShowPage(Page.Gyro));
        };
        var reset = SmallButton(L.T("map.reset"), () => Edit(x => { x.Gyro = new(); x.Touch = new(); }, true));
        reset.VerticalAlignment = VerticalAlignment.Center;
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), Margin = new Thickness(0, 0, 0, 16) };
        header.Children.Add(new TextBlock { Text = L.T("gyro.editing"), FontSize = 14, Foreground = Ui.TextSecondaryBrush, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(picker, 1); header.Children.Add(picker);
        Grid.SetColumn(reset, 2); header.Children.Add(reset);

        // ---- Gyro card
        var g = m.Gyro;
        _gyroView = new GyroView { Width = 196, Height = 196, FlowDirection = FlowDirection.LeftToRight };
        _gyroStatus = new TextBlock { FontSize = 13, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap, MaxWidth = 196, TextAlignment = TextAlignment.Center };
        var recenter = SmallButton(L.T("gyro.recenter"), () => svc.RecenterGyro());
        ToolTip.SetTip(recenter, L.T("gyro.recenterTip"));
        recenter.HorizontalAlignment = HorizontalAlignment.Center;
        recenter.IsEnabled = g.Mode != GyroMode.Off;
        var preview = new StackPanel { Spacing = 10, Margin = new Thickness(0, 0, 28, 0), Children = { _gyroView, _gyroStatus, recenter } };

        var modeSeg = Segmented(new[] { L.T("gyro.off"), L.T("gyro.mouse"), L.T("gyro.stick") }, (int)g.Mode, i => Edit(x => x.Gyro.Mode = (GyroMode)i, true));
        var actSeg = Segmented(new[] { L.T("gyro.always"), L.T("gyro.hold"), L.T("gyro.toggle") }, (int)g.Activation, i => Edit(x => x.Gyro.Activation = (GyroActivation)i, true));
        var buttonCombo = new ComboBox { MinWidth = 200 };
        foreach (var b in MapOrder) buttonCombo.Items.Add(ButtonName(b));
        buttonCombo.SelectedIndex = Array.IndexOf(MapOrder, g.Button);
        buttonCombo.SelectionChanged += (_, _) => { if (buttonCombo.SelectedIndex >= 0) Edit(x => x.Gyro.Button = MapOrder[buttonCombo.SelectedIndex]); };
        var buttonRow = Labeled(g.Activation == GyroActivation.Toggle ? "gyro.toggleButton" : "gyro.holdButton", buttonCombo);
        buttonRow.IsVisible = g.Activation != GyroActivation.Always;

        var invX = new CheckBox { Content = L.T("tune.invertX"), IsChecked = g.InvertX };
        invX.IsCheckedChanged += (_, _) => Edit(x => x.Gyro.InvertX = invX.IsChecked == true);
        var invY = new CheckBox { Content = L.T("tune.invertY"), IsChecked = g.InvertY };
        invY.IsCheckedChanged += (_, _) => Edit(x => x.Gyro.InvertY = invY.IsChecked == true);

        var col1 = new StackPanel { Spacing = 14, Children = { Labeled("gyro.mode", modeSeg), Labeled("gyro.activation", actSeg), buttonRow } };
        var col2 = new StackPanel
        {
            Spacing = 14,
            Children =
            {
                SliderRow("gyro.sensX", 0.1, 4, g.SensX, Pct, v => Edit(x => x.Gyro.SensX = v)),
                SliderRow("gyro.sensY", 0.1, 4, g.SensY, Pct, v => Edit(x => x.Gyro.SensY = v)),
                SliderRow("gyro.smoothing", 0, 0.9, g.Smoothing, Pct, v => Edit(x => x.Gyro.Smoothing = v)),
                SliderRow("gyro.deadzone", 0, 5, g.Deadzone, v => $"{v:0.0}°/s", v => Edit(x => x.Gyro.Deadzone = v)),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 20, Children = { invX, invY } },
            },
        };
        col2.IsEnabled = g.Mode != GyroMode.Off;
        col1.Children[1].IsEnabled = buttonRow.IsEnabled = g.Mode != GyroMode.Off;

        var gyroGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,24,*") };
        gyroGrid.Children.Add(preview);
        Grid.SetColumn(col1, 1); gyroGrid.Children.Add(col1);
        Grid.SetColumn(col2, 3); gyroGrid.Children.Add(col2);
        var gyroCard = Ui.Card(new StackPanel
        {
            Spacing = 16,
            Children =
            {
                new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        new TextBlock { Text = L.T("gyro.title"), FontSize = 17, FontWeight = FontWeight.SemiBold },
                        new TextBlock { Text = L.T("gyro.body"), FontSize = 13, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap },
                    },
                },
                gyroGrid,
            },
        }, 24);

        // ---- Touchpad card
        var t = m.Touch;
        _touchView = new TouchView { Width = 300, Height = 169, FlowDirection = FlowDirection.LeftToRight, Split = t.Mode == TouchMode.Split };
        var touchSeg = Segmented(new[] { L.T("touch.off"), L.T("touch.mouse"), L.T("touch.split") }, (int)t.Mode, i => Edit(x => x.Touch.Mode = (TouchMode)i, true));
        var touchHint = new TextBlock
        {
            Text = L.T(t.Mode switch { TouchMode.Mouse => "touch.mouseHint", TouchMode.Split => "touch.splitHint", _ => "touch.offHint" }),
            FontSize = 13, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap,
        };
        var touchCol = new StackPanel { Spacing = 14, Children = { Labeled("touch.mode", touchSeg), touchHint } };
        if (t.Mode == TouchMode.Mouse)
        {
            touchCol.Children.Add(SliderRow("touch.sens", 0.2, 3, t.Sensitivity, Pct, v => Edit(x => x.Touch.Sensitivity = v)));
            touchCol.Children.Add(SliderRow("touch.accel", 0, 1, t.Acceleration, Pct, v => Edit(x => x.Touch.Acceleration = v)));
        }
        else if (t.Mode == TouchMode.Split)
        {
            touchCol.Children.Add(Labeled("touch.leftHalf", TargetCombo(t.LeftClick, code => Edit(x => x.Touch.LeftClick = code))));
            touchCol.Children.Add(Labeled("touch.rightHalf", TargetCombo(t.RightClick, code => Edit(x => x.Touch.RightClick = code))));
        }
        var touchGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        touchGrid.Children.Add(new Border { Child = _touchView, Margin = new Thickness(0, 0, 28, 0), VerticalAlignment = VerticalAlignment.Top });
        Grid.SetColumn(touchCol, 1); touchGrid.Children.Add(touchCol);
        var touchCard = Ui.Card(new StackPanel
        {
            Spacing = 16,
            Children = { new TextBlock { Text = L.T("touch.title"), FontSize = 17, FontWeight = FontWeight.SemiBold }, touchGrid },
        }, 24);

        var page = new StackPanel { Spacing = 16, MaxWidth = 1100, HorizontalAlignment = HorizontalAlignment.Left, Children = { header, gyroCard, touchCard } };
        return Scroll(page);
    }

    /// <summary>A target dropdown (pad buttons, mouse, keys) for split-touchpad halves; "Disabled" means nothing.</summary>
    private static ComboBox TargetCombo(string code, Action<string> onPick)
    {
        var choices = TargetChoices().Where(c => c.Target is null || c.Target.Value.Kind != TargetKind.Same).ToList();
        var current = MapTarget.Decode(code);
        var combo = new ComboBox { MinWidth = 220, MaxDropDownHeight = 360 };
        int selected = 0;
        for (int i = 0; i < choices.Count; i++)
        {
            var (target, text) = choices[i];
            if (target == null)
            {
                combo.Items.Add(new ComboBoxItem { Content = text, IsEnabled = false, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Ui.TextSecondaryBrush, Padding = new Thickness(12, 10, 12, 2) });
                continue;
            }
            combo.Items.Add(new ComboBoxItem { Content = text });
            if (target.Value == current) selected = i;
        }
        combo.SelectedIndex = selected;
        combo.SelectionChanged += (_, _) =>
        {
            int i = combo.SelectedIndex;
            if (i >= 0 && choices[i].Target is { } tg) onPick(tg.Encode() ?? "off");
        };
        return combo;
    }

    private void RefreshGyro(PadService svc, PadState st)
    {
        var g = svc.ActiveProfile.Motion.Gyro;
        var (x, y) = svc.GyroPreview;
        _gyroView!.Enabled = g.Mode != GyroMode.Off && svc.Connected;
        _gyroView.Active = svc.GyroActive;
        _gyroView.X = x; _gyroView.Y = y;
        _gyroView.InvalidateVisual();
        _gyroStatus!.Text = g.Mode == GyroMode.Off ? L.T("gyro.statusOff")
            : !svc.Connected ? L.T("conn.none")
            : svc.GyroActive ? L.T("gyro.statusOn")
            : g.Activation == GyroActivation.Hold ? L.F("gyro.statusHold", ButtonName(g.Button))
            : L.F("gyro.statusToggle", ButtonName(g.Button));
        _touchView!.State = st;
        _touchView.InvalidateVisual();
    }

    // ---- Adaptive triggers card ----

    private static readonly (TriggerEffectKind Kind, string Key)[] EffectKinds =
    {
        (TriggerEffectKind.Off, "fx.off"), (TriggerEffectKind.Resistance, "fx.resistance"),
        (TriggerEffectKind.Weapon, "fx.weapon"), (TriggerEffectKind.Vibration, "fx.vibration"),
        (TriggerEffectKind.Bow, "fx.bow"), (TriggerEffectKind.Pistol, "fx.pistol"), (TriggerEffectKind.MachineGun, "fx.machinegun"),
        (TriggerEffectKind.Brake, "fx.brake"), (TriggerEffectKind.Gas, "fx.gas"),
    };

    private Control AdaptiveCard(Profile profile)
    {
        var svc = _service!;
        var status = new TextBlock { FontSize = 13, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap };
        var test = SmallButton(L.T("fx.test"), () =>
        {
            svc.ApplyTriggerEffects();
            status.Text = svc.Connected ? L.T("fx.testHint") : L.T("conn.none");
        });

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,40,*") };
        grid.Children.Add(EffectColumn("L2", profile, t => t.L2Effect));
        var r2 = EffectColumn("R2", profile, t => t.R2Effect);
        Grid.SetColumn(r2, 2);
        grid.Children.Add(r2);

        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        top.Children.Add(new StackPanel
        {
            Spacing = 4, Margin = new Thickness(0, 0, 16, 0),
            Children =
            {
                new TextBlock { Text = L.T("fx.title"), FontSize = 17, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = L.T("fx.body"), FontSize = 13, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap },
            },
        });
        test.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumn(test, 1);
        top.Children.Add(test);
        return Ui.Card(new StackPanel { Spacing = 16, Children = { top, grid, status } }, 24);
    }

    private Control EffectColumn(string name, Profile profile, Func<ProfileTuning, TriggerEffect> pick)
    {
        var svc = _service!;
        var e = pick(profile.Tuning);
        void Edit(Action<TriggerEffect> a) => svc.EditTuning(profile, t => a(pick(t)));
        static string Zone(double v) => $"{Math.Round(v) * 10:0}%";
        static string Level(double v) => $"{Math.Round(v):0}/8";

        var start = IntSlider("fx.start", 0, 9, e.Start, Zone, v => Edit(x => x.Start = v));
        var end = IntSlider("fx.end", 1, 9, e.End, Zone, v => Edit(x => x.End = v));
        var strength = IntSlider("fx.strength", 1, 8, e.Strength, Level, v => Edit(x => x.Strength = v));
        var amplitude = IntSlider("fx.amplitude", 1, 8, e.Amplitude, Level, v => Edit(x => x.Amplitude = v));
        var frequency = IntSlider("fx.frequency", 1, 40, e.Frequency, v => $"{Math.Round(v):0} Hz", v => Edit(x => x.Frequency = v));

        void Show(TriggerEffectKind k)
        {
            start.IsVisible = k is TriggerEffectKind.Resistance or TriggerEffectKind.Weapon or TriggerEffectKind.Vibration;
            end.IsVisible = k == TriggerEffectKind.Weapon;
            strength.IsVisible = k is TriggerEffectKind.Resistance or TriggerEffectKind.Weapon;
            amplitude.IsVisible = frequency.IsVisible = k == TriggerEffectKind.Vibration;
        }

        var combo = new ComboBox { MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Stretch };
        for (int i = 0; i < EffectKinds.Length; i++)
        {
            if (i == 4)
                combo.Items.Add(new ComboBoxItem { Content = L.T("fx.presets"), IsEnabled = false, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Ui.TextSecondaryBrush, Padding = new Thickness(12, 10, 12, 2) });
            combo.Items.Add(new ComboBoxItem { Content = L.T(EffectKinds[i].Key) });
        }
        int Index(TriggerEffectKind k) { int i = Array.FindIndex(EffectKinds, x => x.Kind == k); return i >= 4 ? i + 1 : i; }
        TriggerEffectKind KindAt(int index) => EffectKinds[index > 4 ? index - 1 : index].Kind;
        combo.SelectedIndex = Index(e.Kind);
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex < 0 || combo.SelectedIndex == 4) return;
            var k = KindAt(combo.SelectedIndex);
            Edit(x => x.Kind = k);
            Show(k);
        };
        Show(e.Kind);

        return new StackPanel
        {
            Spacing = 14,
            Children =
            {
                new TextBlock { Text = name, FontSize = 15, FontWeight = FontWeight.SemiBold },
                combo, start, end, strength, amplitude, frequency,
            },
        };
    }

    private static Control IntSlider(string key, int min, int max, int value, Func<double, string> fmt, Action<int> set)
    {
        var row = SliderRow(key, min, max, Math.Clamp(value, min, max), fmt, v => set((int)Math.Round(v)));
        var slider = ((StackPanel)row).Children.OfType<Slider>().First();
        slider.IsSnapToTickEnabled = true;
        slider.TickFrequency = 1;
        slider.SmallChange = 1;
        slider.LargeChange = 1;
        return row;
    }

    private Control BuildSettings()
    {
        var en = new ToggleButton { Content = "English", IsChecked = !L.Rtl };
        var ar = new ToggleButton { Content = "العربية", IsChecked = L.Rtl, FontFamily = new FontFamily("Segoe UI") };
        en.Classes.Add("seg"); ar.Classes.Add("seg");
        en.Click += (_, _) => SetLanguage("en");
        ar.Click += (_, _) => SetLanguage("ar");
        var seg = new Border
        {
            Background = Ui.SurfaceSunkenBrush, BorderBrush = Ui.LineBrush, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Left,
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { en, ar } },
        };

        var startup = new ToggleSwitch { OnContent = "", OffContent = "", IsChecked = Startup.IsEnabled, MinWidth = 0 };
        startup.IsCheckedChanged += (_, _) =>
        {
            Startup.SetEnabled(startup.IsChecked == true);
            if (_sidebarStartup != null) _sidebarStartup.IsChecked = startup.IsChecked;
        };
        var startupRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var startupText = Section("startup", "settings.startupHint");
        startupText.Margin = new Thickness(0, 0, 24, 0);
        startupRow.Children.Add(startupText);
        Grid.SetColumn(startup, 1);
        startupRow.Children.Add(startup);

        var version = typeof(MainWindow).Assembly.GetName().Version;
        var card = Ui.Card(new StackPanel
        {
            Spacing = 20,
            Children =
            {
                new StackPanel { Spacing = 12, Children = { Section("settings.language", "settings.languageHint"), seg } },
                new Border { Height = 1, Background = Ui.LineBrush },
                startupRow,
                new Border { Height = 1, Background = Ui.LineBrush },
                Section("settings.about", "settings.aboutBody", $"Yed {version?.ToString(3)}"),
            },
        }, 24);
        return new StackPanel
        {
            Spacing = 16, MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Children = { card, BuildUpdatesCard(), BuildBatteryCard(), BuildHideCard() },
        };
    }

    // ---- Updates ----

    private Ellipse? _updateDot;
    private bool _checkingUpdates;

    private ReleaseInfo? UpdateAvailable => _service?.Settings.LatestRelease is { IsNewer: true } r ? r : null;

    /// <summary>At most once a day, quietly; called when Yed starts and every hour after.</summary>
    internal async Task AutoCheckUpdatesAsync()
    {
        var set = _service!.Settings;
        if (set.CheckUpdates && DateTime.UtcNow - set.LastUpdateCheck > TimeSpan.FromDays(1)) await CheckUpdatesAsync();
    }

    /// <summary>False when GitHub couldn't be reached.</summary>
    private async Task<bool> CheckUpdatesAsync()
    {
        if (_checkingUpdates) return true;
        _checkingUpdates = true;
        var set = _service!.Settings;
        try
        {
            set.LatestRelease = await Updates.FetchLatestAsync();
            set.LastUpdateCheck = DateTime.UtcNow;
            set.Save();
            if (_updateDot != null) _updateDot.IsVisible = UpdateAvailable != null;
            return true;
        }
        catch { return false; }
        finally { _checkingUpdates = false; }
    }

    private Control BuildUpdatesCard()
    {
        var set = _service!.Settings;
        var status = new TextBlock { FontSize = 14, TextWrapping = TextWrapping.Wrap };
        var notes = new SelectableTextBlock { FontSize = 13, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap, FlowDirection = FlowDirection.LeftToRight, FontFamily = new FontFamily("fonts:Inter#Inter, Segoe UI") };
        var notesBox = new Border
        {
            Background = Ui.SurfaceSunkenBrush, BorderBrush = Ui.LineBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
            Padding = new Thickness(14, 12), MaxHeight = 220, Child = new ScrollViewer { Content = notes },
        };
        var download = new Button { Content = L.T("update.download") };
        download.Classes.Add("primary");
        download.Click += (_, _) => { if (UpdateAvailable is { } r) _ = Launcher.LaunchUriAsync(new Uri(r.SetupUrl ?? r.PageUrl)); };
        var page = SmallButton(L.T("update.page"), () => { if (UpdateAvailable is { } r) _ = Launcher.LaunchUriAsync(new Uri(r.PageUrl)); });
        Button check = null!;

        void Show(string? message = null)
        {
            var r = UpdateAvailable;
            string current = Updates.Current.ToString(3);
            status.Text = message ?? (r != null ? L.F("update.available", r.Version, current) : set.LastUpdateCheck == default ? L.F("update.never", current) : L.F("update.latest", current));
            notes.Text = r?.Notes;
            notesBox.IsVisible = !string.IsNullOrEmpty(r?.Notes);
            download.IsVisible = page.IsVisible = r != null;
        }
        check = SmallButton(L.T("update.check"), async () =>
        {
            check.IsEnabled = false;
            Show(L.T("update.checking"));
            bool ok = await CheckUpdatesAsync();
            check.IsEnabled = true;
            Show(ok ? null : L.T("update.failed"));
        });
        check.VerticalAlignment = page.VerticalAlignment = VerticalAlignment.Center;
        Show();

        var auto = new CheckBox { Content = L.T("update.auto"), IsChecked = set.CheckUpdates };
        auto.IsCheckedChanged += (_, _) => { set.CheckUpdates = auto.IsChecked == true; set.Save(); };
        return Ui.Card(new StackPanel
        {
            Spacing = 14,
            Children =
            {
                new TextBlock { Text = L.T("update.title"), FontSize = 15, FontWeight = FontWeight.SemiBold },
                status, notesBox,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { download, check, page } },
                auto,
            },
        }, 24);
    }

    // ---- Hiding the real controller ----

    private Control BuildHideCard()
    {
        var svc = _service!;
        bool installed = svc.Hider?.Installed == true;
        var toggle = new ToggleSwitch { OnContent = "", OffContent = "", IsChecked = installed && svc.Settings.HideRealPad, IsEnabled = installed, MinWidth = 0 };
        Avalonia.Automation.AutomationProperties.SetName(toggle, L.T("hide.title"));
        toggle.IsCheckedChanged += (_, _) => svc.SetHideRealPad(toggle.IsChecked == true);
        var text = Section("hide.title", installed ? "hide.body" : "hide.missing");
        text.Margin = new Thickness(0, 0, 24, 0);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { text } };
        Grid.SetColumn(toggle, 1);
        row.Children.Add(toggle);
        var panel = new StackPanel { Spacing = 14, Children = { row } };
        if (!installed)
        {
            var learn = SmallButton(L.T("warn.learn"), () => _ = Launcher.LaunchUriAsync(new Uri("https://docs.nefarius.at/projects/HidHide/")));
            learn.HorizontalAlignment = HorizontalAlignment.Left;
            panel.Children.Add(learn);
        }
        return Ui.Card(panel, 24);
    }

    private Control BuildBatteryCard()
    {
        var set = _service!.Settings;
        int[] levels = { 30, 20, 10 };

        var again = new TextBlock { Text = L.T("battery.again"), FontSize = 13, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap, IsVisible = set.BatteryAlertAt > 10 };
        var picker = Segmented(levels.Select(l => $"{l}%").ToArray(), Array.IndexOf(levels, set.BatteryAlertAt), i =>
        {
            set.BatteryAlertAt = levels[i];
            set.Save();
            again.IsVisible = levels[i] > 10;
        });
        var level = new StackPanel { Spacing = 8, IsEnabled = set.BatteryAlerts, Children = { Labeled("battery.at", picker), again } };

        var toggle = new ToggleSwitch { OnContent = "", OffContent = "", IsChecked = set.BatteryAlerts, MinWidth = 0 };
        Avalonia.Automation.AutomationProperties.SetName(toggle, L.T("battery.settings"));
        toggle.IsCheckedChanged += (_, _) =>
        {
            set.BatteryAlerts = toggle.IsChecked == true;
            set.Save();
            level.IsEnabled = set.BatteryAlerts;
        };
        var text = Section("battery.settings", "battery.settingsHint");
        text.Margin = new Thickness(0, 0, 24, 0);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { text } };
        Grid.SetColumn(toggle, 1);
        row.Children.Add(toggle);

        var status = new TextBlock { FontSize = 13, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap, IsVisible = false };
        var test = SmallButton(L.T("battery.test"), () =>
        {
            bool ok = Notifier.Show(TryGetPlatformHandle()?.Handle ?? IntPtr.Zero, L.T("battery.testTitle"), L.T("battery.testBody"));
            status.Text = L.T(ok ? "battery.testSent" : "battery.testFailed");
            status.IsVisible = true;
        });
        test.HorizontalAlignment = HorizontalAlignment.Left;
        return Ui.Card(new StackPanel { Spacing = 16, Children = { row, level, test, status } }, 24);
    }

    private static Control Section(string titleKey, string bodyKey, string? extra = null)
    {
        var p = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        p.Children.Add(new TextBlock { Text = L.T(titleKey), FontSize = 15, FontWeight = FontWeight.SemiBold });
        p.Children.Add(new TextBlock { Text = L.T(bodyKey), FontSize = 14, Foreground = Ui.TextSecondaryBrush, TextWrapping = TextWrapping.Wrap });
        if (extra != null) p.Children.Add(new TextBlock { Text = extra, FontSize = 13, Foreground = Ui.TextSecondaryBrush });
        return p;
    }

    private void SetLanguage(string lang)
    {
        if (L.Lang == lang) { Build(); return; }
        L.Lang = lang;
        _service!.Settings.Language = lang;
        _service.Settings.Save();
        Build();
        LanguageChanged?.Invoke();
    }

    private Control BuildHelp()
    {
        var p = new StackPanel { Spacing = 20 };
        for (int i = 1; i <= 3; i++)
        {
            if (i > 1) p.Children.Add(new Border { Height = 1, Background = Ui.LineBrush });
            p.Children.Add(Section($"help.{i}t", $"help.{i}"));
        }
        var card = Ui.Card(p, 24);
        card.MaxWidth = 720;
        card.HorizontalAlignment = HorizontalAlignment.Left;
        card.VerticalAlignment = VerticalAlignment.Top;
        return card;
    }

    // ===================================================================== live refresh

    private static readonly (string Key, Func<PadState, bool> Get)[] ButtonsToWatch =
    {
        ("btn.cross", s => s.Cross), ("btn.circle", s => s.Circle), ("btn.square", s => s.Square), ("btn.triangle", s => s.Triangle),
        ("L1", s => s.L1), ("R1", s => s.R1), ("L2", s => s.L2 > 40), ("R2", s => s.R2 > 40), ("L3", s => s.L3), ("R3", s => s.R3),
        ("btn.create", s => s.Create), ("btn.options", s => s.Options), ("btn.ps", s => s.PS), ("btn.touchpad", s => s.Touchpad),
        ("btn.mute", s => s.Mute), ("btn.up", s => s.DPadUp), ("btn.down", s => s.DPadDown), ("btn.left", s => s.DPadLeft), ("btn.right", s => s.DPadRight),
    };

    private static string PageKey(PadService svc) => $"{svc.DeviceId}|{svc.ActiveProfile.Id}";

    private void RefreshPadPicker(PadService svc)
    {
        var pads = svc.Pads;
        var selected = svc.Selected;
        string shows = string.Join(",", pads.Select(p => p.Player)) + "|" + selected?.Player;
        if (_padPicker == null || shows == _padPickerShows) return;
        _padPickerShows = shows;
        _padPicker.Children.Clear();
        _padPicker.IsVisible = pads.Count > 1;
        if (pads.Count < 2) return;
        foreach (var pad in pads)
        {
            var b = new ToggleButton { Content = L.F("pad.player", pad.Player), IsChecked = pad == selected, FontSize = 13, Padding = new Thickness(12, 7) };
            b.Classes.Add("seg");
            b.Click += (_, _) => { svc.Select(pad); _prev = pad.State; _lastButtonKey = null; _padPickerShows = ""; Build(); };
            _padPicker.Children.Add(b);
        }
    }

    private void Refresh()
    {
        var svc = _service;
        if (svc == null) return;
        // Another controller became the selected one, with another profile: show that profile's settings.
        // Not while drift is being measured, which rebuilds the page itself.
        if (_builtFor != PageKey(svc) && _driftTimer == null && _builtFor != null)
        {
            bool sameProfile = _builtFor.Split('|')[1] == svc.ActiveProfile.Id;
            _builtFor = PageKey(svc);
            if (!sameProfile) { Dispatcher.UIThread.Post(Build); return; }
        }
        RefreshPadPicker(svc);
        var st = svc.State;
        var set = svc.Settings;

        foreach (var (key, get) in ButtonsToWatch)
            if (get(st) && !get(_prev)) _lastButtonKey = key;
        _prev = st;

        // Top bar.
        if (_connText != null)
        {
            if (svc.Connected)
            {
                string name = svc.IsEdge ? "DualSense Edge" : "DualSense";
                _connText.Text = $"{name} · {L.T(svc.Connection == ConnectionKind.Bluetooth ? "conn.bt" : "conn.usb")}";
                _connDot!.Fill = Ui.SuccessBrush;
                _batteryChip!.IsVisible = true;
                int pct = Math.Clamp(st.BatteryPercent, 0, 100);
                _batteryFill!.Width = 16 * pct / 100.0;
                _batteryFill.Background = pct <= 20 && !st.Charging ? Ui.DangerBrush : Ui.SuccessBrush;
                _batteryText!.Text = st.Charging ? $"{pct}% · {L.T("charging")}" : $"{pct}%";
            }
            else
            {
                _connText.Text = L.T("conn.none");
                _connDot!.Fill = Ui.TextSecondaryBrush;
                _batteryChip!.IsVisible = false;
            }
        }

        if (_page == Page.Home && _heroTitle != null) RefreshHome(svc, st, set);
        if (_page == Page.Profiles && _addGame != null) RefreshProfiles(svc);
        if (_page == Page.Buttons && _mapPad != null) RefreshButtons(svc, st);
        if (_page == Page.Sticks && _tuneLeft != null) RefreshSticks(svc, st);
        if (_page == Page.Gyro && _gyroView != null) RefreshGyro(svc, st);
    }

    private void RefreshHome(PadService svc, PadState st, Settings set)
    {
        string? warn = null;
        bool learn = false;
        if (svc.DriverMissing) warn = L.T("warn.driver");
        else if (svc.Ds4WindowsRunning) warn = L.T("warn.ds4w");
        else if (svc.RealPadVisible) { warn = L.T("warn.double"); learn = true; }
        else if (svc.SteamRunning && svc.ActiveMode == OutputMode.PlayStation) warn = L.T("warn.steam");
        _warnLink!.IsVisible = learn;
        _warnText!.Text = warn;
        _warnBanner!.IsVisible = warn != null;

        string see = L.T(svc.ActiveMode switch { OutputMode.PlayStation => "see.ps", OutputMode.Xbox => "see.xbox", _ => "see.native" });
        if (svc.Connected)
        {
            _heroTitle!.Text = L.T("hero.ready");
            _heroBody!.Text = svc.ActiveGame != null ? L.F("hero.bodyGame", see, svc.ActiveGame) : L.F("hero.body", see);
            _heroChips!.IsVisible = true;
            _chipPlayer!.Text = L.F("pad.player", svc.Selected?.Player ?? 1);
            _chipConnText!.Text = L.T(svc.Connection == ConnectionKind.Bluetooth ? "chip.bt" : "chip.wired");
        }
        else
        {
            _heroTitle!.Text = L.T("hero.connect");
            _heroBody!.Text = L.T("hero.connectBody");
            _heroChips!.IsVisible = false;
        }

        _rumble!.IsEnabled = svc.Connected;
        _pad!.State = st;
        _pad.Connected = svc.Connected;
        var eff = svc.EffectiveProfile;
        var light = svc.LightColor;
        _pad.Lightbar = Color.FromRgb(light.R, light.G, light.B);
        _pad.InvalidateVisual();
        _profileChipText!.Text = eff.Name;

        _leftStick!.X = st.LX; _leftStick.Y = st.LY; _leftStick.Pressed = st.L3; _leftStick.InvalidateVisual();
        _rightStick!.X = st.RX; _rightStick.Y = st.RY; _rightStick.Pressed = st.R3; _rightStick.InvalidateVisual();
        _leftValues!.Text = StickText(st.LX, st.LY);
        _rightValues!.Text = StickText(st.RX, st.RY);
        _l2Bar!.Value = st.L2; _l2Bar.InvalidateVisual();
        _r2Bar!.Value = st.R2; _r2Bar.InvalidateVisual();
        _l2Text!.Text = $"{st.L2 * 100 / 255}%";
        _r2Text!.Text = $"{st.R2 * 100 / 255}%";
        _lastButtonText!.Text = _lastButtonKey == null ? L.T("live.none") : L.T(_lastButtonKey);
        _lastButtonText.Foreground = _lastButtonKey == null ? Ui.TextSecondaryBrush : Ui.TextBrush;
        _lastButtonText.FontSize = _lastButtonKey == null ? 15 : 22;
    }

    private static string StickText(byte x, byte y)
    {
        static string Axis(int v) => Math.Clamp(v / 127.0, -1, 1).ToString("+0.00;−0.00; 0.00", System.Globalization.CultureInfo.InvariantCulture);
        return $"X {Axis(x - 128)}\nY {Axis(128 - y)}"; // up is positive
    }

    private void RefreshProfiles(PadService svc)
    {
        var fg = svc.LastForegroundExe;
        bool listed = fg != null && svc.Games.Any(g => g.Exe.Equals(fg, StringComparison.OrdinalIgnoreCase));
        string text = fg == null ? L.T("profiles.add") : listed ? L.F("profiles.listed", fg) : L.F("profiles.addName", fg);
        if (!Equals(_addGame!.Content, text)) _addGame.Content = text;
        _addGame.IsEnabled = fg != null && !listed;
    }
}
