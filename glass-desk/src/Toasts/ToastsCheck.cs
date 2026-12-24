using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace GlassDesk;

partial class Toasts {
    /// A made-up registry and settings file. Notes the order of what happens.
    class Fake : IToastsBanners {
        public Dictionary<string, int?> Reg = [], Disk = []; public List<string> Did = []; public bool Full; public int DieAfter = int.MaxValue;
        public IEnumerable<string> Apps() => [.. Reg.Keys]; public int? Get(string a) => Reg.GetValueOrDefault(a); public Dictionary<string, int?> Load() => new(Disk);
        public void Set(string a, int? v) { if (DieAfter-- <= 0) throw new Exception("crash"); Did.Add("set " + a); if (Reg.ContainsKey(a)) Reg[a] = v; }
        public bool Save(Dictionary<string, int?> b) { if (Full) return false; Did.Add("save"); Disk = b; return true; }
    }
    static ToastsNote N(uint id, string app, string title = "Title", string body = "Text", string name = null, double ago = 0) => new(id, app, name ?? app, title, body, DateTimeOffset.Now.AddMinutes(-ago));
    static void Pump(double ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (_, _) => { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
    const string Snip = "Microsoft.ScreenSketch_8wekyb3d8bbwe!App";

    public void Check(Checker t) { Popups(t); Queue(t); Faces(t); Live(t); Real(t); }

    static void Popups(Checker t) {
        var leave = new ToastsMemory().LeaveAlone; var f = new Fake { Reg = new() { ["chat"] = null, ["mail"] = 1, ["silent"] = 0, [Snip] = null, ["Windows.SystemToast.Bthprops"] = 1 } }; var first = new Dictionary<string, int?>(f.Reg);
        var h = new ToastsHush(f, leave); h.Begin(f.Apps()); t.T("popups: remembered before the first change", f.Did[0] == "save"); t.T("popups: only the right apps hidden", f.Reg["chat"] == 0 && f.Reg["mail"] == 0 && f.Reg[Snip] == null && f.Reg["Windows.SystemToast.Bthprops"] == 1 && h.Count == 2);
        t.T("popups: app that was already at 0 is not ours", !f.Disk.ContainsKey("silent") && !h.Covers(N(1, "silent"))); t.T("popups: card for hidden app, none for the exceptions", h.Covers(N(1, "chat")) && !h.Covers(N(1, Snip)) && !h.Covers(N(1, "")));
        var early = N(2, "new"); f.Reg["new"] = null; t.T("popups: first message of an unknown app gets no card", !h.Covers(early)); h.Look(f.Apps(), DateTimeOffset.Now); t.T("popups: new app hidden, its first message still without card, the next with", f.Reg["new"] == 0 && !h.Covers(early) && h.Covers(N(3, "new", ago: -.01)));
        int writes = f.Did.Count; h.Look(f.Apps(), DateTimeOffset.Now); t.T("popups: nothing written when nothing is new", f.Did.Count == writes);
        h = new(f, leave); h.Begin(f.Apps()); t.T("popups: start after a crash keeps the originals", f.Disk["mail"] == 1 && f.Disk["chat"] == null && f.Disk.Count == 3 && f.Reg["mail"] == 0);
        f.Reg["mail"] = 1; t.T("popups: switched on again in Settings means no card", !h.Covers(N(4, "mail", ago: -1))); f.Reg["mail"] = 0;
        h.End(); first["new"] = null; t.T("popups: stop restores everything", first.All(x => f.Reg[x.Key] == x.Value) && f.Reg.Count == first.Count && f.Disk.Count == 0); writes = f.Did.Count; h.End(); t.T("popups: stopping twice does nothing", f.Did.Count == writes);
        f.DieAfter = 1; try { new ToastsHush(f, leave).Begin(f.Apps()); } catch (Exception e) when (e.Message == "crash") { } f.DieAfter = int.MaxValue; new ToastsHush(f, leave).End(); t.T("popups: crash half way, then repaired by Stop alone", first.All(x => f.Reg[x.Key] == x.Value) && f.Disk.Count == 0);
        f.Full = true; new ToastsHush(f, leave).Begin(f.Apps()); t.T("popups: nothing changed when it could not be written down", first.All(x => f.Reg[x.Key] == x.Value)); f.Full = false;
        new ToastsHush(f, leave).Begin(f.Apps()); new ToastsHush(f, [.. leave, "chat"]).Begin(f.Apps()); t.T("popups: app added to the exceptions gets its popup back", f.Reg["chat"] == null && f.Reg["mail"] == 0);
    }
    static void Queue(Checker t) {
        var d = new ToastsDeck(); d.Add(N(1, "a"), 1000); d.Add(N(2, "b"), 2000); var a = d.Add(N(3, "a"), 3000); t.T("queue: same app joins its card and gets full time", d.Up.Count == 2 && a.Notes.Count == 2 && a.Left == 6000); t.T("queue: too early to go", !d.Tick(7900, false)); t.T("queue: gone after 6 s", d.Tick(8000, false) && d.Up.Count == 1 && d.Up[0] == a);
        d.Tick(8900, true); d.Tick(60000, true); t.T("queue: stays under the mouse", d.Up.Count == 1); d.Tick(60100, false); t.T("queue: 2 s more after the mouse left", d.Up.Count == 1 && !d.Tick(61900, false) && d.Tick(62200, false) && d.Up.Count == 0);
        for (uint i = 0; i < 12; i++) d.Add(N(i, "app" + i), 70000); t.T("queue: four up, four waiting, the rest only in the list", d.Up.Count == 4 && d.Waiting.Count == 4 && d.Waiting[^1].App == "app11"); d.Remove(d.Up[1]); t.T("queue: next one moves up with full time", d.Up.Count == 4 && d.Waiting.Count == 3 && d.Up[3].Left == 6000);
        var keep = d.Up.Skip(1).Concat(d.Waiting).SelectMany(c => c.Notes).Select(n => n.Key).ToHashSet(); t.T("queue: message taken back by its app", d.Keep(keep) && d.Up.Count == 4 && d.Waiting.Count == 2); t.T("queue: no app id never joins", d.Add(N(50, ""), 70000) != d.Add(N(51, ""), 70000));
    }
    const string Long = "This is a very long made-up message that goes on and on to see what a card does when somebody writes a whole letter into a chat window without ever pressing Enter, and then adds a little more, and then even more, because there is always one more thing to say before the end of the day.";
    static void Faces(Checker t) {
        int H(string title, string body, int n = 1) { var c = new ToastsCard { Left = 6000 }; for (int i = 0; i < n; i++) c.Notes.Add(N(1, "", title, body, "App")); return new ToastsCardFace(c, null).Tall(); }
        int s = H("Hi", ""), one = H("Hi", "Short"), l = H(Long, Long + Long, 120), r = H("שלום", "مرحبا كيف حالك اليوم"), word = H(new string('W', 400), new string('m', 900)); t.Say($"heights: title only {s}, short {one}, long {l}, right to left {r}, one endless word {word}");
        t.T("layout: short is small, long stops at 2 + 4 lines", s < one && one < l && l <= 164 && word <= l); t.T("layout: right to left found", ToastsFace.Rtl("שלום") && ToastsFace.Rtl("123 مرحبا") && !ToastsFace.Rtl("Hello שלום") && !ToastsFace.Rtl("😀 ok") && !ToastsFace.Rtl(""));
        var now = new DateTimeOffset(new DateTime(2026, 6, 10, 12, 0, 0)); t.T("layout: times", ToastsFace.When(now.AddSeconds(-5), now) == "now" && ToastsFace.When(now.AddMinutes(-5), now) == "5 min" && ToastsFace.When(now.AddHours(-3), now) == "09:00" && ToastsFace.When(now.AddDays(-1), now) == "Yesterday 12:00" && ToastsFace.When(now.AddDays(-3), now) == "Sun 12:00" && ToastsFace.When(now.AddDays(-30), now) == "11 May");
        var m = Win.Monitors()[0]; var a = new Rect(m.R - 120, m.B - 50, 100, 40); var p = ToastsPanel.Spot(a); t.T("panel: above the clock, right edges in line", p.x + p.w == a.Right && p.y + p.h == a.Y - 12 && p.y >= m.T); p = ToastsPanel.Spot(new Rect(m.R - 10, m.B - 50, 10, 40)); t.T("panel: stays on the screen", p.x + p.w == m.R - 12); p = ToastsPanel.Spot(Rect.Empty); t.T("panel: along the right side for Win+N", p.x + p.w == m.R - 12 && p.y == Win.Work(Win.MonitorFromPoint(new Win.POINT(), 1)).T + 12);
    }
    /// Real windows, far off the screens.
    static void Live(Checker t) {
        var before = Win.GetForegroundWindow(); int dismissed = 0; ToastsCards c = null; c = new() { Corner = () => new(-8600, 0), Busy = () => false, Dismissed = x => { dismissed++; c.Remove(x); } }; c.Warm(); Pump(600); var w = Stopwatch.StartNew(); c.Add(N(1, "", "One", "Text", "A")); t.Say($"first card built in {w.ElapsedMilliseconds} ms"); foreach (var i in new uint[] { 2, 3, 4, 5 }) c.Add(N(i, "", "Next", Long, "B")); Pump(500);
        t.T("cards: four windows up, one waits", c.Deck.Up.Count == 4 && c.Deck.Waiting.Count == 1 && c.Windows == 4); c.Remove(c.Deck.Up[0]); Pump(600); t.T("cards: next one came up, windows are used again", c.Deck.Up.Count == 4 && c.Windows <= 5);
        Pump(7200); t.T("cards: all gone by themselves, timer off", c.Deck.Up.Count == 0 && !c.Ticking); t.T("cards: at most four windows kept", c.Windows <= 5); c.Add(N(9, "", "x", "y", "C")); c.Busy = () => true; Pump(900); t.T("cards: a game going full screen clears them", c.Deck.Up.Count == 0); c.Close();
        var p = new ToastsPanel(false); p.Warm(); var many = Enumerable.Range(0, 60).Select(i => N((uint)i, "", "Title " + i, Long, "App " + i % 9, i * 30)).ToList(); w.Restart(); p.List.Draw(many); p.Place(-9000, 0, 380, 800); p.Appear(0, 24); Pump(1); t.Say($"list with 60 messages open after {w.ElapsedMilliseconds} ms"); Pump(400); t.T("panel: drawn in full", p.List.ActualWidth > 370 && p.List.ActualHeight > 790); p.Close();
        t.T("focus was never taken", Win.GetForegroundWindow() is var f && (f == before || Win.App(f).exe != Environment.ProcessPath));
    }
    static void Real(Checker t) {
        t.T("reading notifications is allowed", ToastsSource.Allowed()); int news = 0, count = 0, apps = 0, fresh = 0; bool dead = false; var s = new ToastsSource(Dispatcher.CurrentDispatcher, n => { news++; count = n.All.Count; apps = n.Apps.Count; fresh += n.Fresh.Count; }, () => dead = true); s.Start(); Pump(3000);
        t.Say($"messages in the list {count}, apps with an entry {apps}"); t.T("list read", news >= 1 && !dead); var w = Stopwatch.StartNew(); _ = ToastsBanners.Real.Apps().Count(); t.Say($"looking through the app entries {w.Elapsed.TotalMilliseconds:0.0} ms");
        var me = Process.GetCurrentProcess(); var c = me.TotalProcessorTime; int r = s.Reads, wakes = s.Wakes; Pump(15000); me.Refresh(); double ms = (me.TotalProcessorTime - c).TotalMilliseconds; t.Say($"15 idle seconds: {ms:0} ms processor time, {s.Reads - r} reads, {s.Wakes - wakes} wake-ups"); t.T("idle use below 1%", ms < 150 + 60 * (s.Reads - r));
        if (int.TryParse(Environment.GetEnvironmentVariable("TOASTS_WATCH"), out int sec)) { var late = new List<double>(); s.Stop(); s = new(Dispatcher.CurrentDispatcher, n => late.AddRange(n.Fresh.Select(x => (DateTimeOffset.Now - x.At).TotalMilliseconds)), () => { }); s.Start(); Pump(sec * 1000); t.Say($"watched {sec} s: {late.Count} new, delays ms {string.Join(" ", late.Select(x => (int)x))}, wake-ups {s.Wakes}, reads {s.Reads}"); }
        s.Stop();
    }

    public void Shot(string file, string backdrop) {
        const int w = 1660, h = 1000; var pic = new BitmapImage(new Uri(backdrop)); var holes = new GeometryGroup(); var all = new Canvas(); var g = new Grid { Width = w, Height = h, ClipToBounds = true, Children = { new Image { Source = pic, Stretch = Stretch.UniformToFill }, new Image { Source = pic, Stretch = Stretch.UniformToFill, Effect = new BlurEffect { Radius = 60 }, Clip = holes }, all } };
        System.Windows.Documents.TextElement.SetFontFamily(g, Glass.Text); System.Windows.Documents.TextElement.SetForeground(g, Glass.White);
        void Add(FrameworkElement e, double x, double y, double ww, double hh) { var b = new Border { Width = ww, Height = hh, CornerRadius = new CornerRadius(8), Background = Glass.B("#99101A26"), Child = e }; Canvas.SetLeft(b, x); Canvas.SetTop(b, y); all.Children.Add(b); holes.Children.Add(new RectangleGeometry(new Rect(x, y, ww, hh), 8, 8)); }
        const string chat = "5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App", disc = "com.squirrel.Discord.Discord", shop = "Microsoft.WindowsStore_8wekyb3d8bbwe!App"; double y = 24;
        void Card(double left, bool hover, params ToastsNote[] n) { var c = new ToastsCard { Left = left }; c.Notes.AddRange(n); var f = new ToastsCardFace(c, null); int tall = f.Tall(); f.Hover(hover); f.Run(left, true); Add(f, w - 384, y, 360, tall); y += tall + 10; }
        Card(5200, false, N(1, chat, "Grandma", "Dinner is at seven. Bring your swimming things!", "WhatsApp")); Card(3900, true, N(2, disc, "Sam", "one", "Discord"), N(3, disc, "Sam", "two", "Discord"), N(4, disc, "Sam (Game night)", Long, "Discord", 2)); Card(2500, false, N(5, "", "تم تحديث التطبيق", "مرحبا، النسخة الجديدة جاهزة الآن. اضغط هنا لمعرفة ما تغير في هذا الإصدار.", "Example App")); Card(1200, false, N(6, shop, "Download finished", "", "Microsoft Store"));
        var list = new ToastsList(); list.Quiet(false, false); list.Draw([N(10, chat, "Grandma", "Dinner is at seven. Bring your swimming things!", "WhatsApp", 3), N(11, chat, "Football group", "Training is moved to Thursday, same place as always.", "WhatsApp", 24), N(12, disc, "Sam (Game night)", Long, "Discord", 41), N(13, disc, "Alex", "gg", "Discord", 130), N(14, disc, "Alex", "one more?", "Discord", 131), N(15, disc, "Kim", "tomorrow then", "Discord", 1500), N(16, disc, "Kim", "ok", "Discord", 1501), N(17, shop, "Download finished", "", "Microsoft Store", 3100)]); Add(list, 440, 24, 380, 952);
        var none = new ToastsList(); none.Quiet(true, false); none.Draw([]); Add(none, 30, 176, 380, 800); var small = new ToastsList(false); small.Quiet(false, false); small.Draw([.. Enumerable.Range(0, 5).Select(i => N((uint)i, "", "Backup " + (i + 1) + " finished", "Everything is saved.", "Night Backup", i * 1500 + 2))]); Add(small, 850, 480, 380, 496);
        for (int i = 0; i < 3; i++) { g.Measure(new Size(w, h)); g.Arrange(new Rect(0, 0, w, h)); g.UpdateLayout(); Pump(500); } var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(g); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using var o = File.Create(file); p.Save(o);
    }
}
