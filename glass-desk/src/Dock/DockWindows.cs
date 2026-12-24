using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
namespace GlassDesk;

/// Glass that can be clicked without ever becoming the active window.
class DockGlass : GlassWindow {
    public bool Through;         // the mouse goes through it
    protected override void OnSourceInitialized(EventArgs e) { base.OnSourceInitialized(e); if (Through) Win.SetWindowLongW(Handle, -20, Win.GetWindowLongW(Handle, -20) | 0x20); HwndSource.FromHwnd(Handle).AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool done) => { if (m != 0x21) return 0; done = true; return 3; }); }
    public static Border Edge(UIElement e, double pad = 0) => new() { BorderBrush = Glass.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(pad), Child = e };
    /// Middle and bottom in screen pixels, kept inside the monitor. Gives the place.
    protected static (int x, int y, int w, int h) Above(FrameworkElement e, double mid, double bottom, Win.RECT mon, double scale) {
        e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); int w = (int)Math.Ceiling(e.DesiredSize.Width * scale), h = (int)Math.Ceiling(e.DesiredSize.Height * scale); return ((int)Math.Clamp(mid - w / 2.0, mon.L + 8, Math.Max(mon.L + 8, mon.R - w - 8)), (int)bottom - h, w, h);
    }
}

/// The dock of one monitor.
class DockBar : DockGlass {
    public readonly Win.RECT Mon, Strip; public readonly double Scale; public readonly DockFace Face; public bool Full; public IntPtr Peek; (int, int, int, int) at; bool asked;
    public DockBar(DockModule desk, Win.RECT mon, Win.RECT work, double scale) {
        Mon = mon; Scale = scale; Strip = mon; Strip.T = work.B < mon.B && work.B > mon.B - 200 ? work.B : mon.B - (int)(48 * scale); Face = new DockFace(desk); Content = Edge(Face); Face.Margin = new Thickness(-1);
        Face.Resized += () => { if (asked) return; asked = true; Dispatcher.BeginInvoke(DispatcherPriority.Render, () => { asked = false; Fit(); }); };
    }
    public double Room => Mon.W / Scale - 20;
    public void Fit() { int w = Math.Min((int)Math.Ceiling(Face.Wanted() * Scale), Mon.W - 8), h = (int)(DockFace.High * Scale); var p = (Mon.L + (Mon.W - w) / 2, Strip.T + (Strip.H - h) / 2, w, h); if (p == at) return; at = p; Place(p.Item1, p.Item2, w, h); }
    protected override void OnDpiChanged(DpiScale a, DpiScale b) { base.OnDpiChanged(a, b); at = default; Dispatcher.BeginInvoke(Fit); }
    /// Shown, unless something fills the monitor or the Windows taskbar has its turn.
    public void Sync() { bool want = !Full && Peek == 0; if (want == Open) return; if (want) { Fit(); Appear(0, Mon.B - Strip.T + 4, 380); } else Vanish(ms: 240); }
}

/// The small name above an icon. It glides along when the mouse goes to the next one.
class DockLabel : DockGlass {
    readonly TextBlock text = Glass.Words("", 12.5); readonly DispatcherTimer show = new() { Interval = TimeSpan.FromMilliseconds(110) }, hide = new() { Interval = TimeSpan.FromMilliseconds(90) }; DockItem on; Action go; (int x, int y, int w, int h) a, b;
    static readonly DependencyProperty Glide = DependencyProperty.Register("Glide", typeof(double), typeof(DockLabel), new PropertyMetadata(1.0, (o, e) => ((DockLabel)o).Between((double)e.NewValue)));
    readonly FrameworkElement face;
    public static FrameworkElement Face(TextBlock t) { t.MaxWidth = 340; t.VerticalAlignment = VerticalAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; t.TextWrapping = TextWrapping.NoWrap; return Edge(new Border { Padding = new Thickness(11, 5, 11, 6), Child = t }); }
    public DockLabel() { Through = true; Content = face = Face(text); show.Tick += (_, _) => { show.Stop(); go?.Invoke(); }; hide.Tick += (_, _) => { hide.Stop(); on = null; Vanish(); }; }
    public void Over(DockItem i, string words, DockBar bar) {
        on = i; hide.Stop(); go = () => {
            if (on != i || PresentationSource.FromVisual(i) == null) return; text.Text = words; var r = DockFace.OnScreen(i); var p = Above(face, r.X + r.Width / 2, bar.Strip.T - 6 * bar.Scale, bar.Mon, bar.Scale);
            if (Open && p.y == b.y) { a = Now; b = p; BeginAnimation(Glide, null); BeginAnimation(Glide, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = new System.Windows.Media.Animation.QuinticEase() }); } else { BeginAnimation(Glide, null); a = b = Now = p; Place(p.x, p.y, p.w, p.h); Appear(0, 6, 200); }
        };
        show.Stop(); if (Open) go(); else show.Start();
    }
    (int x, int y, int w, int h) Now;
    void Between(double q) { int M(int s, int e) => (int)Math.Round(s + (e - s) * q); var n = (M(a.x, b.x), b.y, M(a.w, b.w), b.h); if (n == Now || !Open) return; Now = n; Place(n.Item1, n.Item2, n.Item3, n.Item4); }
    public void Off(DockItem i = null) { if (i != null && i != on) return; show.Stop(); if (i == null) { on = null; hide.Stop(); Vanish(); } else hide.Start(); }
}

