using System.Collections.Concurrent;
using System.Windows.Media.Imaging;
namespace GlassDesk;

/// What the panel can know about the PC. Plain values, so they can be compared, made up for pictures and handed between threads.
enum QK { Net, Wifis, Bt, Volume, Mic, Outputs, Apps, Light, Look, Media }
record QNet(bool Radio, bool On, string Wifi, bool Cable, bool CableUp);                     // Wifi: name of the connected network or null
record QSpot(string Name, int Bars, bool Locked, string Profile, bool Joined);               // Profile: null if the PC does not know this network yet
record QWifis(List<QSpot> Spots, bool Hidden);                                               // Hidden: Windows keeps networks nearby secret while location is off
record QPal(string Name, string Kind, bool Connected) { public bool Input => Kind is "mouse" or "keyboard" or "controller"; }
record QBt(bool Radio, bool On, List<QPal> Pals, bool Sure);                                 // Sure: the list of devices could be read
record QVol(bool Has, double Level, bool Mute);
record QOut(string Id, string Name, string Sub, string Glyph, bool Now);
record QApp(string Key, string Name, BitmapSource Icon, double Level, bool Mute);
record QLight(string Id, double Level);
record QLook(bool Dark, bool? Night);                                                        // Night: null if Windows does not tell
record QMedia(string Title, string Artist, BitmapSource Picture, bool Playing, bool Back, bool Next);

/// Everything the panel reads from and does to the PC goes through here, so that tests can put a fake in between. Never called on the UI thread, except Quiet.
interface IQuickDev {
    event Action<QK> Changed;                    // something changed elsewhere: read it again. From any thread, only while listening
    void Listen(QK group, bool on);              // group: Volume (all sound), Media or Net
    QNet Net(); QWifis Wifis(bool scan); QBt Bt(); QVol Volume(); QVol Mic(); List<QOut> Outputs(); List<QApp> Apps(); List<QLight> Lights(); QLook Look(); QMedia Media(); bool Quiet { get; }
    void SetWifi(bool on); void Join(string profile); void SetBluetooth(bool on); void SetVolume(double v); void SetMute(bool on); void SetMicMute(bool on); void SetOutput(string id); void SetApp(string key, double v); void MuteApp(string key, bool on);
    void SetLight(string id, double v); void SetDark(bool on); void SetQuiet(bool on); void MediaKey(int way); void Open(string uri);     // way: -1 back, 0 play or pause, 1 next
}

/// Runs work in the background one after the other, without owning a thread.
class QuickLane {
    Task last = Task.CompletedTask; readonly object one = new();
    public void Run(Action a) { lock (one) last = last.ContinueWith(_ => { try { a(); } catch (Exception e) { Fail(e); } }, TaskScheduler.Default); }
    public bool Wait(int ms) { Task t; lock (one) t = last; return t.Wait(ms); }
    /// Only the kind of error and where: messages could hold names of networks or devices.
    public static void Fail(Exception e) { while (e is AggregateException { InnerException: { } i }) e = i; Log.Note($"Quick: {e.GetType().Name} 0x{e.HResult:X8} in {e.TargetSite?.Name}"); }
}
/// For sliders: while one value is being written only the newest of the others is kept, and that last one is always written.
class QuickLast(QuickLane lane, int gap, Action<double> write) {
    readonly object one = new(); double want = double.NaN; bool busy;
    public void Set(double v) { lock (one) { want = v; if (busy) return; busy = true; } lane.Run(Step); }
    void Step() { while (true) { double v; lock (one) { v = want; want = double.NaN; if (double.IsNaN(v)) { busy = false; return; } } try { write(v); } catch (Exception e) { QuickLane.Fail(e); } if (gap > 0) Thread.Sleep(gap); } }
}

/// The real PC with every switch disconnected: reads and listens like the real one, only counts what would have been changed.
class QuickReadOnly : QuickReal {
    public readonly ConcurrentQueue<string> Writes = new(); void W(string s) => Writes.Enqueue(s);
    public override void SetWifi(bool on) => W("wifi"); public override void Join(string p) => W("join"); public override void SetBluetooth(bool on) => W("bt"); public override void SetVolume(double v) => W("volume"); public override void SetMute(bool on) => W("mute"); public override void SetMicMute(bool on) => W("mic");
    public override void SetOutput(string id) => W("output"); public override void SetApp(string k, double v) => W("app"); public override void MuteApp(string k, bool on) => W("muteapp"); public override void SetLight(string id, double v) => W("light"); public override void SetDark(bool on) => W("dark");
    public override void SetQuiet(bool on) => W("quiet"); public override void MediaKey(int way) => W("media"); public override void Open(string uri) => W("open");
}

