using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows.Media;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;
using Vortice.Mathematics;
using D2 = Vortice.Direct2D1;
using PixelFormat = Vortice.DCommon.PixelFormat;
using FeatureLevel = Vortice.Direct3D.FeatureLevel;
using BitmapInterpolationMode = Vortice.Direct2D1.BitmapInterpolationMode;
using WpfPoint = System.Windows.Point;
using WpfRect = System.Windows.Rect;
using WpfColor = System.Windows.Media.Color;
namespace GlassStart;

/// One see-through window over all screens that the graphics card draws directly (Direct2D + DirectComposition), at the full speed of the monitor.
/// WPF, which the rest of the launcher uses, only manages every second refresh on a fast monitor.
class Stage : IDisposable {
    readonly ID3D11Device d3; readonly IDXGIDevice dx; readonly ID2D1Factory1 d2f; readonly ID2D1Device d2; public readonly Painter P; readonly ID2D1DeviceContext c;
    IDXGISwapChain1 chain; IDCompositionDevice comp; IDCompositionTarget target; IDCompositionVisual visual; ID2D1Bitmap1 back; IntPtr hwnd; Thread loop; volatile bool run;
    public Action Clicked;
    public Stage() {
        D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport, [FeatureLevel.Level_11_1, FeatureLevel.Level_11_0], out d3).CheckError();
        dx = d3.QueryInterface<IDXGIDevice>(); d2f = D2D1.D2D1CreateFactory<ID2D1Factory1>(D2.FactoryType.MultiThreaded, D2.DebugLevel.None); d2 = d2f.CreateDevice(dx); c = d2.CreateDeviceContext(DeviceContextOptions.None); c.UnitMode = UnitMode.Pixels; P = new Painter(c, d2f);
    }
    static BitmapProperties1 Kind(BitmapOptions o) => new(new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied), 96, 96, o);
    public bool Alive => d3.DeviceRemovedReason.Success;

    delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct CLASS { public uint style; public IntPtr proc; public int a, b; public IntPtr inst, icon, cursor, brush; public string menu, name; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassW(ref CLASS c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int n);
    [DllImport("user32.dll")] static extern IntPtr SetCursor(IntPtr h);
    static readonly WndProc proc = Proc; static Stage now; static bool known;
    static IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l) {
        if (m == 0x20) { SetCursor(IntPtr.Zero); return 1; }          // no mouse arrow
        if (m == 0x21) return 3;                                       // never take the focus
        if (m is 0x201 or 0x204 or 0x207) { var s = now; System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => { if (s != null && now == s) s.Clicked?.Invoke(); }); return 0; }
        return DefWindowProcW(h, m, w, l);
    }
    public void Open(int x, int y, int w, int h) {
        if (!known) { var k = new CLASS { proc = Marshal.GetFunctionPointerForDelegate(proc), name = "GlassStartIntro" }; RegisterClassW(ref k); known = true; }
        now = this; hwnd = CreateWindowExW(0x00200000 | 0x08000000 | 0x80 | 0x8, "GlassStartIntro", "Glass Start intro", 0x80000000, x, y, w, h, 0, 0, 0, 0); if (hwnd == 0) throw new InvalidOperationException("no intro window");
        using var f = DXGI.CreateDXGIFactory2<IDXGIFactory2>(false);
        chain = f.CreateSwapChainForComposition(d3, new SwapChainDescription1 { Width = (uint)w, Height = (uint)h, Format = Format.B8G8R8A8_UNorm, BufferCount = 3, BufferUsage = Usage.RenderTargetOutput, SampleDescription = new SampleDescription(1, 0), Scaling = Scaling.Stretch, SwapEffect = SwapEffect.FlipSequential, AlphaMode = Vortice.DXGI.AlphaMode.Premultiplied });
        using (var s = chain.GetBuffer<IDXGISurface>(0)) back = c.CreateBitmapFromDxgiSurface(s, Kind(BitmapOptions.Target | BitmapOptions.CannotDraw)); c.Target = back;
        comp = DComp.DCompositionCreateDevice<IDCompositionDevice>(dx); comp.CreateTargetForHwnd(hwnd, true, out target).CheckError(); visual = comp.CreateVisual(); visual.SetContent(chain); target.SetRoot(visual); comp.Commit();
    }
    public void Unveil() { ShowWindow(hwnd, 4); Native.SetWindowPos(hwnd, -1, 0, 0, 0, 0, 0x13); }
    void Frame(Action<Painter> draw) { c.BeginDraw(); c.Transform = Matrix3x2.Identity; c.Clear(new Color4(0, 0, 0, 0)); draw(P); c.EndDraw().CheckError(); }
    public void Once(Action<Painter> draw) { Frame(draw); chain.Present(1, PresentFlags.None).CheckError(); }
    /// Draws without showing, so that every brush and shader is ready before the first real frame.
    public void Rehearse(Action<Painter> draw) => Frame(draw);
    /// Draws frame after frame on its own thread. next says false when it is over.
    public void Run(Func<Painter, bool> next, Action<Exception> ended) {
        run = true; loop = new Thread(() => { Exception bad = null; try { bool more = true; while (run && more) { Frame(p => more = next(p)); chain.Present(1, PresentFlags.None).CheckError(); } } catch (Exception e) { bad = e; } ended(bad); }) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "intro" }; loop.Start();
    }
    /// One picture into memory, for checking the look.
    public System.Windows.Media.Imaging.BitmapSource Picture(int w, int h, Action<Painter> draw) {
        using var t = c.CreateBitmap(new SizeI(w, h), IntPtr.Zero, 0, Kind(BitmapOptions.Target)); using var r = c.CreateBitmap(new SizeI(w, h), IntPtr.Zero, 0, Kind(BitmapOptions.CpuRead | BitmapOptions.CannotDraw));
        c.Target = t; Frame(draw); c.Target = null; r.CopyFromBitmap(t); var m = r.Map(MapOptions.Read); var b = System.Windows.Media.Imaging.BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, m.Bits, (int)m.Pitch * h, (int)m.Pitch); b.Freeze(); r.Unmap(); return b;
    }
    public void Dispose() {
        run = false; if (loop != null && loop != Thread.CurrentThread) loop.Join(1000); if (now == this) now = null;
        c.Target = null; P.Dispose(); back?.Dispose(); target?.Dispose(); visual?.Dispose(); comp?.Dispose(); chain?.Dispose(); c.Dispose(); d2.Dispose(); d2f.Dispose(); dx.Dispose(); d3.Dispose(); if (hwnd != 0) DestroyWindow(hwnd);
    }
}

