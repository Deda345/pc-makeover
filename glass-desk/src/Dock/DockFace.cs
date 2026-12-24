using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
namespace GlassDesk;

/// Everything you see on one dock. Knows nothing about windows on the screen, so it can also be drawn into a picture.
class DockFace : Panel {
    public const double High = 42, Cell = 42;
    readonly DockModule desk; readonly StackPanel row = new() { Orientation = Orientation.Horizontal }, pins = new() { Orientation = Orientation.Horizontal }, others = new() { Orientation = Orientation.Horizontal };
    readonly Dictionary<string, DockItem> items = []; readonly Rectangle line = Divider(); readonly TextBlock time = Glass.Words("", 13, true), date = Glass.Words("", 10.5, false, Glass.Soft), net = Glass.Glyph("", 15), vol = Glass.Glyph("", 15), bell = Glass.Glyph("\uEA8F", 15), count = Glass.Words("", 9, true, Glass.B("#FF0E1826")), arcs = Glass.Glyph("\uE701", 15);
    readonly Border badge; double wide; bool filled; (List<DockApp> pins, List<DockApp> others)? later;
    public event Action Resized; public DockItem Dragged;

    public DockFace(DockModule desk) {
        this.desk = desk; Background = Brushes.Transparent; Children.Add(row); row.Height = High; row.Margin = new Thickness(5, 0, 5, 0);
        row.Children.Add(StartButton()); row.Children.Add(pins); row.Children.Add(line); row.Children.Add(others); row.Children.Add(Divider()); line.Visibility = Visibility.Collapsed;
        row.Children.Add(Flat(Glass.Glyph("\uE70E", 11), 28, "Show the Windows taskbar", _ => desk.PeekFrom(this)));
        row.Children.Add(Flat(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { new Grid { Children = { arcs, net } }, new Border { Width = 9 }, vol } }, 58, "Network and sound", r => Hub.ToggleQuick?.Invoke(r)));
        time.HorizontalAlignment = date.HorizontalAlignment = HorizontalAlignment.Center; time.LineHeight = 16; time.LineStackingStrategy = date.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; date.LineHeight = 13;
        row.Children.Add(Flat(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { time, date } }, 74, "Clock and notifications", r => Hub.ToggleHistory?.Invoke(r)));
        badge = new Border { Background = Glass.Accent, CornerRadius = new CornerRadius(7), MinWidth = 14, Height = 14, Padding = new Thickness(3.5, 0, 3.5, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(18, 4, 0, 0), Child = count, Visibility = Visibility.Collapsed };
        count.TextTrimming = TextTrimming.None; arcs.Opacity = .32; count.HorizontalAlignment = HorizontalAlignment.Center; count.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(Flat(new Grid { Children = { bell, badge } }, 36, "Notifications", r => Hub.ToggleHistory?.Invoke(r)));
        Clock(DateTime.Now); Signs("\uE839", "\uE995"); Bell(Hub.UnreadCount, Settings.P.Quiet); PreviewMouseDown += (_, _) => desk.ClosePop();
    }
    static Rectangle Divider() => new() { Width = 1, Height = 20, Fill = Glass.Line, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
    // The content is always as wide as it wants and stays in the middle, while the window follows it one step later.
    protected override Size MeasureOverride(Size s) { row.Measure(new Size(double.PositiveInfinity, High)); double w = row.DesiredSize.Width; if (Math.Abs(w - wide) > .1) { wide = w; Resized?.Invoke(); } return new Size(Math.Min(w, s.Width), High); }
    protected override Size ArrangeOverride(Size s) { double w = row.DesiredSize.Width; row.Arrange(new Rect((s.Width - w) / 2, (s.Height - High) / 2, w, High)); return s; }
    public double Wanted() { row.Measure(new Size(double.PositiveInfinity, High)); return row.DesiredSize.Width; }

    Button Flat(UIElement content, double w, string name, Action<Rect> act) {
        var b = Glass.Plain(content, 9, Brushes.Transparent); b.Width = w; b.Height = 34; b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(1, 0, 1, 0); System.Windows.Automation.AutomationProperties.SetName(b, name);
        b.Click += (_, _) => act(OnScreen(b)); return b;
    }
    /// In screen pixels.
    public static Rect OnScreen(FrameworkElement e) => PresentationSource.FromVisual(e) == null ? new Rect() : new Rect(e.PointToScreen(new Point()), e.PointToScreen(new Point(e.ActualWidth, e.ActualHeight)));
    Button StartButton() {
        var g = new Grid { Width = 19, Height = 19, RenderTransformOrigin = new Point(.5, .5) }; var z = new ScaleTransform(1, 1); g.RenderTransform = z; var tint = new LinearGradientBrush(Colors.White, Glass.Accent.Color, 60); tint.Freeze();
        for (int k = 0; k < 4; k++) g.Children.Add(new Rectangle { Width = 8.5, Height = 8.5, RadiusX = 2.6, RadiusY = 2.6, Fill = k == 3 ? Glass.Accent : tint, HorizontalAlignment = k % 2 == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, VerticalAlignment = k < 2 ? VerticalAlignment.Top : VerticalAlignment.Bottom });
        var b = Flat(g, 40, "Menu", _ => Hub.OpenMenu()); void To(double s) { z.BeginAnimation(ScaleTransform.ScaleXProperty, Glass.Ease(s, 260)); z.BeginAnimation(ScaleTransform.ScaleYProperty, Glass.Ease(s, 260)); } b.MouseEnter += (_, _) => To(1.14); b.MouseLeave += (_, _) => To(1); return b;
    }

    static readonly CultureInfo en = CultureInfo.GetCultureInfo("en-GB");
    public void Clock(DateTime n) { var t = n.ToString("HH:mm", en); if (time.Text != t) { time.Text = t; date.Text = n.ToString("ddd d MMM", en); } }
    public void Signs(string n, string v) { net.Text = n; vol.Text = v; arcs.Visibility = n is "\uE872" or "\uE873" or "\uE874" ? Visibility.Visible : Visibility.Collapsed; }
    public void Bell(int n, bool quiet) { bell.Text = quiet ? "\uE7ED" : "\uEA8F"; bell.Opacity = quiet ? .6 : 1; count.Text = n > 9 ? "9+" : n.ToString(); badge.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed; badge.Opacity = quiet ? .6 : 1; }

    public void Fill((List<DockApp> pins, List<DockApp> others) a, double room = 1900) {
        if (Dragged != null) { later = a; return; }                                     // never move things away from under the mouse
        double cell = Math.Clamp((room - 340) / Math.Max(1, a.pins.Count + a.others.Count), 24, Cell); var gone = items.Keys.ToHashSet();
        foreach (var (panel, list) in new[] { (pins, a.pins), (others, a.others) }) {
            int at = 0; foreach (var app in list) {
                gone.Remove(app.Key); if (!items.TryGetValue(app.Key, out var i)) { items[app.Key] = i = new DockItem(desk, this, app); i.Grow(cell, filled); } else if (i.Cell != cell) i.Grow(cell, false);
                while (at < panel.Children.Count && ((DockItem)panel.Children[at]).Leaving) at++;
                if (at >= panel.Children.Count || panel.Children[at] != i) { panel.Children.Remove(i); panel.Children.Insert(Math.Min(at, panel.Children.Count), i); }
                at++; i.Set(app, filled);
            }
        }
        foreach (var k in gone) { var i = items[k]; items.Remove(k); i.Leave(() => ((Panel)i.Parent)?.Children.Remove(i)); }
        line.Visibility = a.pins.Count > 0 && a.others.Count > 0 ? Visibility.Visible : Visibility.Collapsed; filled = true;
    }
    public void States() { foreach (var i in items.Values) i.State(); }
    public DockItem Item(string key) => items.GetValueOrDefault(key);
    public IEnumerable<DockItem> All => items.Values;

    // ---------- dragging a pin: its neighbours make room, the new order is kept when it is let go ----------
    int from, to;
    public void DragStart(DockItem i) { Dragged = i; from = to = Order().IndexOf(i); Panel.SetZIndex(i, 5); }
    List<DockItem> Order() => [.. pins.Children.Cast<DockItem>().Where(x => !x.Leaving)];
    public double DragTo(double dx) {
        var l = Order(); double cell = Dragged.Cell; dx = Math.Clamp(dx, -from * cell - 6, (l.Count - 1 - from) * cell + 6); int now = Math.Clamp(from + (int)Math.Round(dx / cell), 0, l.Count - 1);
        if (now != to) { to = now; for (int k = 0; k < l.Count; k++) if (l[k] != Dragged) l[k].Slide(k > from && k <= to ? -cell : k < from && k >= to ? cell : 0); } return dx;
    }
    public void DragEnd(double dx, bool keep) {
        var i = Dragged; if (i == null) return; Dragged = null; Panel.SetZIndex(i, 0); int a = from, b = to;
        if (!keep || a == b) { foreach (var x in Order()) x.Slide(0); } else { foreach (var x in Order()) x.Rest(0); pins.Children.Remove(i); pins.Children.Insert(Math.Min(b, pins.Children.Count), i); i.Rest(dx - (b - a) * i.Cell); i.Slide(0); }
        var l = later; later = null; if (keep && a != b) desk.MovePin(i.App.Pin, b); else if (l is { } v) Fill(v);
    }
}

