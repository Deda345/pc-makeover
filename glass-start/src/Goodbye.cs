using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
namespace GlassStart;

/// The end of the day: the desktop closes into a dot, "Goodbye," and the name appear, then the light goes out like an old television. bye.py uses the same times.
partial class Curtain {
    public const double Shut = .75, Bye = .8, Name = 1.7, NameLand = 2.3, Out = 3.35, Dark = 3.85, ByeEnd = 4.1;
    public void DrawBye(Painter d, int L, int T) { d.On(ox - L, oy - T, w / k, h / k, 1 / k); PaintBye(d); d.Off(); }
    void PaintBye(Painter d) {
        double cx = w / 2, cy = h / 2, u = h / 1080, full = way.Reach * k, small = 9 * u; var stop = Here(way.Stop); double tx = stop.X, ty = stop.Y;
        double q = P(t, 0, Shut), shut = q * q * (3 - 2 * q), r = t < Shut ? full * (1 - shut) : 0, open = 1 - shut;
        d.Night(w, h, stop, r);
        double shake = 7 * u * (.5 * Kick(t, Shut, .1) + .6 * Kick(t, NameLand, .12)); d.Shift(Math.Sin(t * 97) * shake, Math.Cos(t * 83) * shake);
        if (r > 0) {
            double left = Math.Min(1, shut * 5), band = (26 + 150 * Math.Sin(Math.PI * open)) * u, R = r + band, e = r / R; byte A(double a) => (byte)(a * left);
            d.Edge([(Math.Max(0, e - .012), Color.FromArgb(0, 255, 255, 255)), (e, Color.FromArgb(A(255), 255, 255, 255)), (e + (1 - e) * .12, Color.FromArgb(A(190), 160, 212, 255)), (e + (1 - e) * .45, Color.FromArgb(A(60), 90, 150, 255)), (1, Color.FromArgb(0, 60, 110, 255))], stop, R);
        }
        double spark = Kick(t, Shut, .15); Ball(d, streak, tx, ty, w * (.2 + .3 * spark), (3 + 7 * spark) * u, spark); Ball(d, glowBall, tx, ty, 420 * u * spark, 420 * u * spark, spark);
        if (t >= Shut) Ball(d, white, tx, ty, small * spark, small * spark, 1);

        double show = OutQ(P(t, Shut, 1.6)), off = InC(P(t, Out, Dark)), life = 1 - P(t, Out, Dark);
        if (side) GalaxyBye(d, cx, cy, u); else Ball(d, warmBall, cx, cy + h * .02, w * .42, h * .26, .32 * show * life);
        // The dust is thrown out of the dot and slowly sinks.
        double burst = OutQ(P(t, Shut, Shut + 1.8)); foreach (var p in dust) Ball(d, p.B, cx + p.X * burst + Math.Sin(t * .5 + p.Phase) * 26 * u * p.Z, cy + p.Y * burst + (t - Shut) * 16 * u * p.Z, p.Size, p.Size, show * life * p.Z * (.45 + .4 * Math.Sin(t * 2.6 + p.Phase)));

        if (side) return;     // the words are only on the screen where the dot is
        double sw = P(t, NameLand + .1, Out - .1), so = Math.Sin(sw * Math.PI), fx = (sw * 1.3 - .65) * w, room = InOut(P(t, Name + .05, NameLand + .1)), land = Kick(t, NameLand, .2);
        if (t < Dark) foreach (var l in letters) {
            double n = l.Second ? P(t, Name + l.Delay, NameLand + l.Delay * .35) : P(t, Bye + l.Delay * .8, Bye + .55 + l.Delay * .8), e = OutQ(n); if (n <= 0) continue;
            double sweep = l.Second ? Math.Exp(-Math.Pow((l.X - fx) / (w * .07), 2)) : 0, grow = l.Second ? 1 + .04 * land : 1 + .5 * (1 - e), dim = l.Second ? 1 : 1 - .25 * room;
            // The name comes down from above this time, the other way round from the welcome.
            double y = l.Second ? -(h * .62) * (1 - e) + h * .035 : -h * .135 * room, x = l.X * (1 + .15 * (1 - e)), sx = grow * (1 + .5 * off), sy = grow * (1 - .985 * off); x *= 1 + .5 * off; y *= 1 - off;
            void Pic(Pic b, double o, double tall = 1, double dy = 0) { if (o <= .003) return; double bw = b.W * l.Scale * sx, bh = b.H * l.Scale * sy * tall; d.Image(b, o, new Rect(cx + x - bw / 2, cy + y + dy - bh / 2, bw, bh)); }
            if (l.Second && n < 1) for (int g = 1; g <= 5; g++) { double back = P(t - g * .028, Name + l.Delay, NameLand + l.Delay * .35); Pic(l.Glow, .34 * (1 - g * .16) * (1 - e * .6), 1 + g * .25, -h * .62 * (OutQ(n) - OutQ(back))); }
            Pic(l.Glow, ((1 - e) * n * 2.4 + .34 + .9 * sweep + (l.Second ? .9 * land : 0)) * dim + off); Pic(l.Sharp, Math.Min(1, n * (l.Second ? 3 : 1.4)) * dim); if (sweep > .05) Pic(l.Glow, sweep * .9);
        }
        Ball(d, streak, cx, cy + h * .115, w * (.2 + .28 * OutQ(P(t, NameLand, NameLand + .5))), (2 + 6 * land) * u, land); Ball(d, warmBall, cx, cy + h * .06, w * .5, h * .3, land * .7);
        Ball(d, streak, cx + fx, cy + h * .035, w * .34, 3.2 * u, so * .8); Ball(d, glowBall, cx + fx, cy + h * .035, 70 * u, 70 * u, so * .45);
        // Everything is squeezed into a line of light, the line runs together into a point, and the point goes out.
        double line = P(t, Out + .15, Dark), gone = P(t, Dark - .05, ByeEnd - .05); if (line > 0 && gone < 1) { double half = w * .5 * (1 - InOut(P(t, Dark - .12, ByeEnd - .1))) + 6 * u; Ball(d, streak, cx, cy, half, (3 + 5 * line) * u, line * (1 - gone * gone)); Ball(d, glowBall, cx, cy, (60 + 120 * line) * u, (60 + 120 * line) * u, line * .8 * (1 - gone)); }
    }
}

