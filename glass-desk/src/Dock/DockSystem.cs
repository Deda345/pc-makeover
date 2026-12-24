using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Networking.Connectivity;
namespace GlassDesk;

/// One quiet thread for everything slow: icons, process lookups, shortcuts, sound device. STA because the shell wants that.
sealed class DockWorker : IDisposable {
    readonly BlockingCollection<Action> jobs = []; readonly Thread thread;
    public DockWorker() { thread = new Thread(() => { foreach (var j in jobs.GetConsumingEnumerable()) try { j(); } catch (Exception e) { Log.Error(e); } }) { IsBackground = true, Name = "dock", Priority = ThreadPriority.BelowNormal }; thread.SetApartmentState(ApartmentState.STA); thread.Start(); }
    public void Do(Action a) { try { jobs.Add(a); } catch (InvalidOperationException) { } }     // already stopped
    public void Dispose() { if (jobs.IsAddingCompleted) return; jobs.CompleteAdding(); thread.Join(1500); }
}

/// Windows calls only the dock needs.
static class DockNative {
    public delegate void WinEvent(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr mod, WinEvent f, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32.dll")] public static extern bool RegisterShellHookWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool DeregisterShellHookWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessageW(string s);
    [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Win.POINT p);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] public static extern int GetGuiResources(IntPtr p, int what);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
    [DllImport("user32.dll")] static extern IntPtr GetClassLongPtrW(IntPtr h, int i);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint pid); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr p, int what, IntPtr b, int n, out int need);

    public static double Scale(Win.RECT m) => GetDpiForMonitor(Win.MonitorFromPoint(new Win.POINT { X = (m.L + m.R) / 2, Y = (m.T + m.B) / 2 }, 2), 0, out uint x, out _) == 0 ? x / 96.0 : 1;
    /// How a program was started. Asks Windows, does not look into the program.
    public static string CommandLine(uint pid) {
        var p = OpenProcess(0x1000, false, pid); if (p == 0) return ""; IntPtr b = 0;
        try { NtQueryInformationProcess(p, 60, 0, 0, out int n); if (n is <= 16 or > 200000) return ""; b = Marshal.AllocHGlobal(n); return NtQueryInformationProcess(p, 60, b, n, out _) == 0 ? Marshal.PtrToStringUni(Marshal.ReadIntPtr(b, 8), Marshal.ReadInt16(b) / 2 & 0x7FFF) : ""; } finally { if (b != 0) Marshal.FreeHGlobal(b); CloseHandle(p); }
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr p, int f, char[] b, ref int n); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr p, ref int n, char[] b);
    /// File and Store id of a running program.
    public static (string exe, string id) Program(uint pid) {
        var p = OpenProcess(0x1000, false, pid); if (p == 0) return ("", null); try { var b = new char[1024]; int n = 1024; var exe = QueryFullProcessImageNameW(p, 0, b, ref n) ? new string(b, 0, n) : ""; n = 1024; return (exe, GetApplicationUserModelId(p, ref n, b) == 0 ? new string(b, 0, n - 1) : null); } finally { CloseHandle(p); }
    }
    /// The icon a window shows itself. It belongs to that window, so it is copied and not destroyed.
    public static BitmapSource WindowIcon(IntPtr h) {
        SendMessageTimeoutW(h, 0x7F, 1, 0, 2, 150, out var i); if (i == 0) i = GetClassLongPtrW(h, -14); if (i == 0) return null;
        try { var s = Imaging.CreateBitmapSourceFromHIcon(i, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); return s; } catch (Exception e) when (e is COMException or ArgumentException) { return null; }
    }
    /// Brought down once to a size that is quick to draw.
    public static BitmapSource Icon(string path) {
        var s = Win.Icon(path, 64); if (s == null || s.PixelWidth <= 80) return s;
        double q = 64.0 / s.PixelWidth; var t = new CachedBitmap(new TransformedBitmap(s, new ScaleTransform(q, q)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); t.Freeze(); return t;
    }
    static readonly uint self = (uint)Environment.ProcessId;
    /// Every window that could decide whether a monitor is filled, front to back.
    public static List<DockModel.Seen> Seen() {
        var l = new List<DockModel.Seen>(); var front = Win.GetForegroundWindow(); bool d3d = SHQueryUserNotificationState(out int state) == 0 && state == 3;
        Win.EnumWindows((h, _) => {
            if (!Win.IsWindowVisible(h) || Win.IsIconic(h) || !Win.GetWindowRect(h, out var r) || r.W < 60 || r.H < 60) return true; Win.GetWindowThreadProcessId(h, out uint pid); if (pid == self) return true;
            int ex = Win.GetWindowLongW(h, -20); if ((ex & 0x20) != 0 && h != front || Win.Cloaked(h)) return true;
            if (Win.Class(h) is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "XamlExplorerHostIslandWindow" or "Windows.UI.Core.CoreWindow" or "GlassStartIntro" || Win.Title(h) is "Glass Start" or "Glass Desk") return true;
            var mon = Win.MonitorFromWindow(h, 2); var m = Win.Monitor(mon); bool task = (ex & 0x80) == 0 && ((ex & 0x40000) != 0 || Win.GetWindow(h, 4) == 0 && (ex & 0x08000000) == 0);
            // Without a strip kept free for the bar a maximised window covers everything too. That is no game.
            if (Win.Work(mon).B == m.B && (Win.GetWindowLongW(h, -16) & 0x01000000) != 0 && (Win.GetWindowLongW(h, -16) & 0x00C00000) == 0x00C00000) r.B = m.B - 1;
            if (d3d && h == front) r = m; l.Add(new(r, m, task, (ex & 8) != 0, h == front, false)); return true;
        }, 0); return l;
    }
    /// Reads the pins of the old taskbar. Slow (shell scripting objects), but only needed once.
    public static List<DockPin> OldPins(string xml) {
        var l = new List<DockPin>(); if (!File.Exists(xml)) return l; dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")), app = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        try {
            foreach (var e in System.Xml.Linq.XDocument.Load(xml).Descendants()) {
                if (e.Attribute("DesktopApplicationLinkPath") is { } a) {
                    var f = Environment.ExpandEnvironmentVariables(a.Value); if (!File.Exists(f)) continue; dynamic s = sh.CreateShortcut(f); string id = null; try { id = app.NameSpace(Path.GetDirectoryName(f)).ParseName(Path.GetFileName(f)).ExtendedProperty("System.AppUserModel.ID") as string; } catch (Exception x) when (x is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
                    l.Add(new() { Name = Path.GetFileNameWithoutExtension(f), Path = f, Id = id ?? "", Exe = (string)s.TargetPath ?? "", Args = (string)s.Arguments ?? "" });
                } else if (e.Attribute("AppUserModelID") is { } u) l.Add(new() { Name = AppName(u.Value) ?? u.Value.Split('!')[^1], Path = @"shell:AppsFolder\" + u.Value, Id = u.Value });
            }
        } finally { Marshal.ReleaseComObject(sh); Marshal.ReleaseComObject(app); } return l;
    }
    /// Name of an installed Store app, or null.
    public static string AppName(string id) { try { return global::Windows.ApplicationModel.AppInfo.GetFromAppUserModelId(id)?.DisplayInfo.DisplayName; } catch (Exception e) when (e is COMException or ArgumentException or FileNotFoundException or UnauthorizedAccessException) { return null; } }
}

/// Network and volume symbols. Both are told by Windows when something changes, nothing is asked again and again.
sealed class DockSigns {
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnumerator { void EnumAudioEndpoints(int flow, int mask, out IntPtr d); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice d); void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice d); void RegisterEndpointNotificationCallback(IDeviceEvents c); void UnregisterEndpointNotificationCallback(IDeviceEvents c); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice { void Activate([MarshalAs(UnmanagedType.LPStruct)] Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.Interface)] out IVolume v); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolume {
        void RegisterControlChangeNotify(IVolumeEvents c); void UnregisterControlChangeNotify(IVolumeEvents c); void GetChannelCount(out int n); void SetMasterVolumeLevel(float f, IntPtr c); void SetMasterVolumeLevelScalar(float f, IntPtr c); void GetMasterVolumeLevel(out float f); void GetMasterVolumeLevelScalar(out float f);
        void SetChannelVolumeLevel(int n, float f, IntPtr c); void SetChannelVolumeLevelScalar(int n, float f, IntPtr c); void GetChannelVolumeLevel(int n, out float f); void GetChannelVolumeLevelScalar(int n, out float f); void SetMute(int m, IntPtr c); void GetMute(out int m);
    }
    [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolumeEvents { [PreserveSig] int OnNotify(IntPtr data); }
    [StructLayout(LayoutKind.Sequential)] struct PropKey { public Guid Id; public int N; }
    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDeviceEvents { [PreserveSig] int OnDeviceStateChanged(IntPtr id, int s); [PreserveSig] int OnDeviceAdded(IntPtr id); [PreserveSig] int OnDeviceRemoved(IntPtr id); [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, IntPtr id); [PreserveSig] int OnPropertyValueChanged(IntPtr id, PropKey k); }
    /// Called by Windows on its own threads: only passes the news on.
    sealed class Ear(DockSigns s) : IVolumeEvents, IDeviceEvents {
        public int OnNotify(IntPtr d) { s.Heard(BitConverter.Int32BitsToSingle(Marshal.ReadInt32(d, 20)), Marshal.ReadInt32(d, 16) != 0); return 0; }
        public int OnDefaultDeviceChanged(int flow, int role, IntPtr id) { if (flow == 0 && role == 1) s.work.Do(s.Attach); return 0; }
        public int OnDeviceStateChanged(IntPtr id, int st) => 0; public int OnDeviceAdded(IntPtr id) => 0; public int OnDeviceRemoved(IntPtr id) => 0; public int OnPropertyValueChanged(IntPtr id, PropKey k) => 0;
    }
    readonly DockWorker work; readonly Action changed; readonly Ear ear; IEnumerator all; IVolume vol; bool stopped;
    public volatile string Net = "\uE839", Vol = "\uE995";
    /// changed is called on any thread, only when a symbol is really another one.
    public DockSigns(DockWorker w, Action changed) { work = w; this.changed = changed; ear = new(this); NetworkInformation.NetworkStatusChanged += NetNews; w.Do(ReadNet); w.Do(() => { all = (IEnumerator)new Enumerator(); all.RegisterEndpointNotificationCallback(ear); Attach(); }); }
    void Attach() {
        if (stopped || all == null) return; Detach(); if (all.GetDefaultAudioEndpoint(0, 1, out var d) != 0 || d == null) { Heard(0, true); return; }
        try { d.Activate(typeof(IVolume).GUID, 23, 0, out vol); vol.RegisterControlChangeNotify(ear); vol.GetMasterVolumeLevelScalar(out float f); vol.GetMute(out int m); Heard(f, m != 0); } finally { Marshal.ReleaseComObject(d); }
    }
    void Detach() { if (vol == null) return; try { vol.UnregisterControlChangeNotify(ear); } catch (COMException) { } Marshal.ReleaseComObject(vol); vol = null; }     // the device may be gone already
    void Heard(float f, bool mute) { var g = VolumeGlyph(f, mute); if (g != Vol) { Vol = g; changed(); } }
    public static string VolumeGlyph(float f, bool mute) => mute ? "\uE74F" : f < .005f ? "\uE992" : f < .34f ? "\uE993" : f < .67f ? "\uE994" : "\uE995";
    void NetNews(object _) => work.Do(ReadNet);
    /// Also called once a minute, because the strength of Wi-Fi is not announced.
    public void Again() => work.Do(ReadNet);
    void ReadNet() {
        if (stopped) return; string g = "\uF384"; try { var p = NetworkInformation.GetInternetConnectionProfile(); if (p != null && p.GetNetworkConnectivityLevel() != NetworkConnectivityLevel.None) g = NetGlyph(p.IsWlanConnectionProfile, p.GetSignalBars()); } catch (Exception e) when (e is COMException or UnauthorizedAccessException) { }
        if (g != Net) { Net = g; changed(); }
    }
    public static string NetGlyph(bool wifi, int? bars) => !wifi ? "\uE839" : bars switch { <= 1 => "\uE872", 2 => "\uE873", 3 => "\uE874", _ => "\uE701" };
    public void Stop() { NetworkInformation.NetworkStatusChanged -= NetNews; work.Do(() => { stopped = true; Detach(); if (all != null) { all.UnregisterEndpointNotificationCallback(ear); Marshal.ReleaseComObject(all); all = null; } }); }
}
