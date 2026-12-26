using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace GlassDesk;

/// Replaces the Windows taskbar by one glass dock per monitor. The real one is only hidden, so its strip stays free.
sealed partial class DockModule : IModule {
    public string Name => "Dock"; const string oldPins = @"C:\Users\dex\desktop-look\taskbar-pins.xml";
    DockPrefs prefs = new(); DockWorker work; DockSigns signs; DockLabel label; DockPop pop; List<DockBar> bars = []; Dispatcher ui; HwndSource ear; DockNative.WinEvent heard; readonly List<IntPtr> hooks = [];
    readonly DispatcherTimer tick = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) }, soon = new() { Interval = TimeSpan.FromMilliseconds(40) }, soonFull = new() { Interval = TimeSpan.FromMilliseconds(60) }, redo = new() { Interval = TimeSpan.FromMilliseconds(600) }, peek = new() { Interval = TimeSpan.FromMilliseconds(70) };
    bool live, on, busy, again; int looksDone, news; int shellMsg, bornMsg, beat, minute = -1; long young, away; string shape; IntPtr active, frontHook, barHook; uint barPid; HashSet<IntPtr> known = [], trays = []; readonly HashSet<IntPtr> flashing = [];
    (List<DockApp> pins, List<DockApp> others) apps = ([], []); (DockItem i, long at) popWas; readonly ConcurrentDictionary<string, (BitmapSource pic, string name)> looks = new(); readonly Dictionary<string, int> tries = [];

    public DockModule() {
        tick.Tick += (_, _) => Beat(); soon.Tick += (_, _) => { soon.Stop(); Refresh(); }; soonFull.Tick += (_, _) => { soonFull.Stop(); CheckFull(); }; redo.Tick += (_, _) => { redo.Stop(); if (Shape() != shape) Build(); else HideTaskbars(); }; peek.Tick += (_, _) => PeekStep();
    }
    public void Start() => Begin(true);
    /// live = false is for checks: nothing of Windows is hidden and the dock stays off the screens.
    void Begin(bool live) {
        this.live = live; on = true; ui = Dispatcher.CurrentDispatcher; prefs = Settings.Get<DockPrefs>("Dock"); work = new(); signs = new(work, () => ui.BeginInvoke(Signs)); label = new(); pop = new(); pop.Gone = () => popWas = (pop.For, Environment.TickCount64);
        if (!prefs.Seeded) work.Do(() => { List<DockPin> l = []; try { l = DockNative.OldPins(oldPins); } catch (Exception e) { Log.Error(e); } ui.BeginInvoke(() => { if (!on || prefs.Seeded) return; prefs.Pins = l; if (l.Count > 0) { prefs.Seeded = true; Keep(); } Poke(); }); });
        // A hidden top-level window hears what Windows tells every taskbar: windows opened, closed, activated, flashing, a new Explorer, other monitors.
        ear = new HwndSource(new HwndSourceParameters("Glass Desk ear") { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x08000080, PositionX = -9000, PositionY = 0, Width = 1, Height = 1 }); ear.AddHook(Hear); shellMsg = DockNative.RegisterWindowMessageW("SHELLHOOK"); bornMsg = DockNative.RegisterWindowMessageW("TaskbarCreated"); DockNative.RegisterShellHookWindow(ear.Handle);
        heard = Heard; foreach (var (a, b) in new[] { (3u, 3u), (0x16u, 0x17u), (0x8017u, 0x8018u) }) hooks.Add(DockNative.SetWinEventHook(a, b, 0, heard, 0, 0, 2));
        Hub.Unread += Unread; Hub.Quiet += Quiet; SetActive(Win.GetForegroundWindow()); Build(); tick.Start(); Refresh();
    }
    public void Stop() {
        if (live) Win.ShowTaskbar(true); if (!on) return; on = false; Hub.Unread -= Unread; Hub.Quiet -= Quiet; foreach (var t in new[] { tick, soon, soonFull, redo, peek }) t.Stop();
        foreach (var h in hooks) DockNative.UnhookWinEvent(h); hooks.Clear(); if (frontHook != 0) DockNative.UnhookWinEvent(frontHook); frontHook = 0; if (barHook != 0) DockNative.UnhookWinEvent(barHook); barHook = 0; barPid = 0; if (ear != null) { DockNative.DeregisterShellHookWindow(ear.Handle); ear.Dispose(); ear = null; }
        foreach (var b in bars) b.Close(); bars.Clear(); pop.Shut(); pop.Close(); label.Off(); label.Close(); signs.Stop(); work.Dispose(); known = []; flashing.Clear(); shape = null; young = 0; busy = again = false;
    }
    void Keep() => Settings.Set("Dock", prefs);

    // ---------- monitors ----------
    List<Win.RECT> Places() => live ? Win.Monitors() : [new Win.RECT { L = -9000, T = 0, R = -7080, B = 1080 }];
    static Win.RECT WorkOf(Win.RECT m) => Win.Work(Win.MonitorFromPoint(new Win.POINT { X = (m.L + m.R) / 2, Y = (m.T + m.B) / 2 }, 2));
    string Shape() => string.Join(";", Places().Select(m => { var w = WorkOf(m); return $"{m.L},{m.T},{m.R},{m.B},{w.B},{DockNative.Scale(m)}"; }));
    void Build() {
        pop.Shut(); label.Off(); peek.Stop(); foreach (var b in bars) b.Close(); shape = Shape(); minute = -1;
        bars = [.. Places().Select(m => new DockBar(this, m, live ? WorkOf(m) : m, DockNative.Scale(m)))]; HideTaskbars(); foreach (var b in bars) b.Face.Fill(apps, b.Room); Signs(); Tell(); Clock(); CheckFull(); foreach (var b in bars) b.Sync();
    }
    void HideTaskbars() { if (!live || !on) return; var all = Win.Taskbars(); trays = [.. all];
        // Windows being shown are only listened to in Explorer: browsers report thousands of parts of their pages this way.
        uint pid = 0; if (all.Count > 0) Win.GetWindowThreadProcessId(all[0], out pid); if (pid != barPid) { if (barHook != 0) DockNative.UnhookWinEvent(barHook); barPid = pid; barHook = pid == 0 ? 0 : DockNative.SetWinEventHook(0x8002, 0x8002, 0, heard, pid, 0, 2); }
         foreach (var h in all) if (Win.IsWindowVisible(h) && !bars.Any(b => b.Peek == h)) Win.ShowWindowAsync(h, 0); }
    bool hold;      // checks only
    void CheckFull() {
        if (hold) return; var seen = DockNative.Seen(); foreach (var b in bars) { b.Full = DockModel.Full(b.Mon, seen); if (b.Full) { if (b.Peek != 0) PeekEnd(b); if (pop.Open && b.Face.All.Contains(pop.For)) pop.Shut(); if (b.Open) label.Off(); } b.Sync(); }
    }
    void Beat() {
        HideTaskbars(); Clock(); CheckFull(); if (++beat % 10 == 0 || Environment.TickCount64 < young) Poke(); if (beat % 60 == 0) signs.Again();     // the full look every 10 seconds is only a safety net
    }
    void Clock() { var n = DateTime.Now; int m = n.Hour * 60 + n.Minute; if (m == minute) return; minute = m; foreach (var b in bars) b.Face.Clock(n); }
    void Signs() { if (on) foreach (var b in bars) b.Face.Signs(signs.Net, signs.Vol); }
    void Unread(int _) => ui.BeginInvoke(Tell); void Quiet(bool _) => ui.BeginInvoke(Tell); void Tell() { foreach (var b in bars) b.Face.Bell(Hub.UnreadCount, Settings.P.Quiet); }

    // ---------- news from Windows ----------
    IntPtr Hear(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done) {
        if (m == shellMsg) switch ((int)w & 0xFFFF) {
            case 1: young = Environment.TickCount64 + 5000; Poke(); break;                 // some programs say who they are only a moment after their window opens
            case 2: flashing.Remove(l); Poke(); break; case 4 or 0x8004: SoonFull(); break; case 0x35 or 0x36: CheckFull(); break;
            case 0x8006: var r = Root(l); if (r != active && flashing.Add(r)) States(); break;
        }
        else if (m == bornMsg) { HideTaskbars(); redo.Stop(); redo.Start(); } else if (m is 0x7E or 0x1A or 0x2E0) { redo.Stop(); redo.Start(); }
        return 0;
    }
    void Heard(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time) {
        news++;         if (!on || obj != 0 || child != 0 || h == 0) return;
        if (ev == 3) SetActive(h); else if (ev == 0x800B) SoonFull(); else if (ev is 0x16 or 0x17) SoonFull();
        else if (ev == 0x8002) { if (trays.Contains(h)) HideTaskbars(); }
        else if (known.Contains(h) || (Win.GetWindowLongW(h, -16) & 0x40000000) == 0 && (Win.GetWindowLongW(h, -20) & 0x80) == 0) Poke();     // not for every tooltip and button
    }
    static IntPtr Root(IntPtr h) { var r = Win.GetAncestor(h, 3); return r == 0 ? h : r; }
    void SetActive(IntPtr h) {
        active = h == 0 ? 0 : Root(h); flashing.Remove(active); flashing.Remove(h); States(); SoonFull(); if (active != 0 && !known.Contains(active)) Poke();
        // Going full screen or back only moves the front window, so only that one is listened to.
        if (frontHook != 0) DockNative.UnhookWinEvent(frontHook); frontHook = 0; uint t = h == 0 ? 0 : Win.GetWindowThreadProcessId(h, out _); if (t != 0) frontHook = DockNative.SetWinEventHook(0x800B, 0x800B, 0, heard, 0, t, 2);
    }
    void SoonFull() { if (on && !soonFull.IsEnabled) soonFull.Start(); }
    void Poke() { if (on && !soon.IsEnabled) soon.Start(); }
    void States() { foreach (var b in bars) b.Face.States(); }

    // ---------- windows and icons, looked up on the worker ----------
    readonly Dictionary<IntPtr, (uint pid, DockWin w, long born, long until)> met = []; long order;
    void Refresh() { if (busy) { again = true; return; } busy = true; var pins = prefs.Pins.ToList(); work.Do(() => { try { Look(pins); } finally { ui.BeginInvoke(() => { busy = false; if (again) { again = false; Poke(); } }); } }); }
    readonly Dictionary<IntPtr, long> fetched = [];
    void Look(List<DockPin> pins) {
        long now0 = Environment.TickCount64;
        looksDone++;         var hs = Win.Windows();
        foreach (var h in hs) if (Win.Parked(h) && now0 - fetched.GetValueOrDefault(h, -60000) > 30000) { Thread.Sleep(300); if (!Win.Parked(h)) continue; fetched[h] = now0; Win.Fetch(h); Log.Note("Dock brought a lost window back"); }
        foreach (var h in met.Keys.Except(hs).Where(h => !Win.IsWindow(h)).ToList()) met.Remove(h); long now = Environment.TickCount64;
        foreach (var h in hs) {
            Win.GetWindowThreadProcessId(h, out uint pid); bool old = met.TryGetValue(h, out var m) && m.pid == pid; if (old && now > m.until) continue;
            var (exe, id) = Win.App(h); met[h] = (pid, new DockWin(h, exe, id ?? "", DockModel.Host(exe) ? DockNative.CommandLine(pid) : ""), old ? m.born : ++order, old ? m.until : now + 5000);
        }
        var g = DockModel.Group(pins, hs.Select(h => met[h]).OrderBy(m => m.born).Select(m => m.w)); var all = g.pins.Concat(g.others).ToList(); Show(g, hs);
        var missing = all.Where(a => !looks.TryGetValue(a.Key, out var l) || l.pic == null && tries.GetValueOrDefault(a.Key) < 6).ToList(); if (missing.Count == 0) return; foreach (var a in missing) { tries[a.Key] = tries.GetValueOrDefault(a.Key) + 1; looks[a.Key] = Dress(a); }     // an app that is just starting often has no icon yet
        Show(g, hs);
        if (looks.Count > 150) foreach (var k in looks.Keys.Except(all.Select(a => a.Key)).ToList()) looks.TryRemove(k, out _);
    }
    void Show((List<DockApp>, List<DockApp>) g, List<IntPtr> hs) => ui.BeginInvoke(() => { if (!on) return; apps = g; known = [.. hs]; flashing.RemoveWhere(h => !Win.IsWindow(h)); foreach (var b in bars) b.Face.Fill(g, b.Room); });
    static (BitmapSource, string) Dress(DockApp a) {
        if (a.Pin is { } p) return (DockNative.Icon(p.Path) ?? (p.Exe != "" ? DockNative.Icon(p.Exe) : null) ?? (p.Id != "" ? DockNative.Icon(@"shell:AppsFolder\" + p.Id) : null), p.Name);
        var w = a.Wins[0]; bool host = DockModel.Host(w.Exe), byId = a.Key.StartsWith("id|"); BitmapSource i = null; string n = null;
        if (byId) { i = DockNative.Icon(@"shell:AppsFolder\" + w.Id); n = DockNative.AppName(w.Id); } if (host || byId) i ??= DockNative.WindowIcon(w.H); if (w.Exe != "") i ??= DockNative.Icon(w.Exe); i ??= DockNative.WindowIcon(w.H);
        if (n == null && !host && !byId && w.Exe != "") try { n = FileVersionInfo.GetVersionInfo(w.Exe).FileDescription?.Trim(); if (string.IsNullOrEmpty(n)) n = Path.GetFileNameWithoutExtension(w.Exe); } catch (IOException) { n = Path.GetFileNameWithoutExtension(w.Exe); }
        return (i, n);                                                                    // no name: the title of the window is shown instead
    }

    // ---------- what an icon asks ----------
    public BitmapSource Icon(DockApp a) => looks.TryGetValue(a.Key, out var l) ? l.pic : null; public bool IconTried(DockApp a) => looks.ContainsKey(a.Key);
    public string Title(DockApp a) => a.Pin?.Name ?? (looks.TryGetValue(a.Key, out var l) && !string.IsNullOrEmpty(l.name) ? l.name : a.Wins.Count > 0 && a.Wins[0].H != 0 ? Win.Title(a.Wins[0].H) : "App");
    public bool IsActive(DockApp a) => active != 0 && a.Wins.Any(w => w.H == active); public bool IsFlashing(DockApp a) => flashing.Count > 0 && a.Wins.Any(w => flashing.Contains(w.H));
    DockBar BarOf(DockItem i) => bars.FirstOrDefault(b => b.Face.IsAncestorOf(i));
    public void ShowLabel(DockItem i) { if (label != null && !pop.Open && BarOf(i) is { Open: true } b) label.Over(i, Title(i.App), b); }
    public void HideLabel(DockItem i = null) => label?.Off(i);
    public void ClosePop() => pop?.Shut();
    bool JustClosed(DockItem i) => popWas.i == i && Environment.TickCount64 - popWas.at < 500;

    public void Click(DockItem i) {
        var w = i.App.Wins.Where(x => Win.IsWindow(x.H)).ToList(); if (w.Count == 0) { OpenNew(i.App); return; }
        if (w.Count == 1) { var h = w[0].H; if (Root(Win.GetForegroundWindow()) == h && !Win.IsIconic(h)) Win.ShowWindowAsync(h, 6); else Win.Focus(h); return; }
        if (JustClosed(i) || BarOf(i) is not { } b) return; HideLabel();
        pop.Show(i, DockPop.Rows([.. w.Select(x => DockPop.Entry(Win.Title(x.H), x.H == active, () => { pop.Shut(); Win.Focus(x.H); }, () => { pop.Shut(); Close(x.H); }))]), b);
    }
    static void Close(IntPtr h) => DockNative.PostMessageW(h, 0x112, 0xF060, 0);
    public void Menu(DockItem i) {
        if (JustClosed(i) || BarOf(i) is not { } b) return; HideLabel(); var a = i.App; var rows = new List<UIElement>(); void Add(string g, string t, Action act) => rows.Add(DockPop.Row(g, t, () => { pop.Shut(); act(); }));
        if (Way(a) != null) Add("\uE8A7", a.Wins.Count > 0 ? "Open new window" : "Open", () => OpenNew(a));
        if (a.Pin != null) Add("\uE77A", "Unpin", () => { prefs.Pins.Remove(a.Pin); Keep(); Poke(); }); else if (Way(a) != null) Add("\uE718", "Pin", () => Pin(a));
        if (a.Wins.Count > 0) { if (rows.Count > 0) rows.Add(DockPop.Line()); Add("\uE8BB", a.Wins.Count > 1 ? $"Close {a.Wins.Count} windows" : "Close window", () => { foreach (var w in a.Wins) Close(w.H); }); }
        if (rows.Count > 0) pop.Show(i, DockPop.Rows([.. rows]), b);
    }
    /// How to open an app, or null. Of a program that runs others (Java...) only the script is kept, never its whole command line: that can hold passwords.
    static DockPin Way(DockApp a) {
        if (a.Pin != null) return a.Pin; if (a.Wins.Count == 0) return null; var w = a.Wins[0]; if (a.Key.StartsWith("id|")) return new() { Path = @"shell:AppsFolder\" + w.Id, Id = w.Id };
        var s = DockModel.Script(w.Cmd); if (w.Exe == "" || DockModel.Host(w.Exe) && !Path.IsPathRooted(s)) return null; return new() { Path = w.Exe, Exe = w.Exe, Id = DockModel.Host(w.Exe) ? "" : w.Id, Args = s == "" ? "" : $"\"{s}\"" };
    }
    void Pin(DockApp a) {
        var p = Way(a); p.Name = Title(a); work.Do(() => {
            if (p.Exe != "" && p.Id != "" && Win.Icon(@"shell:AppsFolder\" + p.Id, 32) != null) p.Path = @"shell:AppsFolder\" + p.Id;     // still right after an update puts the program in another folder
            ui.BeginInvoke(() => { if (!on || prefs.Pins.Any(x => x.Key() == p.Key())) return; prefs.Pins.Add(p); Keep(); Poke(); });
        });
    }
    public void MovePin(DockPin p, int to) { if (!prefs.Pins.Remove(p)) return; prefs.Pins.Insert(Math.Clamp(to, 0, prefs.Pins.Count), p); Keep(); Poke(); }
    public void OpenNew(DockApp a) {
        var p = Way(a); if (p == null) return; foreach (var b in bars) b.Face.Item(a.Key)?.Bounce(); DockNative.AllowSetForegroundWindow(-1);
        work.Do(() => { try { bool link = p.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase), shell = p.Path.StartsWith("shell:"); Process.Start(new ProcessStartInfo(p.Path) { UseShellExecute = true, Arguments = link || shell ? "" : p.Args, WorkingDirectory = link || shell ? "" : Path.GetDirectoryName(p.Path) })?.Dispose(); } catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException) { Log.Note("Dock could not open an app: " + e.Message); } });
    }

    // ---------- programs in the background (tray icons) ----------
    public void Tray(DockFace f, Rect at) {
        if (JustClosed(null) || bars.FirstOrDefault(b => b.Face == f) is not { } bar) return; HideLabel();
        work.Do(() => { List<DockTray> l = []; try { l = DockTray.Read(); } catch (Exception e) { Log.Error(e); } ui.BeginInvoke(() => { if (on && bar.Open) pop.Show(at, DockTray.Face(l, t => { pop.Shut(); work.Do(t.Open); }, () => { pop.Shut(); PeekFrom(f); }), bar); }); });
    }
    // ---------- the real taskbar for a moment, for the menus only a real tray icon has ----------
    public void PeekFrom(DockFace f) {
        if (!live || bars.FirstOrDefault(b => b.Face == f) is not { } bar) return; var h = Win.Taskbars().FirstOrDefault(t => Win.Monitor(Win.MonitorFromWindow(t, 2)).Equals(bar.Mon)); if (h == 0) return;
        label.Off(); bar.Peek = h; away = Environment.TickCount64; bar.Sync(); Win.ShowWindowAsync(h, 8); peek.Start();
    }
    void PeekEnd(DockBar b) { Win.ShowWindowAsync(b.Peek, 0); b.Peek = 0; b.Sync(); }
    void PeekStep() {
        var l = bars.Where(b => b.Peek != 0).ToList(); if (l.Count == 0 || !Win.GetCursorPos(out var p)) { peek.Stop(); return; } long now = Environment.TickCount64;
        // The tray's own flyout and menus belong to the visit.
        var under = Win.GetAncestor(DockNative.WindowFromPoint(p), 2); bool flyout = Win.Class(under) is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "TopLevelWindowForOverflowXamlIsland" or "NotifyIconOverflowWindow" or "#32768" or "Xaml_WindowedPopupClass" or "XamlExplorerHostIslandWindow" or "ControlCenterWindow" or "Windows.UI.Core.CoreWindow";
        foreach (var b in l) { bool inside = flyout || p.X >= b.Strip.L && p.X < b.Strip.R && p.Y >= b.Strip.T && p.Y < b.Strip.B; if (inside) away = now; else if (now - away > 2000 || Keys.Held(1) || Keys.Held(2)) PeekEnd(b); }
    }
}
