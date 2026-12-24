using System.IO;
using System.Text.Json;
using Microsoft.Win32;
namespace GlassDesk;

/// Kept in settings.json under "Toasts". Never any text of a message.
class ToastsMemory {
    public Dictionary<string, int?> Before { get; set; } = [];      // ShowBanner of each app before this program hid its popup; null = there was no value
    public DateTimeOffset Seen { get; set; }                         // when the list was last opened
    /// Windows keeps showing these itself: their buttons matter, and buttons cannot be passed on. A star at the end stands for anything.
    public List<string> LeaveAlone { get; set; } = [
        "Microsoft.ScreenSketch_8wekyb3d8bbwe!App",                 // Snipping Tool
        "Windows.SystemToast.*",                                     // Bluetooth pairing, AutoPlay, Windows Update, full disk, startup apps...
        "Windows.Defender.*", "Microsoft.SecHealthUI_*", "Windows.ActionCenter.*", "windows.immersivecontrolpanel_*", "MicrosoftWindows.*", "Microsoft.Windows.*",
        "Microsoft.WindowsAlarms_*", "Microsoft.YourPhone_*",       // alarms, Phone Link calls
        "5319275A.WhatsAppDesktop_*",                                // the Answer button of a call
    ];
}
/// What the part below needs from Windows. The check uses a made-up one, so that a test never writes to the registry.
interface IToastsBanners { IEnumerable<string> Apps(); int? Get(string app); void Set(string app, int? v); Dictionary<string, int?> Load(); bool Save(Dictionary<string, int?> before); }

class ToastsBanners : IToastsBanners {
    public const string Home = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings"; public static readonly ToastsBanners Real = new();
    /// Every app with an entry whose notifications are on at all. Some ids contain a backslash and so became nested keys.
    public IEnumerable<string> Apps() { var l = new List<string>(); using var k = Registry.CurrentUser.OpenSubKey(Home); if (k != null) Walk(k, "", l); return l; }
    static void Walk(RegistryKey k, string path, List<string> l) {
        foreach (var n in k.GetSubKeyNames()) { using var s = k.OpenSubKey(n); if (s == null) continue; if (s.ValueCount > 0 && s.GetValue("Enabled") is not 0 && s.GetValue("ShowBanner") is null or int) l.Add(path + n); if (s.SubKeyCount > 0) Walk(s, path + n + "\\", l); }
    }
    public int? Get(string app) { using var k = Registry.CurrentUser.OpenSubKey(Home + "\\" + app); return k?.GetValue("ShowBanner") as int?; }
    public void Set(string app, int? v) {
        if (Program.Testing) throw new InvalidOperationException("no registry writes in a test");
        using var k = Registry.CurrentUser.OpenSubKey(Home + "\\" + app, true); if (k == null) return; if (v is int n) k.SetValue("ShowBanner", n, RegistryValueKind.DWord); else k.DeleteValue("ShowBanner", false);
    }
    public Dictionary<string, int?> Load() => Settings.Get<ToastsMemory>("Toasts").Before;
    /// Looks into the file afterwards: nothing may be changed in Windows that is not safely written down.
    public bool Save(Dictionary<string, int?> before) {
        var m = Settings.Get<ToastsMemory>("Toasts"); m.Before = before; Settings.Set("Toasts", m);
        try { var p = JsonSerializer.Deserialize<Prefs>(File.ReadAllText(Path.Combine(Settings.Home, "settings.json"))); return p.Extra["Toasts"].Deserialize<ToastsMemory>().Before.Count == before.Count; } catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException) { Log.Error(e); return false; }
    }
}

/// Turns off Windows' own popup for each app (the same switch as in Settings, "Show notification banners") and puts it back later.
class ToastsHush(IToastsBanners win, List<string> leave) {
    Dictionary<string, int?> before = new(win.Load()); readonly Dictionary<string, DateTimeOffset> since = [];
    public int Count => before.Count;
    public bool Left(string app) => app == "" || leave.Any(x => x.EndsWith('*') ? app.StartsWith(x[..^1], StringComparison.OrdinalIgnoreCase) : app.Equals(x, StringComparison.OrdinalIgnoreCase));
    /// At the start. After a crash the popups are still off and the originals are in "before": they must not be learned again.
    public void Begin(IEnumerable<string> apps) {
        PutBack(before.Keys.Where(Left)); foreach (var a in before.Keys) if (win.Get(a) != 0) Try(a, 0); Look(apps, DateTimeOffset.MinValue);
    }
    /// Hides the popups of apps that are new here. Remembers first, changes second.
    public void Look(IEnumerable<string> apps, DateTimeOffset now) {
        var add = new List<string>(); foreach (var a in apps) if (!before.ContainsKey(a) && !Left(a)) { var v = win.Get(a); if (v == 0) continue; before[a] = v; add.Add(a); }
        if (add.Count == 0) return; if (!win.Save(new(before))) { foreach (var a in add) before.Remove(a); return; }
        foreach (var a in add) if (Try(a, 0)) since[a] = now;
    }
    /// Is this message's popup hidden by us? Only then a card is shown: never twice, and never against a choice made in Settings.
    public bool Covers(ToastsNote n) => before.ContainsKey(n.App) && (!since.TryGetValue(n.App, out var t) || n.At > t) && win.Get(n.App) == 0;
    public void End() => PutBack(before.Keys);
    void PutBack(IEnumerable<string> apps) { var done = apps.ToList().Where(a => Try(a, before[a])).ToList(); if (done.Count == 0) return; foreach (var a in done) { before.Remove(a); since.Remove(a); } win.Save(new(before)); }
    bool Try(string app, int? v) { try { win.Set(app, v); return true; } catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Log.Note("Toasts: could not change the popup setting of " + app); return false; } }
}
