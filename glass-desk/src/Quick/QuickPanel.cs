using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
namespace GlassDesk;

/// The content of the panel. Knows nothing about windows or the real PC, only the device layer it was given.
class QuickPanel : Canvas {
    public const double Wide = 380, Pad = 16; const double Inner = Wide - 2 * Pad;
    readonly IQuickDev dev; readonly Dictionary<QK, QuickLane> lanes; readonly ConcurrentDictionary<QK, bool> waiting = new(); readonly int[] age = new int[16];
    readonly StackPanel main = new() { Width = Inner, Margin = new Thickness(Pad) }, inner = new() { Width = Inner, Margin = new Thickness(Pad) }; readonly TranslateTransform mainX = new(), innerX = new(Wide, 0);
    public readonly QuickTile Net, Bt, Quiet, Night, Dark, Snip, Setup; public readonly QuickBar Volume = new("Volume") { Icon = Speaker }; public readonly Button Mic, SoundMore; readonly TextBlock micIcon; readonly Grid tiles = new(), lights = new() { Margin = new Thickness(0, 10, 0, 0) };
    readonly Border ask, music; readonly TextBlock question, song, artist, playIcon; readonly Image cover; readonly Border coverBox; readonly Button back, play, next; readonly DockPanel sound;
    readonly QuickLast setVolume; readonly Dictionary<string, QuickBar> lamps = [], apps = []; readonly Dictionary<string, QuickLast> setters = [];
    QNet net; QBt bt; QVol vol, mic; QWifis wifis; QLook look; QMedia media; List<QOut> outs; List<QApp> playing; List<QLight> light; Action yes; bool live; int shift, visit; string joining;
    StackPanel outRows, appRows, spotRows, palRows; public QK? Page { get; private set; }      // null: the main page. Outputs, Wifis or Bt: an inner page
    /// The height the current page would like. The window follows it.
    public event Action<double> Tall; public event Action<string> Leave;      // Leave: close the panel first, then open this
    public Button Yes, No;

