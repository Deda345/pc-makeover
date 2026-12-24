using System.IO;
using System.Text.RegularExpressions;
namespace GlassDesk;

/// One pinned app, as it is kept in settings.json. Path is what gets opened: a shortcut, a program or "shell:AppsFolder\id".
class DockPin {
    public string Name { get; set; } = ""; public string Path { get; set; } = ""; public string Id { get; set; } = ""; public string Exe { get; set; } = ""; public string Args { get; set; } = "";
    public string Key() => "pin|" + (Path != "" ? Path : Id).ToLowerInvariant() + "|" + Args.ToLowerInvariant();
}
class DockPrefs { public bool Seeded { get; set; } public List<DockPin> Pins { get; set; } = []; }
/// Cmd is only read for programs that run other programs (Python, Java...).
record DockWin(IntPtr H, string Exe, string Id, string Cmd = "");
/// One icon on the dock.
class DockApp { public string Key; public DockPin Pin; public readonly List<DockWin> Wins = []; }

/// Which window belongs to which icon. No Windows calls in here, so it can be tested with made-up data.
static class DockModel {
    static readonly HashSet<string> hosts = new(StringComparer.OrdinalIgnoreCase) { "python", "pythonw", "java", "javaw", "node", "electron", "cmd", "powershell", "pwsh", "wscript", "cscript", "mshta", "rundll32", "dotnet", "conhost", "ApplicationFrameHost" };
    static bool Same(string a, string b) => !string.IsNullOrEmpty(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    static string Stem(string f) => Path.GetFileNameWithoutExtension(f ?? "");
    public static bool Host(string exe) => hosts.Contains(Stem(exe));
    static bool WebApp(string id) => id?.Contains("_crx_") == true;                    // a web page installed as an app: same program as the browser, but its own icon
    public static bool Packaged(string id) => id?.Contains('!') == true;

    /// The script or jar in a command line, or "".
    public static string Script(string cmd) {
        foreach (Match m in Regex.Matches(cmd ?? "", "\"([^\"]*)\"|(\\S+)")) { var t = m.Groups[1].Success ? m.Groups[1].Value : m.Value; if (!t.Contains(';') && Path.GetExtension(t).ToLowerInvariant() is ".py" or ".pyw" or ".jar" or ".js" or ".mjs" or ".ps1" or ".vbs" or ".hta" or ".cmd" or ".bat") return t; }
        return "";
    }
    /// Windows with the same key share one icon.
    public static string Key(DockWin w) {
        if (Packaged(w.Id) || WebApp(w.Id) || (Host(w.Exe) || w.Exe == "") && !string.IsNullOrEmpty(w.Id)) return "id|" + w.Id.ToLowerInvariant();
        if (w.Exe == "") return "win|" + w.H; return "exe|" + w.Exe.ToLowerInvariant() + (Host(w.Exe) ? "|" + Script(w.Cmd).ToLowerInvariant() : "");
    }
    public static bool Fits(DockPin p, DockWin w) {
        if (Same(p.Id, w.Id)) return true; if (WebApp(w.Id) || WebApp(p.Id)) return false;
        if (Packaged(p.Id) && p.Exe == "" || Packaged(p.Id) && w.Exe.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase)) return !Packaged(w.Id) && InPackage(p.Id, w.Exe);   // e.g. a Store app that gives its windows another id
        if (p.Exe == "" || w.Exe == "") return false;
        if (Host(p.Exe)) { var s = Script(p.Args); return s != "" && Host(w.Exe) && Same(s, Script(w.Cmd)); }
        if (Same(p.Exe, w.Exe)) return true; if (Host(w.Exe)) return false;
        // The shortcut starts a small launcher, and the real program lies in a folder below it (Discord, Epic).
        var root = Path.GetDirectoryName(p.Exe) ?? ""; if (root.Count(c => c == '\\') < 2 || root.StartsWith(@"C:\Windows", StringComparison.OrdinalIgnoreCase)) return false;
        if (!w.Exe.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase) || w.Exe.Contains(@"\steamapps\", StringComparison.OrdinalIgnoreCase)) return false;
        string a = Stem(p.Exe), b = Stem(w.Exe); if (Same(a, "Update")) { var m = Regex.Match(p.Args, @"--processStart[ =]""?([^""\s]+)", RegexOptions.IgnoreCase); return !m.Success || Same(Stem(m.Groups[1].Value), b); }
        return b.StartsWith(a, StringComparison.OrdinalIgnoreCase) || a.StartsWith(b, StringComparison.OrdinalIgnoreCase);
    }
    /// "Name_hash!App" lies in ...\WindowsApps\Name_1.2.3_x64__hash\
    static bool InPackage(string id, string exe) {
        var family = id.Split('!')[0]; int cut = family.LastIndexOf('_'); if (cut < 1) return false;
        return Regex.IsMatch(exe, @"\\WindowsApps\\" + Regex.Escape(family[..cut]) + @"_[^\\]*__" + Regex.Escape(family[(cut + 1)..]) + @"\\", RegexOptions.IgnoreCase);
    }
    /// Pins in their order, then the other apps in the order in which their first window comes. Give the windows oldest first, so that icons keep their place.
    public static (List<DockApp> pins, List<DockApp> others) Group(List<DockPin> pins, IEnumerable<DockWin> wins) {
        var a = pins.Select(p => new DockApp { Key = p.Key(), Pin = p }).ToList(); var o = new List<DockApp>();
        foreach (var w in wins) {
            var to = a.FirstOrDefault(x => Same(x.Pin.Id, w.Id)) ?? a.FirstOrDefault(x => Fits(x.Pin, w));
            if (to == null) { var k = Key(w); to = o.FirstOrDefault(x => x.Key == k); if (to == null) o.Add(to = new DockApp { Key = k }); }
            to.Wins.Add(w);
        }
        return (a, o);
    }

    /// What the full-screen decision needs to know about a window. Task: it would be in Alt+Tab. Through: clicks go through it, so it is only an overlay.
    public readonly record struct Seen(Win.RECT R, Win.RECT Mon, bool Task, bool Top, bool Front, bool Through);
    public static bool Covers(Win.RECT r, Win.RECT m) => r.L <= m.L && r.T <= m.T && r.R >= m.R && r.B >= m.B;
    /// Is this monitor filled by a game or video? Windows are given front to back.
    public static bool Full(Win.RECT mon, IEnumerable<Seen> all) {
        bool answer = false, known = false;
        foreach (var w in all) {
            if (w.Through) continue; bool covers = Covers(w.R, mon);
            if (w.Front && covers) return true;                                          // also when a small always-on-top window lies over it
            if (known || !w.Task && !w.Front) continue;
            if (covers) { answer = true; known = true; } else if (!w.Top && w.Mon.Equals(mon)) known = true;     // a normal window lies in front of whatever is behind it
        }
        return answer;
    }
}