/// One app: icon, light below it, glow, movement and mouse.
class DockItem : Grid {
    public DockApp App; public double Cell; public bool Leaving; readonly DockModule desk; readonly DockFace face;
    readonly Border plate = new() { CornerRadius = new CornerRadius(9), Background = Glass.Hover, Margin = new Thickness(1, 4, 1, 4), Opacity = 0 }, glow = new() { CornerRadius = new CornerRadius(9), Margin = new Thickness(1, 4, 1, 4), Opacity = 0, BorderThickness = new Thickness(1), BorderBrush = Glass.B("#90FF7A66"), Background = Warm() };
    readonly Border bar = new() { Height = 3, Width = 5, CornerRadius = new CornerRadius(1.5), Background = Glass.White, Opacity = 0 }, dot = new() { Height = 3, Width = 5, CornerRadius = new CornerRadius(1.5), Background = Glass.White, Margin = new Thickness(3, 0, 0, 0), Visibility = Visibility.Collapsed };
    readonly Image pic = new() { Width = 26, Height = 26, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; readonly TextBlock none = Glass.Glyph("\uECAA", 20);
    readonly ScaleTransform size = new(1, 1); readonly TranslateTransform hop = new(), shift = new(); bool pressed, flashing, hot; double pressX, dragX; long bounced;
    static Brush Warm() { var b = new RadialGradientBrush(Color.FromArgb(0xB0, 0xFF, 0x5A, 0x48), Color.FromArgb(0x38, 0xFF, 0x5A, 0x48)); b.Freeze(); return b; }

    public DockItem(DockModule desk, DockFace face, DockApp app) {
        this.desk = desk; this.face = face; App = app; Background = Brushes.Transparent; Height = DockFace.High; Cursor = Cursors.Hand; RenderTransform = shift; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); UseLayoutRounding = false;
        var art = new Grid { Margin = new Thickness(0, 0, 0, 3), RenderTransformOrigin = new Point(.5, .5), RenderTransform = new TransformGroup { Children = { size, hop } }, Children = { none, pic } };
        var lights = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 1.5), Children = { bar, dot } };
        Children.Add(plate); Children.Add(glow); Children.Add(art); Children.Add(lights);
        MouseEnter += (_, _) => Hot(true); MouseLeave += (_, _) => Hot(false); LostMouseCapture += (_, _) => { if (pressed) Release(false); };
        MouseLeftButtonDown += (_, e) => { pressed = true; pressX = e.GetPosition(face).X; Size(.92, 120); CaptureMouse(); }; MouseMove += Moved;
        MouseLeftButtonUp += (_, _) => { if (!pressed) return; bool drag = face.Dragged == this, over = IsMouseOver; Release(true); if (!drag && over) desk.Click(this); };
        MouseRightButtonUp += (_, _) => desk.Menu(this); MouseUp += (_, e) => { if (e.ChangedButton == MouseButton.Middle) desk.OpenNew(App); };
    }
    void Moved(object o, MouseEventArgs e) { if (!pressed) return; double dx = e.GetPosition(face).X - pressX; if (face.Dragged == null && App.Pin != null && Math.Abs(dx) > 7) { face.DragStart(this); desk.HideLabel(); Size(1.18, 160); } if (face.Dragged == this) { dragX = face.DragTo(dx); Rest(dragX); } }
    void Release(bool keep) { pressed = false; if (IsMouseCaptured) ReleaseMouseCapture(); if (face.Dragged == this) face.DragEnd(dragX, keep); Size(hot ? 1.18 : 1, 220); }
    public void Slide(double x) => shift.BeginAnimation(TranslateTransform.XProperty, Glass.Ease(x, 240));
    public void Rest(double x) { shift.BeginAnimation(TranslateTransform.XProperty, null); shift.X = x; }

    void Size(double s, double ms) { size.BeginAnimation(ScaleTransform.ScaleXProperty, Glass.Ease(s, ms)); size.BeginAnimation(ScaleTransform.ScaleYProperty, Glass.Ease(s, ms)); }
    /// For pictures: everything at its end at once.
    public void Freeze(bool hot) { this.hot = hot; State(); foreach (var e in new UIElement[] { plate, glow, bar, this, pic }) { double o = Aim(e); e.BeginAnimation(OpacityProperty, null); e.Opacity = o; } bar.BeginAnimation(WidthProperty, null); bar.Width = Active ? 16 : 5; size.ScaleX = size.ScaleY = hot ? 1.18 : 1; }
    void Hot(bool on) { hot = on; if (!pressed) Size(on ? 1.18 : 1, 260); Fade(plate, 180); if (on && face.Dragged == null) desk.ShowLabel(this); else if (!on) desk.HideLabel(this); }
    bool Active => desk.IsActive(App);
    double Aim(UIElement e) => e == plate ? hot ? 1 : Active ? .45 : 0 : e == glow ? flashing ? 1 : 0 : e == bar ? App.Wins.Count == 0 ? 0 : Active ? 1 : .6 : 1;
    void Fade(UIElement e, double ms) => e.BeginAnimation(OpacityProperty, Glass.Ease(Aim(e), ms));
    public void State() {
        bool a = Active, f = desk.IsFlashing(App); Fade(bar, 200); Fade(plate, 200); bar.BeginAnimation(WidthProperty, Glass.Ease(a ? 16 : 5, 240)); dot.Visibility = App.Wins.Count > 1 ? Visibility.Visible : Visibility.Collapsed; dot.Opacity = a ? .8 : .6;
        if (f == flashing) return; flashing = f; if (!f) { Fade(glow, 300); return; }
        // Three slow breaths, then it simply stays lit: an endless animation would keep the graphics card awake.
        var k = new DoubleAnimationUsingKeyFrames(); for (int n = 0; n < 6; n++) k.KeyFrames.Add(new EasingDoubleKeyFrame(n % 2 == 0 ? 1 : .35, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(350 * (n + 1))), new SineEase { EasingMode = EasingMode.EaseInOut })); k.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(2500)))); glow.BeginAnimation(OpacityProperty, k);
    }
    public void Set(DockApp a, bool lively) {
        bool started = App.Wins.Count == 0 && a.Wins.Count > 0; App = a; var i = desk.Icon(a); if (pic.Source != i) { pic.Source = i; if (i != null && lively) { pic.Opacity = 0; pic.BeginAnimation(OpacityProperty, Glass.Ease(1, 200)); } } none.Visibility = i == null && desk.IconTried(a) ? Visibility.Visible : Visibility.Collapsed;
        System.Windows.Automation.AutomationProperties.SetName(this, desk.Title(a)); State(); if (started && lively) Bounce();
    }
    public void Bounce() {
        if (Environment.TickCount64 - bounced < 6000) return; bounced = Environment.TickCount64;     // once when clicked is enough, not again when the window arrives
        var k = new DoubleAnimationUsingKeyFrames(); foreach (var (y, t, up) in new[] { (-7.0, 160, true), (0, 330, false), (-3, 450, true), (0, 580, false) }) k.KeyFrames.Add(new EasingDoubleKeyFrame(y, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(t)), new QuadraticEase { EasingMode = up ? EasingMode.EaseOut : EasingMode.EaseIn })); hop.BeginAnimation(TranslateTransform.YProperty, k);
    }
    public void Grow(double cell, bool lively) { Cell = cell; pic.Width = pic.Height = Math.Min(26, cell - 6); if (!lively) { BeginAnimation(WidthProperty, null); Width = cell; return; } Width = 0; Opacity = 0; BeginAnimation(WidthProperty, Glass.Ease(cell, 300)); BeginAnimation(OpacityProperty, Glass.Ease(1, 300)); }
    public void Leave(Action done) { Leaving = true; IsHitTestVisible = false; if (hot) desk.HideLabel(this); var a = Glass.Ease(0, 220); a.Completed += (_, _) => done(); BeginAnimation(OpacityProperty, Glass.Ease(0, 140)); BeginAnimation(WidthProperty, a); }
}
