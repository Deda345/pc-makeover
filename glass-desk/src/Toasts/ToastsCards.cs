using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
namespace GlassDesk;

/// Pieces that the cards and the list share.
static class ToastsFace {
    public static FrameworkElement Icon(string app, string name, double size) {
        var letter = Glass.Words(name[..1].ToUpperInvariant(), size * .48, true); letter.HorizontalAlignment = HorizontalAlignment.Center; letter.VerticalAlignment = VerticalAlignment.Center;
        var back = new Border { CornerRadius = new CornerRadius(size * .26), Background = Glass.Pane, Child = letter }; var g = new Grid { Width = size, Height = size, Children = { back } };
        ToastsApps.Icon(app, i => { var im = new Image { Source = i }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); g.Children.Clear(); g.Children.Add(im); }); return g;
    }
    /// Text over a few lines, right to left where the writing is.
    public static TextBlock Text(string t, double size, double line, int lines, bool bold, Brush b) {
        var w = Glass.Words(t, size, bold, b); w.TextWrapping = TextWrapping.Wrap; w.LineHeight = line; w.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; w.MaxHeight = line * lines + .5; w.FlowDirection = Rtl(t) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; w.TextAlignment = TextAlignment.Left; return w;
    }
    public static bool Rtl(string t) { foreach (var c in t) { if (c is >= '\u0590' and <= '\u08FF' or >= '\uFB1D' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFC') return true; if (char.IsLetter(c)) return false; } return false; }
    public static string When(DateTimeOffset at, DateTimeOffset now) {
        var en = System.Globalization.CultureInfo.GetCultureInfo("en-GB"); var a = at.LocalDateTime; var n = now.LocalDateTime; if ((n - a).TotalMinutes < 1) return "now"; if ((n - a).TotalMinutes < 60) return (int)(n - a).TotalMinutes + " min";
        return a.Date == n.Date ? a.ToString("HH:mm") : a.Date == n.Date.AddDays(-1) ? "Yesterday " + a.ToString("HH:mm") : (n.Date - a.Date).TotalDays < 7 ? a.ToString("ddd HH:mm", en) : a.ToString("d MMM", en);
    }
    public static Button Cross(string name, Action act, double size = 24) { var b = Glass.Plain(Glass.Glyph("\uE711", size * .42), size / 2, Brushes.Transparent); b.Width = b.Height = size; System.Windows.Automation.AutomationProperties.SetName(b, name); b.Click += (_, e) => { e.Handled = true; act(); }; return b; }
}

/// What is drawn on a card.
class ToastsCardFace : Border {
    public const double Wide = 360; readonly ScaleTransform time = new(1, 1); readonly Border line; public readonly Button Cross; readonly TextBlock when;
    public ToastsCardFace(ToastsCard c, Action close) {
        var n = c.Last; Width = Wide; CornerRadius = new CornerRadius(8); BorderBrush = Glass.Line; BorderThickness = new Thickness(1); Background = Brushes.Transparent; Cursor = Cursors.Hand;
        var head = new DockPanel { Height = 20, Margin = new Thickness(0, 0, 0, 1) }; when = Glass.Words(ToastsFace.When(n.At, DateTimeOffset.Now), 12, false, Glass.Faint); when.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(when, Dock.Right); head.Children.Add(when);
        if (c.Notes.Count > 1) { var p = new Border { CornerRadius = new CornerRadius(9), Background = Glass.Hover, Padding = new Thickness(7, 0, 7, 1), Margin = new Thickness(8, 0, 10, 0), Height = 18, Child = Glass.Words(c.Notes.Count > 99 ? "99+" : c.Notes.Count.ToString(), 11.5, true) }; DockPanel.SetDock(p, Dock.Right); head.Children.Add(p); }
        var name = Glass.Words(n.Name, 12, false, Glass.Soft); name.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(name);
        var words = new StackPanel { Children = { head, ToastsFace.Text(n.Title, 14, 19, 2, true, Glass.White) } }; if (n.Body != "") { var b = ToastsFace.Text(n.Body, 13, 18, 4, false, Glass.Soft); b.Margin = new Thickness(0, 2, 0, 0); words.Children.Add(b); }
        var icon = ToastsFace.Icon(n.App, n.Name, 38); icon.VerticalAlignment = VerticalAlignment.Top; icon.Margin = new Thickness(0, 2, 14, 0); DockPanel.SetDock(icon, Dock.Left);
        Cross = ToastsFace.Cross("Dismiss", close); Cross.HorizontalAlignment = HorizontalAlignment.Right; Cross.VerticalAlignment = VerticalAlignment.Top; Cross.Margin = new Thickness(0, 9, 9, 0); Cross.Visibility = Visibility.Hidden;
        line = new Border { Height = 2, CornerRadius = new CornerRadius(1), Background = Glass.Accent, Opacity = .85, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(9, 0, 9, 1), RenderTransform = time };
        Child = new Grid { Children = { new DockPanel { Margin = new Thickness(15, 12, 15, 15), Children = { icon, words } }, Cross, line } };
    }
    public void Hover(bool on) { Cross.Visibility = on ? Visibility.Visible : Visibility.Hidden; when.Visibility = on ? Visibility.Hidden : Visibility.Visible; }
    /// The thin line runs from what is left to nothing; 60 steps a second are enough for something this slow.
    public void Run(double left, bool held) {
        double q = Math.Clamp(left / ToastsDeck.Life, 0, 1); time.BeginAnimation(ScaleTransform.ScaleXProperty, null); time.ScaleX = q; if (held) return;
        var a = new DoubleAnimation(q, 0, TimeSpan.FromMilliseconds(Math.Max(1, left))); Timeline.SetDesiredFrameRate(a, 60); time.BeginAnimation(ScaleTransform.ScaleXProperty, a);
    }
    public int Tall() { Measure(new Size(Wide, double.PositiveInfinity)); return (int)Math.Ceiling(DesiredSize.Height); }
}

/// The window of one card: glides to its place, follows a drag to the right.
class ToastsCardWindow : GlassWindow {
    static DependencyProperty P(string n) => DependencyProperty.Register(n, typeof(double), typeof(ToastsCardWindow), new PropertyMetadata(0.0, (o, _) => ((ToastsCardWindow)o).Put()));
    static readonly DependencyProperty Y = P("CardY"), Off = P("CardOff");
    public ToastsCard Card; public ToastsCardFace Face; public Action<ToastsCard> Clicked, Swiped; int x, w, h, goal, startX, lastX; long lastAt; double speed; bool down, moved;
    void Put() { Place(x + (int)Math.Round((double)GetValue(Off)), (int)Math.Round((double)GetValue(Y)), w, h); if (Face != null) Face.Opacity = Math.Clamp(1 - (double)GetValue(Off) / 420, .25, 1); }
    public Win.RECT Area => new() { L = x, T = goal, R = x + w, B = goal + h };
    public void Show(ToastsCard c, Action close, double scale) { Card = c; Content = Face = new ToastsCardFace(c, close); w = (int)(ToastsCardFace.Wide * scale); h = (int)Math.Ceiling(Face.Tall() * scale); }
    public void Go(int x, int y) {
        this.x = x; if (Open) { if (goal != y) BeginAnimation(Y, Glass.Ease(goal = y, 320)); Put(); return; }
        goal = y; down = false; BeginAnimation(Off, null); SetValue(Off, 0.0); BeginAnimation(Y, null); SetValue(Y, (double)y); Put(); Appear(40, 0, 300);
    }
    public int Tall => h; public bool Dragged => down;
    public void Empty() { Content = null; Face = null; Card = null; }
    static int Mouse() { Win.GetCursorPos(out var p); return p.X; }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { down = true; moved = false; speed = 0; startX = lastX = Mouse(); lastAt = Environment.TickCount64; CaptureMouse(); }
    protected override void OnMouseMove(MouseEventArgs e) {
        if (!down) return; int m = Mouse(), d = m - startX; long t = Environment.TickCount64; if (t > lastAt) { speed = speed * .5 + .5 * (m - lastX) / (t - lastAt); lastX = m; lastAt = t; }
        if (!moved && Math.Abs(d) < 6) return; moved = true; BeginAnimation(Off, null); SetValue(Off, (double)Math.Max(0, d));
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) {
        if (!down) return; down = false; ReleaseMouseCapture(); if (!moved) { Clicked?.Invoke(Card); return; }
        double d = (double)GetValue(Off); if (Environment.TickCount64 - lastAt > 80) speed = 0; if (d > 110 || d > 20 && speed > .6) Swiped?.Invoke(Card); else BeginAnimation(Off, Glass.Ease(0, 260));
    }
    protected override void OnLostMouseCapture(MouseEventArgs e) { if (down) { down = false; BeginAnimation(Off, Glass.Ease(0, 260)); } }
}

/// Keeps the windows in step with the deck. The windows are used again and again.
class ToastsCards {
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetDpiForSystem();
    public readonly ToastsDeck Deck = new(); readonly Dictionary<ToastsCard, ToastsCardWindow> shown = []; readonly Stack<ToastsCardWindow> spare = new(); readonly DispatcherTimer beat = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(80) };
    public Action<ToastsCard> Opened, Dismissed; public Func<Point> Corner = Edge; public Func<bool> Busy = Win.FullscreenApp; int beats;
    public int Windows => shown.Count + spare.Count; public bool Ticking => beat.IsEnabled;
    public ToastsCards() => beat.Tick += (_, _) => Beat();
    static Point Edge() { var r = Win.Work(Win.MonitorFromPoint(new Win.POINT(), 1)); return new(r.R, r.T); }     // the main monitor starts at 0,0
    /// Shows one empty card for a moment far off the screens, so the first real one does not have to wait for all the loading.
    public void Warm() { var w = New(); var c = new ToastsCard { Left = 1 }; c.Notes.Add(new(0, "", "Warm", "Warm", "Warm", DateTimeOffset.Now)); Face(w, c); w.Go(-9000, 0); w.Vanish(() => { w.Empty(); spare.Push(w); }); }
    ToastsCardWindow New() => new() { Clicked = c => { Opened?.Invoke(c); }, Swiped = c => Dismissed?.Invoke(c) };
    public void Add(ToastsNote n) { var c = Deck.Add(n, Environment.TickCount64); if (shown.TryGetValue(c, out var w)) Face(w, c); Sync(); }
    public void Remove(ToastsCard c) { Deck.Remove(c); Sync(); }
    public void Clear() { Deck.Clear(); Sync(); }
    public void Keep(HashSet<(uint, long)> there) { if (!Deck.Keep(there)) return; foreach (var c in Deck.Up) if (shown.TryGetValue(c, out var w)) Face(w, c); Sync(); }
    void Face(ToastsCardWindow w, ToastsCard c) { w.Show(c, () => Dismissed?.Invoke(c), GetDpiForSystem() / 96.0); w.Face.Run(c.Left, Deck.Held); }
    void Sync() {
        foreach (var (c, w) in shown.Where(x => !Deck.Up.Contains(x.Key)).ToList()) { shown.Remove(c); w.Vanish(() => { w.Empty(); if (spare.Count < ToastsDeck.Most) spare.Push(w); else w.Close(); }, 170); }
        double s = GetDpiForSystem() / 96.0; var at = Corner(); int y = (int)(at.Y + 12 * s);
        foreach (var c in Deck.Up) { if (!shown.TryGetValue(c, out var w)) { w = shown[c] = spare.Count > 0 ? spare.Pop() : New(); Face(w, c); } w.Go((int)(at.X - (12 + ToastsCardFace.Wide) * s), y); y += w.Tall + (int)(10 * s); }
        if (Deck.Up.Count > 0) beat.Start(); else beat.Stop();
    }
    /// Only runs while a card is up. Looks where the mouse is instead of trusting enter and leave, which get lost when windows move.
    void Beat() {
        if (++beats % 6 == 0 && Busy()) { Clear(); return; }
        Win.GetCursorPos(out var p); bool held = false; foreach (var w in shown.Values) { var r = w.Area; bool on = w.Dragged || p.X >= r.L && p.X < r.R && p.Y >= r.T && p.Y < r.B; w.Face.Hover(on); held |= on; }
        bool was = Deck.Held; bool changed = Deck.Tick(Environment.TickCount64, held); if (was != held) foreach (var (c, w) in shown) w.Face.Run(c.Left, held); if (changed) Sync();
    }
    public void Close() { Deck.Clear(); beat.Stop(); foreach (var w in shown.Values.Concat(spare)) w.Close(); shown.Clear(); spare.Clear(); }
}
