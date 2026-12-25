using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
namespace GlassStart;

static class Native {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int Size; public RECT Mon, Work; public int Flags; }
    [StructLayout(LayoutKind.Sequential)] public struct KBD { public uint Vk, Scan, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr H; public uint M; public IntPtr W, L; public uint T; public POINT P; }
    [StructLayout(LayoutKind.Sequential)] public struct INPUT { public int Type; public int Pad; public ushort Vk, Scan; public uint Flags, Time; public IntPtr Extra; public long Fill; }
    public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);

    [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookExW(int id, HookProc p, IntPtr mod, uint thread);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern int GetMessageW(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] public static extern bool PostThreadMessageW(uint t, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern uint SendInput(uint n, INPUT[] i, int size);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, int f);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT p, int f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfoW(IntPtr m, ref MONITORINFO i);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(IntPtr h, char[] b, int n);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr d);
    [DllImport("user32.dll")] public static extern int GetWindowLongW(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern int SetWindowLongW(IntPtr h, int i, int v);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr d);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleBitmap(IntPtr d, int w, int h);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr d, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr d);
    [DllImport("gdi32.dll")] public static extern int SetStretchBltMode(IntPtr d, int m);
    [DllImport("gdi32.dll")] public static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, uint rop);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int s);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool LockWorkStation();
    [DllImport("powrprof.dll")] public static extern bool IsPwrHibernateAllowed();
    [DllImport("powrprof.dll")] public static extern bool SetSuspendState(bool hib, bool force, bool noWake);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string path, IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory v);
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE s, int flags, out IntPtr bmp); }

    public static MONITORINFO Monitor(IntPtr m) { var i = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() }; GetMonitorInfoW(m, ref i); return i; }

    /// Icon of a file, shortcut or installed app ("shell:AppsFolder\id"), with transparency.
    public static BitmapSource Icon(string path, int size) {
        IntPtr b = IntPtr.Zero;
        try {
            SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out var f);
            if (f.GetImage(new SIZE { W = size, H = size }, 0x4 | 0x1, out b) != 0 && f.GetImage(new SIZE { W = size, H = size }, 0x1, out b) != 0) return null;
            var s = FromAlphaBitmap(b, out bool framed); if (framed) { DeleteObject(b); b = IntPtr.Zero; if (f.GetImage(new SIZE { W = 48, H = 48 }, 0x4, out b) == 0) s = FromAlphaBitmap(b, out _); }
            return s;
        } catch { return null; } finally { if (b != IntPtr.Zero) DeleteObject(b); }
    }
    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, W, H, Stride; public short Planes, Bpp; public IntPtr Bits; }
    [DllImport("gdi32.dll")] static extern int GetObjectW(IntPtr h, int n, out BITMAP b);
    [StructLayout(LayoutKind.Sequential)] struct BMI { public int Size, W, H; public short Planes, Bpp; public int Comp, Img, X, Y, Used, Imp; }
    [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr b, uint start, uint lines, byte[] bits, ref BMI bi, uint use);
    /// Programs that only bring a small icon get it back in the middle of a big empty frame. True if this is such a picture: something at the edge, nothing between 5% and 15%, something inside.
    static bool Framed(byte[] px, int w, int h) {
        if (w < 90 || w != h) return false; bool Any(int from, int to) { for (int y = from; y < h - from; y++) for (int x = from; x < w - from; x++) if ((x < to || y < to || x >= w - to || y >= h - to) && px[(y * w + x) * 4 + 3] > 24) return true; return false; }
        return Any(0, w / 25) && !Any(w / 20, w * 3 / 20);
    }
    static BitmapSource FromAlphaBitmap(IntPtr h, out bool framed) {
        GetObjectW(h, Marshal.SizeOf<BITMAP>(), out var b);
        var bi = new BMI { Size = 40, W = b.W, H = -b.H, Planes = 1, Bpp = 32 }; var px = new byte[b.W * b.H * 4];
        var dc = GetDC(IntPtr.Zero); GetDIBits(dc, h, 0, (uint)b.H, px, ref bi, 0); ReleaseDC(IntPtr.Zero, dc);
        bool alpha = false; for (int i = 3; i < px.Length && !alpha; i += 4) alpha = px[i] != 0;
        if (!alpha) for (int i = 3; i < px.Length; i += 4) px[i] = 255;
        framed = alpha && Framed(px, b.W, b.H); BitmapSource s = BitmapSource.Create(b.W, b.H, 96, 96, System.Windows.Media.PixelFormats.Pbgra32, null, px, b.W * 4);
        if (b.W > 128) s = new CachedBitmap(new TransformedBitmap(s, new System.Windows.Media.ScaleTransform(96.0 / b.W, 96.0 / b.W)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);     // there are hundreds, so none is kept bigger than needed
        s.Freeze(); return s;
    }
    /// The white sheet of paper Windows uses when a program or link has no icon of its own.
    public static bool Blank(BitmapSource s) {
        int w = s.PixelWidth, h = s.PixelHeight; var px = new byte[w * h * 4]; s.CopyPixels(px, w * 4, 0); int l = w, r = 0, t = h, d = 0, full = 0, white = 0;
        for (int i = 0; i < px.Length; i += 4) { if (px[i + 3] < 200) continue; int x = i / 4 % w, y = i / 4 / w; l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); d = Math.Max(d, y); full++; if (px[i] > 205 && Math.Abs(px[i] - px[i + 2]) < 12) white++; }
        if (full == 0) return true; double bw = r - l + 1, bh = d - t + 1; return white > full * .9 && full > bw * bh * .88 && bw / bh is > .68 and < .86;
    }

    /// Small copy of what is on the monitor. Shrinking it is most of the blur.
    public static BitmapSource Backdrop(RECT r, int w, int h) {
        var s = GetDC(IntPtr.Zero); var d = CreateCompatibleDC(s); var b = CreateCompatibleBitmap(s, w, h); var o = SelectObject(d, b);
        try {
            SetStretchBltMode(d, 4); StretchBlt(d, 0, 0, w, h, s, r.L, r.T, r.R - r.L, r.B - r.T, 0x00CC0020); SelectObject(d, o);
            var x = Imaging.CreateBitmapSourceFromHBitmap(b, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); x.Freeze(); return x;
        } finally { DeleteObject(b); DeleteDC(d); ReleaseDC(IntPtr.Zero, s); }
    }

    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    /// The taskbar itself is what is visible at this place, not a window on top of it.
    public static bool TaskbarAt(int x, int y) { var h = GetAncestor(WindowFromPoint(new POINT { X = x, Y = y }), 2); var c = new char[64]; return new string(c, 0, GetClassNameW(h, c, 64)) is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd"; }

    [StructLayout(LayoutKind.Sequential)] struct BLUR { public uint Flags; public int On; public IntPtr Region; public int Max; }
    [DllImport("dwmapi.dll")] static extern int DwmEnableBlurBehindWindow(IntPtr h, ref BLUR b);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
    /// See-through window that the graphics card draws directly. The usual way (AllowsTransparency) copies every frame through normal memory, which is slow on a full screen.
    public static void SeeThrough(System.Windows.Interop.HwndSource s) {
        s.CompositionTarget.BackgroundColor = System.Windows.Media.Colors.Transparent;
        var r = CreateRectRgn(0, 0, -1, -1); var b = new BLUR { Flags = 3, On = 1, Region = r }; DwmEnableBlurBehindWindow(s.Handle, ref b); DeleteObject(r);
    }

    /// A game or video is filling a screen, so the Windows key should be left alone.
    public static bool FullscreenApp() {
        if (SHQueryUserNotificationState(out int s) == 0 && (s == 3 || s == 4)) return true;
        var h = GetForegroundWindow(); if (h == IntPtr.Zero || !GetWindowRect(h, out var r)) return false;
        var c = new char[64]; var n = new string(c, 0, GetClassNameW(h, c, 64));
        if (n is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "XamlExplorerHostIslandWindow" or "Windows.UI.Core.CoreWindow") return false;
        if ((GetWindowLongW(h, -16) & 0x00C00000) == 0x00C00000) return false;
        var m = Monitor(MonitorFromWindow(h, 2)).Mon; return r.L <= m.L && r.T <= m.T && r.R >= m.R && r.B >= m.B;
    }
}
