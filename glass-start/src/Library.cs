using System.Collections.Concurrent;
using System.Data.OleDb;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows.Media.Imaging;
namespace GlassStart;

public class Item {
    public string Name, Path, Kind;               // Kind: game, launcher, app, file
    public string Cover;
    public string IconPath => Kind == "app" ? @"shell:AppsFolder\" + Path : Path;
    public string Key => Kind == "app" ? "app:" + Path : Kind + ":" + System.IO.Path.GetFileName(Path);
}

public class Prefs {
    public string WelcomeText { get; set; } = "Welcome,|Dexter";
    public bool WelcomeOn { get; set; } = true;
    public bool WelcomeSound { get; set; } = true;
    public bool GoodbyeOn { get; set; } = true;
    public List<string> PinnedApps { get; set; } = ["Google Chrome", "Claude", "Discord", "WhatsApp", "Telegram", "Spotify", "Prism Launcher", "Steam", "Epic Games Launcher", "Roblox Studio", "Visual Studio Code", "Photo Picker", "OBS Studio", "DaVinci Resolve", "Blender 4.3", "Settings"];
    public List<string> FirstGames { get; set; } = [];
    public List<string> Hidden { get; set; } = [];
    public Dictionary<string, string> NiceNames { get; set; } = [];     // file name of a shortcut => name to show
    public Dictionary<string, int> Opened { get; set; } = [];
}

static class Library {
    public static readonly string Home = Environment.GetEnvironmentVariable("GLASSSTART_HOME") ?? (Greeting.Guest ? AppContext.BaseDirectory.TrimEnd('\\') : null) ?? @"C:\Users\dex\glass-start";
    static readonly string PrefFile = System.IO.Path.Combine(Home, "settings.json");
    public static Prefs P = new();
    public static List<Item> Games = [], Launchers = [], Apps = [];
    static readonly HashSet<string> LauncherNames = ["Battle.net", "CurseForge", "EA", "Epic Games Launcher", "FTB Electron App", "Game Center", "Modrinth App", "Nitrox Launcher", "Paradox Launcher v2", "Riot Client", "TLauncher", "Ubisoft Connect", "Lunar Client", "SteamVR"];

    public static void LoadPrefs() {
        try { if (File.Exists(PrefFile)) P = JsonSerializer.Deserialize<Prefs>(File.ReadAllText(PrefFile)) ?? new(); else Save(); }
        catch (JsonException) { File.Copy(PrefFile, PrefFile + ".broken", true); P = new(); }
    }
    public static void Save() {
        try { File.WriteAllText(PrefFile + ".tmp", JsonSerializer.Serialize(P, new JsonSerializerOptions { WriteIndented = true })); File.Move(PrefFile + ".tmp", PrefFile, true); } catch (IOException) { }
    }
    static string Title(string file) => P.NiceNames.TryGetValue(file, out var n) ? n : file.Replace(" - Shortcut", "").Replace("®", "").Replace("™", "").Replace(" - ", ": ");

