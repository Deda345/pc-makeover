using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace GlassDesk;

/// Checks and pictures. Writes only ever reach the fake or the read-only device.
static class QuickTests {
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr p, int what);
    static void Wait(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (_, _) => { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
    static void Settle(QuickPanel p) { for (int i = 0; i < 3; i++) { p.Idle(8000); Wait(15); } }
    static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    public static void Run(Checker t) {
        // ---------- the key ----------
        var k = new QuickKey(); t.T("Win+A opens and A is kept", k.Feed(0x41, true, true, false) == (true, true)); t.T("holding A does it only once", k.Feed(0x41, true, true, false) == (true, false)); t.T("letting A go is kept too, also after Win", k.Feed(0x41, false, false, false) == (true, false));
        t.T("A alone is left alone", k.Feed(0x41, true, false, false) == (false, false) && k.Feed(0x41, false, false, false) == (false, false)); t.T("Win+Shift+A is left alone", k.Feed(0x41, true, true, true) == (false, false) && k.Feed(0x41, false, true, true) == (false, false)); t.T("other keys are left alone", k.Feed(0x42, true, true, false) == (false, false));

        // ---------- nothing is written without a click ----------
        var d = new QuickFake(); var h = new QuickHost(d, true); var p = h.Panel; h.Warm(); Settle(p); int opened = 0;
        for (int i = 0; i < 12; i++) {
            d.V = new(true, i / 12.0, i % 2 == 0); d.M = new(true, .5, i % 3 == 0); d.L = new(i % 2 == 0, i % 3 == 0 ? null : i % 2 == 1); d.Lamps = [new("a", 1 - i / 12.0), new("b", i / 12.0)]; d.Q = i % 2 == 1; d.N = new(i % 4 != 0, i % 2 == 0, i % 3 == 0 ? "Pine Cabin" : null, true, i % 3 == 1); d.B = d.B with { On = i % 2 == 0, Radio = i % 5 != 0 }; d.A = [new("m", "Music Player", null, i / 12.0, i % 2 == 0)]; d.P = i % 4 == 0 ? null : new("Song " + i, "", null, i % 2 == 0, true, false);
            h.Show(default); if (h.Open) opened++; Settle(p); foreach (var g in new QK?[] { QK.Outputs, QK.Bt, QK.Wifis, null }) { p.Go(g); foreach (var c in new[] { QK.Volume, QK.Mic, QK.Outputs, QK.Media, QK.Net }) d.Tell(c); Settle(p); } if (i % 2 == 0) Wait(60); h.Close(); Wait(i % 3 * 90);
        }
        Wait(300); t.T("opened 12 times", opened == 12); t.T("building, opening, refreshing and paging writes nothing (writes: " + d.Writes.Count + ")", d.Writes.IsEmpty); t.T("no listener is left when closed", d.Listening == 0);
        int before = d.Reads.Values.Sum(); d.Tell(QK.Volume); Wait(50); t.T("news while closed is ignored", d.Reads.Values.Sum() == before); h.End();

        // ---------- clicks do exactly one thing ----------
        d = new QuickFake(); h = new QuickHost(d, true); p = h.Panel; h.Warm(); Settle(p); h.Show(default); Settle(p); Wait(350); string Last() { Settle(p); var s = string.Join(" | ", d.Writes); d.Writes.Clear(); return s; }
        void Is(string what, string want) { var got = Last(); t.T(what + (got == want ? "" : $" (wanted {want}, got {got})"), got == want); }
        p.Volume.Move(.30); Is("volume slider", "volume 0.30"); d.V = new(true, .9, false); Wait(320); d.Tell(QK.Volume); Settle(p); t.T("volume follows a change from elsewhere", p.Volume.Value == .9); Is("and does not write it back", "");
        p.Volume.Tap(); Is("mute by its icon", "mute True"); Wait(320); p.Volume.Move(.5); Is("moving it ends mute", "mute False | volume 0.50"); Click(p.Mic); Is("microphone", "mic True"); Click(p.Quiet.Main); Is("do not disturb", "quiet True"); t.T("tile lights up", p.Quiet.Lit); Click(p.Dark.Main); Is("dark mode off", "dark False"); t.T("dark tile goes dark", !p.Dark.Lit);
        for (int i = 0; i <= 50; i++) { p.Lamp("a").Move(i / 100.0); if (i % 10 == 0) Wait(20); } Settle(p); var lamp = d.Writes.ToArray(); t.T($"brightness: few writes, the last value wins ({lamp.Length} for 51 moves)", lamp.Length <= 4 && lamp[^1] == "light a 0.50"); d.Writes.Clear();
        Click(p.PlayKey); Is("play or pause", "media 0");
        Click(p.Bt.Main); Settle(p); t.T("Bluetooth with a mouse asks first", p.Asking && p.Question.Contains("mouse") && d.Writes.IsEmpty); Click(p.No); Is("keep on", ""); t.T("question is gone", !p.Asking); Click(p.Bt.Main); Settle(p); Click(p.Yes); Is("turn off", "bt False"); Click(p.Bt.Main); Is("turning on needs no question", "bt True");
        d.B = d.B with { Pals = [new("Studio Headphones", "sound", true)] }; Click(p.Bt.Main); Is("headphones only: no question", "bt False"); d.B = new(true, true, [], false); Click(p.Bt.Main); Is("(on again)", "bt True"); d.B = new(true, true, [], false); Click(p.Bt.Main); Settle(p); t.T("devices unreadable: asks to be safe", p.Asking); Click(p.No);
        Click(p.Net.Main); Settle(p); t.T("Wi-Fi as only connection asks first", p.Asking && d.Writes.IsEmpty); Click(p.No); d.N = d.N with { CableUp = true, Cable = true }; Click(p.Net.Main); Is("with a cable it just switches", "wifi False"); Click(p.Net.Main); Is("and on again", "wifi True");
        Click(p.SoundMore); Settle(p); Click(p.Rows.First()); Is("choose another output", "output 2"); p.App("g").Move(.2); Is("volume of one program", "app g 0.20"); p.App("c").Tap(); Is("unmute one program", "muteapp c False"); Wait(350); t.T("inner page: window has its height", Math.Abs(h.Height - p.Natural()) < 1); p.Go(null); Wait(400); t.T("back: window has its height", Math.Abs(h.Height - p.Natural()) < 1);
        d.N = new(true, true, null, false, false); d.S = d.S with { Spots = [.. d.S.Spots.Select(s => s with { Joined = false })] }; p.Go(QK.Wifis); Settle(p); Click(p.Rows.First()); Is("known network connects", "join Pine Cabin"); Click(p.Rows.ElementAt(2)); Wait(250); Is("new network opens the settings", "open ms-settings:network-wifi"); t.T("and closes the panel", !h.Open);
        d.N = new(false, false, null, true, true); d.B = new(false, false, [], true); d.Lamps = []; d.P = null; h.Show(default); Settle(p); t.T("no Wi-Fi: honest Ethernet tile", p.Net.Title == "Ethernet" && p.Net.Sub == "Connected" && p.Net.More.Visibility != Visibility.Visible); t.T("no Bluetooth: tile hidden", p.Bt.Visibility != Visibility.Visible); t.T("no monitor answers: row hidden, nothing plays: hidden", p.Lamp("a") == null && !p.HasMusic); Click(p.Night.Main); Wait(250); Is("night light opens the settings", "open ms-settings:nightlight");
        d.Slow = 60; d.V = new(true, .7, false); h.Show(default); Settle(p); Wait(350); d.Tell(QK.Volume); Wait(10); p.Volume.Move(.2); Settle(p); t.T("an old answer does not undo a click", p.Volume.Value == .2); d.Slow = 0; h.Close(); Wait(250); h.End();

        // ---------- the real PC, read only ----------
        var r = new QuickReadOnly(); void Read<T>(string what, Func<T> f, Func<T, string> say) { var w = Stopwatch.StartNew(); try { var v = Task.Run(f).Result; t.T($"reads {what}: {say(v)} ({w.ElapsedMilliseconds} ms)", true); } catch (Exception e) { while (e.InnerException != null) e = e.InnerException; t.T($"reads {what}: {e.GetType().Name} 0x{e.HResult:X8}", false); } }
        static string Y(bool b) => b ? "yes" : "no";
        Read("network", r.Net, n => $"Wi-Fi radio {Y(n.Radio)}, on {Y(n.On)}, connected {Y(n.Wifi != null)}, cable {Y(n.CableUp)}"); Read("Wi-Fi list", () => r.Wifis(false), n => n.Spots.Count + " networks"); Read("Bluetooth", r.Bt, b => $"radio {Y(b.Radio)}, on {Y(b.On)}, sure {Y(b.Sure)}, paired {b.Pals.Count}, connected {b.Pals.Count(x => x.Connected)}, connected input {b.Pals.Count(x => x.Connected && x.Input)}");
        Read("volume", r.Volume, v => "device " + Y(v.Has)); Read("microphone", r.Mic, v => "device " + Y(v.Has)); Read("outputs", r.Outputs, o => $"{o.Count}, current {o.Count(x => x.Now)}, named {o.Count(x => x.Name != "")}"); Read("programs with sound", r.Apps, a => $"{a.Count}, with icon {a.Count(x => x.Icon != null)}"); Read("brightness", r.Lights, l => l.Count + " monitors answer"); Read("colours", r.Look, l => $"dark known, night light known {Y(l.Night != null)}"); Read("media", r.Media, m => m == null ? "nothing" : "something, picture " + Y(m.Picture != null));
        t.T("way to choose the output exists", Task.Run(QuickReal.CanChoose).Result);

        h = new QuickHost(r, true); h.Warm(); Settle(h.Panel); Wait(200); var times = new List<double>(); var frames = new List<double>();
        for (int i = 0; i < 10; i++) { var w = Stopwatch.StartNew(); h.Show(default); times.Add(w.Elapsed.TotalMilliseconds); bool seen = false; int n = 0; EventHandler f = null; f = (_, _) => { if (++n < 2) return; CompositionTarget.Rendering -= f; frames.Add(w.Elapsed.TotalMilliseconds); seen = true; }; CompositionTarget.Rendering += f; while (!seen) Wait(1); Wait(260); h.Close(); Wait(200); }
        t.T($"opens fast: first {times[0]:0.0} ms, slowest {times.Max():0.0} ms, first frame drawn after {frames[0]:0.0} ms, slowest {frames.Max():0.0} ms", frames.Max() < 50);
        var me = Process.GetCurrentProcess(); double Cpu(int ms) { me.Refresh(); var a = me.TotalProcessorTime; Wait(ms); me.Refresh(); return (me.TotalProcessorTime - a).TotalMilliseconds; }
        Settle(h.Panel); Wait(1500); double shut = Cpu(10000); h.Show(default); Settle(h.Panel); Wait(1500); double open = Cpu(10000); h.Panel.Go(QK.Outputs); Settle(h.Panel); Wait(1500); double page = Cpu(10000); h.Close(); Wait(300);
        t.T($"processor time in 10 s: closed {shut:0} ms, open {open:0} ms, sound page {page:0} ms", shut < 100 && open < 300 && page < 600);
        (int h, int gdi, int user, long mem) Count() { for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); Wait(100); } me.Refresh(); return (me.HandleCount, GetGuiResources(me.Handle, 0), GetGuiResources(me.Handle, 1), GC.GetTotalMemory(true) / 1024); }
        void Rounds(int n) { for (int i = 0; i < n; i++) { h.Show(default); if (i % 5 == 0) { h.Panel.Go(i % 10 == 0 ? QK.Outputs : QK.Bt); } h.Panel.Idle(8000); Wait(5); h.Close(); Wait(170); h.Panel.Idle(8000); } }
        Rounds(180); /* worker threads of Windows and .NET come first, then it stays level */ var c0 = Count(); Rounds(100); var c1 = Count(); t.T($"100 rounds: handles {c0.h} to {c1.h}, drawing objects {c0.gdi} to {c1.gdi}, windows {c0.user} to {c1.user}, memory {c0.mem} to {c1.mem} KB", c1.h - c0.h < 25 && c1.gdi - c0.gdi < 5 && c1.user - c0.user < 5 && c1.mem - c0.mem < 1500);
        t.T("sound objects are let go when closed", r.Quietly); t.T("nothing would have been written to the real PC (" + r.Writes.Count + ")", r.Writes.IsEmpty); h.End();
    }

    public static void Shot(string file, string backdrop) {
        static BitmapSource Art() { var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawRectangle(new LinearGradientBrush(Color.FromRgb(20, 40, 90), Color.FromRgb(60, 200, 170), 60), null, new Rect(0, 0, 128, 128)); d.DrawEllipse(new SolidColorBrush(Color.FromArgb(230, 255, 236, 200)), null, new Point(86, 44), 17, 17); d.DrawGeometry(new SolidColorBrush(Color.FromRgb(14, 28, 54)), null, Geometry.Parse("M0,128 L0,96 L34,62 L62,92 L90,70 L128,104 L128,128Z")); } var b = new RenderTargetBitmap(128, 128, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b; }
        QuickPanel Make(Action<QuickFake> f, QK? page = null) { var d = new QuickFake(); d.P = d.P with { Picture = Art() }; f?.Invoke(d); var p = new QuickPanel(d); p.Live(true); Settle(p); if (page != null) { p.Go(page, false); Settle(p); } return p; }
        var ask = Make(d => { d.N = new(false, false, null, true, true); d.V = d.V with { Mute = true }; d.M = d.M with { Mute = true }; d.Lamps = [new("a", .08)]; d.Q = true; d.L = new(false, true); d.P = null; }); Click(ask.Bt.Main); Settle(ask);
        var all = new[] { Make(null), ask, Make(null, QK.Wifis), Make(null, QK.Bt), Make(null, QK.Outputs) }; int w = 5 * 380 + 6 * 34, h = 760; var sharp = new BitmapImage(new Uri(backdrop)); var g = new Grid { Width = w, Height = h, ClipToBounds = true, Children = { new Image { Source = sharp, Stretch = Stretch.UniformToFill } } }; var over = new Canvas(); var holes = new GeometryGroup(); int x = 34;
        foreach (var p in all) { p.Measure(new Size(380, 2000)); double high = Math.Ceiling(p.Natural()); double y = h - 34 - high; holes.Children.Add(new RectangleGeometry(new Rect(x, y, 380, high), 8, 8)); var card = new Border { Width = 380, Height = high, CornerRadius = new CornerRadius(8), Background = Glass.B("#99101A26"), BorderBrush = Glass.Line, BorderThickness = new Thickness(.6) }; var host = new Grid { Width = 380, Height = high, Children = { card, p } }; Canvas.SetLeft(host, x); Canvas.SetTop(host, y); over.Children.Add(host); x += 414; }
        g.Children.Add(new Border { Clip = holes, Child = new Image { Source = sharp, Stretch = Stretch.UniformToFill, Effect = new BlurEffect { Radius = 60, RenderingBias = RenderingBias.Performance } } }); g.Children.Add(over); System.Windows.Documents.TextElement.SetFontFamily(g, Glass.Text); System.Windows.Documents.TextElement.SetForeground(g, Glass.White);
        for (int i = 0; i < 2; i++) { g.Measure(new Size(w, h)); g.Arrange(new Rect(0, 0, w, h)); g.UpdateLayout(); Wait(50); } var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(g); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var o = File.Create(file); e.Save(o);
    }
}
