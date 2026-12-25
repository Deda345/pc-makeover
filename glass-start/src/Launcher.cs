using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace GlassStart;

class Launcher : Window {
    static SolidColorBrush B(string c) { var b = (SolidColorBrush)new BrushConverter().ConvertFromString(c); b.Freeze(); return b; }
    static readonly Brush White = B("#FFFFFF"), Soft = B("#C8FFFFFF"), Glass = B("#24FFFFFF"), Hover = B("#40FFFFFF"), Line = B("#3CFFFFFF"), Clear = Brushes.Transparent, Red = B("#D9C0392B"), Dark = B("#66101A28");
    static readonly FontFamily Text = new("Segoe UI Variable Text, Segoe UI"), Big = new("Segoe UI Variable Display, Segoe UI"), Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public readonly Grid Root = new() { ClipToBounds = true };
    readonly Image back = new() { Stretch = Stretch.UniformToFill };
    Border finder; readonly Viewbox backBox; readonly Grid stage = new(), veil = new();
    readonly TextBlock clock = new() { FontFamily = Big, FontSize = 46, FontWeight = FontWeights.SemiBold, Foreground = White }, date = new() { FontSize = 16, Foreground = Soft, Margin = new Thickness(2, -4, 0, 0) };
    readonly TextBox box = new() { Background = Clear, BorderThickness = new Thickness(0), Foreground = White, CaretBrush = White, FontSize = 18, VerticalContentAlignment = VerticalAlignment.Center, FocusVisualStyle = null };
    readonly TextBlock hint = new() { Text = "Search apps, games and files", Foreground = Soft, FontSize = 18, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, Margin = new Thickness(3, 0, 0, 0) };
    readonly TextBlock note = new() { Foreground = White, FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center };
    readonly ScrollViewer page = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false, PanningMode = PanningMode.VerticalOnly };
    readonly StackPanel tabs = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
    readonly DispatcherTimer tick = new() { Interval = TimeSpan.FromSeconds(1) }, wait = new() { Interval = TimeSpan.FromMilliseconds(160) };
    readonly List<(Border row, Item item)> results = []; readonly List<Button> power = []; readonly List<(UIElement e, ScaleTransform size, TranslateTransform move)> parts = [];
    string view = "Home"; int chosen, search; DateTime loaded = DateTime.MinValue; bool closing, menuOpen;

    public Launcher() {
        Title = "Glass Start"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; AllowsTransparency = true; Background = Clear; FontFamily = Text; Foreground = White; UseLayoutRounding = true;
        System.Windows.Documents.TextElement.SetFontFamily(Root, Text); System.Windows.Documents.TextElement.SetForeground(Root, White);
        backBox = new Viewbox { Stretch = Stretch.UniformToFill, Child = new Grid { Width = 480, Height = 270, ClipToBounds = true, Children = { back } } };
        veil.Children.Add(backBox); veil.Children.Add(new Border { Background = B("#8A0E1826") }); Root.Children.Add(veil); Root.Children.Add(stage);
        stage.Margin = new Thickness(110, 64, 110, 40); stage.Background = Clear;
        foreach (var h in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) stage.RowDefinitions.Add(new RowDefinition { Height = h });
        Put(TopRow(), 0); Put(tabs, 1); tabs.Margin = new Thickness(0, 34, 0, 22); Put(page, 2); Put(note, 3);
        Root.SizeChanged += (_, e) => { double w = e.NewSize.Width, side = w < 1500 ? 44 : 110; stage.Margin = new Thickness(side, e.NewSize.Height < 900 ? 32 : 64, side, e.NewSize.Height < 900 ? 20 : 40); finder.Width = Math.Clamp(w - 2 * side - 2 * 407, 220, 620); };     // smaller screens and laptops with 150% size
        box.TextChanged += (_, _) => { hint.Visibility = box.Text == "" ? Visibility.Visible : Visibility.Collapsed; note.Text = ""; Draw(); };
        wait.Tick += (_, _) => { wait.Stop(); FindFiles(); };
        tick.Tick += (_, _) => Time(); PreviewKeyDown += Keys; Deactivated += (_, _) => { if (!menuOpen) Shut(); };
        Root.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource is Grid or ScrollViewer or WrapPanel or StackPanel) Shut(); };
        Content = Root; Closing += (_, e) => { if (!Application.Current.Dispatcher.HasShutdownStarted) { e.Cancel = true; Shut(); } };
    }
    void Put(UIElement e, int row) {
        Grid.SetRow(e, row); stage.Children.Add(e); var z = new ScaleTransform(1, 1); var m = new TranslateTransform();
        e.RenderTransformOrigin = new Point(.5, .5); e.RenderTransform = new TransformGroup { Children = { z, m } }; parts.Add((e, z, m));
    }

    // ---------- opening and closing ----------
    public void Warm() { var h = new WindowInteropHelper(this).EnsureHandle(); Native.SetWindowLongW(h, -20, Native.GetWindowLongW(h, -20) | 0x80); loaded = DateTime.Now; foreach (var i in Library.Pinned()) Library.Icon(i, _ => { }); foreach (var g in Library.SortedGames().Take(30)) if (g.Cover == null) Library.Icon(g, _ => { }); else Cover(g.Cover); }
    public void Toggle() {
        if (IsVisible && !closing) { Shut(); return; }
        if (closing) { closing = false; Activate(); box.Focus(); Move(true); return; }     // pressed again while fading: glide back in
        Native.GetCursorPos(out var p); Appear(Native.Monitor(Native.MonitorFromPoint(p, 2)).Mon, true);
    }
    public void Appear(Native.RECT m, bool focus) {
        var h = new WindowInteropHelper(this).EnsureHandle(); Prepare(Native.Backdrop(m, 480, 270), "Home"); Rest(false);
        ShowActivated = focus; Native.SetWindowPos(h, -1, m.L, m.T, m.R - m.L, m.B - m.T, 0x10); Show(); Native.SetWindowPos(h, -1, m.L, m.T, m.R - m.L, m.B - m.T, focus ? 0 : 0x10u);
        if (focus) { Native.SetForegroundWindow(h); Activate(); box.Focus(); Keyboard.Focus(box); }
        int seen = 0; EventHandler go = null; go = (_, _) => { if (++seen < 3) return; CompositionTarget.Rendering -= go; if (IsVisible && !closing) Move(true); }; CompositionTarget.Rendering += go;     // start once the pictures are drawn, so no frame is lost
        if (DateTime.Now - loaded > TimeSpan.FromMinutes(10)) { loaded = DateTime.Now; Library.Background(Library.Load); }
    }

    /// Everything at its start (hidden) or end (shown) position, without movement.
    void Rest(bool shown) {
        veil.BeginAnimation(OpacityProperty, null); veil.Opacity = shown ? 1 : 0;
        foreach (var (e, z, m) in parts) { e.BeginAnimation(OpacityProperty, null); z.BeginAnimation(ScaleTransform.ScaleXProperty, null); z.BeginAnimation(ScaleTransform.ScaleYProperty, null); m.BeginAnimation(TranslateTransform.YProperty, null); e.Opacity = shown ? 1 : 0; z.ScaleX = z.ScaleY = shown ? 1 : .965; m.Y = shown ? 0 : 14; if (Cached) e.CacheMode = shown ? null : new BitmapCache(); }
    }
    const bool Cached = false;      // caching made the parts stutter when they settle
    int turn;
    /// Opening: the desktop blurs while the parts glide up into place, one just after the other. Closing: the same, quicker and together.
    void Move(bool open) {
        int me = ++turn; var glide = new QuinticEase { EasingMode = EasingMode.EaseOut }; var fade = new SineEase { EasingMode = open ? EasingMode.EaseOut : EasingMode.EaseInOut };
        DoubleAnimation A(double to, double ms, IEasingFunction f, double wait = 0) => new(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = f, BeginTime = TimeSpan.FromMilliseconds(wait) };
        for (int k = 0; k < parts.Count; k++) {
            var (e, z, m) = parts[k]; if (Cached) e.CacheMode ??= new BitmapCache(); double w = open ? 30 + k * 28 : 0, d = open ? 420 : 170; IEasingFunction f = open ? glide : fade;
            e.BeginAnimation(OpacityProperty, A(open ? 1 : 0, open ? 220 : 130, fade, w)); m.BeginAnimation(TranslateTransform.YProperty, A(open ? 0 : 8, d, f, w));
            foreach (var x in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) z.BeginAnimation(x, A(open ? 1 : .98, d, f, w));
        }
        var v = A(open ? 1 : 0, open ? 260 : 190, fade, open ? 0 : 20); if (!open) v.Completed += (_, _) => { if (me == turn && closing) Gone(); };
        veil.BeginAnimation(OpacityProperty, v);
        if (open) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) }; t.Tick += (_, _) => { t.Stop(); if (me == turn && !closing) Rest(true); }; t.Start(); }
    }
    /// Blurs the small copy of the desktop once, so nothing has to be blurred while things move.
    static BitmapSource Soften(BitmapSource b) {
        if (b.PixelWidth > 480) b = new TransformedBitmap(b, new ScaleTransform(480.0 / b.PixelWidth, 480.0 / b.PixelWidth)); b = new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0);
        int w = b.PixelWidth, h = b.PixelHeight, r = 5; var p = new byte[w * h * 4]; b.CopyPixels(p, w * 4, 0); var q = new byte[p.Length];
        void Pass(byte[] from, byte[] to, int lines, int length, int line, int step) {
            for (int y = 0; y < lines; y++) for (int c = 0; c < 3; c++) {
                int At(int x) => from[y * line + Math.Clamp(x, 0, length - 1) * step + c]; int sum = 0; for (int x = -r; x <= r; x++) sum += At(x);
                for (int x = 0; x < length; x++) { to[y * line + x * step + c] = (byte)(sum / (2 * r + 1)); sum += At(x + r + 1) - At(x - r); }
            }
        }
        for (int k = 0; k < 3; k++) { Pass(p, q, h, w, w * 4, 4); Pass(q, p, w, h, 4, w * 4); }
        var o = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, p, w * 4); o.Freeze(); return o;
    }
    public void Prepare(BitmapSource b, string v) { back.Source = Soften(b); view = v; box.Text = ""; note.Text = ""; Calm(); Time(); tick.Start(); Draw(); }
    public void Type(string s) { box.Text = s; wait.Stop(); FindFiles(); }
    public void Shut() { if (closing || !IsVisible) return; closing = true; wait.Stop(); Move(false); }
    void Gone() { Hide(); closing = false; tick.Stop(); wait.Stop(); back.Source = null; page.Content = null; results.Clear(); }
    void Time() { var n = DateTime.Now; clock.Text = n.ToString("HH:mm"); date.Text = n.ToString("dddd d MMMM", System.Globalization.CultureInfo.GetCultureInfo("en-GB")); }
    void Go(Item i) { var err = Library.Open(i); if (err == null) Shut(); else note.Text = "Could not open " + i.Name + ". " + err; }

    // ---------- top row ----------
    UIElement TopRow() {
        var g = new Grid(); for (int i = 0; i < 3; i++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 1 ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
        g.Children.Add(new StackPanel { Children = { clock, date } });
        var inner = new DockPanel { Margin = new Thickness(20, 0, 20, 0) }; var ic = Glyph("\uE721", 18); ic.Margin = new Thickness(0, 0, 12, 0); inner.Children.Add(ic); inner.Children.Add(new Grid { Children = { hint, box } });
        var s = finder = new Border { Width = 620, Height = 58, CornerRadius = new CornerRadius(29), Background = Glass, BorderBrush = Line, BorderThickness = new Thickness(1), Child = inner, VerticalAlignment = VerticalAlignment.Top }; Grid.SetColumn(s, 1); g.Children.Add(s);
        var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 6, 0, 0) }; Grid.SetColumn(p, 2); g.Children.Add(p);
        p.Children.Add(Round("\uE713", "Settings", () => { Run("explorer.exe", "ms-settings:"); }));
        p.Children.Add(Round("\uE80A", "Normal Windows Start menu", () => Native.SendInput(4, [K(0x11, 0), K(0x1B, 0), K(0x1B, 2), K(0x11, 2)], 40)));
        p.Children.Add(Round("\uE72E", "Lock", () => Rest(Away.Lock))); p.Children.Add(Round("\uE708", "Sleep", () => Rest(Away.Sleep)));
        if (Native.IsPwrHibernateAllowed()) p.Children.Add(Round("\u2744", "Hibernate", () => Rest(Away.Hibernate)));
        p.Children.Add(Round("\uE777", "Restart", () => Leave("/r /t 0"), true)); p.Children.Add(Round("\uE7E8", "Shut down", () => Leave("/s /t 0"), true));
        return g;
    }
    void Rest(Away how) { if (Bye != null) Bye.Rest(how); else Goodbye.Real(how); }
    public Goodbye Bye; void Leave(string how) { if (Bye != null) Bye.Then(how); else Run("shutdown.exe", how); }
    static Native.INPUT K(ushort vk, uint f) => new() { Type = 1, Vk = vk, Flags = f };
    static void Run(string f, string a) => Process.Start(new ProcessStartInfo(f, a) { UseShellExecute = false, CreateNoWindow = true });
    static TextBlock Glyph(string g, double s) => new() { Text = g, FontFamily = g[0] < 0xE000 ? new FontFamily("Segoe UI Symbol") : Icons, FontSize = s, Foreground = White, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    Button Round(string glyph, string name, Action act, bool twice = false) {
        var b = Plain(Glyph(glyph, 17), 23, Glass); b.Width = b.Height = 46; b.Margin = new Thickness(10, 0, 0, 0); b.ToolTip = name; System.Windows.Automation.AutomationProperties.SetName(b, name);
        b.Click += (_, _) => { if (twice && b.Tag == null) { Calm(); b.Tag = true; b.Background = Red; note.Text = "Click again to " + name.ToLowerInvariant(); return; } Shut(); act(); };
        if (twice) power.Add(b); return b;
    }
    void Calm() { foreach (var b in power) { b.Tag = null; b.Background = Glass; } }

    /// A button with no Windows look, only rounded glass that lights up.
    static Button Plain(UIElement content, double radius, Brush bg) {
        var f = new FrameworkElementFactory(typeof(Border), "b"); f.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius)); f.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        f.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent }); f.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var t = new ControlTemplate(typeof(Button)) { VisualTree = f }; var h = new Trigger { Property = IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BackgroundProperty, Hover, "b")); t.Triggers.Add(h);
        return new Button { Template = t, Content = content, Background = bg, Focusable = false, Cursor = Cursors.Hand };
    }

    // ---------- pages ----------
    void Draw() {
        results.Clear(); chosen = 0; search++; tabs.Children.Clear(); wait.Stop();
        foreach (var v in new[] { "Home", "Games", "Apps" }) {
            var on = v == view && box.Text == ""; var b = Plain(new TextBlock { Text = v, FontSize = 15, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, Foreground = on ? White : Soft }, 18, on ? Hover : Clear);
            b.Padding = new Thickness(20, 7, 20, 8); b.Margin = new Thickness(3, 0, 3, 0); b.Click += (_, _) => { view = v; if (box.Text != "") box.Text = ""; else Draw(); box.Focus(); }; tabs.Children.Add(b);
        }
        var s = new StackPanel(); page.ScrollToTop();
        if (box.Text.Trim() != "") { Results(s, Library.Find(box.Text), "Apps and games"); wait.Start(); }
        else if (view == "Games") { s.Children.Add(Tiles(Library.SortedGames())); if (Library.Launchers.Count > 0) { s.Children.Add(Head("Launchers")); s.Children.Add(AppGrid(Library.Launchers)); } if (Library.Games.Count + Library.Launchers.Count == 0) s.Children.Add(new TextBlock { Text = "No games found yet. Games from Steam and Epic show up here by themselves.\nFor others, make a folder called Games on your desktop and put their shortcuts in it.", TextAlignment = TextAlignment.Center, Foreground = Soft, FontSize = 17, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 60, 0, 0) }); }
        else if (view == "Apps") s.Children.Add(AppGrid(Library.Apps));
        else { if (Library.SortedGames().Count > 0) { s.Children.Add(Head("Games")); s.Children.Add(Tiles([.. Library.SortedGames().Take(10)])); } s.Children.Add(Head("Apps")); s.Children.Add(AppGrid(Library.Pinned())); }
        page.Content = s;
    }
    static TextBlock Head(string t) => new() { Text = t, FontFamily = Big, FontSize = 21, FontWeight = FontWeights.SemiBold, Foreground = White, Margin = new Thickness(10, 14, 0, 12) };
    static WrapPanel Wrap() => new() { HorizontalAlignment = HorizontalAlignment.Center, Background = Clear };

    static readonly Dictionary<string, BitmapSource> covers = [];
    static BitmapSource Cover(string f) {
        if (covers.TryGetValue(f, out var c)) return c;
        try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(f); b.EndInit(); b.Freeze(); return covers[f] = b; } catch { return null; }
    }
    WrapPanel Tiles(List<Item> items) {
        var w = Wrap();
        foreach (var i in items) {
            var face = new Grid(); var pic = i.Cover == null ? null : Cover(i.Cover); var card = new Border { Width = 146, Height = 206, CornerRadius = new CornerRadius(14), Background = Glass, Child = face, BorderBrush = Line, BorderThickness = new Thickness(1) };
            if (pic != null && pic.PixelHeight > pic.PixelWidth) card.Background = new ImageBrush(pic) { Stretch = Stretch.UniformToFill };
            else if (pic != null) { card.Background = new ImageBrush(pic) { Stretch = Stretch.UniformToFill }; face.Children.Add(new Border { Background = B("#A0101A28"), CornerRadius = new CornerRadius(13) }); face.Children.Add(new Image { Source = pic, VerticalAlignment = VerticalAlignment.Center }); }
            else { var im = new Image { Width = 72, Height = 72 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); face.Children.Add(im); if (i.Icon == "") face.Children.Add(Glyph("\uE7FC", 54)); else Library.Icon(i, x => im.Source = x); }
            RenderOptions.SetBitmapScalingMode(card, BitmapScalingMode.HighQuality);
            var t = Label(i.Name, 146); var b = Plain(new StackPanel { Children = { card, t } }, 18, Clear); b.Padding = new Thickness(8); b.Margin = new Thickness(2); b.ToolTip = i.Name; b.Click += (_, _) => Go(i); Menu(b, i); w.Children.Add(b);
        }
        return w;
    }
    static TextBlock Label(string n, double w) => new() { Text = n, Width = w, FontSize = 13, Foreground = White, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 8, 0, 0) };
    WrapPanel AppGrid(List<Item> items) {
        var w = Wrap();
        foreach (var i in items) {
            var im = new Image { Width = 44, Height = 44 }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); Library.Icon(i, x => im.Source = x);
            var tile = new Border { Width = 76, Height = 76, CornerRadius = new CornerRadius(20), Background = Glass, BorderBrush = Line, BorderThickness = new Thickness(1), Child = im, HorizontalAlignment = HorizontalAlignment.Center };
            var b = Plain(new StackPanel { Children = { tile, Label(i.Name, 112) } }, 18, Clear); b.Padding = new Thickness(8, 10, 8, 10); b.Margin = new Thickness(36 / 4.0, 2, 36 / 4.0, 2); b.ToolTip = i.Name; b.Click += (_, _) => Go(i); Menu(b, i); w.Children.Add(b);
        }
        return w;
    }
    void Menu(Button b, Item i) {
        b.ContextMenuOpening += (_, e) => { e.Handled = true; var m = new ContextMenu { PlacementTarget = b }; void Add(string t, Action a) { var x = new MenuItem { Header = t }; x.Click += (_, _) => { a(); Library.Save(); Draw(); }; m.Items.Add(x); }
            if (i.Kind == "app") { if (Library.P.PinnedApps.Contains(i.Name)) Add("Remove from Home", () => Library.P.PinnedApps.Remove(i.Name)); else Add("Add to Home", () => Library.P.PinnedApps.Add(i.Name)); }
            else { if (i.Kind == "game") { Add("Move to the front", () => Library.P.Opened[i.Key] = Library.P.Opened.Values.DefaultIfEmpty(0).Max() + 1); Add("Hide from this menu", () => Library.P.Hidden.Add(i.Key)); } if (!i.Path.Contains("://")) Add("Show in folder", () => Run("explorer.exe", "/select,\"" + i.Path + "\"")); }
            menuOpen = true; m.Closed += (_, _) => { menuOpen = false; if (!IsActive) Shut(); }; m.IsOpen = true; };
        b.ContextMenu = new ContextMenu();
    }

    // ---------- search ----------
    void Results(StackPanel s, List<Item> items, string head) {
        if (items.Count == 0) return; var h = Head(head); h.Width = 760; h.Margin = new Thickness(0, 14, 0, 8); s.Children.Add(h);
        foreach (var i in items) {
            var im = new Image { Width = 34, Height = 34, Margin = new Thickness(0, 0, 16, 0) }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); Library.Icon(i, x => im.Source = x);
            var kind = i.Kind == "file" ? System.IO.Path.GetDirectoryName(i.Path).Replace(Library.User + "\\", "") : i.Kind == "game" ? "Game" : i.Kind == "launcher" ? "Launcher" : "App"; var d = new DockPanel(); DockPanel.SetDock(im, Dock.Left); d.Children.Add(im);
            var k = new TextBlock { Text = kind, Foreground = Soft, FontSize = 13, MaxWidth = 300, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) }; DockPanel.SetDock(k, Dock.Right); d.Children.Add(k);
            d.Children.Add(new TextBlock { Text = i.Name, FontSize = 16, Foreground = White, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var r = new Border { Width = 760, Height = 54, CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 0, 16, 0), Child = d, Background = Clear, Cursor = Cursors.Hand, Margin = new Thickness(0, 1, 0, 1) }; int n = results.Count;
            r.MouseEnter += (_, _) => Choose(n); r.MouseLeftButtonUp += (_, _) => Go(i); results.Add((r, i)); s.Children.Add(r);
        }
        Choose(chosen);
    }
    void Choose(int n) { if (results.Count == 0) return; chosen = Math.Clamp(n, 0, results.Count - 1); for (int k = 0; k < results.Count; k++) results[k].row.Background = k == chosen ? Hover : Clear; results[chosen].row.BringIntoView(); }
    void FindFiles() {
        int id = search; var q = box.Text;
        Task.Run(() => Library.Files(q)).ContinueWith(t => { if (id != search || page.Content is not StackPanel s) return; Results(s, t.Result, "Files"); if (results.Count == 0) s.Children.Add(new TextBlock { Text = "Nothing found for \"" + q.Trim() + "\"", Foreground = Soft, FontSize = 17, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 60, 0, 0) }); }, TaskScheduler.FromCurrentSynchronizationContext());
    }
    void Keys(object o, KeyEventArgs e) {
        if (closing) { e.Handled = true; return; }
        if (e.Key == Key.Escape) { if (box.Text != "") box.Text = ""; else Shut(); }
        else if (e.Key == Key.Down) Choose(chosen + 1); else if (e.Key == Key.Up) Choose(chosen - 1);
        else if (e.Key == Key.Enter) { if (results.Count > 0) Go(results[chosen].item); }
        else if (e.Key == Key.Tab) { view = view == "Home" ? "Games" : view == "Games" ? "Apps" : "Home"; if (box.Text != "") box.Text = ""; else Draw(); }
        else { if (!box.IsKeyboardFocused) box.Focus(); return; }
        e.Handled = true;
    }
}
