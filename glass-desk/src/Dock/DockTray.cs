using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
namespace GlassDesk;

/// A program that runs in the background with an icon in Windows' tray. Windows keeps a list of all that ever had one; this shows those that run now.
sealed class DockTray {
    public string Name, Exe, Id; public BitmapSource Pic;
    /// Slow: background thread only.
    public static List<DockTray> Read() {
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase); using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings")) if (k != null) foreach (var n in k.GetSubKeyNames()) { using var s = k.OpenSubKey(n); if (s?.GetValue("ExecutablePath") is string p && p != "") known.Add(Same(p)); }
        var l = new Dictionary<string, DockTray>(StringComparer.OrdinalIgnoreCase); int me = Process.GetCurrentProcess().SessionId; var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
        foreach (var p in Process.GetProcesses()) using (p) {
            if (p.SessionId != me) continue; var (exe, id) = DockNative.Program((uint)p.Id); if (exe == "" || exe.StartsWith(win, StringComparison.OrdinalIgnoreCase) || l.ContainsKey(exe) || !known.Contains(Same(exe))) continue;
            string name = null; try { name = FileVersionInfo.GetVersionInfo(exe).FileDescription?.Trim(); } catch (IOException) { } if (id != null) name = DockNative.AppName(id) ?? name; if (string.IsNullOrEmpty(name)) name = Path.GetFileNameWithoutExtension(exe);
            l[exe] = new() { Name = name, Exe = exe, Id = id, Pic = (id != null ? DockNative.Icon(@"shell:AppsFolder\" + id) : null) ?? DockNative.Icon(exe) };
        }
        return [.. l.Values.DistinctBy(t => t.Name).OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)];
    }
    /// The folder of a Store app has its version in it and some paths start with the number of a known folder, so those are compared without it.
    static string Same(string p) => p.StartsWith('{') || p.Contains(@"\WindowsApps\") ? Path.GetFileName(p) : p;
    /// Its window to the front. Without a window the program is started once more, which makes nearly all of them show theirs.
    public void Open() {
        foreach (var h in Win.Windows()) if (Exe.Equals(Win.App(h).exe, StringComparison.OrdinalIgnoreCase)) { Win.Focus(h); return; }
        DockNative.AllowSetForegroundWindow(-1);
        try { if (Id != null) Process.Start("explorer.exe", $"\"shell:AppsFolder\\{Id}\"")?.Dispose(); else Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(Exe) })?.Dispose(); } catch (System.ComponentModel.Win32Exception e) { Log.Note("Dock could not open a background app, code " + e.NativeErrorCode); }
    }
    public static FrameworkElement Face(List<DockTray> l, Action<DockTray> open, Action old) {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = l.Count > 7 ? 2 : 1 };
        foreach (var t in l) {
            var pic = new Image { Source = t.Pic, Width = 20, Height = 20 }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); var w = Glass.Words(t.Name); w.Margin = new Thickness(11, 0, 10, 1); w.VerticalAlignment = VerticalAlignment.Center; w.MaxWidth = 150;
            var b = Glass.Plain(new StackPanel { Orientation = Orientation.Horizontal, Children = { pic, w } }, 6, Brushes.Transparent); b.Height = 36; b.MinWidth = 190; b.Padding = new Thickness(9, 0, 8, 0); b.Click += (_, _) => open(t); g.Children.Add(b);
        }
        var none = Glass.Words("No apps in the background", 13, false, Glass.Soft); none.Margin = new Thickness(12, 9, 12, 9);
        return DockPop.Rows(l.Count > 0 ? g : none, DockPop.Line(), DockPop.Row("\uE712", "Show the Windows tray", old));
    }
}
