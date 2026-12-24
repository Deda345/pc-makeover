using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace GlassDesk;

partial class Switcher {
    /// Plays keys the way Windows delivers them: a key that is kept never becomes "held". "T+" press, "T-" release, "A!" released but nobody told us, "~200" time passes. Gives what the grid was told, and what the program in front saw (m = Mask).
    static (string acts, string seen) Play(string script) {
        var down = new HashSet<int>(); var k = new SwitcherKeys(v => v switch { 0x12 => down.Contains(0xA4) || down.Contains(0xA5), 0x10 => down.Contains(0xA0), 0x11 => down.Contains(0xA2), _ => down.Contains(v) });
        var names = new Dictionary<char, uint> { ['A'] = 0xA4, ['G'] = 0xA5, ['S'] = 0xA0, ['C'] = 0xA2, ['W'] = 0x5B, ['T'] = 9, ['E'] = 0x1B, ['L'] = 0x25, ['U'] = 0x26, ['R'] = 0x27, ['D'] = 0x28, ['X'] = 0x58, ['K'] = 0x2E, ['4'] = 0x73, ['N'] = 0x0D, ['V'] = 0xAF };
        double ms = 5000; var acts = new List<string>(); var seen = new List<string>();
        foreach (var s in script.Split(' ')) {
            if (s[0] == '~') { ms += double.Parse(s[1..]); continue; } if (s == "reset") { k.Reset(); continue; } int vk = (int)names[s[0]]; if (s[1] == '!') { down.Remove(vk); continue; }
            ms += 10; bool dn = s[1] == '+'; var r = k.Key((uint)vk, dn, ms); if (r.Mask) seen.Add("m"); if (r.Act != 0) acts.Add(r.Act + (r.Repeat ? "*" : "")); if (!r.Keep) { seen.Add(s); if (dn) down.Add(vk); else down.Remove(vk); }
        }
        return (string.Join(" ", acts), string.Join(" ", seen));
    }
    static void Wait(double ms, Func<bool> until = null) { var f = new DispatcherFrame(); var w = Stopwatch.StartNew(); var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(5) }; t.Tick += (_, _) => { if (w.ElapsedMilliseconds >= ms || until?.Invoke() == true) { t.Stop(); f.Continue = false; } }; t.Start(); Dispatcher.PushFrame(f); }
    static void Frames(int n) { var f = new DispatcherFrame(); EventHandler e = null; e = (_, _) => { if (--n <= 0) { CompositionTarget.Rendering -= e; f.Continue = false; } }; CompositionTarget.Rendering += e; Dispatcher.PushFrame(f); }
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr p, int what);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Win.RECT r, int n);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr d);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr d, int w, int h); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o);
    static BitmapSource Photo(IntPtr h) { Win.GetWindowRect(h, out var r); var s = GetDC(0); var d = CreateCompatibleDC(s); var b = CreateCompatibleBitmap(s, r.W, r.H); var o = SelectObject(d, b); PrintWindow(h, d, 2); SelectObject(d, o); var p = Imaging.CreateBitmapSourceFromHBitmap(b, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); Win.DeleteObject(b); DeleteDC(d); ReleaseDC(0, s); return p; }
    /// A plain white window (WPF draws nothing on a window that is on no screen, so its inside stays white) far off the screens that never becomes active.
    static HwndSource Fake(int n, int w, int h) {
        var s = new HwndSource(new HwndSourceParameters("Example " + n) { WindowStyle = 0x00CF0000, ExtendedWindowStyle = 0x08000080, PositionX = -9000, PositionY = 0, Width = w, Height = h });
        Win.SetWindowPos(s.Handle, 1, -9000, 0, w, h, 0x50); return s;
    }

    public void Check(Checker t) {
        void K(string what, string script, string acts, string seen) { var r = Play(script); t.T($"keys: {what}" + (r == (acts, seen) ? "" : $"  got [{r.acts}] [{r.seen}]"), r == (acts, seen)); }
        K("quick tap", "A+ T+ T- A-", "Open Go", "A+ m m A-");
        K("Alt up before Tab", "A+ T+ A- T-", "Open Go", "A+ m m A-");
        K("Tab still held after Alt is up stays away from the program", "A+ T+ A- ~30 T+ ~30 T+ T-", "Open Go", "A+ m m A-");
        K("hold and tab", "A+ T+ T- ~300 T+ T- ~200 T+ T- A-", "Open Next Next Go", "A+ m m m m A-");
        K("shift goes back", "A+ T+ T- S+ T+ T- S- A-", "Open Back Go", "A+ m S+ m m S- m A-");
        K("starts backwards", "A+ S+ T+ T- S- A-", "OpenBack Go", "A+ S+ m m S- m A-");
        K("esc", "A+ T+ T- E+ E- A-", "Open Cancel", "A+ m m m A-");
        K("esc and again", "A+ T+ T- E+ E- T+ T- A-", "Open Cancel Open Go", "A+ m m m m A-");
        K("arrows, delete, enter", "A+ T+ T- R+ R- D+ D- L+ L- U+ U- K+ K- N+ N- A-", "Open Right Down Left Up CloseOne Go", "A+ m m m m m m m m A-");
        K("Alt lost, then typing", "A+ T+ T- A! X+ X- X+ X-", "Open Cancel", "A+ m X+ X- X+ X-");
        K("Alt lost while Tab is held", "A+ T+ A! ~30 T+ ~30 T+ T- T+ T-", "Open Cancel", "A+ m T+ T-");
        K("closed by the mouse or the timer, then typing", "A+ T+ T- reset X+ X- A- X+ X-", "Open", "A+ m X+ X- m A- X+ X-");
        K("closed by the mouse while Tab is held does not open again", "A+ T+ reset ~30 T+ ~30 T+ T- A-", "Open", "A+ m m A-");
        K("tab repeat moves at an even pace", "A+ T+ ~400 T+ ~20 T+ ~20 T+ ~20 T+ ~20 T+ T- A-", "Open Next* Next* Go", "A+ m m A-");
        K("lost Tab release does not swallow a later Tab", "A+ T+ A- ~5000 T+ T-", "Open Go", "A+ m m A- T+ T-");
        K("ctrl+alt+tab untouched", "C+ A+ T+ T- A- C-", "", "C+ A+ T+ T- A- C-"); K("AltGr+tab untouched", "C+ G+ T+ T- C- G-", "", "C+ G+ T+ T- C- G-");
        K("win+tab untouched", "W+ T+ T- W-", "", "W+ T+ T- W-"); K("plain tab, shift+tab, ctrl+tab untouched", "T+ T- S+ T+ T- S- C+ T+ T- C-", "", "T+ T- S+ T+ T- S- C+ T+ T- C-");
        K("alt alone and alt+F4 untouched", "A+ A- A+ 4+ 4- A-", "", "A+ A- A+ 4+ 4- A-"); K("alt+F4 with the grid open never reaches the program", "A+ T+ T- 4+ 4- A-", "Open Go", "A+ m m m A-");
        K("volume keys still work", "A+ T+ T- V+ V- A-", "Open Go", "A+ m V+ V- m A-"); K("typing after switching", "A+ T+ T- A- X+ X- T+ T- E+ E- N+ N-", "Open Go", "A+ m m A- X+ X- T+ T- E+ E- N+ N-");

        List<IntPtr> z = [5, 1, 2, 3, 4]; var o = Order(z, [1, 4, 9, 2], 1); t.T("order: last used first, unknown ones after, gone ones out", o.SequenceEqual([1, 4, 2, 5, 3])); t.T("order: the previous window first", First(o, 1, false) == 1 && First(o, 77, false) == 0 && First([1], 1, false) == 0 && First(o, 1, true) == 4 && First([], 1, false) == -1);

        var rnd = new Random(1); double[] shapes = [16 / 9.0, 16 / 9.0, 1.4, 1, .6, 21 / 9.0, 3.5, .3]; bool fits = true, apart = true, even = true; double t16 = 0, t40 = 0;
        foreach (var (mw, mh) in new[] { (1920.0, 1032.0), (1080, 1872), (1366, 720), (2560, 1392), (1280, 672) }) for (int n = 1; n <= 40; n++) for (int run = 0; run < 3; run++) {
            var a = Enumerable.Range(0, n).Select(_ => run == 0 ? 16 / 9.0 : shapes[rnd.Next(shapes.Length)]).ToArray(); var (c, size, tall) = SwitcherGrid.Fit(a, mw * .88, mh * .8); if (mw == 1920 && run == 0) { if (n == 16) t16 = tall; if (n == 40) t40 = tall; }
            fits &= size.Width <= mw * .88 + .5 && size.Height <= mh * .8 + .5 && c.Length == n && c.All(r => r.X >= SwitcherGrid.Edge - .5 && r.Y >= SwitcherGrid.Edge - .5 && r.Right <= size.Width - SwitcherGrid.Edge + .5 && r.Bottom <= size.Height - SwitcherGrid.Edge + .5);
            for (int i = 0; i < n; i++) for (int j = 0; j < i; j++) { var x = Rect.Intersect(c[i], c[j]); if (!x.IsEmpty && x.Width > 0 && x.Height > 0) apart = false; }
            for (int i = 0; i < n; i++) { int u = SwitcherGrid.Row(c, i, false), d = SwitcherGrid.Row(c, i, true); even &= u <= i && d >= i && (u == i) == (c[i].Y == c[0].Y) && (d == i) == (c[i].Y == c[^1].Y); }
        }
        t.T("grid: 1 to 40 windows stay inside five kinds of monitor", fits); t.T("grid: no cards overlap", apart); t.T("grid: up and down find the next row", even); t.Say($"preview height on 1920x1080: 16 windows {t16}, 40 windows {t40}");

        // ---- the real glass, at x = -9000 ----
        Build(); place = new() { L = -9000, T = 0, R = -7080, B = 1032 }; bool held = true; alt = () => held; var gone = new List<IntPtr>(); var closed = new List<IntPtr>(); go = gone.Add; close = closed.Add;
        var fakes = Enumerable.Range(0, 8).Select(i => Fake(i, 900 + 60 * i, 600)).ToList(); var ids = fakes.Select(f => f.Handle).ToList(); Use(ids);
        void Use(List<IntPtr> l) { windows = () => [.. l]; foreground = () => l[0]; }
        double Ms() => clock.Elapsed.TotalMilliseconds; Wait(300); Warm(); Wait(300); t.T("warm-up stays hidden", !panel.IsVisible && SwitcherPanel.Alive == 0);

        Do(SwitcherAct.Open, false, Ms()); Wait(60); t.T("prepared but cloaked before the quick-tap time is over", panel.Ready && !panel.Revealed && Win.Cloaked(panel.Handle)); Do(SwitcherAct.Go, false, Ms()); Wait(200); t.T("quick tap goes to the previous window and shows nothing", gone.SequenceEqual([ids[1]]) && !panel.IsVisible && SwitcherPanel.Alive == 0);

        gone.Clear(); Do(SwitcherAct.Open, false, Ms()); Wait(500); t.T("held: grid is open with a live picture per window", panel.IsVisible && panel.Revealed && !Win.Cloaked(panel.Handle) && SwitcherPanel.Alive == 8 && panel.Failed == 0);
        Win.GetWindowRect(ids[0], out var wr); DwmGetWindowAttribute(ids[0], 9, out var er, 16); var c0 = panel.Cards[0]; t.Say($"picture source {c0.SrcW}x{c0.SrcH}, window {wr.W}x{wr.H}, visible frame {er.W}x{er.H}");
        t.T("pictures keep their shape", panel.Cards.All(c => Math.Abs(c.Picture().Width / c.Picture().Height - c.Aspect) < .01));
        DwmFlush(); var shot = new FormatConvertedBitmap(Photo(panel.Handle), PixelFormats.Bgr32, null, 0); int Seen() { int hit = 0; foreach (var c in panel.Cards) { var r = c.Picture(); var px = new byte[4]; shot.CopyPixels(new Int32Rect((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2), 1, 1), px, 4, 0); if (px[0] > 240 && px[1] > 240 && px[2] > 240) hit++; } return hit; }
        t.T($"live pictures are really drawn inside the layered glass ({Seen()} of 8)", Seen() == 8);

        Do(SwitcherAct.Down, false, Ms()); int low = chosen; Do(SwitcherAct.Up, false, Ms()); t.T("arrow down and up change the row", low > 1 && chosen < low);
        chosen = 2; panel.Choose(2); Do(SwitcherAct.CloseOne, false, Ms()); t.T("close asks the chosen window", closed.SequenceEqual([ids[2]])); fakes[2].Dispose(); Wait(600); t.T("the grid closes the gap", panel.Cards.Count == 7 && chosen == 2 && list[2] == ids[3] && SwitcherPanel.Alive == 7 && panel.Cards.All(c => c.Now == c.To));
        Do(SwitcherAct.Go, false, Ms()); Wait(500); t.T("letting go opens the chosen one and hides the grid", gone.SequenceEqual([ids[3]]) && !panel.IsVisible && SwitcherPanel.Alive == 0); ids.RemoveAt(2);

        gone.Clear(); Do(SwitcherAct.Open, false, Ms()); Wait(400); held = false; Wait(600); t.T("Alt lost: the safety timer closes the grid without switching", !active && !panel.IsVisible && gone.Count == 0); held = true;
        Do(SwitcherAct.Open, false, Ms()); Wait(300); Do(SwitcherAct.Cancel, false, Ms()); Wait(40); Do(SwitcherAct.Open, false, Ms()); Wait(500); t.T("opened again while fading out", panel.IsVisible && panel.Revealed && SwitcherPanel.Alive == 7); Do(SwitcherAct.Cancel, false, Ms()); Wait(400);

        // Time, with his real set of windows: only counts and times are written.
        var real = Win.Windows(); if (real.Count > 1) Use(real); foreach (var h in real) icons.Of(h); Wait(3000, () => icons.Count >= real.Count); t.Say($"{real.Count} real windows, {icons.Count} icons found, {real.Count(Win.IsIconic)} minimised"); t.T("icons are found", icons.Count >= real.Count * .8);
        var ready = new List<double>(); var tabs = new List<double>(); var waits = new List<double>();
        for (int i = 0; i < 12; i++) {
            var w = Stopwatch.StartNew(); Do(SwitcherAct.Open, false, Ms()); Ready(); ready.Add(w.Elapsed.TotalMilliseconds); Do(SwitcherAct.Next, false, Ms()); Frames(2); DwmFlush(); tabs.Add(w.Elapsed.TotalMilliseconds); Wait(220); Do(SwitcherAct.Cancel, false, Ms()); Wait(220);
            w.Restart(); Do(SwitcherAct.Open, false, Ms()); Wait(400, () => panel.Revealed); Frames(1); DwmFlush(); waits.Add(w.Elapsed.TotalMilliseconds); Do(SwitcherAct.Cancel, false, Ms()); Wait(220);
        }
        double Mid(List<double> l) => l.Order().ElementAt(l.Count / 2); t.Say($"built in {Mid(ready):0} ms (worst {ready.Max():0}); second Tab at once: first frame after {Mid(tabs):0} ms (worst {tabs.Max():0}); only holding Alt: {Mid(waits):0} ms, of which {Quick} are the wait for a quick tap");
        t.T("first frame within 50 ms of the work starting", Mid(tabs) <= 50); t.T("held: first frame within 50 ms after the quick-tap wait", Mid(waits) <= Quick + 50);

        // Leaks.
        Use(ids); var me = Process.GetCurrentProcess(); (int gdi, int user, int hnd) Count() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Wait(100); me.Refresh(); return (GetGuiResources(me.Handle, 0), GetGuiResources(me.Handle, 1), me.HandleCount); }
        void Once() { Do(SwitcherAct.Open, false, Ms()); Do(SwitcherAct.Next, false, Ms()); Wait(15); Do(SwitcherAct.Cancel, false, Ms()); Wait(500, () => !panel.IsVisible); }
        for (int i = 0; i < 10; i++) Once(); var a0 = Count(); for (int i = 0; i < 100; i++) Once(); var a1 = Count();
        t.T($"100 opens leak nothing: GDI {a0.gdi} to {a1.gdi}, USER {a0.user} to {a1.user}, handles {a0.hnd} to {a1.hnd}, pictures {SwitcherPanel.Alive}", a1.gdi - a0.gdi < 5 && a1.user - a0.user < 5 && a1.hnd - a0.hnd < 25 && SwitcherPanel.Alive == 0 && panel.Failed == 0);
        var cpu = me.TotalProcessorTime; Wait(3000); me.Refresh(); var spent = (me.TotalProcessorTime - cpu).TotalMilliseconds; t.T($"idle: {spent:0} ms of processor time in 3 s", spent < 90);
        foreach (var f in fakes) f.Dispose(); Stop(); Win.GetWindowThreadProcessId(Win.GetForegroundWindow(), out uint who); t.T("never took the focus", who != Environment.ProcessId);
    }

    // ---- picture for --shot: the same cards and grid, with painted windows ----
    static UIElement Painted(int k) {
        var b = new[] { "#F6F7F9", "#1E1F26", "#0F2A43", "#FFFFFF", "#23272E", "#14351F", "#3B1D46" }[k % 7]; bool light = k % 7 is 0 or 3; var g = new Grid { Background = Glass.B(b), ClipToBounds = true }; string ink = light ? "#30304050" : "#38FFFFFF";
        g.Children.Add(new Border { Height = 12, VerticalAlignment = VerticalAlignment.Top, Background = Glass.B(light ? "#E3E7EC" : "#28FFFFFF") });
        if (k % 3 == 1) g.Children.Add(new Border { Width = 44, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0), Background = Glass.B(ink) });
        if (k % 7 is 2 or 5) g.Children.Add(new Border { Margin = new Thickness(16, 28, 16, 16), CornerRadius = new CornerRadius(5), Background = new LinearGradientBrush(Color.FromRgb(90, (byte)(120 + 13 * k % 90), 220), Color.FromRgb((byte)(230 - 17 * k % 80), 130, 120), 30) });
        else { var s = new StackPanel { Margin = new Thickness(k % 3 == 1 ? 58 : 18, 26, 18, 0) }; for (int i = 0; i < 14; i++) s.Children.Add(new Border { Height = 5, Margin = new Thickness(0, 0, 0, 7), HorizontalAlignment = HorizontalAlignment.Left, Width = 40 + (i * 53 + k * 37) % 110, Background = Glass.B(i % 5 == 0 ? "#808EC5FF" : ink) }); g.Children.Add(s); }
        return g;
    }
    static BitmapSource Badge(int k) { var v = new DrawingVisual(); using (var d = v.RenderOpen()) { var c = new[] { Colors.CornflowerBlue, Colors.Coral, Colors.MediumSeaGreen, Colors.Goldenrod, Colors.MediumPurple, Colors.Tomato, Colors.LightSeaGreen }[k % 7]; d.DrawRoundedRectangle(new LinearGradientBrush(c, Color.Multiply(c, .7f) with { A = 255 }, 90), null, new Rect(2, 2, 60, 60), 15, 15); d.DrawEllipse(Brushes.White, null, new Point(32, 32), 13, 13); } var b = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b; }
    static (FrameworkElement e, Size size) Sample(int n, int chosen, double w, double h) {
        string[] names = ["Holiday plan", "Project notes", "Music", "Shopping list and a very long title that does not fit", "Code editor", "Pictures", "Chat", "Mail", "Calculator", "Weather"]; double[] shape = [16 / 9.0, 1.5, 16 / 9.0, 1.2, 16 / 9.0, 1.33, .8, 1.6];
        var c = new Canvas(); var cards = Enumerable.Range(0, n).Select(i => new SwitcherCard(0, names[i % names.Length], i % 6 != 3) { Aspect = i % 6 == 3 ? 1.6 : shape[i % shape.Length], Icon = Badge(i) }).ToList(); var (at, size, _) = SwitcherGrid.Fit([.. cards.Select(x => x.Aspect)], w, h);
        var f = SwitcherPanel.Frame(); Canvas.SetLeft(f, at[chosen].X - 1); Canvas.SetTop(f, at[chosen].Y - 1); f.Width = at[chosen].Width + 2; f.Height = at[chosen].Height + 2; c.Children.Add(f);
        for (int i = 0; i < n; i++) { cards[i].Put(at[i]); cards[i].On = i == chosen; if (i % 6 != 3) cards[i].Box.Child = Painted(i); c.Children.Add(cards[i].Face); } (c.Width, c.Height) = (size.Width, size.Height); return (c, size);
    }
    public void Shot(string file, string backdrop) {
        const int W = 1920, H = 1790; var pic = new BitmapImage(new Uri(backdrop)); var g = new Canvas { Width = W, Height = H }; g.Children.Add(new Image { Source = pic, Width = W, Height = H, Stretch = Stretch.UniformToFill });
        System.Windows.Documents.TextElement.SetFontFamily(g, Glass.Text); System.Windows.Documents.TextElement.SetForeground(g, Glass.White);
        void Add(int n, int chosen, double cx, double y, double w, double h) {
            var (e, s) = Sample(n, chosen, w, h); double x = Math.Round(cx - s.Width / 2); var clip = new RectangleGeometry(new Rect(x, y, s.Width, s.Height), 8, 8);
            var blur = new Image { Source = pic, Width = W, Height = H, Stretch = Stretch.UniformToFill, Effect = new BlurEffect { Radius = 70 } }; g.Children.Add(new Canvas { Width = W, Height = H, Clip = clip, Children = { blur } });
            var p = new Border { Width = s.Width, Height = s.Height, CornerRadius = new CornerRadius(8), Background = Glass.B("#99101A26"), Child = e }; Canvas.SetLeft(p, x); Canvas.SetTop(p, y); g.Children.Add(p);
        }
        Add(8, 1, W / 2, 30, W * .88, 1032 * .8); Add(2, 1, 560, 850, 1060, 720); Add(1, 0, 1530, 850, 700, 720); Add(24, 9, W / 2, 1200, 1500, 560);
        g.Measure(new Size(W, H)); g.Arrange(new Rect(0, 0, W, H)); g.UpdateLayout(); Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        var b = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32); b.Render(g); var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b)); using var f = File.Create(file); enc.Save(f);
    }
}