/// A made-up PC for tests and pictures.
class QuickFake : IQuickDev {
    public readonly ConcurrentQueue<string> Writes = new(); public readonly ConcurrentDictionary<QK, int> Reads = new(); public int Listening; public int Slow;
    public QNet N = new(true, true, "Pine Cabin", false, false); public QBt B = new(true, true, [new("Desk Mouse", "mouse", true), new("Studio Headphones", "sound", true), new("Travel Keyboard", "keyboard", false), new("Game Controller", "controller", false)], true);
    public QWifis S = new([new("Pine Cabin", 4, true, "Pine Cabin", true), new("Lakeside Cafe", 3, true, "Lakeside Cafe", false), new("Boat House", 3, true, null, false), new("Forest Guest", 2, false, null, false), new("Old Mill", 1, true, null, false)], false);
    public QVol V = new(true, .62, false), M = new(true, .8, false); public QLook L = new(true, false); public bool Q; public List<QLight> Lamps = [new("a", .75), new("b", .4)];
    public List<QOut> O = [new("1", "Headphones", "USB Audio", "\uE7F6", true), new("2", "Speakers", "Desk Speakers", "\uE7F5", false), new("3", "Monitor", "Display Audio", "\uE7F4", false)];
    public List<QApp> A = [new("m", "Music Player", null, .8, false), new("g", "Space Game", null, .45, false), new("c", "Voice Chat", null, .6, true)]; public QMedia P = new("Northern Lights", "The Paper Boats", null, true, true, true);
    public event Action<QK> Changed; public void Tell(QK k) => Changed?.Invoke(k);
    T R<T>(QK k, Func<T> v) { Reads.AddOrUpdate(k, 1, (_, n) => n + 1); if (Slow > 0) Thread.Sleep(Slow); return v(); }     // slow first, then the value: like a real device
    void W(string s, Action a) { Writes.Enqueue(s); a(); }
    public void Listen(QK g, bool on) => Interlocked.Add(ref Listening, on ? 1 : -1);
    public QNet Net() => R(QK.Net, () => N); public QWifis Wifis(bool scan) => R(QK.Wifis, () => S); public QBt Bt() => R(QK.Bt, () => B); public QVol Volume() => R(QK.Volume, () => V); public QVol Mic() => R(QK.Mic, () => M); public List<QOut> Outputs() => R(QK.Outputs, () => O);
    public List<QApp> Apps() => R(QK.Apps, () => A); public List<QLight> Lights() => R(QK.Light, () => Lamps); public QLook Look() => R(QK.Look, () => L); public QMedia Media() => R(QK.Media, () => P); public bool Quiet => Q;
    static string F(double v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    public void SetWifi(bool on) => W("wifi " + on, () => N = N with { On = on, Wifi = null }); public void Join(string p) => W("join " + p, () => { }); public void SetBluetooth(bool on) => W("bt " + on, () => B = B with { On = on });
    public void SetVolume(double v) => W("volume " + F(v), () => V = V with { Level = v }); public void SetMute(bool on) => W("mute " + on, () => V = V with { Mute = on }); public void SetMicMute(bool on) => W("mic " + on, () => M = M with { Mute = on });
    public void SetOutput(string id) => W("output " + id, () => O = [.. O.Select(o => o with { Now = o.Id == id })]); public void SetApp(string k, double v) => W("app " + k + " " + F(v), () => A = [.. A.Select(a => a.Key == k ? a with { Level = v } : a)]); public void MuteApp(string k, bool on) => W("muteapp " + k + " " + on, () => A = [.. A.Select(a => a.Key == k ? a with { Mute = on } : a)]);
    public void SetLight(string id, double v) => W("light " + id + " " + F(v), () => Lamps = [.. Lamps.Select(l => l.Id == id ? l with { Level = v } : l)]); public void SetDark(bool on) => W("dark " + on, () => L = L with { Dark = on }); public void SetQuiet(bool on) => W("quiet " + on, () => Q = on);
    public void MediaKey(int way) => W("media " + way, () => { if (way == 0) P = P with { Playing = !P.Playing }; }); public void Open(string uri) => W("open " + uri, () => { });
}
