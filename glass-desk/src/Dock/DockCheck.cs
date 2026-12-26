using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace GlassDesk;

/// Checks and pictures. Names here are made up, and nothing appears on a screen.
sealed partial class DockModule {
    static void Wait(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (_, _) => { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
    static T Away<T>(Func<T> f) { T r = default; var t = new Thread(() => r = f()); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); return r; }

    public void Check(Checker t) {
        // which window belongs to which pin
        DockPin chrome = new() { Name = "Chrome", Path = @"C:\a\Chrome.lnk", Id = "Chrome", Exe = @"C:\Program Files\Google\Chrome\Application\chrome.exe" }, disc = new() { Name = "Discord", Path = "d.lnk", Exe = @"C:\Users\me\AppData\Local\Discord\Update.exe", Args = "--processStart Discord.exe" }, epic = new() { Path = "e.lnk", Exe = @"C:\Users\me\AppData\Local\Epic Games\Launcher\EpicGamesLauncher.exe" },
            files = new() { Path = "f.lnk", Id = "Files_1abc!App", Exe = @"C:\Users\me\AppData\Local\Files\Files.App.Launcher.exe" }, store = new() { Path = "s", Id = "Talk_9xyz!Main" }, script = new() { Path = "p.lnk", Exe = @"C:\Py\pythonw.exe", Args = "\"C:\\my tools\\picker.py\"" }, steam = new() { Path = "st.lnk", Exe = @"C:\Program Files (x86)\Steam\steam.exe" };
        DockWin W(int h, string exe, string id = "", string cmd = "") => new(h, exe, id, cmd);
        Win.RECT Rc(int l, int tp, int r, int b) => new() { L = l, T = tp, R = r, B = b }; var room = Rc(0, 0, 1920, 1040);
        t.T("lost window: a real size stays, a stub gets a real one", Win.Middle(Rc(-9000, 0, -8000, 600), room) is { L: 460, T: 220, W: 1000, H: 600 } && Win.Middle(Rc(-32000, -32000, -31840, -31972), room) is { L: 240, T: 104, W: 1440, H: 832 } && Win.Middle(Rc(5000, 0, 9000, 3000), room) is { L: 0, T: 0, W: 1920, H: 1040 });
        t.T("same app id", DockModel.Fits(chrome, W(1, @"D:\x\other.exe", "chrome"))); t.T("same program", DockModel.Fits(chrome, W(1, chrome.Exe, "Chrome.Profile2"))); t.T("a web app is not its browser", !DockModel.Fits(chrome, W(1, chrome.Exe, "Chrome._crx_abc")));
        t.T("Update.exe starts another program", DockModel.Fits(disc, W(1, @"C:\Users\me\AppData\Local\Discord\app-1.0.1\Discord.exe")) && !DockModel.Fits(disc, W(1, @"C:\Users\me\AppData\Local\Discord\app-1.0.1\other.exe"))); t.T("launcher with the program in a folder below", DockModel.Fits(epic, W(1, @"C:\Users\me\AppData\Local\Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe")));
        t.T("Files by app id", DockModel.Fits(files, W(1, @"C:\Program Files\WindowsApps\Files_4.0_x64__1abc\Files.exe", "Files_1abc!App"))); t.T("Store app with another window id", DockModel.Fits(store, W(1, @"C:\Program Files\WindowsApps\Talk_2.1.0_x64__9xyz\app\talk.exe", "com.talk")) && !DockModel.Fits(store, W(1, @"C:\Program Files\WindowsApps\Talk_2.1.0_x64__other\talk.exe")));
        t.T("Python script only by its own name", DockModel.Fits(script, W(1, @"C:\Py\pythonw.exe", "", "pythonw.exe \"C:\\my tools\\picker.py\" -x")) && !DockModel.Fits(script, W(1, @"C:\Py\pythonw.exe", "", "pythonw.exe C:\\else.py"))); t.T("a Steam game is not Steam", !DockModel.Fits(steam, W(1, @"C:\Program Files (x86)\Steam\steamapps\common\Steamy\steamy.exe")) && DockModel.Fits(steam, W(1, @"C:\Program Files (x86)\Steam\bin\cef\steamwebhelper.exe")));
        var g = DockModel.Group([chrome, disc, files], [W(1, @"C:\w\notes.exe"), W(2, chrome.Exe, "Chrome"), W(3, @"C:\w\paint.exe"), W(4, chrome.Exe, "Chrome"), W(5, @"C:\w\notes.exe"), W(6, chrome.Exe, "Chrome._crx_abc")]);
        t.T("groups", g.pins.Count == 3 && g.pins[0].Wins.Count == 2 && g.pins[1].Wins.Count == 0 && g.others.Count == 3 && g.others[0].Wins.Count == 2 && g.others[1].Wins[0].H == 3);
        t.T("Java command line: jar found, class path is not", DockModel.Script("javaw -cp a.jar;b.jar Main") == "" && DockModel.Script("javaw -jar \"C:\\g g\\game.jar\" --token x") == @"C:\g g\game.jar");
        t.T("unknown Java app cannot be pinned", Way(new DockApp { Key = "exe|javaw", Wins = { W(1, @"C:\j\javaw.exe", "", "javaw -cp a.jar;b.jar Main --token x") } }) == null);
        // full screen, per monitor
        Win.RECT A = new() { R = 1920, B = 1080 }, B = new() { L = 1920, T = -3, R = 3840, B = 1077 }, small = new() { L = 100, T = 100, R = 900, B = 700 }, max = new() { L = -8, T = -8, R = 1928, B = 1040 };
        DockModel.Seen S(Win.RECT r, Win.RECT m, bool front = false, bool top = false, bool task = true, bool through = false) => new(r, m, task, top, front, through);
        t.T("game in front", DockModel.Full(A, [S(A, A, true)]) && !DockModel.Full(B, [S(A, A, true)])); t.T("video stays full while the other monitor is used", DockModel.Full(B, [S(small, A, true), S(B, B)])); t.T("window in front of a game", !DockModel.Full(A, [S(small, A, true), S(A, A)])); t.T("maximised is not full", !DockModel.Full(A, [S(max, A, true)]));
        t.T("small window that is always on top over a game", DockModel.Full(A, [S(small, A, top: true), S(A, A, true)])); t.T("overlays do not count", !DockModel.Full(A, [S(A, A, top: true, through: true), S(A, A, top: true, task: false), S(small, A, true)]));
        t.T("symbols", DockSigns.VolumeGlyph(.5f, true) == "\uE74F" && DockSigns.VolumeGlyph(1, false) == "\uE995" && DockSigns.NetGlyph(true, 2) == "\uE873" && DockSigns.NetGlyph(false, null) == "\uE839");
        // the real pins
        var tray = Away(DockTray.Read); t.T($"background apps: {tray.Count}, all with a name and an icon", tray.Count > 0 && tray.All(x => x.Name != "" && x.Pic != null));
        int want = System.Xml.Linq.XDocument.Load(oldPins).Descendants().Count(e => e.Attribute("DesktopApplicationLinkPath") != null || e.Attribute("AppUserModelID") != null); var pins = Away(() => DockNative.OldPins(oldPins)); t.T($"pins: {pins.Count} of {want} resolve", pins.Count == want && pins.All(p => p.Id != "" || p.Exe != ""));
        int icons = Away(() => pins.Count(p => Dress(new DockApp { Key = p.Key(), Pin = p }).Item1 != null)); t.T($"icons: {icons} of {want}", icons == want);
        // the real thing, off the screens and without touching the taskbar
        var before = Win.GetForegroundWindow(); int shown = Win.Taskbars().Count(Win.IsWindowVisible); Begin(false); Wait(3000); var f = bars[0]; Win.GetWindowRect(f.Handle, out var r);
        t.T($"dock is built, {r.W} x {r.H}, middle {(r.L + r.R) / 2}", f.Open && Win.IsWindowVisible(f.Handle) && r.H == 42 && Math.Abs((r.L + r.R) / 2 + 8040) <= 1 && r.W < 1900 && r.R < 0); t.T($"window is as wide as its content ({f.Face.Wanted():0.#})", Math.Abs(r.W - f.Face.Wanted()) <= 1);
        t.T("every open window has an icon", known.Count > 0 && apps.pins.Concat(apps.others).Sum(a => a.Wins.Count) == Win.Windows().Count); int none = apps.pins.Concat(apps.others).Count(a => Icon(a) == null); t.T($"{apps.pins.Count} pins ({apps.pins.Count(a => a.Wins.Count > 0)} running), {apps.others.Count} other apps, without icon: {none}", none == 0);
        t.T("never takes the focus", (Win.GetWindowLongW(f.Handle, -20) & 0x08000000) != 0 && before != f.Handle && Win.GetForegroundWindow() != f.Handle); t.Say($"network and volume symbol: {(int)signs.Net[0]:X} {(int)signs.Vol[0]:X}");
        hold = true; f.Full = true; f.Sync(); Wait(500); t.T("glides away", !Win.IsWindowVisible(f.Handle)); f.Full = false; f.Sync(); Wait(600); t.T("comes back", Win.IsWindowVisible(f.Handle)); hold = false;
        var one = f.Face.All.First(); ShowLabel(one); Wait(500); Win.GetWindowRect(label.Handle, out var lr); t.T("label above the icon", label.Open && lr.B < r.T && lr.L >= -9000 && lr.R < -7080); ShowLabel(f.Face.All.Last()); Wait(400); HideLabel(); Menu(one); Wait(400); Win.GetWindowRect(pop.Handle, out var pr); t.T("menu above the icon", pop.Open && pr.B <= r.T && pr.L >= -9000); pop.Shut(); Wait(300);
        // news of a window that asks for attention, as Windows would send it to the hidden window
        var other = known.FirstOrDefault(k => k != active); if (other != 0) { bool x = false; Hear(ear.Handle, shellMsg, 0x8006, other, ref x); t.T("a window that asks for attention glows", apps.pins.Concat(apps.others).Count(IsFlashing) == 1); flashing.Clear(); States(); }
        // dragging the first pin two places to the right, without a mouse
        if (prefs.Pins.Count > 3) { var p = prefs.Pins[0]; var i = f.Face.Item(p.Key()); f.Face.DragStart(i); f.Face.DragTo(DockFace.Cell * 2.1); f.Face.DragEnd(DockFace.Cell * 2.1, true); Wait(500); t.T("pin moved and kept", prefs.Pins.IndexOf(p) == 2 && apps.pins[2].Pin == p); }
        var sw = Stopwatch.StartNew(); for (int k = 0; k < 100; k++) CheckFull(); t.Say($"full-screen look: {sw.Elapsed.TotalMilliseconds / 100:0.000} ms"); sw.Restart(); for (int k = 0; k < 100; k++) Win.Taskbars(); t.Say($"taskbar look: {sw.Elapsed.TotalMilliseconds / 100:0.000} ms");
        // quiet, then 200 made-up changes
        var me = Process.GetCurrentProcess(); Wait(1500); int l0 = looksDone, n0 = news; var cpu = me.TotalProcessorTime; Wait(10000); me.Refresh(); double ms = (me.TotalProcessorTime - cpu).TotalMilliseconds; t.Say($"looks at the windows in that time: {looksDone - l0}, news: {news - n0}"); t.T($"idle: {ms:0} ms of processor time in 10 s ({ms / 100:0.00} % of one core)", ms < 200);
        (int h, int gdi, int user) Count() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); me.Refresh(); return (me.HandleCount, DockNative.GetGuiResources(me.Handle, 0), DockNative.GetGuiResources(me.Handle, 1)); }
        void Fake(int n) { for (int k = 0; k < n; k++) { var a = DockModel.Group(prefs.Pins, Enumerable.Range(1, 3 + k % 4).Select(x => W(-x, $@"C:\fake\app{x}.exe"))); flashing.Clear(); flashing.Add(-(k % 3) - 1); f.Face.Fill(a, f.Room); if (k % 5 == 0) Refresh(); Wait(12); } flashing.Clear(); Wait(800); }
        Fake(20); var c1 = Count(); Fake(200); var c2 = Count(); t.T($"200 changes: handles {c1.h} to {c2.h}, GDI {c1.gdi} to {c2.gdi}, USER {c1.user} to {c2.user}", c2.h - c1.h < 25 && c2.gdi - c1.gdi < 8 && c2.user - c1.user < 8);
        Refresh(); Wait(600); int windows = Application.Current.Windows.Count; Stop(); Wait(300); t.T("stopped: windows closed, no hooks", Application.Current.Windows.Count == windows - 3 && hooks.Count == 0 && frontHook == 0); t.T("the Windows taskbar was never touched", Win.Taskbars().Count(Win.IsWindowVisible) == shown);
        Begin(false); Wait(1200); t.T("starts again", bars[0].Open && bars[0].Face.All.Any()); Stop();
    }

    public void Shot(string file, string backdrop) {
        var pins = Away(() => DockNative.OldPins(oldPins)); string[] more = [@"C:\Windows\System32\notepad.exe", @"C:\Windows\explorer.exe", @"C:\Windows\System32\charmap.exe"];
        var wins = new List<DockWin>(); int n = 1; foreach (var k in new[] { 0, 0, 0, 1, 5, 6 }) if (k < pins.Count) wins.Add(new(n++, pins[k].Exe, pins[k].Id)); foreach (var m in more) wins.Add(new(n++, m, "")); apps = DockModel.Group(pins, wins);
        var l = apps.pins.Concat(apps.others).ToList(); var got = Away(() => l.Select(a => a.Pin != null ? Dress(a) : (DockNative.Icon(a.Wins[0].Exe), Path.GetFileNameWithoutExtension(a.Wins[0].Exe))).ToList()); for (int k = 0; k < l.Count; k++) looks[l[k].Key] = got[k];
        const int w = 1200, h = 780; var c = new Canvas { Width = w, Height = h }; var g = new Grid { Width = w, Height = h, Children = { new Image { Source = new BitmapImage(new Uri(backdrop)), Stretch = Stretch.UniformToFill }, c } }; System.Windows.Documents.TextElement.SetFontFamily(g, Glass.Text); System.Windows.Documents.TextElement.SetForeground(g, Glass.White); g.UseLayoutRounding = true;
        FrameworkElement Panel(FrameworkElement e, double mid, double bottom, double zoom = 1) { var b = new Border { Background = Glass.B("#B0141E2C"), CornerRadius = new CornerRadius(8), Child = e, LayoutTransform = new ScaleTransform(zoom, zoom) }; b.Measure(new Size(5000, 5000)); Canvas.SetLeft(b, Math.Round(mid - b.DesiredSize.Width / 2)); Canvas.SetTop(b, bottom - b.DesiredSize.Height); c.Children.Add(b); return b; }
        DockFace Face(IntPtr front, IntPtr calls, string hover, int unread, bool quiet, string net, string vol) { active = front; flashing.Clear(); if (calls != 0) flashing.Add(calls); var f = new DockFace(this) { Margin = new Thickness(-1) }; f.Fill(apps); f.Clock(new DateTime(2026, 12, 24, 21, 44, 0)); f.Signs(net, vol); f.Bell(unread, quiet); foreach (var i in f.All) i.Freeze(i.App.Key == hover); return f; }
        double Mid(DockFace f, string key) { g.Measure(new Size(w, h)); g.Arrange(new Rect(0, 0, w, h)); g.UpdateLayout(); return f.Item(key).TranslatePoint(new Point(DockFace.Cell / 2, 0), c).X; }
        var hot = l[5].Key; var f1 = Face(1, 0, hot, 0, false, "\uE839", "\uE995"); Panel(DockGlass.Edge(f1), w / 2, 100); Panel(DockLabel.Face(Glass.Words("Discord", 12.5)), Mid(f1, hot), 52);
        var f2 = Face(4, 5, "", 3, false, "\uE873", "\uE993"); Panel(DockGlass.Edge(f2), w / 2, 370); void No() { }
        Panel(DockTray.Face(Away(DockTray.Read), _ => { }, No), 1010, 322); Panel(DockPop.Rows(DockPop.Entry("Weather for the week", true, No, No), DockPop.Entry("Recipes for pancakes and other things that are good on a slow Sunday", false, No, No), DockPop.Entry("Notes", false, No, No)), Mid(f2, l[0].Key) + 20, 322); Panel(DockPop.Rows(DockPop.Row("\uE8A7", "Open new window", No), DockPop.Row("\uE718", "Pin", No), DockPop.Line(), DockPop.Row("\uE8BB", "Close window", No)), Mid(f2, l[^2].Key), 322);
        var f3 = Face(7, 0, "", 12, true, "\uF384", "\uE74F"); Panel(DockGlass.Edge(f3), w / 2, 450); var f4 = Face(1, 5, l[6].Key, 3, false, "\uE701", "\uE994"); Panel(DockGlass.Edge(f4), w / 2 + 330, 580, 2); var f5 = Face(1, 5, "", 3, false, "\uE701", "\uE994"); Panel(DockGlass.Edge(f5), w / 2 - 330, 720, 2);
        for (int k = 0; k < 2; k++) { g.Measure(new Size(w, h)); g.Arrange(new Rect(0, 0, w, h)); g.UpdateLayout(); Wait(300); }
        var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(g); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using var o = File.Create(file); p.Save(o);
    }
}
