using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace GlassStart;

/// Finds installed games of Steam and Epic, for people who have no Games folder on their desktop. Only reads the lists these programs keep.
static class Stores {
    static readonly string[] notGames = ["Steamworks Common Redistributables", "SteamVR", "Steam Linux Runtime", "Proton"];
    public static void Find(List<Item> games, List<Item> launchers) {
        foreach (var f in new Func<IEnumerable<Item>>[] { Steam, Epic }) try { foreach (var g in f()) if (!games.Any(x => x.Name == g.Name)) games.Add(g); } catch (Exception e) { Program.Log(e); }
    }
    /// Value of a key in Steam's own text format: "name"   "value"
    public static IEnumerable<string> Values(string text, string key) => Regex.Matches(text, "\"" + key + "\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase).Select(m => Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1"));
    static IEnumerable<Item> Steam() {
        if (Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is not string steam) yield break; steam = Path.GetFullPath(steam);
        var list = Path.Combine(steam, "steamapps", "libraryfolders.vdf"); var folders = new List<string> { steam }; if (File.Exists(list)) folders.AddRange(Values(File.ReadAllText(list), "path"));
        foreach (var dir in folders.Select(f => Path.Combine(Path.GetFullPath(f), "steamapps")).Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists))
            foreach (var f in Directory.GetFiles(dir, "appmanifest_*.acf")) {
                string t; try { t = File.ReadAllText(f); } catch (IOException) { continue; } var id = Values(t, "appid").FirstOrDefault(); var name = Values(t, "name").FirstOrDefault(); var place = Values(t, "installdir").FirstOrDefault();
                if (id == null || string.IsNullOrEmpty(name) || notGames.Any(name.StartsWith) || place == null || !Directory.Exists(Path.Combine(dir, "common", place))) continue;
                yield return new Item { Name = Clean(name), Path = "steam://rungameid/" + id, Kind = "game", Cover = Art(steam, id), Icon = "" };
            }
    }
    /// The cover Steam has already downloaded. Older and newer Steam keep it in different places.
    static string Art(string steam, string id) {
        var c = Path.Combine(steam, "appcache", "librarycache"); foreach (var n in new[] { "library_600x900.jpg", "library_capsule.jpg", "header.jpg", "library_header.jpg" }) {
            if (File.Exists(Path.Combine(c, id + "_" + n))) return Path.Combine(c, id + "_" + n); var d = Path.Combine(c, id); if (Directory.Exists(d) && Directory.EnumerateFiles(d, n, SearchOption.AllDirectories).FirstOrDefault() is { } f) return f;
        } return null;
    }
    static IEnumerable<Item> Epic() {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"); if (!Directory.Exists(dir)) yield break;
        foreach (var f in Directory.GetFiles(dir, "*.item")) {
            JsonElement r; try { r = JsonDocument.Parse(File.ReadAllText(f)).RootElement; } catch (Exception e) when (e is IOException or JsonException) { continue; }
            string S(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : ""; var place = S("InstallLocation"); if (S("DisplayName") == "" || S("AppName") == "" || !Directory.Exists(place) || (S("MainGameAppName") != "" && S("MainGameAppName") != S("AppName"))) continue;
            var exe = Path.Combine(place, S("LaunchExecutable")); yield return new Item { Name = Clean(S("DisplayName")), Path = "com.epicgames.launcher://apps/" + Uri.EscapeDataString(S("AppName")) + "?action=launch&silent=true", Kind = "game", Icon = File.Exists(exe) ? exe : "" };
        }
    }
    static string Clean(string n) => n.Replace("\u00ae", "").Replace("\u2122", "").Trim();
}