/// Small menu or list of windows above an icon. As it never gets the focus, it looks itself for clicks outside and for Esc, only while it is open.
class DockPop : DockGlass {
    public DockItem For; public Action Gone; readonly DispatcherTimer look = new() { Interval = TimeSpan.FromMilliseconds(30) }; bool down; (int x, int y, int w, int h) at;
    public DockPop() { look.Tick += (_, _) => { bool d = Keys.Held(1) || Keys.Held(2) || Keys.Held(4), press = d && !down; down = d; if (Keys.Held(0x1B) || press && Win.GetCursorPos(out var p) && !(p.X >= at.x && p.X < at.x + at.w && p.Y >= at.y && p.Y < at.y + at.h)) Shut(); }; }
    public void Show(DockItem i, FrameworkElement face, DockBar bar) { For = i; Show(DockFace.OnScreen(i), face, bar, true); }
    public void Show(Rect r, FrameworkElement face, DockBar bar, bool item = false) { if (!item) For = null; Content = face; face.ClearValue(WidthProperty); at = Above(face, r.X + r.Width / 2, bar.Strip.T - 6 * bar.Scale, bar.Mon, bar.Scale); Place(at.x, at.y, at.w, at.h); down = true; look.Start(); Appear(0, 10, 220); }
    public void Shut() { if (!Open) return; look.Stop(); Vanish(); Gone?.Invoke(); }

    public static FrameworkElement Rows(params UIElement[] rows) { var s = new StackPanel(); foreach (var r in rows) s.Children.Add(r); return Edge(s, 5); }
    public static UIElement Row(string glyph, string words, Action act) {
        var g = Glass.Glyph(glyph, 14); g.Width = 20; var t = Glass.Words(words); t.Margin = new Thickness(9, 0, 14, 1); t.VerticalAlignment = VerticalAlignment.Center;
        var b = Glass.Plain(new StackPanel { Orientation = Orientation.Horizontal, Children = { g, t } }, 6, Brushes.Transparent); b.Height = 32; b.MinWidth = 180; b.Padding = new Thickness(8, 0, 8, 0); b.Click += (_, _) => act(); return b;
    }
    public static UIElement Line() => new Border { Height = 1, Background = Glass.Pane, Margin = new Thickness(8, 4, 8, 4) };
    /// A window with its title. The cross closes only this one.
    public static UIElement Entry(string words, bool active, Action go, Action close) {
        var t = Glass.Words(words, 13, active); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(10, 0, 8, 1); t.MaxWidth = 300; var g = new Grid { Height = 34 }; g.ColumnDefinitions.Add(new()); g.ColumnDefinitions.Add(new() { Width = new GridLength(34) });
        var light = new Border { Width = 3, Height = 14, CornerRadius = new CornerRadius(1.5), Background = active ? Glass.White : Glass.Faint, VerticalAlignment = VerticalAlignment.Center }; var b = Glass.Plain(new StackPanel { Orientation = Orientation.Horizontal, Children = { light, t } }, 6, active ? Glass.Pane : Brushes.Transparent); b.Padding = new Thickness(8, 0, 4, 0); b.MinWidth = 200; b.Click += (_, _) => go(); g.Children.Add(b);
        var x = Glass.Plain(Glass.Glyph("\uE8BB", 9), 6, Brushes.Transparent); x.Margin = new Thickness(2, 3, 2, 3); System.Windows.Automation.AutomationProperties.SetName(x, "Close"); x.Click += (_, _) => close(); Grid.SetColumn(x, 1); g.Children.Add(x); return g;
    }
}
