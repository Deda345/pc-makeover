using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
namespace GlassStart;

/// Puts the black screens up while the PC is locked and plays the animation when it is unlocked.
class Welcome {
    readonly string text; List<Curtain> screens = []; Stage stage; int L, T, W, H, moved; readonly Stopwatch time = new(); readonly System.Media.SoundPlayer sound = new(System.IO.Path.Combine(Library.Home, Greeting.Guest ? "intro-other.wav" : "intro.wav")); readonly DispatcherTimer guard = new() { Interval = TimeSpan.FromMilliseconds(700) }; bool playing; int seen;
    readonly List<double> gaps = []; double lastFrame; bool mark; int frame;
    public bool Sound = true; public bool Busy => stage != null;
    public Welcome(string text) {
        this.text = text; try { sound.Load(); } catch (Exception e) { Program.Log(e); }
        SystemEvents.SessionSwitch += (_, e) => Application.Current.Dispatcher.BeginInvoke(() => {
            if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock) Program.Note($"{e.Reason}, Windows says locked: {Locked()}");
            if (e.Reason is SessionSwitchReason.SessionLock && !Native.FullscreenApp()) Cover();
            else if (e.Reason is SessionSwitchReason.SessionUnlock && Busy) Play();
        });
        // Never leave a black screen behind: if Windows says the PC is unlocked and nothing is playing, play and go away.
        guard.Tick += (_, _) => { if (playing) { if (time.Elapsed.TotalSeconds > Curtain.End + 2) Clear(); return; } seen = Locked() == false ? seen + 1 : 0; if (seen >= 3) { Program.Note("Unlocked without a message, playing now"); Play(); } };
    }
    public void Cover() {
        Clear(); Show(0, false); seen = 0; guard.Start();
    }
    /// After a restart: black at once, then wait behind the Windows "Welcome" screen and play the moment the desktop is really showing.
    public void SignIn() {
        Cover(); guard.Stop(); var since = Stopwatch.StartNew(); var look = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(40) };
        look.Tick += (_, _) => {
            if (!Busy || playing) { look.Stop(); return; }
            if (Locked() == true) { look.Stop(); guard.Start(); Program.Note("Signed in but locked, waiting for the unlock"); }
            else if (DesktopShowing()) { look.Stop(); guard.Start(); Program.Note($"Signed in, desktop showing after {since.ElapsedMilliseconds} ms, playing"); Play(); }
            else if (since.Elapsed.TotalSeconds > 60) { look.Stop(); Program.Note("Signed in, but the desktop never showed"); Clear(); }
        };
        look.Start();
    }
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetUserObjectInformationW(IntPtr h, int what, char[] b, int size, out int need);
    /// "Welcome" and the password screen live on a separate, protected desktop. This says whether the normal one is in front.
    public static bool DesktopShowing() {
        var d = OpenInputDesktop(0, false, 1); if (d == IntPtr.Zero) return false;
        try { var b = new char[64]; return GetUserObjectInformationW(d, 2, b, 128, out _) && new string(b).TrimEnd('\0').StartsWith("Default", StringComparison.OrdinalIgnoreCase); } finally { CloseDesktop(d); }
    }
    public void OffScreen() { Show(-9000, false); guard.Start(); }
    /// For the speed test: full size, but only the last dark column of pixels is on a real screen. That column changes with every frame.
    public void AtTheEdge() { var all = Monitors(); Show(all[0].L + 1 - all.Max(r => r.R), true); guard.Start(); }
    public static List<Native.RECT> Monitors() { var l = new List<Native.RECT>(); EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr m, IntPtr _, ref Native.RECT r, IntPtr _) => { l.Add(r); return true; }, IntPtr.Zero); return [.. l.OrderBy(r => r.L)]; }
    void Show(int move, bool test) {
        moved = move; mark = test; var all = Monitors(); var way = new Flight(all); L = all.Min(r => r.L); T = all.Min(r => r.T); W = all.Max(r => r.R) - L; H = all.Max(r => r.B) - T;
        foreach (var r in all) { screens.Add(new Curtain(1920, 1920.0 * (r.B - r.T) / (r.R - r.L), text, way, r)); if (Curtain.Test == "one") break; } Build();
    }
    void Build() {
        stage = new Stage(); try { stage.Clicked = Clear; stage.Open(L + moved, T, W, H); for (double t = .5; t < Curtain.End; t += .7) stage.Rehearse(p => Draw(p, t)); stage.Once(p => Draw(p, 0)); stage.Unveil(); } catch (Exception e) { Program.Log(e); Drop(); }
    }
    void Draw(Painter p, double t) { foreach (var c in screens) { c.At(t); c.Draw(p, L, T); } if (mark) p.Mark(W - 3, H, (byte)(++frame % 2 * 40 + 8)); }
    public void Play() {
        if (playing || !Busy) return; if (!stage.Alive) { Program.Note("The graphics driver restarted while locked, building the intro again"); stage.Dispose(); stage = null; Build(); if (!Busy) return; }
        playing = true; if (Sound && Library.P.WelcomeSound) try { sound.Play(); } catch (Exception e) { Program.Log(e); } gaps.Clear(); lastFrame = 0; time.Restart(); var mine = stage;
        stage.Run(p => { var t = time.Elapsed.TotalSeconds; if (lastFrame > 0) gaps.Add((t - lastFrame) * 1000); lastFrame = t; Draw(p, Math.Min(t, Curtain.End)); return t < Curtain.End; }, bad => Application.Current?.Dispatcher.BeginInvoke(() => { if (bad != null) Program.Log(bad); if (stage == mine) Clear(); }));
    }
    void Drop() { var s = stage; stage = null; screens = []; try { s?.Dispose(); } catch (Exception e) { Program.Log(e); } }
    void Clear() {
        var was = playing; if (was && time.Elapsed.TotalSeconds < Curtain.End) sound.Stop(); guard.Stop(); playing = false; time.Reset(); Drop();
        if (was && gaps.Count > 5) { gaps.Sort(); Program.Note($"Intro drew {gaps.Count} frames, {1000 / gaps[gaps.Count / 2]:0} a second, 95% under {gaps[(int)(gaps.Count * .95)]:0.0} ms, slowest {gaps[^1]:0} ms"); }
    }

    delegate bool MonProc(IntPtr m, IntPtr dc, ref Native.RECT r, IntPtr d);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonProc p, IntPtr d);
    [DllImport("wtsapi32.dll")] static extern bool WTSQuerySessionInformationW(IntPtr server, int session, int info, out IntPtr buf, out int size);
    [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr p);
    /// Asks Windows whether this session is locked. The lock screen picture sits on the normal desktop, so looking at the desktop is not enough. null: unknown.
    public static bool? Locked() {
        if (!WTSQuerySessionInformationW(IntPtr.Zero, -1, 25, out var p, out var n)) return null;
        try { return n < 20 ? null : Marshal.ReadInt32(p, 16) switch { 0 => true, 1 => false, _ => null }; } finally { WTSFreeMemory(p); }
    }
}
