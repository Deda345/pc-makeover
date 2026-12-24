using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
namespace GlassDesk;

/// One piece of the desk. Found by itself, needs an empty constructor. Everything runs on the UI thread unless said otherwise.
interface IModule {
    string Name { get; }                       // same as its folder, also its on/off name in settings.json
    void Start();
    void Stop();                               // must put back everything Windows had before. Called on quit, on switch off and at the end of the session
    void Check(Checker t);                     // --check Name: silent, off the screens, takes no focus
    void Shot(string file, string backdrop);   // --shot Name out.png backdrop.jpg: draws itself into a picture without opening a window on a screen
}
class Checker { public readonly List<string> Lines = []; public int Bad; public void T(string what, bool ok) { Lines.Add((ok ? "ok   " : "FAIL ") + what); if (!ok) Bad++; } public void Say(string s) => Lines.Add("     " + s); }

/// How the pieces talk to each other without knowing each other. A piece that is off simply leaves its entry empty.
static class Hub {
    public static Action<Rect> ToggleQuick, ToggleHistory;     // anchor in screen pixels: the panel opens above it, right edges in line
    public static event Action<int> Unread; public static int UnreadCount; public static void SetUnread(int n) { UnreadCount = n; Unread?.Invoke(n); }
    public static event Action<bool> Quiet; public static void SetQuiet(bool on) { Settings.P.Quiet = on; Settings.Save(); Quiet?.Invoke(on); }
    /// Opens the glass Windows menu (another program).
    public static void OpenMenu() { try { EventWaitHandle.OpenExisting("GlassStart.Show").Set(); } catch (WaitHandleCannotBeOpenedException) { Keys.Tap(0x5B); } }
}

class Prefs {
    public HashSet<string> Off { get; set; } = [];                                    // pieces that are switched off
    public bool Quiet { get; set; }                                                    // do not disturb
    public Dictionary<string, JsonElement> Extra { get; set; } = [];                   // room for each piece, under its own name
}
static class Settings {
    public static readonly string Home = Environment.GetEnvironmentVariable("GLASSDESK_HOME") ?? @"C:\Users\dex\glass-desk"; static readonly string file = Path.Combine(Home, "settings.json");
    public static Prefs P = new(); static readonly JsonSerializerOptions how = new() { WriteIndented = true };
    public static void Load() { try { if (File.Exists(file)) P = JsonSerializer.Deserialize<Prefs>(File.ReadAllText(file)) ?? new(); } catch (JsonException) { File.Copy(file, file + ".broken", true); } }
    public static void Save() { if (Program.Testing) return; try { File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(P, how)); File.Move(file + ".tmp", file, true); } catch (IOException e) { Log.Error(e); } }
    public static T Get<T>(string name) where T : new() { try { return P.Extra.TryGetValue(name, out var e) ? e.Deserialize<T>() ?? new() : new(); } catch (JsonException) { return new(); } }
    public static void Set<T>(string name, T v) { P.Extra[name] = JsonSerializer.SerializeToElement(v); Save(); }
}
static class Log {
    static readonly object one = new(); static readonly string file = Path.Combine(Settings.Home, "glass-desk.log");
    public static void Note(string s) { lock (one) try { File.AppendAllText(file, $"{DateTime.Now:s} {s}\n"); } catch (IOException) { } }     // never write what is in a notification or a window title
    public static void Error(Exception e) => Note(e.ToString());
}