    public static void Load() {
        var games = new List<Item>(); var launchers = new List<Item>(); var apps = new List<Item>();
        dynamic wsh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Games");
        foreach (var f in Directory.Exists(dir) ? Directory.GetFiles(dir) : []) {
            var stem = System.IO.Path.GetFileNameWithoutExtension(f); var ext = System.IO.Path.GetExtension(f).ToLowerInvariant();
            if (ext is not (".lnk" or ".url" or ".bat")) continue;
            if (ext == ".lnk") try {
                string t = wsh.CreateShortcut(f).TargetPath;
                if (t != "" && Directory.Exists(System.IO.Path.GetPathRoot(t)) && !File.Exists(t)) continue;      // the game is gone
            } catch { }
            var c = System.IO.Path.Combine(Home, "covers", stem + ".jpg");
            var it = new Item { Name = Title(stem), Path = f, Kind = LauncherNames.Contains(stem) ? "launcher" : "game", Cover = File.Exists(c) ? c : null };
            (it.Kind == "game" ? games : launchers).Add(it);
        }
        dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        foreach (dynamic i in sh.NameSpace("shell:AppsFolder").Items()) {
            string n = i.Name, p = i.Path;
            if (n.StartsWith("Uninstall", StringComparison.OrdinalIgnoreCase) || p.StartsWith("http") || p.StartsWith("steam:")) continue;
            if (!apps.Any(a => a.Name == n)) apps.Add(new Item { Name = n, Path = p, Kind = "app" });
        }
        Games = games; Launchers = [.. launchers.OrderBy(x => x.Name)]; Apps = [.. apps.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)];
    }
    static int Uses(Item i) => P.Opened.GetValueOrDefault(i.Key);
    static int Rank(string n) { var r = P.FirstGames.IndexOf(n); return r < 0 ? 999 : r; }
    public static List<Item> SortedGames() => [.. Games.Where(g => !P.Hidden.Contains(g.Key)).OrderByDescending(Uses).ThenBy(g => Rank(g.Name)).ThenBy(g => g.Name)];
    public static List<Item> Pinned() => [.. P.PinnedApps.Select(n => Apps.FirstOrDefault(a => a.Name == n)).Where(a => a != null)];

    public static int Score(string name, string q) {
        var n = name.ToLowerInvariant(); if (n == q) return 100; if (n.StartsWith(q)) return 80;
        var words = n.Split([' ', ':', '-', '.', '(', ')'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Any(w => w.StartsWith(q))) return 60;
        if (q.Length > 1 && string.Concat(words.Select(w => w[0])).StartsWith(q)) return 50;
        return q.Length > 1 && n.Contains(q) ? 30 : 0;
    }
    public static List<Item> Find(string text) {
        var q = text.Trim().ToLowerInvariant(); if (q == "") return [];
        return [.. Games.Concat(Launchers).Concat(Apps).Select(i => (i, s: Score(i.Name, q))).Where(x => x.s > 0)
            .OrderByDescending(x => x.s + Math.Min(15, Uses(x.i) * 3) + (P.PinnedApps.Contains(x.i.Name) ? 8 : 0) + (x.i.Kind == "game" ? 4 : 0)).ThenBy(x => x.i.Name.Length)
            .Select(x => x.i).DistinctBy(i => i.Name).Take(8)];
    }
    /// Files by name from the index Windows already keeps.
    public static List<Item> Files(string text) {
        var q = new string([.. text.Where(c => char.IsLetterOrDigit(c) || c is ' ' or '_' or '-' or '.')]).Trim(); var r = new List<Item>(); if (q.Length < 2) return r;
        try {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).Replace('\\', '/').Replace("'", "''");
            using var c = new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows'"); c.Open();
            using var cmd = new OleDbCommand($"SELECT TOP 30 System.ItemNameDisplay, System.ItemPathDisplay FROM SystemIndex WHERE SCOPE='file:{home}' AND CONTAINS(System.FileName,'\"{q}*\"') ORDER BY System.DateModified DESC", c) { CommandTimeout = 3 };
            using var d = cmd.ExecuteReader();
            while (d.Read() && r.Count < 7) { var p = d.GetString(1); if (!p.Contains(@"\AppData\") && !p.Contains(@"\node_modules\")) r.Add(new Item { Name = d.GetString(0), Path = p, Kind = "file" }); }
        } catch (Exception e) when (e is OleDbException or InvalidOperationException) { }
        return r;
    }
    public static string Open(Item i) {
        try {
            if (i.Kind == "app") Process.Start(new ProcessStartInfo("explorer.exe", "\"shell:AppsFolder\\" + i.Path + "\"") { UseShellExecute = false });
            else Process.Start(new ProcessStartInfo(i.Path) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(i.Path) });
            if (i.Kind != "file") { P.Opened[i.Key] = Uses(i) + 1; Save(); }
            return null;
        } catch (Exception e) { return e.Message; }
    }

    // Icons are read one after another on a background thread and kept.
    static readonly ConcurrentDictionary<string, BitmapSource> icons = new(); static readonly BlockingCollection<Action> work = [];
    static Library() { var t = new Thread(() => { foreach (var a in work.GetConsumingEnumerable()) try { a(); } catch { } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start(); }
    public static void Background(Action a) => work.Add(a);
    public static void Icon(Item i, Action<BitmapSource> done) {
        if (icons.TryGetValue(i.IconPath, out var b)) { done(b); return; }
        Background(() => { var x = Native.Icon(i.IconPath, 96); if (x == null) return; icons[i.IconPath] = x; System.Windows.Application.Current.Dispatcher.BeginInvoke(() => done(x)); });
    }
}
