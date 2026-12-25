using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace GlassStart;

static class Program {
    [STAThread] static int Main(string[] a) {
        if (a.Contains("--test")) return Tests.Run();
        if (a.Length > 0 && a[0] == "--shot") return Shot(a);
        if (a.Length > 0 && a[0] == "--frames") return Frames(a);
        if (a.Contains("--smooth")) return Smooth();
        if (a.Contains("--pace")) return Pace(a.Contains("--old"));
        if (a.Length > 0 && a[0] == "--menu") return MenuCheck(a);
        if (a.Contains("--byecheck")) return ByeCheck();
        if (a.Length > 0 && a[0] == "--set") return Library.Set(a[1..]);
        if (Greeting.Guest) return Hello();
        using var one = new Mutex(true, "GlassStart.One", out bool first);
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, "GlassStart.Show"); using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, "GlassStart.Quit." + Convert.ToHexString(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(Library.Home.ToLowerInvariant()))));
        if (!first) { (a.Contains("--quit") ? quit : show).Set(); return 0; }
        if (a.Contains("--quit")) return 0;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) => { Log(e.Exception); e.Handled = true; };
        Library.LoadPrefs(); var w = new Launcher();
        var hello = Library.P.WelcomeOn ? new Welcome(Greeting.Text) : null; if (hello != null && a.Contains("--signin")) hello.SignIn();
        w.Bye = new Goodbye(() => hello?.Busy == true);
        Library.Background(() => { Library.Load(); app.Dispatcher.BeginInvoke(w.Warm); Library.ReadIcons(); });
        StartButton.Watch(); var key = new WinKey(() => app.Dispatcher.BeginInvoke(DispatcherPriority.Send, () => { if (hello?.Busy != true && !w.Bye.Black) w.Toggle(); })) { Hold = () => w.Bye.Key(), Lock = () => app.Dispatcher.BeginInvoke(DispatcherPriority.Send, w.Bye.AskedToLock) };
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; t.Tick += (_, _) => key.Pause(!w.IsVisible && Native.FullscreenApp()); t.Start();
        new Thread(() => { while (true) if (WaitHandle.WaitAny([show, quit]) == 0) app.Dispatcher.BeginInvoke(w.Toggle); else { app.Dispatcher.BeginInvoke(app.Shutdown); return; } }) { IsBackground = true }.Start();
        return app.Run();
    }
    static readonly string LogFile = Greeting.Guest ? Path.Combine(Path.GetTempPath(), "glass-start.log") : Path.Combine(Library.Data, "glass-start.log");
    public static void Log(Exception e) { try { File.AppendAllText(LogFile, $"{DateTime.Now:s} {e}\n"); } catch { } }
    public static void Note(string s) { try { File.AppendAllText(LogFile, $"{DateTime.Now:s} {s}\n"); } catch { } }

    /// For the other people on this PC: only the intro, no menu and no Windows key. --skip name: that person has the whole program. Helper accounts of programs are not people.
    static int Hello() {
        var me = Environment.UserName; var args = Environment.GetCommandLineArgs(); int skip = Array.IndexOf(args, "--skip"); if ((skip > 0 && skip + 1 < args.Length && me.Equals(args[skip + 1], StringComparison.OrdinalIgnoreCase)) || me.StartsWith("CodexSandbox", StringComparison.OrdinalIgnoreCase)) return 0;
        using var one = new Mutex(true, "GlassStart.Hello", out bool first); if (!first) return 0;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.DispatcherUnhandledException += (_, e) => { Log(e.Exception); e.Handled = true; };
        var hi = new Welcome(Greeting.Text); hi.SignIn(); _ = new Goodbye(() => hi.Busy); return app.Run();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    /// Asks this program the same questions Windows asks when it turns off, without turning anything off. Silent and off the screens.
    static int ByeCheck() {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var all = Welcome.Monitors(); var b = new Goodbye(() => false) { Sound = false, Edge = all[0].L + 1 - all.Max(r => r.R) }; var o = new List<string>();
        void T(string n, bool ok) => o.Add((ok ? "ok   " : "FAIL ") + n); bool On(Func<bool> f) => app.Dispatcher.Invoke(f, DispatcherPriority.Background);
        new Thread(() => { try {
            Thread.Sleep(2000); var ears = b.Ears.ToList(); T("listening on " + ears.Count, ears.Count > 0); var s = System.Diagnostics.Stopwatch.StartNew();
            SendMessageW(ears[0], 0x11, 0, unchecked((nint)0x80000000)); T($"signing out is left alone ({s.ElapsedMilliseconds} ms)", s.ElapsedMilliseconds < 300 && On(() => !b.Black));
            s.Restart(); bool yes = ears.All(e => SendMessageW(e, 0x11, 0, 0) == 1); T($"turning off: goodbye played, answer yes after {s.ElapsedMilliseconds} ms, {Goodbye.Fps:0} frames a second", yes && s.ElapsedMilliseconds is > 3900 and < 4900); T("still black afterwards", On(() => b.Black));
            SendMessageW(ears[0], 0x16, 0, 0); Thread.Sleep(500); T("cancelled: desktop back, program still running", On(() => !b.Black));
            s.Restart(); SendMessageW(ears[0], 0x11, 0, 0); T($"works a second time ({s.ElapsedMilliseconds} ms)", s.ElapsedMilliseconds is > 3900 and < 4900 && On(() => b.Black));
            app.Dispatcher.Invoke(b.Clear); app.Dispatcher.Invoke(() => b.Then("/a")); Thread.Sleep(2500); bool mid = On(() => b.Black); Thread.Sleep(3500); T("menu button: goodbye first, desktop back if Windows refuses", mid && On(() => !b.Black));     // /a only cancels a planned shutdown
            // Lock, sleep and hibernate with a pretend lock.
            int locks = 0; Away? went = null; b.LockIt = () => { locks++; return true; }; b.Down = h => went = h;
            s.Restart(); app.Dispatcher.Invoke(() => b.Rest(Away.Lock)); T("a key is kept during the goodbye", b.Key()); while (locks == 0 && s.ElapsedMilliseconds < 7000) Thread.Sleep(5); T($"lock: comes after the goodbye ({s.ElapsedMilliseconds} ms), black until then", s.ElapsedMilliseconds is > 3900 and < 4900 && On(() => b.Black && b.Resting));
            app.Dispatcher.Invoke(b.Locked); T("locked: our black screen is gone, keys are free", On(() => !b.Black && !b.Resting) && !b.Key());
            s.Restart(); locks = 0; app.Dispatcher.Invoke(() => b.Rest(Away.Hibernate)); Thread.Sleep(1100); b.Key(); while (locks == 0 && s.ElapsedMilliseconds < 7000) Thread.Sleep(5); T($"a key makes the lock come at once ({s.ElapsedMilliseconds} ms)", s.ElapsedMilliseconds < 1500);
            app.Dispatcher.Invoke(b.Locked); Thread.Sleep(1600); T("hibernate follows the lock", went == Away.Hibernate);
            b.LockIt = () => false; app.Dispatcher.Invoke(() => b.Rest(Away.Lock)); Thread.Sleep(1100); b.Key(); Thread.Sleep(6600); T("no lock: the desktop comes back", On(() => !b.Black && !b.Resting));
        } catch (Exception e) { o.Add("FAIL " + e); } File.WriteAllLines(Path.Combine(Library.Data, "bye-result.txt"), o); app.Dispatcher.BeginInvoke(() => { b.Clear(); app.Shutdown(); }); }) { IsBackground = true }.Start();
        return app.Run();
    }

    /// Plays the animation far outside the screens and writes down how smooth it was.
    static int Smooth() {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var w = new Welcome(Greeting.Text) { Sound = false }; w.OffScreen(); var times = new List<double>(); var s = System.Diagnostics.Stopwatch.StartNew(); double last = -1;
        CompositionTarget.Rendering += (_, e) => { var t = s.Elapsed.TotalMilliseconds; if (last >= 0) times.Add(t - last); last = t; if (!w.Busy) { times.Sort(); File.WriteAllText(Path.Combine(Library.Data, "smooth.txt"), $"frames {times.Count} in {t:0} ms, middle {times[times.Count / 2]:0.0} ms, 95% under {times[(int)(times.Count * .95)]:0.0} ms, worst {times[^1]:0.0} ms, closed by itself: yes"); app.Shutdown(); } };
        w.Play(); app.Run(); return 0;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindowW(string c, string n);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    /// Counts how many different frames really arrive on the monitor. --pace [--old]
    static int Pace(bool old) {
        var args = Environment.GetCommandLineArgs(); Curtain.Test = args.Contains("empty") ? "empty" : args.Contains("one") ? "one" : ""; var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var w = new Welcome(Greeting.Text) { Sound = false }; w.AtTheEdge();
        int changes = 0, reads = 0; bool run = true; var bins = new int[19]; var s = new System.Diagnostics.Stopwatch();
        var look = new Thread(() => { var dc = GetDC(IntPtr.Zero); uint was = 0; while (run) { var c = GetPixel(dc, 0, 500); reads++; if (c != was) { was = c; changes++; int b = (int)(s.Elapsed.TotalSeconds * 2); if (b < 19) bins[b]++; } } }) { IsBackground = true };
        var cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime; bool started = false;
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) }; t.Tick += (_, _) => { if (!started) { started = true; t.Interval = TimeSpan.FromMilliseconds(100); s.Start(); look.Start(); w.Play(); return; } if (args.Contains("click") && s.Elapsed.TotalSeconds > 3) PostMessageW(FindWindowW("GlassStartIntro", null), 0x201, 0, 0); if (w.Busy) return; run = false; t.Stop(); var sec = s.Elapsed.TotalSeconds;
            Note($"{(old ? "OLD" : "NEW")} {Curtain.Test} reached the monitor: {changes / sec:0} a second ({reads / sec:0} looks a second), each half second: {string.Join(" ", bins.Select(b => b * 2))}, processor {(System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalSeconds - sec:0.0} s"); app.Shutdown(); }; t.Start(); app.Run(); return 0;
    }

    /// Draws moments of the welcome animation over a picture: --frames out.png backdrop.jpg
    static int Frames(string[] a) {
        var app = new Application(); bool bye = a.Contains("--bye"); double[] ts = bye ? [.1, .3, .45, .6, .8, 1.0, 1.3, 1.6, 1.95, 2.15, 2.32, 2.8, 3.55, 3.75, 3.92] : a.Contains("--words") ? [.5, .9, 1.4, 1.9, 2.4, 2.72, 2.9, 3.3, 3.8, 4.15, 4.28, 4.38, 4.6, 5.0, 5.6] : [3.4, 4.4, 4.95, 5.2, 5.45, 5.7, 5.95, 6.2, 6.5, 6.88, 7.35, 7.98, 8.2, 8.4, 8.6]; var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
        var both = new[] { new Native.RECT { L = 0, T = 0, R = 1920, B = 1080 }, new Native.RECT { L = 1920, T = -3, R = 3840, B = 1077 } };
        int sc = Array.IndexOf(a, "--screens"); if (sc > 0) { int x = 0; both = [.. a[sc + 1].Split('+').Select(v => { var p = v.Split('x'); var r = new Native.RECT { L = x, T = 0, R = x + int.Parse(p[0]), B = int.Parse(p[1]) }; x = r.R; return r; })]; }     // --screens 1366x768 or 1080x1920+2560x1440
        int allT = both.Min(m => m.T), allW = both.Max(m => m.R), allH = both.Max(m => m.B) - allT; var way = new Flight(both); var stage = new Stage(); var both2 = both.Select(m => new Curtain(1920, 1920.0 * (m.B - m.T) / (m.R - m.L), bye ? Greeting.Bye : Greeting.Text, way, m)).ToList(); var bg = new BitmapImage(new Uri(a[2]));
        foreach (var t in ts) {
            var pair = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(3) };
            var pic = stage.Picture(allW, allH, p => { foreach (var c in both2) { c.At(t); if (bye) c.DrawBye(p, 0, allT); else c.Draw(p, 0, allT); } });
            pair.Children.Add(new System.Windows.Controls.Grid { Width = 801, Height = 226, Children = { new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Children = { new System.Windows.Controls.Image { Source = bg, Stretch = Stretch.UniformToFill }, new System.Windows.Controls.Image { Source = bg, Stretch = Stretch.UniformToFill } } }, new System.Windows.Controls.Image { Source = pic, Stretch = sc > 0 ? Stretch.Uniform : Stretch.Fill } } });
            g.Children.Add(pair);
        }
        var size = new Size(2430, 1160); g.Background = Brushes.DimGray; g.Measure(size); g.Arrange(new Rect(size)); g.UpdateLayout(); var b = new RenderTargetBitmap(2430, 1160, 96, 96, PixelFormats.Pbgra32); b.Render(g);
        var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var f = File.Create(a[1]); e.Save(f); return 0;
    }

    /// Opens and closes the menu far outside the screens: writes how smooth it was, then draws moments of it over a picture. --menu out.png backdrop.jpg
    static int MenuCheck(string[] a) {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext()); Library.LoadPrefs(); Library.Load();
        var w = new Launcher(); w.Warm(); var far = new Native.RECT { L = -9000, T = 0, R = -7080, B = 1080 }; var s = System.Diagnostics.Stopwatch.StartNew(); var shots = new List<BitmapSource>(); int round = 0; double t0 = 0, last = -1; bool shutting = false; var gaps = new List<double>(); var report = new List<string>();
        double[] at = [30, 80, 140, 220, 330, 700, 60, 110, 150]; int next = 0;
        void Begin() { t0 = s.Elapsed.TotalMilliseconds; last = -1; shutting = false; gaps.Clear(); w.Appear(far, false); }
        CompositionTarget.Rendering += (_, _) => {
            if (round is 0 or > 5) return; double n = s.Elapsed.TotalMilliseconds, t = n - t0; if (last >= 0) { gaps.Add(n - last); if (n - last > 30) report.Add($"    gap {n - last:0} ms ending at {t:0} ms ({(shutting ? "closing" : "opening")})"); } else report.Add($"round {round}: first frame after {t:0} ms"); last = n;
            if (round == 5 && next < at.Length && shutting == next > 5 && t >= at[next]) { var b = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32); b.Render(w.Root); shots.Add(b); next++; }
            if (!shutting && t > 1000) { shutting = true; t0 = n; w.Shut(); }
        };
        w.IsVisibleChanged += (_, _) => {
            if (w.IsVisible) return; gaps.Sort(); if (gaps.Count > 0) report.Add($"  {gaps.Count} frames, middle {gaps[gaps.Count / 2]:0.0} ms, 95% under {gaps[(int)(gaps.Count * .95)]:0.0}, worst {gaps[^1]:0.0}");
            if (round < 5) { round++; app.Dispatcher.BeginInvoke(DispatcherPriority.Background, Begin); return; }
            File.WriteAllLines(Path.Combine(Library.Data, "menu.txt"), report); var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 }; var bg = new BitmapImage(new Uri(a[2]));
            foreach (var x in shots) g.Children.Add(new System.Windows.Controls.Grid { Margin = new Thickness(1), Children = { new System.Windows.Controls.Image { Source = bg, Stretch = Stretch.UniformToFill }, new System.Windows.Controls.Image { Source = x } } });
            var size = new Size(1920, 1080); g.Measure(size); g.Arrange(new Rect(size)); g.UpdateLayout(); var o = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32); o.Render(g); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(o)); using (var f = File.Create(a[1])) e.Save(f); app.Shutdown();
        };
        var go = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) }; go.Tick += (_, _) => { go.Stop(); round = 1; Begin(); }; go.Start(); app.Run(); return 0;
    }

    /// Draws a view into a picture without opening a window: --shot out.png view backdrop.jpg [search]
    static int Shot(string[] a) {
        var app = new Application(); SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext()); Library.LoadPrefs(); Library.Load();
        var w = new Launcher(); var bg = new BitmapImage(new Uri(a[3])); w.Prepare(bg, a[2]); if (a.Length > 4 && !a[4].StartsWith("--")) w.Type(a[4]);
        var r = w.Root; w.Content = null; int sz = Array.IndexOf(a, "--size"); var size = sz > 0 ? Size.Parse(a[sz + 1]) : new Size(1920, 1080);
        void Lay() { r.Measure(size); r.Arrange(new Rect(size)); r.UpdateLayout(); }
        Lay(); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
        t.Tick += (_, _) => { t.Stop(); Lay(); var b = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32); b.Render(r); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(a[1])) e.Save(f); app.Shutdown(); };
        t.Start(); app.Run(); return 0;
    }
}
