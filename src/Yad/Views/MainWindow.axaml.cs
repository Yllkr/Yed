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

    // Home parts (null on other pages).
    private Border? _warnBanner;
    private TextBlock? _warnText;
    private TextBlock? _heroTitle, _heroBody;
    private TextBlock? _chipConnText;
    private StackPanel? _heroChips;
    private Button? _rumble;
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

        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("232,*") };
        root.Children.Add(BuildSidebar());

        var main = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Margin = new Thickness(32, 24, 32, 28) };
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
        _warnBanner = null; _warnText = null; _heroTitle = null; _heroBody = null; _chipConnText = null; _heroChips = null;
        _pad = null; _modeRows.Clear(); _swatches.Clear();
        _leftStick = _rightStick = null; _leftValues = _rightValues = null;
        _l2Bar = _r2Bar = null; _l2Text = _r2Text = null; _lastButtonText = null;
        _gameList = null; _addGame = null;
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

        var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Children = { conn, _batteryChip } };
        Grid.SetColumn(chips, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 20), Children = { title, chips } };
    }

    private Control BuildPage() => _page switch
    {
        Page.Home => BuildHome(),
        Page.Profiles => Scroll(BuildProfiles()),
        Page.Settings => Scroll(BuildSettings()),
        Page.Help => Scroll(BuildHelp()),
        _ => BuildComingSoon(),
    };

    private static ScrollViewer Scroll(Control c) => new() { Content = c, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };

    // ===================================================================== home

    private Control BuildHome()
    {
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };

        // Warning banner (only shown when needed).
        _warnText = new TextBlock { FontSize = 13, Foreground = new SolidColorBrush(Color.Parse("#F8DC9A")), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        var warnIcon = Ui.Icon(Ui.IconWarning, new SolidColorBrush(Ui.Warning), 18);
        warnIcon.Margin = new Thickness(0, 0, 10, 0);
        _warnBanner = new Border
        {
            IsVisible = false, Margin = new Thickness(0, 0, 0, 16), Padding = new Thickness(14, 10),
            CornerRadius = new CornerRadius(Ui.ControlRadius), Background = new SolidColorBrush(Color.Parse("#2A2412")),
            BorderBrush = new SolidColorBrush(Color.Parse("#4A3D17")), BorderThickness = new Thickness(1),
            Child = new DockPanel { Children = { warnIcon, _warnText } },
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
        return grid;
    }

    private Control BuildHero()
    {
        _chipConnText = new TextBlock { FontSize = 12, FontWeight = FontWeight.SemiBold };
        var c1 = new Border { Child = _chipConnText };
        c1.Classes.Add("chip"); c1.Classes.Add("onHero");
        var c2 = new Border { Child = new TextBlock { Text = L.T("chip.player"), FontSize = 12, FontWeight = FontWeight.SemiBold } };
        c2.Classes.Add("chip"); c2.Classes.Add("onHero");
        _heroChips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { c1, c2 } };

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
        var current = _service!.Settings.Mode;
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
        UpdateSwatches();
        return Ui.Card(new StackPanel
        {
            Spacing = 14,
            Children = { new TextBlock { Text = L.T("light.title"), FontSize = 15, FontWeight = FontWeight.SemiBold }, swatches },
        }, 18);
    }

    private void UpdateSwatches()
    {
        var s = _service!.Settings;
        foreach (var (b, c) in _swatches) b.Classes.Set("selected", c.R == s.Red && c.G == s.Green && c.B == s.Blue);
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

    private Control BuildProfiles()
    {
        _gameList = new StackPanel { Spacing = 8 };
        _addGame = new Button { HorizontalAlignment = HorizontalAlignment.Left };
        _addGame.Classes.Add("primary");
        _addGame.Click += (_, _) =>
        {
            var exe = _service!.LastForegroundExe;
            if (exe == null) return;
            _service.AddGame(exe, OutputMode.Xbox);
            FillGameList();
        };
        FillGameList();

        var card = Ui.Card(new StackPanel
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
        card.MaxWidth = 760;
        card.HorizontalAlignment = HorizontalAlignment.Left;
        card.VerticalAlignment = VerticalAlignment.Top;
        return card;
    }

    private void FillGameList()
    {
        var svc = _service!;
        _gameList!.Children.Clear();
        List<GameRule> rules;
        lock (svc.Settings.Games) rules = svc.Settings.Games.ToList();
        if (rules.Count == 0)
        {
            _gameList.Children.Add(new TextBlock { Text = L.T("profiles.empty"), FontSize = 14, Foreground = Ui.TextSecondaryBrush });
            return;
        }
        foreach (var rule in rules)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
            g.Children.Add(new TextBlock
            {
                Text = rule.Exe, FontSize = 14, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            var combo = new ComboBox { MinWidth = 180, Margin = new Thickness(12, 0, 0, 0) };
            foreach (var (_, key) in Modes) combo.Items.Add(L.T(key));
            combo.SelectedIndex = Array.FindIndex(Modes, m => m.Mode == rule.Mode);
            combo.SelectionChanged += (_, _) => { if (combo.SelectedIndex >= 0) svc.SetGameMode(rule, Modes[combo.SelectedIndex].Mode); };
            Grid.SetColumn(combo, 1);
            g.Children.Add(combo);
            var remove = new Button { Content = L.T("profiles.remove"), Margin = new Thickness(8, 0, 0, 0) };
            remove.Classes.Add("secondary");
            remove.Click += (_, _) => { svc.RemoveGame(rule); FillGameList(); };
            Grid.SetColumn(remove, 2);
            g.Children.Add(remove);
            _gameList.Children.Add(new Border
            {
                Background = Ui.SurfaceSunkenBrush, BorderBrush = Ui.LineBrush, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 8, 8, 8), Child = g,
            });
        }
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
        card.MaxWidth = 640;
        card.HorizontalAlignment = HorizontalAlignment.Left;
        card.VerticalAlignment = VerticalAlignment.Top;
        return card;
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

    private void Refresh()
    {
        var svc = _service;
        if (svc == null) return;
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
        if (_page == Page.Profiles && _addGame != null) RefreshProfiles(svc, set);
    }

    private void RefreshHome(PadService svc, PadState st, Settings set)
    {
        string? warn = null;
        if (svc.DriverMissing) warn = L.T("warn.driver");
        else if (svc.Ds4WindowsRunning) warn = L.T("warn.ds4w");
        else if (svc.SteamRunning && svc.ActiveMode == OutputMode.PlayStation) warn = L.T("warn.steam");
        _warnText!.Text = warn;
        _warnBanner!.IsVisible = warn != null;

        string see = L.T(svc.ActiveMode switch { OutputMode.PlayStation => "see.ps", OutputMode.Xbox => "see.xbox", _ => "see.native" });
        if (svc.Connected)
        {
            _heroTitle!.Text = L.T("hero.ready");
            _heroBody!.Text = svc.ActiveGame != null ? L.F("hero.bodyGame", see, svc.ActiveGame) : L.F("hero.body", see);
            _heroChips!.IsVisible = true;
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
        _pad.Lightbar = Color.FromRgb(set.Red, set.Green, set.Blue);
        _pad.InvalidateVisual();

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

    private void RefreshProfiles(PadService svc, Settings set)
    {
        var fg = svc.LastForegroundExe;
        bool listed;
        lock (set.Games) listed = fg != null && set.Games.Any(g => g.Exe.Equals(fg, StringComparison.OrdinalIgnoreCase));
        string text = fg == null ? L.T("profiles.add") : listed ? L.F("profiles.listed", fg) : L.F("profiles.addName", fg);
        if (!Equals(_addGame!.Content, text)) _addGame.Content = text;
        _addGame.IsEnabled = fg != null && !listed;
    }
}