/// Keyboard listener on its own thread. A piece gives a function; true keeps the key away from Windows. It must answer at once: post real work to the UI thread.
static class Keys {
    [StructLayout(LayoutKind.Sequential)] struct KBD { public uint Vk, Scan, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr H; public uint M; public IntPtr W, L; public uint T; public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public int Type, Pad; public ushort Vk, Scan; public uint Flags, Time; public IntPtr Extra; public long Fill; }
    delegate IntPtr HookProc(int c, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookExW(int id, HookProc p, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetMessageW(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] static extern bool PostThreadMessageW(uint t, uint m, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] i, int size);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    public static bool Held(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;
    static readonly IntPtr mark = 0x47444B31; static readonly List<Func<uint, bool, bool>> ears = []; static HookProc proc; static IntPtr hook; static uint thread; static bool paused;
    /// (key, pressed) => keep it. Keys sent by this program are not reported.
    public static void Listen(Func<uint, bool, bool> f) { lock (ears) ears.Add(f); }
    public static void Unlisten(Func<uint, bool, bool> f) { lock (ears) ears.Remove(f); }
    public static void Run() {
        var ready = new ManualResetEventSlim(); new Thread(() => {
            thread = GetCurrentThreadId(); proc = Heard; hook = SetWindowsHookExW(13, proc, 0, 0); ready.Set();
            while (GetMessageW(out var m, 0, 0, 0) > 0) if (m.M == 0x8001) { if (m.W != 0) { UnhookWindowsHookEx(hook); hook = 0; } else if (hook == 0) hook = SetWindowsHookExW(13, proc, 0, 0); }
        }) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "keys" }.Start(); ready.Wait();
    }
    /// The listener is taken out completely while a game fills the screen.
    public static void Pause(bool on) { if (on == paused) return; paused = on; PostThreadMessageW(thread, 0x8001, on ? 1 : 0, 0); }
    static IntPtr Heard(int c, IntPtr w, IntPtr l) {
        if (c == 0) { var k = Marshal.PtrToStructure<KBD>(l); if (k.Extra != mark) { bool dn = w == 0x100 || w == 0x104, keep = false; Func<uint, bool, bool>[] all; lock (ears) all = [.. ears]; foreach (var f in all) try { keep |= f(k.Vk, dn); } catch (Exception e) { Log.Error(e); } if (keep) return 1; } }
        return CallNextHookEx(0, c, w, l);
    }
    static INPUT Key(int vk, uint flags, IntPtr extra) => new() { Type = 1, Vk = (ushort)vk, Flags = flags, Extra = extra };
    /// Presses keys together, e.g. Tap(0x5B, 0x4E) for Win+N.
    public static void Tap(params int[] vks) { var i = vks.Select(v => Key(v, 0, mark)).Concat(vks.Reverse().Select(v => Key(v, 2, mark))).ToArray(); SendInput((uint)i.Length, i, Marshal.SizeOf<INPUT>()); }
    /// After keeping a key that was pressed together with Win or Alt: an unused key, so that neither the glass menu, the Start menu nor a window's menu bar thinks it was pressed alone. Also lets this program take the foreground.
    public static void Mask() { INPUT[] i = [Key(0xE8, 0, 0), Key(0xE8, 2, 0)]; SendInput(2, i, Marshal.SizeOf<INPUT>()); }
}

static class Program {
    public static bool Testing; static List<IModule> all = []; static readonly HashSet<IModule> running = [];
    [DllImport("kernel32.dll")] static extern bool SetProcessShutdownParameters(uint level, uint flags);
    [STAThread] static int Main(string[] a) {
        if (a.Length > 1 && a[0] == "--guard") return Guard(int.Parse(a[1])); if (a.Contains("--repair")) return Repair();
        all = [.. typeof(Program).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(IModule).IsAssignableFrom(t)).Select(t => (IModule)Activator.CreateInstance(t)).OrderBy(m => m.Name)];
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());     // the pieces start before the loop runs, and need it to find their way back to this thread
        if (a.Length > 0 && a[0] is "--check" or "--shot" or "--look") { Testing = true; return Try(a); }
        using var one = new Mutex(false, "GlassDesk.One"); bool first; try { first = one.WaitOne(a.Contains("--quit") ? 0 : 3000); } catch (AbandonedMutexException) { first = true; } using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, "GlassDesk.Quit");
        if (a.Contains("--quit")) { if (!first) quit.Set(); return 0; } if (!first) return 0;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.DispatcherUnhandledException += (_, e) => { Log.Error(e.Exception); e.Handled = true; }; AppDomain.CurrentDomain.UnhandledException += (_, e) => { Log.Note("CRASH " + e.ExceptionObject); Stop(); };
        Settings.Load(); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath, "--guard " + Environment.ProcessId) { UseShellExecute = false, CreateNoWindow = true });
        Keys.Run(); foreach (var m in all.Where(m => !Settings.P.Off.Contains(m.Name))) try { m.Start(); running.Add(m); } catch (Exception e) { Log.Error(e); try { m.Stop(); } catch (Exception x) { Log.Error(x); } }
        Log.Note("Running: " + string.Join(", ", running.Select(m => m.Name)));
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; t.Tick += (_, _) => Keys.Pause(Win.FullscreenApp()); t.Start();
        new Thread(() => { quit.WaitOne(); app.Dispatcher.Invoke(() => { Stop(); app.Shutdown(); }); }) { IsBackground = true }.Start();
        app.SessionEnding += (_, _) => Stop(); return app.Run();
    }
    static void Stop() { foreach (var m in running) try { m.Stop(); } catch (Exception e) { Log.Error(e); } running.Clear(); }
    /// A second tiny copy that only waits: if the desk dies in any way, Windows gets its taskbar and its popups back.
    static int Guard(int pid) { try { System.Diagnostics.Process.GetProcessById(pid).WaitForExit(); } catch (ArgumentException) { } return Repair(); }
    /// Puts back what a desk that died could not. Does nothing while a desk is running. Every piece that changes something of Windows can be stopped without having been started.
    static int Repair() {
        using var one = new Mutex(false, "GlassDesk.One"); bool mine; try { mine = one.WaitOne(1000); } catch (AbandonedMutexException) { mine = true; } if (!mine) return 1;
        try { Win.ShowTaskbar(true); Settings.Load(); foreach (var t in typeof(Program).Assembly.GetTypes().Where(t => t.Name == "Toasts")) ((IModule)Activator.CreateInstance(t)).Stop(); } catch (Exception e) { Log.Error(e); return 2; } finally { one.ReleaseMutex(); } return 0;
    }
    static int Try(string[] a) {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; int r = 0;
        if (a[0] == "--look") { Glass.Look(a[1]); return 0; }
        var m = all.First(x => x.Name.Equals(a[1], StringComparison.OrdinalIgnoreCase));
        app.Dispatcher.BeginInvoke(() => { if (a[0] == "--shot") { try { m.Shot(a[2], a[3]); } catch (Exception e) { File.WriteAllText(a[2] + ".error.txt", e.ToString()); r = 1; } } else { var c = new Checker(); try { m.Check(c); } catch (Exception e) { c.T(e.ToString(), false); } File.WriteAllLines(Path.Combine(Settings.Home, "check-" + m.Name + ".txt"), c.Lines); r = c.Bad; } app.Shutdown(); });
        app.Run(); return r;
    }
}
