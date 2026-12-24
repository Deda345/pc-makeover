using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
namespace GlassDesk;

/// The sound half of the real PC (Core Audio). Everything here runs on the sound lane, one call after the other, so nothing needs a lock.
partial class QuickReal {
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyClient { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnumerator {
        [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out ICollection c); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice d); [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice d);
        [PreserveSig] int RegisterEndpointNotificationCallback(IDeviceEvents e); [PreserveSig] int UnregisterEndpointNotificationCallback(IDeviceEvents e);
    }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICollection { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice {
        [PreserveSig] int Activate([MarshalAs(UnmanagedType.LPStruct)] Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int mode, out IProps p); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [StructLayout(LayoutKind.Sequential)] struct PK { public Guid Id; public int N; public PK(string g, int n) { Id = new(g); N = n; } }
    [StructLayout(LayoutKind.Sequential)] struct PV { public short Vt, A, B, C; public IntPtr P, Q; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PV v);
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IProps { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetAt(int i, out PK k); [PreserveSig] int GetValue(ref PK k, out PV v); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolume {
        [PreserveSig] int RegisterControlChangeNotify(IVolumeEvents e); [PreserveSig] int UnregisterControlChangeNotify(IVolumeEvents e); [PreserveSig] int GetChannelCount(out int n); [PreserveSig] int SetMasterVolumeLevel(float db, [MarshalAs(UnmanagedType.LPStruct)] Guid me);
        [PreserveSig] int SetMasterVolumeLevelScalar(float v, [MarshalAs(UnmanagedType.LPStruct)] Guid me); [PreserveSig] int GetMasterVolumeLevel(out float db); [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
        [PreserveSig] int SetChannelVolumeLevel(int c, float db, [MarshalAs(UnmanagedType.LPStruct)] Guid me); [PreserveSig] int SetChannelVolumeLevelScalar(int c, float v, [MarshalAs(UnmanagedType.LPStruct)] Guid me); [PreserveSig] int GetChannelVolumeLevel(int c, out float db); [PreserveSig] int GetChannelVolumeLevelScalar(int c, out float v);
        [PreserveSig] int SetMute(int on, [MarshalAs(UnmanagedType.LPStruct)] Guid me); [PreserveSig] int GetMute(out int on);
    }
    [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolumeEvents { [PreserveSig] int OnNotify(IntPtr data); }
    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDeviceEvents {
        [PreserveSig] int OnDeviceStateChanged(IntPtr id, int state); [PreserveSig] int OnDeviceAdded(IntPtr id); [PreserveSig] int OnDeviceRemoved(IntPtr id); [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, IntPtr id); [PreserveSig] int OnPropertyValueChanged(IntPtr id, PK k);
    }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISessions { [PreserveSig] int GetAudioSessionControl(IntPtr g, int f, out IntPtr c); [PreserveSig] int GetSimpleAudioVolume(IntPtr g, int f, out IntPtr v); [PreserveSig] int GetSessionEnumerator(out ISessionList l); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISessionList { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISession {
        [PreserveSig] int GetState(out int s); [PreserveSig] int GetDisplayName(out IntPtr s); [PreserveSig] int SetDisplayName(IntPtr s, IntPtr g); [PreserveSig] int GetIconPath(out IntPtr s); [PreserveSig] int SetIconPath(IntPtr s, IntPtr g); [PreserveSig] int GetGroupingParam(out Guid g); [PreserveSig] int SetGroupingParam(IntPtr g, IntPtr c);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr e); [PreserveSig] int UnregisterAudioSessionNotification(IntPtr e); [PreserveSig] int GetSessionIdentifier(out IntPtr s); [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr s); [PreserveSig] int GetProcessId(out uint pid); [PreserveSig] int IsSystemSoundsSession();
    }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISimpleVolume { [PreserveSig] int SetMasterVolume(float v, [MarshalAs(UnmanagedType.LPStruct)] Guid me); [PreserveSig] int GetMasterVolume(out float v); [PreserveSig] int SetMute(int on, [MarshalAs(UnmanagedType.LPStruct)] Guid me); [PreserveSig] int GetMute(out int on); }
    /// Not documented by Microsoft, but unchanged since Windows 7 and what EarTrumpet uses. Only the 11th function is needed, the others hold its place.
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IPolicy { void A(); void B(); void C(); void D(); void E(); void F(); void G(); void H(); void I(); void J(); [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role); }

    static readonly Guid me = new("6a1f3c52-9b0e-4f57-8a53-51c1d0e7a9b4");      // marks our own changes, so that they do not come back as news
    class VolumeEvents(Action tell) : IVolumeEvents { public int OnNotify(IntPtr d) { if (d != 0 && Marshal.PtrToStructure<Guid>(d) != me) tell(); return 0; } }
    class DeviceEvents(Action tell) : IDeviceEvents { public int OnDeviceStateChanged(IntPtr id, int s) { tell(); return 0; } public int OnDeviceAdded(IntPtr id) => 0; public int OnDeviceRemoved(IntPtr id) => 0; public int OnDefaultDeviceChanged(int f, int r, IntPtr id) { if (r == 1) tell(); return 0; } public int OnPropertyValueChanged(IntPtr id, PK k) => 0; }

    IEnumerator list; bool hearing; volatile bool moved; readonly DeviceEvents devices; readonly VolumeEvents[] ears; readonly IVolume[] ends = new IVolume[2];     // 0 speakers, 1 microphone. Kept only while the panel is open
    readonly object making = new(); IEnumerator Devices { get { lock (making) return list ??= Make(); } }
    [DllImport("ole32.dll")] static extern int CoCreateInstance([MarshalAs(UnmanagedType.LPStruct)] Guid c, IntPtr o, int ctx, [MarshalAs(UnmanagedType.LPStruct)] Guid i, out IntPtr p);
    /// Windows has only one such object per program, and .NET would hand out the wrapper the dock made on its own thread, which cannot be used here. So a wrapper of our own.
    static IEnumerator Make() { Marshal.ThrowExceptionForHR(CoCreateInstance(typeof(Enumerator).GUID, 0, 23, typeof(IEnumerator).GUID, out var p)); try { return (IEnumerator)Marshal.GetUniqueObjectForIUnknown(p); } finally { Marshal.Release(p); } }
    static void Free(object o) { if (o != null) Marshal.ReleaseComObject(o); }
    static T Part<T>(IDevice d) where T : class { if (d == null) return null; try { return d.Activate(typeof(T).GUID, 23, 0, out var o) == 0 ? (T)o : null; } finally { Free(d); } }
    IDevice Default(int flow, int role = 1) => Devices.GetDefaultAudioEndpoint(flow, role, out var d) == 0 ? d : null;
    void Drop() { for (int i = 0; i < 2; i++) if (ends[i] != null) { ends[i].UnregisterControlChangeNotify(ears[i]); Free(ends[i]); ends[i] = null; } }
    void ListenSound(bool on) {
        if (on == hearing) return; hearing = on; if (on) { moved = false; Devices.RegisterEndpointNotificationCallback(devices); } else { Devices.UnregisterEndpointNotificationCallback(devices); Drop(); }
    }
    /// Volume of the current device. While the panel is open it is kept and listened to, else let go at once.
    T End<T>(int flow, Func<IVolume, T> use, T none = default) {
        if (moved) { moved = false; Drop(); } var v = ends[flow]; bool keep = v != null;
        if (v == null) { v = Part<IVolume>(Default(flow)); if (v == null) return none; if (hearing) { v.RegisterControlChangeNotify(ears[flow]); ends[flow] = v; keep = true; } }
        try { return use(v); } finally { if (!keep) Free(v); }
    }
    static QVol Level(IVolume v) => v.GetMasterVolumeLevelScalar(out float f) == 0 && v.GetMute(out int m) == 0 ? new(true, f, m != 0) : new(false, 0, false);
    public QVol Volume() => End(0, Level, new(false, 0, false)); public QVol Mic() => End(1, Level, new(false, 0, false));
    public virtual void SetVolume(double v) => End(0, e => e.SetMasterVolumeLevelScalar((float)Math.Clamp(v, 0, 1), me)); public virtual void SetMute(bool on) => End(0, e => e.SetMute(on ? 1 : 0, me)); public virtual void SetMicMute(bool on) => End(1, e => e.SetMute(on ? 1 : 0, me));

    static string Words(IProps p, PK k) { if (p.GetValue(ref k, out var v) != 0) return ""; try { return v.Vt == 31 ? Marshal.PtrToStringUni(v.P) : v.Vt == 19 ? ((int)v.P).ToString() : ""; } finally { PropVariantClear(ref v); } }
    static string Id(IDevice d) { if (d == null) return null; try { return d.GetId(out var s) == 0 ? s : null; } finally { Free(d); } }
    /// All working outputs. Gets each device in turn, the caller must not keep it.
    void EachOutput(Action<IDevice> f) { if (Devices.EnumAudioEndpoints(0, 1, out var c) != 0) return; try { c.GetCount(out int n); for (int i = 0; i < n; i++) if (c.Item(i, out var d) == 0) try { f(d); } finally { Free(d); } } finally { Free(c); } }
    public List<QOut> Outputs() {
        var l = new List<QOut>(); var now = Id(Default(0));
        EachOutput(d => { d.GetId(out var id); if (d.OpenPropertyStore(0, out var p) != 0) return; try { var kind = Words(p, new("1da5d803-d492-4edd-8c23-e0c0ffee7f0e", 0)); l.Add(new(id, Words(p, new("a45c254e-df1c-4efd-8020-67d146a850e0", 2)), Words(p, new("026e516e-b814-414b-83cd-856d6fef4822", 2)), kind is "3" or "5" ? "\uE7F6" : kind == "9" ? "\uE7F4" : "\uE7F5", id == now)); } finally { Free(p); } });
        return l;
    }
    public virtual void SetOutput(string id) {
        var talk = Id(Default(0, 2)); bool same = talk == null || talk == Id(Default(0)); var p = (IPolicy)new PolicyClient();      // calls keep their own device if that was a different one on purpose
        try { p.SetDefaultEndpoint(id, 0); p.SetDefaultEndpoint(id, 1); if (same) p.SetDefaultEndpoint(id, 2); } finally { Free(p); }
    }

    /// For the check: the way exists on this Windows. Nothing is called. And: nothing of the sound system is held.
    public static bool CanChoose() { var p = new PolicyClient(); try { return p is IPolicy; } finally { Free(p); } }
    public bool Quietly => !hearing && ends[0] == null && ends[1] == null;

    /// Every program that is playing right now, on all outputs.
    void EachSession(Action<string, ISimpleVolume> f, bool all) => EachOutput(d => {
        if (d.Activate(typeof(ISessions).GUID, 23, 0, out var o) != 0) return; var m = (ISessions)o; ISessionList l = null;
        try { if (m.GetSessionEnumerator(out l) != 0) return; l.GetCount(out int n); for (int i = 0; i < n; i++) if (l.GetSession(i, out var s) == 0) try { var c = (ISession)s; c.GetState(out int st); if (st != 1 && !all) continue; c.GetProcessId(out uint pid); var key = c.IsSystemSoundsSession() == 0 ? "system" : Exe(pid); if (key != "") f(key, (ISimpleVolume)s); } finally { Free(s); } } finally { Free(l); Free(m); }
    });
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint pid); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr p, int f, char[] b, ref int n);
    static string Exe(uint pid) { var p = OpenProcess(0x1000, false, pid); if (p == 0) return ""; try { var b = new char[1024]; int n = 1024; return QueryFullProcessImageNameW(p, 0, b, ref n) ? new string(b, 0, n) : ""; } finally { CloseHandle(p); } }
    readonly Dictionary<string, (string name, BitmapSource icon)> faces = [];
    (string name, BitmapSource icon) Face(string exe) {
        if (exe == "system") return ("System sounds", null); if (faces.TryGetValue(exe, out var f)) return f; string n = null; try { n = FileVersionInfo.GetVersionInfo(exe).FileDescription?.Trim(); } catch (IOException) { }
        return faces[exe] = (string.IsNullOrEmpty(n) ? Path.GetFileNameWithoutExtension(exe) : n, Win.Icon(exe, 40));
    }
    public List<QApp> Apps() { var l = new List<QApp>(); EachSession((k, v) => { if (l.Any(a => a.Key == k)) return; v.GetMasterVolume(out float f); v.GetMute(out int m); var (n, i) = Face(k); l.Add(new(k, n, i, f, m != 0)); }, false); return [.. l.OrderBy(a => a.Name)]; }
    public virtual void SetApp(string key, double x) => EachSession((k, v) => { if (k == key) v.SetMasterVolume((float)Math.Clamp(x, 0, 1), me); }, true);
    public virtual void MuteApp(string key, bool on) => EachSession((k, v) => { if (k == key) v.SetMute(on ? 1 : 0, me); }, true);
}
