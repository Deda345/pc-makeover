using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
namespace GlassDesk;

/// One message. Lives in memory only.
record ToastsNote(uint Id, string App, string Name, string Title, string Body, DateTimeOffset At) { public (uint, long) Key => (Id, At.Ticks); }

/// Reads Windows' own list of notifications on a background thread and reports what changed on the UI thread.
/// The listener's event does not work without a package identity (0x80070490), and asking twice a second costs 8% of a core.
/// So this sleeps until Windows writes the "last notification" time of an app in the registry, which it does 10 to 40 ms after each message.
class ToastsSource(Dispatcher ui, Action<ToastsNews> tell, Action broken) {
    [DllImport("advapi32.dll")] static extern int RegNotifyChangeKeyValue(Microsoft.Win32.SafeHandles.SafeRegistryHandle k, bool all, uint what, Microsoft.Win32.SafeHandles.SafeWaitHandle e, bool wait);
    readonly ManualResetEvent stop = new(false); readonly AutoResetEvent kick = new(false); Dictionary<(uint, long), ToastsNote> known; readonly DateTimeOffset born = DateTimeOffset.Now;
    public int Reads, Wakes;
    public void Start() => new Thread(Run) { IsBackground = true, Name = "toasts" }.Start();
    public void Stop() => stop.Set();
    public void Refresh() => kick.Set();
    public static bool Allowed() { try { return UserNotificationListener.Current.GetAccessStatus() == UserNotificationListenerAccessStatus.Allowed; } catch (COMException) { return false; } }

    void Run() {
        int failed = 0; bool woke = false; long read = 0; using var changed = new AutoResetEvent(false); using var key = Registry.CurrentUser.OpenSubKey(ToastsBanners.Home);
        while (true) {
            bool armed = key != null && RegNotifyChangeKeyValue(key.Handle, true, 5, changed.SafeWaitHandle, true) == 0, found = false;     // armed before reading, so nothing falls in between
            try { read = Environment.TickCount64; found = Read(); failed = 0; } catch (Exception e) when (e is COMException or AggregateException or UnauthorizedAccessException or InvalidOperationException) { if (++failed == 5) { Log.Note("Toasts: Windows does not give the notifications any more, code " + e.GetBaseException().HResult.ToString("X")); ui.BeginInvoke(broken); return; } }
            int wait = failed > 0 ? 2000 : woke && !found ? 250 : armed ? 60000 : 900;                                                      // 250: the time can be written before the message is in the list. 60000: only notices messages that were cleared elsewhere
            int why = WaitHandle.WaitAny([stop, kick, changed], wait); if (why == 0) return; woke = why == 2; if (!woke) continue;
            Wakes++; if (stop.WaitOne((int)Math.Clamp(300 - (Environment.TickCount64 - read), 40, 300))) return;                            // one look costs about 40 ms of processor time: not more than three a second in a flood
        }
    }
    /// True if there was something new.
    bool Read() {
        if (!Allowed()) throw new UnauthorizedAccessException(); Reads++; var now = new Dictionary<(uint, long), ToastsNote>(); var fresh = new List<ToastsNote>();
        foreach (var n in UserNotificationListener.Current.GetNotificationsAsync(NotificationKinds.Toast).AsTask().Result) {
            var k = (n.Id, n.CreationTime.Ticks); if (known != null && known.TryGetValue(k, out var old)) { now[k] = old; continue; }
            var note = Parse(n); now[k] = note; if (known != null && note.At > born && note.At > DateTimeOffset.Now.AddMinutes(-1)) fresh.Add(note);     // old ones can come back into the list when others are cleared
        }
        bool first = known == null, same = !first && fresh.Count == 0 && now.Count == known.Count && now.Keys.All(known.ContainsKey); known = now; if (same) return false;
        var news = new ToastsNews([.. now.Values.OrderByDescending(n => n.At)], [.. fresh.OrderBy(n => n.At)], [.. ToastsBanners.Real.Apps()], first); ui.BeginInvoke(() => tell(news)); return fresh.Count > 0;
    }
    static ToastsNote Parse(UserNotification n) {
        string app = "", name = "", title = "", body = "";
        try { app = n.AppInfo?.AppUserModelId ?? ""; name = n.AppInfo?.DisplayInfo?.DisplayName ?? ""; } catch (Exception e) when (e is COMException or NotImplementedException) { }
        try { var t = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements().Select(x => x.Text?.Trim()).Where(x => !string.IsNullOrEmpty(x)).ToList() ?? []; if (t.Count > 0) { title = t[0]; body = string.Join("\n", t.Skip(1)); } } catch (Exception e) when (e is COMException or NotImplementedException) { }
        if (name == "") name = "Windows"; if (title == "") title = "New notification"; return new(n.Id, app, name, title, body, n.CreationTime);
    }
    /// Takes messages out of Windows' list too.
    public void Remove(IEnumerable<ToastsNote> notes) { uint[] ids = [.. notes.Select(n => n.Id)]; Task.Run(() => { foreach (var i in ids) try { UserNotificationListener.Current.RemoveNotification(i); } catch (Exception e) when (e is COMException or ArgumentException) { } }); }
}
record ToastsNews(List<ToastsNote> All, List<ToastsNote> Fresh, List<string> Apps, bool First);

