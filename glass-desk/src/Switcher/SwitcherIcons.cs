using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace GlassDesk;

/// Program icons, loaded on their own sleeping thread and kept, so that opening the grid never waits for one. Used from the UI thread.
sealed class SwitcherIcons {
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
    [DllImport("user32.dll")] static extern IntPtr GetClassLongPtrW(IntPtr h, int i);
    static readonly HashSet<string> hosts = new(StringComparer.OrdinalIgnoreCase) { "java.exe", "javaw.exe", "python.exe", "pythonw.exe", "mmc.exe", "wscript.exe", "" };     // here the window knows its icon better than the program file
    readonly BlockingCollection<(IntPtr h, uint pid)> todo = []; readonly Dispatcher ui = Dispatcher.CurrentDispatcher; readonly Dictionary<IntPtr, (uint pid, BitmapSource icon)> known = [];
    public event Action<IntPtr, BitmapSource> Came;
    public SwitcherIcons() { var t = new Thread(Work) { IsBackground = true, Name = "switcher icons", Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start(); }
    /// The icon if it is there already. Otherwise null, and Came tells when it is.
    public BitmapSource Of(IntPtr h) { Win.GetWindowThreadProcessId(h, out uint pid); if (known.TryGetValue(h, out var k) && k.pid == pid) return k.icon; known[h] = (pid, null); if (!todo.IsAddingCompleted) todo.Add((h, pid)); return null; }
    public void Forget() { foreach (var h in known.Keys.Where(h => !Win.IsWindow(h)).ToList()) known.Remove(h); }
    public int Count => known.Values.Count(k => k.icon != null);
    public void Stop() => todo.CompleteAdding();
    void Work() {
        var files = new Dictionary<string, BitmapSource>();
        foreach (var (h, pid) in todo.GetConsumingEnumerable()) try {
            var (exe, id) = Win.App(h); BitmapSource icon = null; string key = id + "|" + exe;
            if (hosts.Contains(Path.GetFileName(exe))) icon = Own(h);
            if (icon == null && !files.TryGetValue(key, out icon)) { if (!string.IsNullOrEmpty(id)) icon = Win.Icon(@"shell:AppsFolder\" + id, 64); if (icon == null && exe != "") icon = Win.Icon(exe, 64); if (icon != null) files[key] = icon; }
            icon ??= Own(h); if (icon == null) continue;
            ui.BeginInvoke(() => { known[h] = (pid, icon); Came?.Invoke(h, icon); }, DispatcherPriority.Background);
        } catch (Exception e) { Log.Error(e); }
    }
    static BitmapSource Own(IntPtr h) {     // these icons belong to the other program: never destroy them
        IntPtr i = 0; foreach (int size in new[] { 1, 2, 0 }) if (SendMessageTimeoutW(h, 0x7F, size, 0, 2, 60, out i) != 0 && i != 0) break;
        if (i == 0) i = GetClassLongPtrW(h, -14); if (i == 0) i = GetClassLongPtrW(h, -34); if (i == 0) return null;
        try { var b = Imaging.CreateBitmapSourceFromHIcon(i, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); b.Freeze(); return b; } catch (Exception e) when (e is COMException or ArgumentException) { return null; }
    }
}
