using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
namespace GlassDesk;

/// Alt+Tab in glass.
partial class Switcher : IModule {
    delegate void Event(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr mod, Event f, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern void SwitchToThisWindow(IntPtr h, bool alt);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int kind, out uint x, out uint y);
    const double Quick = 120;     // ms: let go before this and nothing is shown

    public string Name => "Switcher";
    readonly Stopwatch clock = Stopwatch.StartNew(); readonly List<IntPtr> used = []; SwitcherKeys keys; SwitcherPanel panel; SwitcherIcons icons; Dispatcher ui; Event front; IntPtr hook;
    List<IntPtr> list = []; int chosen, noAlt; bool active; DispatcherTimer show, guard;
    // Replaced in the checks, so that these never touch real windows or keys.
    Action<IntPtr> go = Focus, close = h => PostMessageW(h, 0x10, 0, 0); Func<bool> alt = () => Keys.Held(SwitcherKeys.Alt); Func<List<IntPtr>> windows = Win.Windows; Func<IntPtr> foreground = Win.GetForegroundWindow; Win.RECT? place;

    void Build() {
        ui = Dispatcher.CurrentDispatcher; keys = new(Keys.Held); icons = new(); panel = new(); icons.Came += panel.SetIcon;
        panel.Hover = n => { chosen = n; panel.Choose(n); }; panel.Pick = n => { if (!active) return; chosen = n; Finish(true); }; panel.Close1 = CloseOne;
        show = new(DispatcherPriority.Send, ui); show.Tick += (_, _) => { show.Stop(); if (active) Reveal(); }; guard = new(DispatcherPriority.Normal, ui) { Interval = TimeSpan.FromMilliseconds(80) }; guard.Tick += (_, _) => Look();
    }
    public void Start() {
        Build(); used.AddRange(Win.Windows()); foreach (var h in used) icons.Of(h);
        hook = SetWinEventHook(3, 3, 0, front = Fronted, 0, 0, 2); ui.BeginInvoke(Warm, DispatcherPriority.ApplicationIdle); Keys.Listen(Heard);
    }
    public void Stop() {
        Keys.Unlisten(Heard); if (hook != 0) UnhookWinEvent(hook); hook = 0; active = false; show?.Stop(); guard?.Stop(); icons?.Stop(); panel?.Close(); panel = null; keys = null; icons = null; used.Clear(); list = [];
    }
    /// Once through everything while hidden, so that the first real Alt+Tab is as quick as the later ones.
    void Warm() { if (panel == null || active) return; var m = Win.Monitors()[0]; panel.Prepare(Recent(out _), 0, m, 1, icons.Of); ui.BeginInvoke(() => { if (!active) panel?.Fold(); }, DispatcherPriority.ApplicationIdle); }

    /// On the keyboard thread: decide, mask, post, return.
    bool Heard(uint vk, bool down) {
        var k = keys; if (k == null) return false; double at = clock.Elapsed.TotalMilliseconds; var r = k.Key(vk, down, at);
        if (r.Mask) Keys.Mask();     // here and not later: only now is it certain to arrive before Alt comes up
        if (r.Act != SwitcherAct.None) ui.BeginInvoke(DispatcherPriority.Send, () => Do(r.Act, r.Repeat, at)); return r.Keep;
    }
    void Fronted(IntPtr hk, uint ev, IntPtr h, int obj, int child, uint thread, uint time) {
        if (h == 0 || panel == null) return; h = Root(h); used.Remove(h); used.Insert(0, h); if (used.Count > 200) used.RemoveAll(x => !Win.IsWindow(x)); if (Win.IsWindowVisible(h) && Win.Title(h) != "") icons.Of(h);
        if (active && (Keys.Held(1) || Keys.Held(2))) Finish(false);     // clicked something beside the grid
    }
    static IntPtr Root(IntPtr h) { var o = Win.GetAncestor(h, 3); return o != 0 && Win.IsWindowVisible(o) ? o : h; }     // a dialog counts as its program's window

    /// Last used first. The order on the screen alone is wrong for minimised windows (Windows puts them at the bottom) and for windows that always stay on top.
    public static List<IntPtr> Order(List<IntPtr> now, List<IntPtr> used, IntPtr front) { var at = new Dictionary<IntPtr, int>(); for (int i = 0; i < used.Count; i++) at.TryAdd(used[i], i); return [.. now.OrderBy(h => h == front ? -1 : at.GetValueOrDefault(h, int.MaxValue))]; }
    /// The previous window. With the desktop in front that is the first one, not the second.
    public static int First(List<IntPtr> l, IntPtr front, bool back) => l.Count == 0 ? -1 : back ? l.Count - 1 : l[0] == front ? Math.Min(1, l.Count - 1) : 0;
    List<IntPtr> Recent(out IntPtr f) { var all = windows(); f = foreground(); if (f != 0 && !all.Contains(f)) f = Root(f); return Order(all, used, f); }

