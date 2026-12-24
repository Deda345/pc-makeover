using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace GlassDesk;

/// Decides which presses of A belong to Win+A. No Windows calls in here, so it can be tested.
class QuickKey {
    bool kept;
    public (bool keep, bool go) Feed(uint vk, bool down, bool win, bool other) {
        if (vk != 0x41) return default; if (!down) { bool k = kept; kept = false; return (k, false); }      // the letting go belongs to the press, also when Win was let go first
        if (kept) return (true, false); if (!win || other) return default; kept = true; return (true, true);      // held down: only once
    }
}

/// The glass window around the panel: where it stands, how it grows, when it closes.
class QuickHost {
    static readonly DependencyProperty High = DependencyProperty.RegisterAttached("QuickHigh", typeof(double), typeof(QuickHost), new PropertyMetadata(0.0, (o, e) => ((o as FrameworkElement)?.Tag as QuickHost)?.Grow((double)e.NewValue)));
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int kind, out uint x, out uint y);
    public readonly GlassWindow Win1; public readonly QuickPanel Panel; readonly DispatcherTimer watch = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) }; readonly bool test;
    Rect anchor; double scale = 1, high; int right, bottom, room, ticks; DateTime opened, touched; public volatile bool Open;
    public double Height => high;
    public QuickHost(IQuickDev dev, bool test) {
        this.test = test; Panel = new QuickPanel(dev) { Tag = this, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; Win1 = new GlassWindow { TakesFocus = !test, Content = Panel };
        Panel.Tall += Follow; Panel.Leave += uri => Close(() => Task.Run(() => { try { dev.Open(uri); } catch (Exception e) { QuickLane.Fail(e); } })); watch.Tick += (_, _) => Tick();
        Win1.Deactivated += (_, _) => { if (!OnAnchor()) Close(); }; Win1.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { Close(); e.Handled = true; } }; Win1.PreviewMouseDown += (_, _) => touched = DateTime.UtcNow;
    }
    /// Draws everything once far away from the screens, so that the first real opening is as quick as the others.
    public void Warm() { bool f = Win1.TakesFocus; Win1.Place(-9000, -9000, 380, 500); Win1.TakesFocus = false; Win1.Appear(0, 0, 1); Win1.Vanish(() => Win1.TakesFocus = f, 1); Panel.Refresh(); }
    public void Toggle(Rect a) { if (Open) Close(); else Show(a); }
    public void Show(Rect a) {
        if (a.IsEmpty || a.Width <= 0) a = default; anchor = a; Win.GetCursorPos(out var p); if (a != default) p = new Win.POINT { X = (int)(a.X + a.Width / 2), Y = (int)(a.Y + a.Height / 2) }; var m = Win.MonitorFromPoint(p, 2); var w = Win.Work(m); scale = GetDpiForMonitor(m, 0, out uint dx, out _) == 0 ? dx / 96.0 : 1; int gap = (int)(12 * scale);
        right = w.R - gap; bottom = w.B - gap; if (a != default) { right = Math.Clamp((int)a.Right, w.L + (int)(380 * scale) + gap, w.R - gap); if (a.Top - w.T > 300) bottom = Math.Min((int)a.Top - gap, w.B - gap); } room = bottom - w.T - gap; if (test) { right = -9000; bottom = -8000; room = 2000; }
        Panel.Go(null, false); Open = true; opened = DateTime.UtcNow; Panel.BeginAnimation(High, null); Panel.SetValue(High, 0.0); Panel.SetValue(High, to = Panel.Natural()); for (int k = 1; k < 5; k++) Keys.GetAsyncKeyState(k);      // forget clicks from before
        Win1.Appear(0, 16); Panel.Live(true); ticks = 0; watch.Start();
    }
    public void Close(Action then = null) { if (!Open) { then?.Invoke(); return; } Open = false; watch.Stop(); Panel.Live(false); Win1.Vanish(() => { Panel.Go(null, false); then?.Invoke(); }); }
    public void End() { Open = false; watch.Stop(); Panel.End(); Win1.Close(); }
    /// The bottom stays where it is, the top moves.
    void Grow(double h) { if (h <= 0) return; high = h; int px = Math.Min((int)Math.Ceiling(h * scale), room), w = (int)Math.Round(380 * scale); Win1.Place(right - w, bottom - px, w, px); }
    void Follow(double h) {
        if (!Open || Math.Abs(h - to) < .5 && Panel.HasAnimatedProperties) return; to = h; if (Math.Abs(h - high) < .5) { Panel.BeginAnimation(High, null); Panel.SetValue(High, h); return; }
        var a = Glass.Ease(h, 320); double wait = 250 - (DateTime.UtcNow - opened).TotalMilliseconds; if (wait > 0) a.BeginTime = TimeSpan.FromMilliseconds(wait);      // first glide in, then grow: both at once would fight over the position
        Panel.BeginAnimation(High, a);
    }
    double to;
    bool OnAnchor() { if (anchor == default || !(Keys.Held(1) || Keys.Held(2))) return false; Win.GetCursorPos(out var p); return anchor.Contains(p.X, p.Y); }      // that click is going to toggle the panel anyway
    /// Clicks on windows that never take the focus (the dock) do not tell us, so look. Only while the panel is open.
    void Tick() {
        if (++ticks % 10 == 0) Panel.Second(); if (test) return; bool click = false; for (int k = 1; k < 5; k++) if (k != 3) click |= Keys.GetAsyncKeyState(k) != 0; if (!click || Mouse.Captured != null || DateTime.UtcNow - touched < TimeSpan.FromMilliseconds(250)) return;
        Win.GetCursorPos(out var p); if (Win.GetWindowRect(Win1.Handle, out var r) && p.X >= r.L && p.X < r.R && p.Y >= r.T && p.Y < r.B || anchor != default && anchor.Contains(p.X, p.Y)) return; Close();
    }
}

class QuickModule : IModule {
    public string Name => "Quick"; QuickHost host; readonly QuickKey key = new(); bool esc; Dispatcher ui;
    public void Start() { ui = Dispatcher.CurrentDispatcher; host = new QuickHost(new QuickReal(), false); host.Warm(); Hub.ToggleQuick = Toggle; Hub.Quiet += Quiet; Keys.Listen(Ear); }
    public void Stop() { Keys.Unlisten(Ear); Hub.Quiet -= Quiet; if (Hub.ToggleQuick == Toggle) Hub.ToggleQuick = null; var h = host; host = null; if (h == null) return; h.End(); try { h.Panel.Idle(1500); } catch (AggregateException) { } }      // nothing of Windows was changed by itself, so nothing has to be put back
    void Toggle(Rect a) => host?.Toggle(a);
    void Quiet(bool on) => host?.Panel.Refresh(true);
    static bool Down(params int[] k) => k.Any(Keys.Held);
    /// On the keyboard thread: decide at once, work later.
    bool Ear(uint vk, bool down) {
        if (vk == 0x1B) { if (!down) { bool k = esc; esc = false; return k; } if (host?.Open != true || Down(0x10, 0x11, 0x12, 0x5B, 0x5C)) return false; esc = true; ui.BeginInvoke(() => host?.Close()); return true; }
        if (vk != 0x41) return false; var (keep, go) = key.Feed(vk, down, Down(0x5B, 0x5C), Down(0x10, 0x11, 0x12)); if (go) { Keys.Mask(); ui.BeginInvoke(DispatcherPriority.Send, () => host?.Toggle(default)); } return keep;
    }
    public void Check(Checker t) => QuickTests.Run(t);
    public void Shot(string file, string backdrop) => QuickTests.Shot(file, backdrop);
}