    public QuickPanel(IQuickDev dev) {
        this.dev = dev; Width = Wide; ClipToBounds = true; Background = Brushes.Transparent; QuickLane net_ = new(), bt_ = new(), snd = new(), scr = new(), med = new();
        lanes = new() { [QK.Net] = net_, [QK.Wifis] = net_, [QK.Bt] = bt_, [QK.Volume] = snd, [QK.Mic] = snd, [QK.Outputs] = snd, [QK.Apps] = snd, [QK.Light] = scr, [QK.Look] = new(), [QK.Media] = med };
        main.RenderTransform = mainX; inner.RenderTransform = innerX; inner.Visibility = Visibility.Hidden; Children.Add(main); Children.Add(inner); foreach (var p in new[] { main, inner }) p.SizeChanged += (_, _) => { if (p == Now) Tall?.Invoke(Natural()); };

        Net = new("\uE701", "Wi-Fi", true, NetClick, () => Go(QK.Wifis)); Bt = new("\uE702", "Bluetooth", true, BtClick, () => Go(QK.Bt)); Quiet = new("\uE7ED", "Do not disturb", true, () => { dev.SetQuiet(!dev.Quiet); ShowQuiet(); });
        Night = new QuickTile("\uF08C", "Night light", true, () => Leave?.Invoke("ms-settings:nightlight")).Away(); Dark = new("\uE708", "Dark mode", false, () => { bool on = !Dark.Lit; Dark.Set(on, ""); Do(QK.Look, () => dev.SetDark(on)); });
        Snip = new("\uF7ED", "Screen snip", false, () => Leave?.Invoke("ms-screenclip:")); Setup = new("\uE713", "Settings", false, () => Leave?.Invoke("ms-settings:")); main.Children.Add(tiles); Lay();
        question = Glass.Words("", 13.5, true); question.TextWrapping = TextWrapping.Wrap; Yes = QuickUi.Text("Turn off", () => { var y = yes; Calm(); y?.Invoke(); }, Glass.Red); No = QuickUi.Text("Keep on", Calm); No.Margin = new Thickness(8, 0, 0, 0);
        ask = new Border { CornerRadius = new CornerRadius(20), Background = QuickUi.Tile, Padding = new Thickness(16, 13, 16, 14), Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed, Child = new StackPanel { Children = { question, new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 11, 0, 0), Children = { Yes, No } } } } }; main.Children.Add(ask);

        micIcon = Glass.Glyph("\uE720", 17); Mic = QuickUi.Push(micIcon, 22, QuickUi.Tile, "Microphone", () => { if (mic == null) return; bool on = !mic.Mute; ShowMic(mic with { Mute = on }); Do(QK.Mic, () => dev.SetMicMute(on)); }); SoundMore = QuickUi.Round("\uE76C", 44, "Sound output and programs", () => Go(QK.Outputs)); ((TextBlock)SoundMore.Content).FontSize = 13; Mic.Width = Mic.Height = 44;
        foreach (var b in new[] { SoundMore, Mic }) { b.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(b, Dock.Right); } sound = new DockPanel { Margin = new Thickness(0, 16, 0, 0), Children = { SoundMore, Mic, Volume } }; main.Children.Add(sound); main.Children.Add(lights);
        setVolume = new(snd, 0, dev.SetVolume); Volume.Moved += v => { Stale(QK.Volume); if (vol?.Mute == true && v > 0) { vol = vol with { Mute = false }; snd.Run(() => dev.SetMute(false)); } setVolume.Set(v); }; Volume.Tapped += () => { if (vol?.Has != true) return; bool on = !vol.Mute; ShowVolume(vol with { Mute = on, Level = Volume.Value }); Do(QK.Volume, () => dev.SetMute(on)); };

        cover = new Image { Stretch = Stretch.UniformToFill }; coverBox = new Border { Width = 52, Height = 52, CornerRadius = new CornerRadius(12), Background = QuickUi.Tile, Margin = new Thickness(0, 0, 12, 0) }; song = Glass.Words("", 13.5, true); artist = Glass.Words("", 12, false, Glass.Soft); playIcon = Glass.Glyph("\uE768", 16);
        void Media(int way) => Do(QK.Media, () => dev.MediaKey(way)); back = QuickUi.Round("\uE892", 34, "Previous", () => Media(-1), Brushes.Transparent); next = QuickUi.Round("\uE893", 34, "Next", () => Media(1), Brushes.Transparent); play = QuickUi.Push(playIcon, 19, QuickUi.Tile, "Play or pause", () => { if (media != null) ShowMedia(media with { Playing = !media.Playing }); Media(0); }); play.Width = play.Height = 38;
        var keys = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), Children = { back, play, next } }; DockPanel.SetDock(keys, Dock.Right);
        music = new Border { CornerRadius = new CornerRadius(20), Background = QuickUi.Tile, Padding = new Thickness(10), Margin = new Thickness(0, 16, 0, 0), Visibility = Visibility.Collapsed, Child = new DockPanel { Children = { coverBox, keys, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { song, artist } } } } }; main.Children.Add(music);
        dev.Changed += Heard;
    }
    public void End() { dev.Changed -= Heard; Live(false); }
    public bool Idle(int ms) => lanes.Values.Distinct().All(l => l.Wait(ms));
    void Heard(QK k) { if (live) Load(k); }      // Load may be called from any thread
    static string Speaker(double v) => v < 0 ? "\uE74F" : v == 0 ? "\uE992" : v < .34 ? "\uE993" : v < .67 ? "\uE994" : "\uE995";
    static bool Same<T>(List<T> a, List<T> b) => a != null && b != null && a.SequenceEqual(b);
    void UI(Action a) => Dispatcher.BeginInvoke(a);
    void Later(int ms, Action a) { int me = visit; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (_, _) => { t.Stop(); if (me == visit && live) a(); }; t.Start(); }

    /// Two wide tiles in a row and three small ones below. An odd wide one takes the whole row, so there is never a hole.
    void Lay() {
        var big = new[] { Net, Bt, Quiet, Night }.Where(t => t.Visibility == Visibility.Visible).ToList(); tiles.Children.Clear(); tiles.RowDefinitions.Clear(); if (tiles.ColumnDefinitions.Count == 0) for (int i = 0; i < 6; i++) tiles.ColumnDefinitions.Add(new());
        tiles.Margin = new Thickness(-4); void Put(QuickTile t, int r, int c, int n) { while (tiles.RowDefinitions.Count <= r) tiles.RowDefinitions.Add(new() { Height = GridLength.Auto }); t.Margin = new Thickness(4); Grid.SetRow(t, r); Grid.SetColumn(t, c); Grid.SetColumnSpan(t, n); tiles.Children.Add(t); }
        for (int i = 0; i < big.Count; i++) Put(big[i], i / 2, i % 2 * 3, i == big.Count - 1 && i % 2 == 0 ? 6 : 3); int k = 0; foreach (var t in new[] { Dark, Snip, Setup }) Put(t, (big.Count + 1) / 2, 2 * k++, 2);
    }

    // ---------- reading ----------
    /// Live: listeners on and everything read again. Not live: the panel costs nothing.
    public void Live(bool on) {
        if (on == live) return; live = on; visit++; foreach (var g in new[] { QK.Volume, QK.Media, QK.Net }) lanes[g].Run(() => dev.Listen(g, on));
        if (on) Refresh(); else { Calm(); joining = null; }
    }
    public void Refresh(bool quietOnly = false) { ShowQuiet(); if (quietOnly) return; foreach (var k in new[] { QK.Volume, QK.Mic, QK.Net, QK.Bt, QK.Look, QK.Media, QK.Light }) Load(k); }
    void Stale(QK k) { age[(int)k]++; waiting.TryRemove(k, out _); }
    /// Changes something, then reads it back. Answers that were asked for before the change are thrown away.
    void Do(QK k, Action write) { Stale(k); lanes[k].Run(write); Load(k); }
    void Load(QK k, bool scan = false) {
        if (!waiting.TryAdd(k, true)) return; int a = Volatile.Read(ref age[(int)k]);
        lanes[k].Run(() => {
            if (Volatile.Read(ref age[(int)k]) != a) return; waiting.TryRemove(k, out _);
            Action show = k switch { QK.Net => F(dev.Net(), ShowNet), QK.Wifis => F(dev.Wifis(scan), ShowWifis), QK.Bt => F(dev.Bt(), ShowBt), QK.Volume => F(dev.Volume(), ShowVolume), QK.Mic => F(dev.Mic(), ShowMic), QK.Outputs => F(dev.Outputs(), ShowOutputs), QK.Apps => F(dev.Apps(), ShowApps), QK.Light => F(dev.Lights(), ShowLights), QK.Look => F(dev.Look(), ShowLook), _ => F(dev.Media(), ShowMedia) };
            UI(() => { if (age[(int)k] == a) show(); });
        });
        static Action F<T>(T v, Action<T> show) => () => show(v);
    }

    // ---------- showing. Nothing in here may write ----------
    void ShowQuiet() => Quiet.Set(dev.Quiet, dev.Quiet ? "On" : "Off");
    void ShowNet(QNet n) {
        net = n; bool wifi = n.Radio; Net.More.Visibility = wifi ? Visibility.Visible : Visibility.Collapsed; if (wifi) Net.Set(n.On, !n.On ? n.CableUp ? "Off, on cable" : "Off" : n.Wifi ?? (n.CableUp ? "On, on cable" : "Not connected"), "Wi-Fi", "\uE701"); else Net.Set(n.CableUp, n.CableUp ? "Connected" : "Not connected", "Ethernet", "\uE839");
    }
    void ShowBt(QBt b) {
        bool change = bt?.Radio != b.Radio; bt = b; var on = b.Pals.Where(p => p.Connected).ToList(); Bt.Set(b.On, !b.On ? "Off" : on.Count == 0 ? "On" : on.Count == 1 ? on[0].Name : on.Count + " devices"); if (change) { Bt.Visibility = b.Radio ? Visibility.Visible : Visibility.Collapsed; Lay(); } if (Page == QK.Bt) DrawPals();
    }
    void ShowLook(QLook l) { look = l; Dark.Set(l.Dark, ""); Night.Set(l.Night == true, l.Night == null ? "Settings" : l.Night == true ? "On" : "Off"); }
    void ShowVolume(QVol v) { vol = v; Volume.IsEnabled = v.Has; Volume.Opacity = v.Has ? 1 : .5; Volume.Label = v.Has ? "" : "No sound device"; Volume.Show(v.Level, v.Has && v.Mute); }
    void ShowMic(QVol v) { mic = v; Mic.Visibility = v.Has ? Visibility.Visible : Visibility.Collapsed; micIcon.Text = v.Mute ? "\uF781" : "\uE720"; Mic.Background = v.Mute ? Glass.Red : QuickUi.Tile; System.Windows.Automation.AutomationProperties.SetName(Mic, v.Mute ? "Microphone is muted" : "Microphone is on"); }
    void ShowMedia(QMedia m) {
        media = m; music.Visibility = m == null ? Visibility.Collapsed : Visibility.Visible; if (m == null) { cover.Source = null; coverBox.Child = null; return; }
        song.Text = m.Title; artist.Text = m.Artist; artist.Visibility = string.IsNullOrEmpty(m.Artist) ? Visibility.Collapsed : Visibility.Visible; playIcon.Text = m.Playing ? "\uE769" : "\uE768"; coverBox.Background = m.Picture == null ? QuickUi.Tile : new ImageBrush(m.Picture) { Stretch = Stretch.UniformToFill }; coverBox.Child = m.Picture == null ? Glass.Glyph("\uE8D6", 20) : null;
        foreach (var (b, ok) in new[] { (back, m.Back), (next, m.Next) }) { b.IsEnabled = ok; b.Opacity = ok ? 1 : .35; }
    }
    void ShowLights(List<QLight> l) {
        if (light == null || !light.Select(x => x.Id).SequenceEqual(l.Select(x => x.Id))) {
            lights.Children.Clear(); lights.ColumnDefinitions.Clear(); lights.RowDefinitions.Clear(); lamps.Clear(); lights.Visibility = l.Count > 0 ? Visibility.Visible : Visibility.Collapsed; bool two = l.Count > 1; for (int i = 0; i < (two ? 2 : 1); i++) lights.ColumnDefinitions.Add(new());
            for (int i = 0; i < l.Count; i++) {
                var id = l[i].Id; var b = new QuickBar(two ? "Brightness of screen " + (i + 1) : "Brightness") { Icon = _ => "\uE706", Label = two ? (i + 1).ToString() : "", Notch = .05, Margin = two ? new Thickness(i % 2 * 4, i > 1 ? 8 : 0, i % 2 == 0 ? 4 : 0, 0) : default };
                var set = Setter("light " + id, QK.Light, 220, v => dev.SetLight(id, v)); b.Moved += v => { Stale(QK.Light); set.Set(v); }; if (i % 2 == 0) lights.RowDefinitions.Add(new() { Height = GridLength.Auto }); Grid.SetColumn(b, two ? i % 2 : 0); Grid.SetRow(b, i / 2); lights.Children.Add(b); lamps[id] = b;
            }
        }
        light = l; foreach (var x in l) lamps[x.Id].Show(x.Level, false);
    }
    QuickLast Setter(string key, QK k, int gap, Action<double> w) => setters.TryGetValue(key, out var s) ? s : setters[key] = new(lanes[k], gap, w);

    // ---------- clicks that need a thought first ----------
    void Calm() { yes = null; ask.Visibility = Visibility.Collapsed; }
    void Ask(string q, Action a) { question.Text = q; yes = a; ask.Visibility = Visibility.Visible; }
    void SwitchNet(bool on) { Net.Set(on, on ? "Turning on" : "Off"); Do(QK.Net, () => dev.SetWifi(on)); foreach (int ms in new[] { 1500, 4000, 8000 }) Later(ms, () => Load(QK.Net)); }
    void SwitchBt(bool on) { Bt.Set(on, on ? "Turning on" : "Off"); Do(QK.Bt, () => dev.SetBluetooth(on)); foreach (int ms in new[] { 1500, 5000 }) Later(ms, () => Load(QK.Bt)); }
    void NetClick() {
        if (net == null) return; if (!net.Radio) { Leave?.Invoke("ms-settings:network-ethernet"); return; } Calm(); if (!net.On) { SwitchNet(true); return; }
        Fresh(QK.Net, dev.Net, n => { if (n == null || !n.CableUp) Ask("Wi-Fi is your only connection. Turn it off?", () => SwitchNet(false)); else SwitchNet(false); });
    }
    void BtClick() {
        if (bt == null) return; Calm(); if (!bt.On) { SwitchBt(true); return; }
        Fresh(QK.Bt, dev.Bt, b => { var l = b?.Pals.Where(p => p.Connected && p.Input).Select(p => p.Kind).Distinct().ToList(); if (b == null || !b.Sure) Ask("This could disconnect a mouse or keyboard. Turn off?", () => SwitchBt(false)); else if (l.Count > 0) Ask($"This will disconnect your {string.Join(" and ", l)}. Turn off?", () => SwitchBt(false)); else SwitchBt(false); });
    }
    /// Looks again right before switching off, because what is connected may have changed since the panel was opened. null if it could not be read.
    void Fresh<T>(QK k, Func<T> read, Action<T> then) where T : class { int me = visit; lanes[k].Run(() => { T v = null; try { v = read(); } catch (Exception e) { QuickLane.Fail(e); } UI(() => { if (me == visit && live) then(v); }); }); }

    // ---------- pages ----------
    StackPanel Now => Page == null ? main : inner;
    public double Natural() { Now.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return Now.DesiredSize.Height; }
    protected override Size MeasureOverride(Size s) { base.MeasureOverride(s); return new Size(Wide, Now.DesiredSize.Height); }
    public void Go(QK? to, bool move = true) {
        if (to == Page) return; Page = to; int me = ++shift; Calm(); if (to != null) Draw(to.Value); inner.Visibility = main.Visibility = Visibility.Visible; bool deep = to != null;
        void Done() { if (me != shift) return; (deep ? main : inner).Visibility = Visibility.Hidden; if (!deep) { inner.Children.Clear(); outRows = appRows = spotRows = palRows = null; apps.Clear(); foreach (var k in setters.Keys.Where(k => k.StartsWith("app ")).ToList()) setters.Remove(k); } }
        double a = deep ? -Wide : 0, b = deep ? 0 : Wide; if (!move) { foreach (var (t, x) in new[] { (mainX, a), (innerX, b) }) { t.BeginAnimation(TranslateTransform.XProperty, null); t.X = x; } Done(); }
        else { var e = Glass.Ease(b, 320); e.Completed += (_, _) => Done(); mainX.BeginAnimation(TranslateTransform.XProperty, Glass.Ease(a, 320)); innerX.BeginAnimation(TranslateTransform.XProperty, e); }
        InvalidateMeasure(); Tall?.Invoke(Natural());
    }
    /// About once a second while the panel is open: programs come and go without telling.
    public void Second() { if (Page == QK.Outputs) Load(QK.Apps); }
    static TextBlock Head(string t) { var h = Glass.Words(t, 12.5, true, Glass.Soft); h.Margin = new Thickness(8, 14, 0, 6); return h; }
    static TextBlock Say(string t) { var h = Glass.Words(t, 13, false, Glass.Soft); h.TextWrapping = TextWrapping.Wrap; h.Margin = new Thickness(10, 10, 10, 10); return h; }
    static ScrollViewer Roll(StackPanel s, double max) => new() { Content = s, MaxHeight = max, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false };
    void Draw(QK k) {
        inner.Children.Clear(); apps.Clear(); var b = QuickUi.Round("\uE72B", 38, "Back", () => Go(null)); var t = Glass.Words(k == QK.Outputs ? "Sound" : k == QK.Bt ? "Bluetooth" : "Wi-Fi", 18, true); t.FontFamily = Glass.Big; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(12, 0, 0, 2); inner.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 10), Children = { b, t } });
        void Foot(string text, string uri) { var x = QuickUi.Text(text, () => Leave?.Invoke(uri)); x.Margin = new Thickness(0, 12, 0, 0); inner.Children.Add(x); }
        if (k == QK.Outputs) {
            inner.Children.Add(Head("Play sound on")); ((FrameworkElement)inner.Children[^1]).Margin = new Thickness(8, 2, 0, 6); inner.Children.Add(Roll(outRows = new(), 230)); inner.Children.Add(Head("Programs")); inner.Children.Add(Roll(appRows = new(), 220)); Foot("Sound settings", "ms-settings:sound");
            DrawOutputs(); DrawApps(); Load(QK.Outputs); Load(QK.Apps);
        } else if (k == QK.Bt) { inner.Children.Add(Roll(palRows = new(), 330)); DrawPals(); Foot("Bluetooth settings", "ms-settings:bluetooth"); Load(QK.Bt); }
        else { inner.Children.Add(Roll(spotRows = new(), 340)); DrawSpots(); Foot("Wi-Fi settings", "ms-settings:network-wifi"); Load(QK.Wifis, true); foreach (int ms in new[] { 1500, 4500 }) Later(ms, () => { if (Page == QK.Wifis) Load(QK.Wifis); }); }
    }
    static TextBlock End(string g, Brush b = null) { var x = Glass.Glyph(g, 14); x.Foreground = b ?? Glass.Soft; x.Margin = new Thickness(8, 0, 0, 0); return x; }

    void ShowOutputs(List<QOut> o) { bool same = Same(outs, o); outs = o; if (!same) DrawOutputs(); }
    void DrawOutputs() {
        if (outRows == null) return; outRows.Children.Clear(); if (outs == null) return; if (outs.Count == 0) outRows.Children.Add(Say("No sound device found."));
        foreach (var o in outs) outRows.Children.Add(QuickUi.Row(o.Glyph, o.Name, o.Sub, o.Now ? End("\uE73E", Glass.White) : null, o.Now, o.Now ? null : () => { ShowOutputs([.. outs.Select(x => x with { Now = x.Id == o.Id })]); Do(QK.Outputs, () => dev.SetOutput(o.Id)); Stale(QK.Volume); Load(QK.Volume); }));
    }
    void ShowApps(List<QApp> a) { bool same = playing != null && playing.Select(x => x.Key).SequenceEqual(a.Select(x => x.Key)); playing = a; if (appRows == null) return; if (!same) DrawApps(); foreach (var x in a) if (apps.TryGetValue(x.Key, out var b)) b.Show(x.Level, x.Mute); }
    void DrawApps() {
        if (appRows == null) return; appRows.Children.Clear(); apps.Clear(); if (playing == null) return; if (playing.Count == 0) appRows.Children.Add(Say("Nothing is playing sound right now."));
        foreach (var a in playing) {
            var key = a.Key; var b = new QuickBar("Volume of " + a.Name) { Height = 42, Label = a.Name, Picture = a.Icon, Icon = v => v < 0 ? "\uE74F" : "\uE8D6", Margin = new Thickness(0, 0, 0, 8) }; b.Show(a.Level, a.Mute, false); var set = Setter("app " + key, QK.Apps, 0, v => dev.SetApp(key, v));
            void Keep(Func<QApp, QApp> f) => playing = [.. playing.Select(x => x.Key == key ? f(x) : x)];
            b.Moved += v => { Stale(QK.Apps); if (playing.FirstOrDefault(x => x.Key == key)?.Mute == true && v > 0) lanes[QK.Apps].Run(() => dev.MuteApp(key, false)); Keep(x => x with { Level = v, Mute = x.Mute && v == 0 }); set.Set(v); };
            b.Tapped += () => { if (playing.FirstOrDefault(x => x.Key == key) is not { } x) return; bool on = !x.Mute; Keep(y => y with { Mute = on }); b.Show(x.Level, on); Do(QK.Apps, () => dev.MuteApp(key, on)); }; apps[key] = b; appRows.Children.Add(b);
        }
        if (playing.Count > 0) ((FrameworkElement)appRows.Children[^1]).Margin = default;
    }
    public QuickBar App(string key) => apps.GetValueOrDefault(key); public QuickBar Lamp(string id) => lamps.GetValueOrDefault(id); public bool Asking => ask.Visibility == Visibility.Visible; public string Question => question.Text; public bool HasMusic => music.Visibility == Visibility.Visible; public Button PlayKey => play; public IEnumerable<Button> Rows => new[] { outRows, spotRows, palRows }.Where(r => r != null).SelectMany(r => r.Children.OfType<Button>());

    void ShowWifis(QWifis w) { bool same = wifis != null && wifis.Hidden == w.Hidden && Same(wifis.Spots, w.Spots) && joining == null; if (w.Spots.Any(s => s.Joined && s.Profile == joining)) { joining = null; Load(QK.Net); } wifis = w; if (!same) DrawSpots(); }
    void DrawSpots() {
        if (spotRows == null) return; spotRows.Children.Clear(); if (net?.On == false) { spotRows.Children.Add(Say("Wi-Fi is off.")); return; } if (wifis == null) { spotRows.Children.Add(Say("Looking for networks.")); return; } if (wifis.Spots.Count == 0) spotRows.Children.Add(Say("No networks found."));
        if (wifis.Hidden) { spotRows.Children.Add(Say("Windows only shows networks nearby while location is on. These are the ones this PC knows.")); }
        foreach (var s in wifis.Spots) spotRows.Children.Add(QuickUi.Row(s.Bars switch { 1 => "\uE872", 2 => "\uE873", 3 => "\uE874", _ => "\uE701" }, s.Name, s.Joined ? "Connected" : s.Profile != null && s.Profile == joining ? "Connecting" : s.Profile != null ? "Known" : s.Locked ? "New, needs a password" : "New, open", s.Joined ? End("\uE73E", Glass.White) : s.Profile == null ? End("\uE8A7") : s.Locked ? End("\uE72E") : null, s.Joined, s.Joined ? null : () => {
            if (s.Profile == null) { Leave?.Invoke("ms-settings:network-wifi"); return; } joining = s.Profile; DrawSpots(); Do(QK.Wifis, () => dev.Join(s.Profile)); foreach (int ms in new[] { 1500, 4000 }) Later(ms, () => Load(QK.Wifis)); Later(9000, () => { joining = null; DrawSpots(); Load(QK.Wifis); Load(QK.Net); });
        }));
    }
    void DrawPals() {
        if (palRows == null) return; palRows.Children.Clear(); if (bt == null) return; if (!bt.On) { palRows.Children.Add(Say("Bluetooth is off.")); return; } if (bt.Pals.Count == 0) palRows.Children.Add(Say("No paired devices."));
        foreach (var p in bt.Pals) palRows.Children.Add(QuickUi.Row(p.Kind switch { "mouse" => "\uE962", "keyboard" => "\uE765", "controller" => "\uE7FC", "sound" => "\uE7F6", "phone" => "\uE8EA", _ => "\uE702" }, p.Name, p.Connected ? "Connected" : "Not connected", null, p.Connected, null));
    }
}
