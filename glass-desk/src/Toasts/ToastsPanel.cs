using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
namespace GlassDesk;

/// The list with everything on it. Drawn anew whenever something changes; the scroll position stays.
class ToastsList : Border {
    public Action<List<ToastsNote>> Cleared; public Action<ToastsNote> Opened; public Action<bool> Silenced;
    readonly StackPanel rows = new(); readonly ScrollViewer scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false, PanningMode = PanningMode.VerticalOnly }; readonly HashSet<string> wide = [];
    readonly Button clear, sw; readonly TranslateTransform knob = new(); readonly Border track; readonly Border month = new(); List<ToastsNote> notes = []; DateTime page = DateTime.Today; bool quiet;
    const int Short = 3;
    public ToastsList(bool calendar = true) {
        CornerRadius = new CornerRadius(8); BorderBrush = Glass.Line; BorderThickness = new Thickness(1); var g = new Grid(); foreach (var h in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.RowDefinitions.Add(new RowDefinition { Height = h });
        var title = Glass.Words("Notifications", 21, true); title.FontFamily = Glass.Big; clear = Glass.Plain(Glass.Words("Clear all", 13), 14, Glass.Pane); clear.Padding = new Thickness(13, 5, 13, 6); clear.VerticalAlignment = VerticalAlignment.Center; clear.Click += (_, _) => Sweep(notes, rows.Children.OfType<FrameworkElement>()); DockPanel.SetDock(clear, Dock.Right);
        Put(new DockPanel { Margin = new Thickness(20, 16, 16, 12), Children = { clear, title } }, 0);
        track = new Border { Width = 40, Height = 22, CornerRadius = new CornerRadius(11), Child = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = Glass.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(3, 0, 0, 0), RenderTransform = knob } }; DockPanel.SetDock(track, Dock.Right);
        var moon = Glass.Glyph("\uE708", 15); moon.Margin = new Thickness(0, 0, 12, 0); var dnd = Glass.Words("Do not disturb"); dnd.VerticalAlignment = VerticalAlignment.Center;
        sw = Glass.Plain(new DockPanel { Children = { track, moon, dnd } }, 10, Glass.Pane); sw.Padding = new Thickness(14, 9, 12, 9); sw.Margin = new Thickness(12, 0, 12, 10); sw.Click += (_, _) => Silenced?.Invoke(!quiet); Put(sw, 1);
        scroll.Content = rows; scroll.Margin = new Thickness(12, 0, 12, 0); Put(scroll, 2); if (calendar) { month.BorderBrush = Glass.Pane; month.BorderThickness = new Thickness(0, 1, 0, 0); month.Padding = new Thickness(14, 10, 14, 12); Put(month, 3); Month(); } Child = g;
        void Put(UIElement e, int r) { Grid.SetRow(e, r); g.Children.Add(e); }
    }
    public void Quiet(bool on, bool move) { quiet = on; track.Background = on ? Glass.Accent : Glass.Hover; knob.BeginAnimation(TranslateTransform.XProperty, move ? Glass.Ease(on ? 18 : 0, 180) : null); if (!move) knob.X = on ? 18 : 0; }
    public void Today() { page = DateTime.Today; wide.Clear(); scroll.ScrollToTop(); Month(); }
    public void Draw(List<ToastsNote> all) {
        notes = all; rows.Children.Clear(); clear.Visibility = all.Count > 0 ? Visibility.Visible : Visibility.Hidden; var now = DateTimeOffset.Now;
        scroll.VerticalContentAlignment = all.Count > 0 ? VerticalAlignment.Top : VerticalAlignment.Center; if (all.Count == 0) { rows.Children.Add(Nothing()); return; }
        foreach (var g in all.GroupBy(n => n.App == "" ? n.Name : n.App)) {      // "all" is newest first, so the groups are too
            var list = g.ToList(); var box = new StackPanel { Margin = new Thickness(0, 0, 0, 12) }; var icon = ToastsFace.Icon(list[0].App, list[0].Name, 20); icon.Margin = new Thickness(0, 0, 10, 0);
            var x = ToastsFace.Cross("Clear all from " + list[0].Name, () => Sweep(list, [box])); DockPanel.SetDock(x, Dock.Right); var count = Glass.Words(list.Count > 1 ? list.Count.ToString() : "", 12, false, Glass.Faint); count.VerticalAlignment = VerticalAlignment.Center; count.Margin = new Thickness(8, 0, 8, 0); DockPanel.SetDock(count, Dock.Right);
            var name = Glass.Words(list[0].Name, 13, true); name.VerticalAlignment = VerticalAlignment.Center; box.Children.Add(new DockPanel { Margin = new Thickness(8, 0, 6, 5), Children = { icon, x, count, name } });
            bool open = wide.Contains(g.Key); foreach (var n in open ? list : list.Take(Short)) box.Children.Add(Row(n, now));
            if (list.Count > Short) { var more = Glass.Plain(Glass.Words(open ? "Show less" : $"Show {list.Count - Short} more", 12, false, Glass.Soft), 9, Brushes.Transparent); more.Padding = new Thickness(12, 4, 12, 5); more.HorizontalAlignment = HorizontalAlignment.Left; string key = g.Key; more.Click += (_, _) => { if (!wide.Remove(key)) wide.Add(key); Draw(notes); }; box.Children.Add(more); }
            rows.Children.Add(box);
        }
    }
    FrameworkElement Row(ToastsNote n, DateTimeOffset now) {
        var when = Glass.Words(ToastsFace.When(n.At, now), 11.5, false, Glass.Faint); when.Margin = new Thickness(10, 1, 0, 0); when.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(when, Dock.Right);
        var s = new StackPanel { Children = { new DockPanel { Children = { when, ToastsFace.Text(n.Title, 13, 18, 1, true, Glass.White) } } } }; if (n.Body != "") s.Children.Add(ToastsFace.Text(n.Body, 12.5, 17, 3, false, Glass.Soft));
        var b = Glass.Plain(s, 10, Glass.Pane); b.Padding = new Thickness(12, 8, 12, 10); b.Click += (_, _) => Opened?.Invoke(n); var g = new Grid { Margin = new Thickness(0, 0, 0, 4), Children = { b } };
        var x = ToastsFace.Cross("Clear", () => Sweep([n], [g]), 22); x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; x.Margin = new Thickness(0, 5, 6, 0); x.Visibility = Visibility.Hidden; g.Children.Add(x);
        g.MouseEnter += (_, _) => { x.Visibility = Visibility.Visible; when.Opacity = 0; }; g.MouseLeave += (_, _) => { x.Visibility = Visibility.Hidden; when.Opacity = 1; }; return g;
    }
    /// The rows fade and fold up, then they are really taken out.
    void Sweep(List<ToastsNote> what, IEnumerable<FrameworkElement> seen) {
        var l = seen.ToList(); if (l.Count == 0 || what.Count == 0) return; what = [.. what]; rows.IsHitTestVisible = false; DoubleAnimation last = null;
        foreach (var e in l) { e.Height = e.ActualHeight; e.ClipToBounds = true; e.BeginAnimation(OpacityProperty, Glass.Ease(0, 120)); last = Glass.Ease(0, 190); if (e == l[^1]) last.Completed += (_, _) => { rows.IsHitTestVisible = true; Cleared?.Invoke(what); }; e.BeginAnimation(HeightProperty, last); }
    }
    static UIElement Nothing() {
        var a = Glass.Words("All caught up", 16, true); a.HorizontalAlignment = HorizontalAlignment.Center; a.Margin = new Thickness(0, 16, 0, 3); var b = Glass.Words("New messages will show up here.", 13, false, Glass.Soft); b.HorizontalAlignment = HorizontalAlignment.Center;
        return new StackPanel { Margin = new Thickness(0, 24, 0, 28), Children = { new Border { Width = 64, Height = 64, CornerRadius = new CornerRadius(32), Background = Glass.Pane, Child = Glass.Glyph("\uEA8F", 26) }, a, b } };
    }
    // ---------- calendar ----------
    void Month() {
        var en = CultureInfo.GetCultureInfo("en-GB"); var first = new DateTime(page.Year, page.Month, 1); var start = first.AddDays(-(((int)first.DayOfWeek + 6) % 7)); var u = new UniformGrid { Columns = 7, Rows = 7 };
        foreach (var d in new[] { "Mo", "Tu", "We", "Th", "Fr", "Sa", "Su" }) u.Children.Add(Cell(d, Glass.Faint, false));
        for (int i = 0; i < 42; i++) { var d = start.AddDays(i); u.Children.Add(Cell(d.Day.ToString(), d.Date == DateTime.Today ? Glass.B("#FF0E1826") : d.Month == page.Month ? Glass.White : Glass.B("#50FFFFFF"), d.Date == DateTime.Today)); }
        Button Arrow(string g, string name, int by) { var b = Glass.Plain(Glass.Glyph(g, 11), 13, Brushes.Transparent); b.Width = b.Height = 26; System.Windows.Automation.AutomationProperties.SetName(b, name); b.Click += (_, _) => { page = first.AddMonths(by); Month(); }; DockPanel.SetDock(b, Dock.Right); return b; }
        var t = Glass.Plain(Glass.Words(first.ToString("MMMM yyyy", en), 14, true), 9, Brushes.Transparent); t.Padding = new Thickness(9, 3, 9, 4); t.HorizontalAlignment = HorizontalAlignment.Left; t.Click += (_, _) => { page = DateTime.Today; Month(); };
        month.Child = new StackPanel { Children = { new DockPanel { Margin = new Thickness(0, 0, 4, 4), Children = { Arrow("\uE76C", "Next month", 1), Arrow("\uE76B", "Month before", -1), t } }, u } };
    }
    static UIElement Cell(string t, Brush b, bool today) { var w = Glass.Words(t, 12, today, b); w.HorizontalAlignment = HorizontalAlignment.Center; w.VerticalAlignment = VerticalAlignment.Center; return new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = today ? Glass.Accent : null, Child = w }; }
}

