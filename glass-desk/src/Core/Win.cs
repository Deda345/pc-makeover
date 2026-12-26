using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
namespace GlassDesk;

/// Windows calls that more than one piece needs. Calls only one piece needs belong in that piece.
static class Win {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; public readonly int W => R - L; public readonly int H => B - T; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int Size; public RECT Mon, Work; public int Flags; }
    delegate bool MonProc(IntPtr m, IntPtr dc, ref RECT r, IntPtr l); public delegate bool Each(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonProc p, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr m, ref MONITORINFO i);
    [DllImport("user32.dll")] public static extern bool EnumWindows(Each f, IntPtr l);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, int f);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT p, int f);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int n);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint what);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32.dll")] public static extern IntPtr GetLastActivePopup(IntPtr h);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern int GetWindowLongW(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern int SetWindowLongW(IntPtr h, int i, int v);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, char[] b, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int InternalGetWindowText(IntPtr h, char[] b, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowExW(IntPtr p, IntPtr after, string c, string n);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr d);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr d, int w, int h); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d); [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, uint rop);

    public static string Class(IntPtr h) { var c = new char[128]; return new string(c, 0, GetClassNameW(h, c, 128)); }
    public static string Title(IntPtr h) { var c = new char[512]; return new string(c, 0, InternalGetWindowText(h, c, 512)); }
    static MONITORINFO Info(IntPtr m) { var i = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() }; GetMonitorInfoW(m, ref i); return i; }
    public static RECT Monitor(IntPtr m) => Info(m).Mon; public static RECT Work(IntPtr m) => Info(m).Work;
    /// All screens, the main one first.
    public static List<RECT> Monitors() { var l = new List<(RECT r, bool main)>(); EnumDisplayMonitors(0, 0, (IntPtr m, IntPtr _, ref RECT r, IntPtr _) => { l.Add((r, (Info(m).Flags & 1) != 0)); return true; }, 0); return [.. l.OrderByDescending(x => x.main).ThenBy(x => x.r.L).Select(x => x.r)]; }
    public static bool Cloaked(IntPtr h) => DwmGetWindowAttribute(h, 14, out int v, 4) == 0 && v != 0;
    /// The windows a person would expect in Alt+Tab or on a taskbar, last used first.
    public static List<IntPtr> Windows() {
        var l = new List<IntPtr>(); EnumWindows((h, _) => {
            if (!IsWindowVisible(h) || Cloaked(h)) return true; int ex = GetWindowLongW(h, -20); if ((ex & 0x80) != 0) return true; if ((ex & 0x40000) == 0 && (GetWindow(h, 4) != 0 || (ex & 0x08000000) != 0)) return true;
            if (Title(h) == "" || Class(h) is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow") return true; l.Add(h); return true;
        }, 0); return l;
    }
    [StructLayout(LayoutKind.Sequential)] struct PLACE { public int Size, Flags, Show, MinX, MinY, MaxX, MaxY; public RECT Normal; }
    [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref PLACE p); [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h, ref PLACE p); [DllImport("user32.dll")] static extern IntPtr MonitorFromRect(ref RECT r, int f);
    static PLACE Placed(IntPtr h) { var p = new PLACE { Size = Marshal.SizeOf<PLACE>() }; GetWindowPlacement(h, ref p); return p; }
    /// Its place is on no screen at all: open, or once it is no longer minimised. It happens when screens come and go, or when a program remembers the far away spot where Windows keeps minimised windows.
    public static bool Lost(IntPtr h) { if (!IsIconic(h)) return GetWindowRect(h, out var r) && r.W > 0 && MonitorFromRect(ref r, 0) == 0; var n = Placed(h).Normal; return n.W > 0 && MonitorFromRect(ref n, 0) == 0; }
    /// Not minimised, and yet at the spot for minimised windows: nobody can see or reach it there.
    public static bool Parked(IntPtr h) => !IsIconic(h) && (GetWindowLongW(h, -16) & 0x00C00000) == 0x00C00000 && GetWindowRect(h, out var r) && r.L == -32000 && r.T == -32000;
    /// Where a lost window goes: the middle of the screen, with its own size if that was a real one.
    public static RECT Middle(RECT was, RECT room) { int w = was.W < 400 || was.H < 300 ? room.W * 3 / 4 : Math.Min(was.W, room.W), h = was.W < 400 || was.H < 300 ? room.H * 4 / 5 : Math.Min(was.H, room.H), x = room.L + (room.W - w) / 2, y = room.T + (room.H - h) / 2; return new() { L = x, T = y, R = x + w, B = y + h }; }
    public static void Fetch(IntPtr h) {
        var room = Work(MonitorFromWindow(0, 1)); if (IsIconic(h)) { var p = Placed(h); p.Normal = Middle(p.Normal, room); SetWindowPlacement(h, ref p); return; }
        if (GetWindowRect(h, out var r)) { var m = Middle(r, room); SetWindowPos(h, 0, m.L, m.T, m.W, m.H, 0x4014); }
    }
    /// Brings a window to the front, also out of minimised. Call it after a key or click that this program saw, or after Keys.Mask().
    public static void Focus(IntPtr h) { if (Lost(h)) Fetch(h); if (IsIconic(h)) ShowWindowAsync(h, 9); var p = GetLastActivePopup(h); if (p != 0 && IsWindowVisible(p)) h = p; if (!SetForegroundWindow(h)) { Keys.Mask(); SetForegroundWindow(h); } }
    public static List<IntPtr> Taskbars() { var l = new List<IntPtr>(); foreach (var c in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" }) for (IntPtr h = 0; (h = FindWindowExW(0, h, c, null)) != 0;) l.Add(h); return l; }
    /// Only hides or shows the bars. No setting of Windows is changed, and the space for them stays reserved.
    public static void ShowTaskbar(bool on) { foreach (var h in Taskbars()) ShowWindowAsync(h, on ? 8 : 0); }
    /// A game or video is filling a screen.
    public static bool FullscreenApp() {
        if (SHQueryUserNotificationState(out int s) == 0 && s is 3 or 4) return true; var h = GetForegroundWindow(); if (h == 0 || !GetWindowRect(h, out var r)) return false;
        if (Class(h) is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "XamlExplorerHostIslandWindow" or "Windows.UI.Core.CoreWindow" or "GlassStartIntro") return false; if (Title(h) is "Glass Start" or "Glass Desk") return false;
        if ((GetWindowLongW(h, -16) & 0x00C00000) == 0x00C00000) return false; var m = Monitor(MonitorFromWindow(h, 2)); return r.L <= m.L && r.T <= m.T && r.R >= m.R && r.B >= m.B;
    }
    public static void Grab(int x, int y, int w, int h, string file) {
        var s = GetDC(0); var d = CreateCompatibleDC(s); var b = CreateCompatibleBitmap(s, w, h); var o = SelectObject(d, b); BitBlt(d, 0, 0, w, h, s, x, y, 0x00CC0020); SelectObject(d, o);
        var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(Imaging.CreateBitmapSourceFromHBitmap(b, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()))); using (var f = System.IO.File.Create(file)) p.Save(f); DeleteObject(b); DeleteDC(d); ReleaseDC(0, s);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string path, IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory v);
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE s, int flags, out IntPtr bmp); }
    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, W, H, Stride; public short Planes, Bpp; public IntPtr Bits; } [DllImport("gdi32.dll")] static extern int GetObjectW(IntPtr h, int n, out BITMAP b);
    [StructLayout(LayoutKind.Sequential)] struct BMI { public int Size, W, H; public short Planes, Bpp; public int Comp, Img, X, Y, Used, Imp; } [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr b, uint start, uint lines, byte[] bits, ref BMI bi, uint use);
    /// Programs that only bring a small icon get it back in the middle of a big empty frame. True if this is such a picture: something at the edge, nothing between 5% and 15%, something inside.
    static bool Framed(byte[] px, int w, int h) {
        if (w < 60 || w != h) return false; bool Any(int from, int to) { for (int y = from; y < h - from; y++) for (int x = from; x < w - from; x++) if ((x < to || y < to || x >= w - to || y >= h - to) && px[(y * w + x) * 4 + 3] > 24) return true; return false; }
        return Any(0, w / 25) && !Any(w / 20, w * 3 / 20);
    }
    /// Icon of a file, shortcut or installed app ("shell:AppsFolder\id"), with transparency, or null. Can be slow: not on the UI thread.
    public static BitmapSource Icon(string path, int size) {
        IntPtr b = 0; try {
            SHCreateItemFromParsingName(path, 0, typeof(IShellItemImageFactory).GUID, out var f); var n = new SIZE { W = size, H = size }; if (f.GetImage(n, 5, out b) != 0 && f.GetImage(n, 1, out b) != 0) return null;
            Read: GetObjectW(b, Marshal.SizeOf<BITMAP>(), out var i); var bi = new BMI { Size = 40, W = i.W, H = -i.H, Planes = 1, Bpp = 32 }; var px = new byte[i.W * i.H * 4]; var dc = GetDC(0); GetDIBits(dc, b, 0, (uint)i.H, px, ref bi, 0); ReleaseDC(0, dc);
            bool alpha = false; for (int k = 3; k < px.Length && !alpha; k += 4) alpha = px[k] != 0; if (!alpha) for (int k = 3; k < px.Length; k += 4) px[k] = 255; if (alpha && Framed(px, i.W, i.H)) { DeleteObject(b); b = 0; if (f.GetImage(new SIZE { W = 48, H = 48 }, 4, out b) != 0) return null; goto Read; } var s = BitmapSource.Create(i.W, i.H, 96, 96, System.Windows.Media.PixelFormats.Pbgra32, null, px, i.W * 4); s.Freeze(); return s;
        } catch (Exception e) when (e is COMException or System.IO.IOException or ArgumentException) { return null; } finally { if (b != 0) DeleteObject(b); }
    }
    [StructLayout(LayoutKind.Sequential)] struct PKEY { public Guid Id; public int N; } [StructLayout(LayoutKind.Sequential)] struct PROP { public short Vt; public short a, b, c; public IntPtr P, Q; }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IPropertyStore { void GetCount(out uint n); void GetAt(uint i, out PKEY k); [PreserveSig] int GetValue(ref PKEY k, out PROP v); }
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore s); [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROP v);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint pid); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr p, int f, char[] b, ref int n); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr p, ref int n, char[] b);
    /// The program behind a window: its file, and its app id if it has one (Store apps, Chrome, Discord...). Looks through the frame that Windows puts around Store apps.
    public static (string exe, string appId) App(IntPtr h) {
        string id = null; if (SHGetPropertyStoreForWindow(h, typeof(IPropertyStore).GUID, out var s) == 0 && s != null) { var k = new PKEY { Id = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), N = 5 }; if (s.GetValue(ref k, out var v) == 0) { if (v.Vt == 31) id = Marshal.PtrToStringUni(v.P); PropVariantClear(ref v); } Marshal.ReleaseComObject(s); }
        GetWindowThreadProcessId(h, out uint pid); if (Class(h) == "ApplicationFrameWindow") for (IntPtr c = 0; (c = FindWindowExW(h, c, null, null)) != 0;) { GetWindowThreadProcessId(c, out uint q); if (q != pid) { pid = q; break; } }
        var p = OpenProcess(0x1000, false, pid); if (p == 0) return ("", id); try { var b = new char[1024]; int n = 1024; string exe = QueryFullProcessImageNameW(p, 0, b, ref n) ? new string(b, 0, n) : ""; n = 1024; if (string.IsNullOrEmpty(id) && GetApplicationUserModelId(p, ref n, b) == 0) id = new string(b, 0, n - 1); return (exe, id); } finally { CloseHandle(p); }
    }
}
