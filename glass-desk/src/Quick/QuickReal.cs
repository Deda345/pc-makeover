using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Foundation;
using Windows.Media.Control;
namespace GlassDesk;

/// The real PC. Reading changes nothing. Everything that changes something is virtual and only called after a click.
partial class QuickReal : IQuickDev {
    public event Action<QK> Changed;
    public QuickReal() { ears = [new(() => Changed?.Invoke(QK.Volume)), new(() => Changed?.Invoke(QK.Mic))]; devices = new(() => { moved = true; Changed?.Invoke(QK.Volume); Changed?.Invoke(QK.Mic); Changed?.Invoke(QK.Outputs); }); }
    static T Get<T>(IAsyncOperation<T> op, int ms = 4000) { var t = op.AsTask(); if (!t.Wait(ms)) { op.Cancel(); throw new TimeoutException(); } return t.Result; }
    public void Listen(QK g, bool on) { if (g == QK.Volume) ListenSound(on); else if (g == QK.Media) ListenMedia(on); else if (on) NetworkChange.NetworkAddressChanged += NetNews; else NetworkChange.NetworkAddressChanged -= NetNews; }
    void NetNews(object o, EventArgs e) => Changed?.Invoke(QK.Net);

    // ---------- network ----------
    [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(uint v, IntPtr r, out uint got, out IntPtr h); [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr h, IntPtr r); [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);
    [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr h, IntPtr r, out IntPtr l); [DllImport("wlanapi.dll")] static extern int WlanScan(IntPtr h, ref Guid i, IntPtr ssid, IntPtr ie, IntPtr r);
    [DllImport("wlanapi.dll")] static extern int WlanGetAvailableNetworkList(IntPtr h, ref Guid i, uint f, IntPtr r, out IntPtr l); [DllImport("wlanapi.dll")] static extern int WlanGetProfileList(IntPtr h, ref Guid i, IntPtr r, out IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct JOIN { public int Mode; [MarshalAs(UnmanagedType.LPWStr)] public string Profile; public IntPtr Ssid, Bssids; public int Bss, Flags; } [DllImport("wlanapi.dll")] static extern int WlanConnect(IntPtr h, ref Guid i, ref JOIN p, IntPtr r);
    static T Wlan<T>(Func<IntPtr, Guid, T> f, T none) {
        if (WlanOpenHandle(2, 0, out _, out var h) != 0) return none;
        try { if (WlanEnumInterfaces(h, 0, out var l) != 0) return none; Guid id; try { if (Marshal.ReadInt32(l) == 0) return none; id = Marshal.PtrToStructure<Guid>(l + 8); } finally { WlanFreeMemory(l); } return f(h, id); } finally { WlanCloseHandle(h, 0); }
    }
    static readonly string[] unreal = ["virtual", "hyper-v", "tap-", "vpn", "wireguard", "loopback", "bluetooth"];
    static string Ssid() { try { return Windows.Networking.Connectivity.NetworkInformation.GetConnectionProfiles().FirstOrDefault(p => p.IsWlanConnectionProfile && p.GetNetworkConnectivityLevel() != 0)?.ProfileName; } catch (COMException) { return null; } }     // needs no location permission, unlike asking the Wi-Fi service
    static Radio Find(RadioKind k) => Get(Radio.GetRadiosAsync()).FirstOrDefault(r => r.Kind == k);
    public QNet Net() {
        var cables = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet && !unreal.Any(u => n.Description.Contains(u, StringComparison.OrdinalIgnoreCase))).ToList();
        bool up = cables.Any(n => n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0); var r = Find(RadioKind.WiFi); bool on = r?.State == RadioState.On; return new(r != null, on, on ? Ssid() : null, cables.Count > 0, up);
    }
    /// Asking for networks nearby makes Windows show a permission question if location was never decided, so look first and never ask by accident.
    static bool MayLook() { const string k = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location"; static bool Yes(RegistryKey root, string p) { using var x = root.OpenSubKey(p); return x?.GetValue("Value") as string == "Allow"; } return Yes(Registry.LocalMachine, k) && Yes(Registry.CurrentUser, k) && Yes(Registry.CurrentUser, k + @"\NonPackaged"); }
    static string Chars(IntPtr p) => Marshal.PtrToStringUni(p);
    public QWifis Wifis(bool scan) => Wlan((h, id) => {
        var l = new List<QSpot>(); IntPtr p; if (MayLook()) {
            if (scan) WlanScan(h, ref id, 0, 0, 0); if (WlanGetAvailableNetworkList(h, ref id, 0, 0, out p) == 0) try {
                for (int i = 0, n = Marshal.ReadInt32(p); i < n; i++) { var a = p + 8 + i * 628; var b = new byte[Math.Clamp(Marshal.ReadInt32(a, 512), 0, 32)]; Marshal.Copy(a + 516, b, 0, b.Length); int q = Marshal.ReadInt32(a, 604), f = Marshal.ReadInt32(a, 620); var name = System.Text.Encoding.UTF8.GetString(b); if (name != "") l.Add(new(name, q > 75 ? 4 : q > 50 ? 3 : q > 25 ? 2 : 1, Marshal.ReadInt32(a, 608) != 0, (f & 2) != 0 ? Chars(a) : null, (f & 1) != 0)); }
                return new QWifis([.. l.GroupBy(s => s.Name).Select(g => g.OrderByDescending(s => s.Joined).ThenByDescending(s => s.Profile != null).ThenByDescending(s => s.Bars).First()).OrderByDescending(s => s.Joined).ThenByDescending(s => s.Profile != null).ThenByDescending(s => s.Bars)], false);
            } finally { WlanFreeMemory(p); }
        }
        if (WlanGetProfileList(h, ref id, 0, out p) == 0) try { var now = Ssid(); for (int i = 0, n = Marshal.ReadInt32(p); i < n; i++) { var s = Chars(p + 8 + i * 516); l.Add(new(s, 0, true, s, s == now)); } } finally { WlanFreeMemory(p); }
        return new([.. l.OrderByDescending(s => s.Joined)], true);
    }, new([], false));
    static void Switch(RadioKind k, bool on) { if (Get(Radio.RequestAccessAsync()) == RadioAccessStatus.Allowed && Find(k) is { } r) Get(r.SetStateAsync(on ? RadioState.On : RadioState.Off), 10000); }
    public virtual void SetWifi(bool on) => Switch(RadioKind.WiFi, on); public virtual void SetBluetooth(bool on) => Switch(RadioKind.Bluetooth, on);
    public virtual void Join(string profile) => Wlan((h, id) => { var j = new JOIN { Profile = profile, Bss = 3 }; return WlanConnect(h, ref id, ref j, 0); }, 0);

    // ---------- Bluetooth ----------
    static readonly string[] asks = ["System.Devices.Aep.IsConnected", "System.Devices.Aep.Category", "System.Devices.Aep.Bluetooth.Cod.Major", "System.Devices.Aep.Bluetooth.Cod.Minor", "System.Devices.Aep.Bluetooth.Le.Appearance.Category", "System.Devices.Aep.Bluetooth.Le.Appearance.Subcategory"];
    public QBt Bt() {
        var r = Find(RadioKind.Bluetooth); if (r == null) return new(false, false, [], true); bool on = r.State == RadioState.On, sure = true; var l = new List<QPal>();
        foreach (var paired in new[] { BluetoothDevice.GetDeviceSelectorFromPairingState(true), BluetoothLEDevice.GetDeviceSelectorFromPairingState(true) }) try {      // classic, low energy. Only with these exact words Windows answers at once, else it searches the air for 30 seconds
            foreach (var d in Get(DeviceInformation.FindAllAsync(paired, asks, DeviceInformationKind.AssociationEndpoint))) if (!string.IsNullOrWhiteSpace(d.Name) && d.Pairing.IsPaired) l.Add(new(d.Name, Kind(d), d.Properties.TryGetValue(asks[0], out var c) && c is true));
        } catch (Exception e) { sure = false; QuickLane.Fail(e); }
        return new(true, on, [.. l.GroupBy(p => p.Name).Select(g => g.OrderByDescending(p => p.Connected).ThenBy(p => p.Kind == "device").First()).OrderByDescending(p => p.Connected).ThenBy(p => p.Name)], sure);
    }
    static string Kind(DeviceInformation d) {
        int N(string k) => d.Properties.TryGetValue(k, out var v) && v != null ? Convert.ToInt32(v) : -1; int major = N(asks[2]), minor = N(asks[3]), le = N(asks[4]), sub = N(asks[5]); var cat = d.Properties.TryGetValue(asks[1], out var c) && c is string[] s ? string.Join(" ", s) : "";
        bool Has(string w) => cat.Contains(w, StringComparison.OrdinalIgnoreCase);
        if (major == 5) return (minor & 15) is 1 or 2 ? "controller" : (minor & 16) != 0 ? "keyboard" : "mouse"; if (le == 15) return sub == 1 ? "keyboard" : sub is 3 or 4 ? "controller" : "mouse";
        return Has("Keyboard") ? "keyboard" : Has("Mouse") || Has("Pointer") ? "mouse" : Has("Gam") || Has("Input") ? "controller" : major == 4 || Has("Audio") || Has("Head") || Has("Speaker") ? "sound" : major == 2 || Has("Phone") ? "phone" : "device";
    }

    // ---------- brightness ----------
    delegate bool MonProc(IntPtr m, IntPtr dc, IntPtr r, IntPtr l); [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonProc p, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct PHYS { public IntPtr H; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name; }
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out int n); [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, int n, [Out] PHYS[] p); [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(int n, PHYS[] p);
    [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out int min, out int now, out int max); [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, int v);
    readonly Dictionary<string, (int min, int max)> range = []; List<QLight> lamps; DateTime asked;
    /// Every screen, named by its place on the desk, so that a value never goes to the wrong one after screens were moved.
    static void EachScreen(Action<string, IntPtr> f) {
        var all = new List<IntPtr>(); EnumDisplayMonitors(0, 0, (m, _, _, _) => { all.Add(m); return true; }, 0);
        foreach (var m in all.OrderBy(m => Win.Monitor(m).L)) { if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m, out int n) || n == 0) continue; var p = new PHYS[n]; if (!GetPhysicalMonitorsFromHMONITOR(m, n, p)) continue; var r = Win.Monitor(m); try { for (int i = 0; i < n; i++) f($"{r.L},{r.T},{i}", p[i].H); } finally { DestroyPhysicalMonitors(n, p); } }
    }
    public List<QLight> Lights() {
        if (lamps != null && DateTime.UtcNow - asked < TimeSpan.FromMinutes(1)) return lamps; var l = new List<QLight>();
        EachScreen((id, h) => { if (GetMonitorBrightness(h, out int a, out int v, out int b) && b > a) { range[id] = (a, b); l.Add(new(id, (v - a) / (double)(b - a))); } }); asked = DateTime.UtcNow; return lamps = l;
    }
    public virtual void SetLight(string id, double v) { if (!range.TryGetValue(id, out var r)) return; EachScreen((k, h) => { if (k == id) SetMonitorBrightness(h, r.min + (int)Math.Round(Math.Clamp(v, 0, 1) * (r.max - r.min))); }); lamps = [.. lamps.Select(l => l.Id == id ? l with { Level = v } : l)]; }

    // ---------- colours ----------
    const string Theme = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", NightKey = @"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\default$windows.data.bluelightreduction.bluelightreductionstate\windows.data.bluelightreduction.bluelightreductionstate";
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, string l, uint f, uint ms, out IntPtr r);
    /// Night light: Windows has no official switch, only this private record. It is good enough to read (0x15 on, 0x13 off), not to write.
    public QLook Look() {
        using var k = Registry.CurrentUser.OpenSubKey(Theme); using var n = Registry.CurrentUser.OpenSubKey(NightKey); var d = n?.GetValue("Data") as byte[];
        return new(k?.GetValue("AppsUseLightTheme") is 0, d?.Length > 18 ? d[18] == 0x15 ? true : d[18] == 0x13 ? false : null : null);
    }
    public virtual void SetDark(bool on) { using (var k = Registry.CurrentUser.CreateSubKey(Theme)) foreach (var n in new[] { "AppsUseLightTheme", "SystemUsesLightTheme" }) k.SetValue(n, on ? 0 : 1, RegistryValueKind.DWord); SendMessageTimeoutW(0xFFFF, 0x1A, 0, "ImmersiveColorSet", 2, 200, out _); }
    public bool Quiet => Settings.P.Quiet; public virtual void SetQuiet(bool on) => Hub.SetQuiet(on);
    public virtual void Open(string uri) => Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true })?.Dispose();

    // ---------- what is playing ----------
    GlobalSystemMediaTransportControlsSessionManager player; GlobalSystemMediaTransportControlsSession song; bool watching;
    GlobalSystemMediaTransportControlsSessionManager Player => player ??= Get(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
    void SongMoved(GlobalSystemMediaTransportControlsSessionManager m, CurrentSessionChangedEventArgs e) => Changed?.Invoke(QK.Media); void SongNew(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs e) => Changed?.Invoke(QK.Media); void SongState(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs e) => Changed?.Invoke(QK.Media);
    void Watch(GlobalSystemMediaTransportControlsSession s) { if (song != null) { song.MediaPropertiesChanged -= SongNew; song.PlaybackInfoChanged -= SongState; } song = s; if (s != null) { s.MediaPropertiesChanged += SongNew; s.PlaybackInfoChanged += SongState; } }
    void ListenMedia(bool on) { if (on == watching) return; var p = Player; watching = on; if (on) p.CurrentSessionChanged += SongMoved; else { p.CurrentSessionChanged -= SongMoved; Watch(null); } }
    public QMedia Media() {
        var s = Player.GetCurrentSession(); if (watching) Watch(s); if (s == null) return null; var i = s.GetPlaybackInfo(); if (i.PlaybackStatus is not (GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing or GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused)) return null;
        var p = Get(s.TryGetMediaPropertiesAsync()); if (string.IsNullOrWhiteSpace(p?.Title)) return null; return new(p.Title, p.Artist, Cover(p.Thumbnail), i.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing, i.Controls.IsPreviousEnabled, i.Controls.IsNextEnabled);
    }
    static BitmapSource Cover(Windows.Storage.Streams.IRandomAccessStreamReference r) {
        if (r == null) return null; try {
            using var s = Get(r.OpenReadAsync(), 2000); if (s.Size is 0 or > 20_000_000) return null; using var m = new MemoryStream(); using (var n = s.AsStreamForRead()) n.CopyTo(m); m.Position = 0;
            var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelHeight = 128; b.StreamSource = m; b.EndInit(); b.Freeze(); return b;
        } catch (Exception e) when (e is not OutOfMemoryException) { return null; }     // no picture is fine
    }
    public virtual void MediaKey(int way) { var s = Player.GetCurrentSession(); if (s != null) Get(way < 0 ? s.TrySkipPreviousAsync() : way > 0 ? s.TrySkipNextAsync() : s.TryTogglePlayPauseAsync()); }
}