/// Icon and window of an app. Everything here can be slow: background thread only, except Icon which answers later.
static class ToastsApps {
    static readonly Dictionary<string, Task<BitmapSource>> icons = [];
    public static void Icon(string app, Action<BitmapSource> then) {
        if (!icons.TryGetValue(app, out var t)) icons[app] = t = Task.Run(() => Find(app));
        if (t.IsCompletedSuccessfully) { if (t.Result != null) then(t.Result); } else t.ContinueWith(x => { if (x.IsCompletedSuccessfully && x.Result != null) then(x.Result); }, TaskScheduler.FromCurrentSynchronizationContext());
    }
    static BitmapSource Find(string app) {
        if (app == "") return null; var i = Win.Icon(@"shell:AppsFolder\" + app, 64); if (i != null) return i;
        using (var k = Registry.ClassesRoot.OpenSubKey(@"AppUserModelId\" + app)) if (k?.GetValue("IconUri") is string f) {
            f = Environment.ExpandEnvironmentVariables(f.Replace("file:///", "")); if (File.Exists(f)) try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 64; b.UriSource = new Uri(f); b.EndInit(); b.Freeze(); return b; } catch (Exception e) when (e is NotSupportedException or IOException or FileFormatException) { }
        }
        var exe = Exe(app); return exe == null ? null : Win.Icon(exe, 64);
    }
    /// Programs that only have a tray icon get an invented app id that ends in the number of their tray icon entry.
    static string Exe(string app) {
        const string made = "NotifyIconGeneratedAumid_"; if (!app.StartsWith(made)) return null; using var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings\" + app[made.Length..]);
        if (k?.GetValue("ExecutablePath") is not string p) return null; if (p.StartsWith('{') && p.IndexOf('}') is int e and > 0) { p = Known(p[..(e + 1)]) + p[(e + 1)..]; } return File.Exists(p) ? p : null;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint f, IntPtr t, out IntPtr p);
    static string Known(string guid) { if (!Guid.TryParse(guid, out var g) || SHGetKnownFolderPath(g, 0, 0, out var p) != 0) return ""; try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); } }
    /// Its open window to the front, or start it.
    public static void Open(string app) => Task.Run(() => {
        if (app == "") return; var exe = Exe(app); int bang = app.IndexOf('!');
        foreach (var h in Win.Windows()) { var (file, id) = Win.App(h); if (id != null && (id.Equals(app, StringComparison.OrdinalIgnoreCase) || bang > 0 && id.StartsWith(app[..(bang + 1)], StringComparison.OrdinalIgnoreCase)) || exe != null && exe.Equals(file, StringComparison.OrdinalIgnoreCase)) { Win.Focus(h); return; } }
        try { if (exe != null) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = true });
            else if (Win.Icon(@"shell:AppsFolder\" + app, 16) != null) System.Diagnostics.Process.Start("explorer.exe", $"\"shell:AppsFolder\\{app}\"");     // with an unknown id Explorer would open Documents instead
        } catch (System.ComponentModel.Win32Exception e) { Log.Note("Toasts: could not open an app, code " + e.NativeErrorCode); }
    });
}