class ToastsPanel : GlassWindow {
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetDpiForSystem();
    public readonly ToastsList List = new(); readonly DispatcherTimer watch = new() { Interval = TimeSpan.FromMilliseconds(60) }; Rect home; bool wasDown; long shut; public Action Gone;
    /// Read by the keyboard thread.
    public volatile bool Showing;
    public ToastsPanel(bool focus) {
        TakesFocus = focus; Tint = 0xB0261A10; Content = List; Deactivated += (_, _) => Shut(); watch.Tick += (_, _) => Look();
        Closing += (_, e) => watch.Stop();
    }
    /// Lays the list out once without showing it, so that it opens quickly the first time.
    public void Warm() { var n = new ToastsNote(0, "", "Warm", "Warm", "Warm", DateTimeOffset.Now); Place(-9000, 0, 380, 800); List.Draw([n, n, n, n]); List.Measure(new Size(380, 800)); List.Arrange(new Rect(0, 0, 380, 800)); List.UpdateLayout(); List.Draw([]); }
    public void Toggle(Rect anchor) {
        if (Showing) { Shut(); return; } if (Environment.TickCount64 - shut < 250 && anchor.Width > 0) return;     // this very click on the clock has just closed it
        var (x, y, w, h) = Spot(anchor); home = anchor; List.Today(); Showing = true; wasDown = true; Place(x, y, w, h); Appear(0, anchor.Width > 0 ? 24 : 0, 260); watch.Start();
    }
    public static (int x, int y, int w, int h) Spot(Rect a) {
        double s = GetDpiForSystem() / 96.0; int w = (int)(380 * s), gap = (int)(12 * s); if (a.IsEmpty || a.Width <= 0) { var r = Win.Work(Win.MonitorFromPoint(new Win.POINT(), 1)); return (r.R - w - gap, r.T + gap, w, r.H - 2 * gap); }
        var m = Win.Monitor(Win.MonitorFromPoint(new Win.POINT { X = (int)(a.X + a.Width / 2), Y = (int)(a.Y + a.Height / 2) }, 2)); int bottom = (int)a.Y - gap, h = Math.Min((int)(800 * s), bottom - m.T - gap); return (Math.Clamp((int)a.Right - w, m.L + gap, m.R - w - gap), bottom - h, w, h);
    }
    /// Clicks on glass that takes no focus (our own bar) do not deactivate this window, so the mouse button is watched too, only while open.
    void Look() {
        bool d = Keys.Held(1) || Keys.Held(2); if (d && !wasDown && Win.GetCursorPos(out var p) && Win.GetWindowRect(Handle, out var r) && !(p.X >= r.L && p.X < r.R && p.Y >= r.T && p.Y < r.B) && !(home.Width > 0 && home.Contains(p.X, p.Y))) Shut(); wasDown = d;
    }
    public void Shut() { if (!Showing) return; Showing = false; shut = Environment.TickCount64; watch.Stop(); Gone?.Invoke(); Vanish(() => List.Draw([])); }
}