enum Away { Lock, Sleep, Hibernate }

/// Plays the goodbye before the PC locks, sleeps, turns off or restarts, then keeps the screens black until Windows is done.
class Goodbye {
    readonly System.Media.SoundPlayer sound = new(Greeting.Sound("bye")); readonly Func<bool> busy;
    Stage stage; List<Curtain> screens = []; readonly Stopwatch time = new(); DispatcherTimer after; bool played, elsewhere; int L, T, W, H;
    public bool Sound = true; public int Edge; public static double Fps; public bool Black => stage != null;
    public Goodbye(Func<bool> introBusy) {
        busy = introBusy; try { sound.Load(); } catch (Exception e) { Program.Log(e); }
        SetProcessShutdownParameters(0x3FF, 0);     // Windows asks this program first, while the desktop still looks normal
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, Listen);
        Microsoft.Win32.SystemEvents.SessionSwitch += (_, e) => { if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Background, Locked); };
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => { try { Prepare(); var l = screens; screens = []; Task.Run(() => Warm(l)); } catch (Exception e) { Program.Log(e); } });     // draws the letters now, there is no time for it later
    }
    /// From the menu: goodbye first, then the real thing. args is what shutdown.exe gets.
    public void Then(string args) {
        if (stage != null) return; SetProcessShutdownParameters(0x100, 0);     // now this one goes last, so it stays black to the end
        void Go() { try { var p = Process.Start(new ProcessStartInfo("shutdown.exe", args) { UseShellExecute = false, CreateNoWindow = true }); p.EnableRaisingEvents = true; p.Exited += (_, _) => { if (p.ExitCode != 0) { Program.Note("shutdown.exe said " + p.ExitCode); Application.Current?.Dispatcher.BeginInvoke(Clear); } }; } catch (Exception e) { Program.Log(e); Clear(); } }
        if (!Library.P.GoodbyeOn) Go(); else Play(Go);
    }
    // Lock, sleep and hibernate: goodbye, then the real lock. The intro puts its own black screen up when Windows says "locked", so this one goes away then.
    DispatcherTimer late; volatile bool resting; long restAt; Action skipNow; public Func<bool> LockIt = Native.LockWorkStation; public Action<Away> Down = Real;
    public bool Resting => resting;
    public void Rest(Away how) {
        if (stage != null || resting) return; resting = true; restAt = Environment.TickCount64; Program.Note(how + ", saying goodbye");
        void Go() {
            // Whatever goes wrong in the animation, the lock itself always comes.
            if (!LockIt()) Program.Note("Windows refused to lock, code " + Marshal.GetLastWin32Error());
            late = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; late.Tick += (_, _) => { Program.Note("No lock came, showing the desktop again"); Rested(); }; late.Start();
            if (how != Away.Lock) { var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) }; t.Tick += (_, _) => { t.Stop(); Task.Run(() => Down(how)); }; t.Start(); }
        }
        if (Library.P.GoodbyeOn && !busy() && Welcome.Locked() != true) Play(Go); else Go();
    }
    public static void Real(Away how) { if (how == Away.Lock) Native.LockWorkStation(); else if (!Native.SetSuspendState(how == Away.Hibernate, false, false)) Program.Note(how + " was refused by Windows"); }
    void Rested() { late?.Stop(); late = null; resting = false; Clear(); }
    /// Windows says the PC is locked now. Runs after the intro has put up its black screen.
    public void Locked() { if (resting) Rested(); }
    /// A key during the goodbye does not reach the programs behind it, it only makes the lock come at once. The keys that started it do not count.
    public bool Key() { if (!resting) return false; if (Environment.TickCount64 - restAt > 900) Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Send, () => skipNow?.Invoke()); return true; }
    /// The first drawing in a program wakes up the graphics driver, which can take a second. Windows does not wait that long, so it is done early, into memory.
    static void Warm(List<Curtain> l) { try { using var s = new Stage(); s.Picture(64, 64, p => { foreach (var c in l) { c.At(2.4); c.DrawBye(p, 0, 0); } }); } catch (Exception e) { Program.Log(e); } }
    void Prepare() {
        var all = Welcome.Monitors(); var way = new Flight(all); L = all.Min(r => r.L); T = all.Min(r => r.T); W = all.Max(r => r.R) - L; H = all.Max(r => r.B) - T;
        screens = [.. all.Select(r => new Curtain(1920, 1920.0 * (r.B - r.T) / (r.R - r.L), Greeting.Bye, way, r))];
    }
    /// A click during the animation skips to the end of it.
    public void Play(Action done) {
        bool finished = false; Stage own = null; void Finish() { if (finished) return; finished = true; if (own != null && stage != own) { done(); return; } skipNow = null; if (!resting) {     // cancelled in the meantime: a later goodbye must still be able to play
            played = true; Watch(); } done(); }
        try {
            var ready = Stopwatch.StartNew(); Prepare(); var s = own = stage = new Stage(); bool skip = false; s.Clicked = () => { if (!finished) skip = true; else if (!resting) Clear(); }; skipNow = () => skip = true;
            s.Open(L + Edge, T, W, H); for (double t = .2; t < Curtain.ByeEnd; t += .5) s.Rehearse(p => Draw(p, t)); s.Once(p => Draw(p, 0)); s.Unveil();
            if (Sound && Library.P.WelcomeSound) try { sound.Play(); } catch (Exception e) { Program.Log(e); } int n = 0; time.Restart(); var prep = ready.ElapsedMilliseconds;
            s.Run(p => { var t = skip ? Curtain.ByeEnd : time.Elapsed.TotalSeconds; n++; Draw(p, Math.Min(t, Curtain.ByeEnd)); return t < Curtain.ByeEnd; }, bad => { Fps = n / time.Elapsed.TotalSeconds; if (bad != null) Program.Log(bad); Program.Note($"Goodbye drew {n} frames, {Fps:0} a second, ready after {prep} ms"); Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Send, () => { if (bad != null && !resting) Clear(); Finish(); }); });
        } catch (Exception e) { Program.Log(e); Clear(); Finish(); }
    }
    void Draw(Painter p, double t) { foreach (var c in screens) { c.At(t); c.DrawBye(p, L, T); } }
    /// Never leave a black screen behind: if the shutdown was cancelled the desktop comes back, and after 40 seconds in any case.
    void Watch() {
        after?.Stop(); var since = Stopwatch.StartNew(); elsewhere = false; after = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        after.Tick += (_, _) => { bool here = Welcome.DesktopShowing(); if (!here) { elsewhere = true; since.Restart(); } else if (elsewhere || since.Elapsed.TotalSeconds > 40) { Program.Note("The PC stayed on, showing the desktop again"); Clear(); } }; after.Start();
    }
    public void Clear() { after?.Stop(); played = false; var s = stage; stage = null; screens = []; try { s?.Dispose(); } catch (Exception e) { Program.Log(e); } SetProcessShutdownParameters(0x3FF, 0); }

    // Shutting down the normal Windows way: Windows asks every program first and waits up to 5 seconds, just long enough.
    delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l); delegate bool Each(IntPtr h, IntPtr l);
    [DllImport("kernel32.dll")] static extern bool SetProcessShutdownParameters(uint level, uint flags);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread, Each f, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder b, int n);
    [DllImport("user32.dll")] static extern IntPtr SetWindowLongPtrW(IntPtr h, int what, IntPtr v);
    [DllImport("user32.dll")] static extern IntPtr CallWindowProcW(IntPtr f, IntPtr h, uint m, IntPtr w, IntPtr l);
    readonly Dictionary<IntPtr, IntPtr> old = []; WndProc mine; public IReadOnlyCollection<IntPtr> Ears => old.Keys;
    /// WPF would close the whole launcher as soon as Windows asks, even if the shutdown is cancelled afterwards. So the question is answered here.
    void Listen() {
        mine = Heard; var f = Marshal.GetFunctionPointerForDelegate(mine);
        EnumThreadWindows(GetCurrentThreadId(), (h, _) => { var b = new StringBuilder(200); GetClassNameW(h, b, 200); if (b.ToString().StartsWith("HwndWrapper")) old[h] = 0; return true; }, 0);
        foreach (var h in old.Keys.ToList()) old[h] = SetWindowLongPtrW(h, -4, f);
    }
    IntPtr Heard(IntPtr h, uint m, IntPtr w, IntPtr l) {
        const uint Ask = 0x11, End = 0x16; const long SignOut = 0x80000000, Update = 1;
        if (m == Ask) { if ((l & (SignOut | Update)) == 0) Hold(); return 1; }
        if (m == End) { if (w == 0) { if (stage != null) { Program.Note("The shutdown was cancelled"); Application.Current.Dispatcher.BeginInvoke(Clear); } } else if ((l & Update) != 0) Application.Current.Dispatcher.BeginInvoke(Application.Current.Shutdown); return 0; }
        return CallWindowProcW(old[h], h, m, w, l);
    }
    void Hold() {
        if (stage != null || played || busy() || !Library.P.GoodbyeOn || Welcome.Locked() == true) return; Program.Note("Windows is turning off, saying goodbye");
        var wait = new DispatcherFrame(); var limit = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.7) }; limit.Tick += (_, _) => wait.Continue = false; limit.Start(); Play(() => wait.Continue = false); if (!played) Dispatcher.PushFrame(wait); limit.Stop(); if (!played) { played = true; Watch(); }
    }
}