    void Do(SwitcherAct act, bool repeat, double at) {
        if (panel == null) return;
        try {
            if (act is SwitcherAct.Open or SwitcherAct.OpenBack) { Begin(act == SwitcherAct.OpenBack, at); return; }
            if (!active) return;
            switch (act) {
                case SwitcherAct.Next: case SwitcherAct.Right: Step(1, repeat); break;
                case SwitcherAct.Back: case SwitcherAct.Left: Step(-1, repeat); break;
                case SwitcherAct.Up: case SwitcherAct.Down: Reveal(); panel.Choose(chosen = SwitcherGrid.Row([.. panel.Cards.Select(c => c.To)], chosen, act == SwitcherAct.Down)); break;
                case SwitcherAct.CloseOne: Reveal(); CloseOne(chosen); break;
                case SwitcherAct.Go: Finish(true); break;
                case SwitcherAct.Cancel: Finish(false); break;
            }
        } catch (Exception e) { Log.Error(e); active = false; keys?.Reset(); show.Stop(); guard.Stop(); panel?.Fold(); }
    }
    void Begin(bool back, double at) {
        list = Recent(out var f); if (list.Count == 0) { keys.Reset(); return; }
        chosen = First(list, f, back); active = true; noAlt = 0; guard.Start(); where = f;
        ui.BeginInvoke(() => { if (active) Ready(); }, DispatcherPriority.Input);     // after a release that is already waiting, so a quick tap is not held up by drawing
        show.Interval = TimeSpan.FromMilliseconds(Math.Max(1, Quick - (clock.Elapsed.TotalMilliseconds - at))); show.Start();
    }
    IntPtr where;
    /// On the screen of the active window: the eyes are there, the mouse may lie anywhere. From the desktop: where the mouse is.
    void Ready() {
        if (panel.Ready) return; IntPtr m; if (where != 0 && list.Contains(where) && !Win.IsIconic(where)) m = Win.MonitorFromWindow(where, 2); else { Win.GetCursorPos(out var p); m = Win.MonitorFromPoint(p, 2); }
        double s = place == null && GetDpiForMonitor(m, 0, out uint x, out _) == 0 ? x / 96.0 : 1; panel.Prepare(list, chosen, place ?? Win.Work(m), s, icons.Of);
    }
    void Reveal() { show.Stop(); Ready(); panel.Reveal(); }
    void Step(int d, bool repeat) { int n = chosen + d; if (repeat && (n < 0 || n >= list.Count)) return; chosen = (n + list.Count) % list.Count; Reveal(); panel.Choose(chosen); }     // a held Tab stops at the end instead of racing round
    void Finish(bool to) {
        active = false; keys.Reset(); show.Stop(); guard.Stop(); if (to && chosen >= 0 && chosen < list.Count && Win.IsWindow(list[chosen])) go(list[chosen]); panel.Fold(); icons.Forget();
    }
    /// Only asks. The card goes when the window is really gone: a program may first want to know whether to save.
    void CloseOne(int n) { if (active && n >= 0 && n < list.Count) close(list[n]); }
    /// While the grid is open: is Alt really still down, and are all windows still there?
    void Look() {
        if (!alt()) { if (++noAlt >= 2) { Finish(false); return; } } else noAlt = 0;
        if (!panel.Ready) return; var gone = list.Where(h => !Win.IsWindow(h) || !Win.IsWindowVisible(h) || Win.Cloaked(h)).ToHashSet(); if (gone.Count == 0) return;
        int before = list.Take(chosen).Count(gone.Contains); list.RemoveAll(gone.Contains); if (list.Count == 0) { Finish(false); return; } chosen = Math.Clamp(chosen - before, 0, list.Count - 1); panel.Remove(gone.Contains, chosen);
    }
    static void Focus(IntPtr h) {
        var old = Win.GetForegroundWindow(); Win.Focus(h); if (old == h) return;
        // Windows sometimes says yes and does nothing, and a minimised administrator window ignores a normal restore. One more try, only if nothing at all happened.
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) }; t.Tick += (_, _) => { t.Stop(); if (Win.IsWindow(h) && Win.GetForegroundWindow() == old && Root(old) != h || Win.IsIconic(h) && Win.GetForegroundWindow() == h) { Keys.Mask(); SwitchToThisWindow(h, true); } }; t.Start();
    }
}