/// A colour or a round glow that shapes can be filled with.
class Paint { public readonly Brush B; public Paint(Brush b) { if (b.CanFreeze) b.Freeze(); B = b; } }
/// A letter as a picture.
class Pic {
    public readonly int W, H; public readonly byte[] Px;
    public Pic(System.Windows.Media.Imaging.BitmapSource b) { W = b.PixelWidth; H = b.PixelHeight; Px = new byte[W * H * 4]; b.CopyPixels(Px, W * 4, 0); }
}

/// The few shapes the intro needs. Places are in the units of one screen; On() says where that screen is.
class Painter(ID2D1DeviceContext c, ID2D1Factory1 f) : IDisposable {
    readonly Dictionary<object, IDisposable> made = []; Matrix3x2 screen = Matrix3x2.Identity;
    readonly ID2D1StrokeStyle round = f.CreateStrokeStyle(new StrokeStyleProperties { StartCap = CapStyle.Round, EndCap = CapStyle.Round });
    readonly ID2D1SolidColorBrush black = c.CreateSolidColorBrush(new Color4(0, 0, 0, 1)), clear = c.CreateSolidColorBrush(new Color4(0, 0, 0, 0)), any = c.CreateSolidColorBrush(new Color4(1, 1, 1, 1));
    static Color4 C(WpfColor k) => new(k.R / 255f, k.G / 255f, k.B / 255f, k.A / 255f);
    static Vector2 V(double x, double y) => new((float)x, (float)y);
    public void On(double x, double y, double w, double h, double scale) { c.Transform = Matrix3x2.Identity; c.PushAxisAlignedClip(new Rect((float)x, (float)y, (float)w, (float)h), AntialiasMode.Aliased); screen = Matrix3x2.CreateScale((float)scale) * Matrix3x2.CreateTranslation(V(x, y)); c.Transform = screen; }
    public void Off() { c.Transform = Matrix3x2.Identity; c.PopAxisAlignedClip(); }
    public void Shift(double x, double y) => c.Transform = Matrix3x2.CreateTranslation(V(x, y)) * screen;
    ID2D1Brush Get(Paint p) {
        if (made.TryGetValue(p, out var m)) return (ID2D1Brush)m; ID2D1Brush b;
        if (p.B is SolidColorBrush s) b = c.CreateSolidColorBrush(C(s.Color)); else { using var g = Stops(((System.Windows.Media.GradientBrush)p.B).GradientStops.Select(x => (x.Offset, x.Color))); b = Ball(g); }
        made[p] = b; return b;
    }
    ID2D1GradientStopCollection Stops(IEnumerable<(double at, WpfColor k)> s) => c.CreateGradientStopCollection([.. s.Select(x => new D2.GradientStop { Position = (float)Math.Clamp(x.at, 0, 1), Color = C(x.k) })]);
    ID2D1RadialGradientBrush Ball(ID2D1GradientStopCollection g) => c.CreateRadialGradientBrush(new RadialGradientBrushProperties { Center = Vector2.Zero, RadiusX = 1, RadiusY = 1 }, g);
    static void Place(ID2D1Brush b, double x, double y, double rx, double ry) { if (b is ID2D1RadialGradientBrush) b.Transform = Matrix3x2.CreateScale(V(rx, ry)) * Matrix3x2.CreateTranslation(V(x, y)); }
    public void Oval(Paint p, double o, double x, double y, double rx, double ry) { var b = Get(p); b.Opacity = (float)Math.Clamp(o, 0, 1); Place(b, x, y, rx, ry); c.FillEllipse(new Ellipse(V(x, y), (float)rx, (float)ry), b); }
    public void Circle(Paint p, double o, double thick, double x, double y, double r) { var b = Get(p); b.Opacity = (float)Math.Clamp(o, 0, 1); c.DrawEllipse(new Ellipse(V(x, y), (float)r, (float)r), b, (float)thick); }
    public void Line(Paint p, double o, double thick, WpfPoint from, WpfPoint to) { var b = Get(p); b.Opacity = (float)Math.Clamp(o, 0, 1); c.DrawLine(V(from.X, from.Y), V(to.X, to.Y), b, (float)thick, round); }
    public unsafe void Image(Pic p, double o, WpfRect r) {
        if (r.Width <= .01 || r.Height <= .01) return; if (!made.TryGetValue(p, out var m)) fixed (byte* px = p.Px) made[p] = m = c.CreateBitmap(new SizeI(p.W, p.H), (IntPtr)px, (uint)p.W * 4, new BitmapProperties1(new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied), 96, 96, BitmapOptions.None));
        c.DrawBitmap((ID2D1Bitmap)m, new Rect((float)r.X, (float)r.Y, (float)r.Width, (float)r.Height), (float)Math.Clamp(o, 0, 1), BitmapInterpolationMode.Linear, null);
    }
    /// Black everywhere, with a round see-through opening.
    public void Night(double w, double h, WpfPoint at, double r) {
        c.FillRectangle(new Rect(-40, -40, (float)w + 80, (float)h + 80), black);
        if (r > 0) { c.PrimitiveBlend = PrimitiveBlend.Copy; c.FillEllipse(new Ellipse(V(at.X, at.Y), (float)r, (float)r), clear); c.PrimitiveBlend = PrimitiveBlend.SourceOver; }
    }
    /// The glowing edge changes shape in every frame, so it is made fresh.
    public void Edge(IEnumerable<(double, WpfColor)> stops, WpfPoint at, double r) { using var g = Stops(stops); using var b = Ball(g); Place(b, at.X, at.Y, r, r); c.FillEllipse(new Ellipse(V(at.X, at.Y), (float)r, (float)r), b); }
    public void Mark(int x, int h, byte blue) { c.Transform = Matrix3x2.Identity; any.Color = new Color4(0, 0, blue / 255f, 1); c.FillRectangle(new Rect(x, 0, 3, h), any); }
    public void Dispose() { foreach (var m in made.Values) m.Dispose(); round.Dispose(); black.Dispose(); clear.Dispose(); any.Dispose(); }
}
