using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
namespace GlassDesk;

/// Colours, fonts and controls. Same look as the glass Windows menu: white on smoky blue glass, thin light edge, soft movement, no Windows chrome.
static class Glass {
    public static SolidColorBrush B(string c) { var b = (SolidColorBrush)new BrushConverter().ConvertFromString(c); b.Freeze(); return b; }
    public static readonly SolidColorBrush White = B("#FFFFFF"), Soft = B("#C8FFFFFF"), Faint = B("#80FFFFFF"), Pane = B("#24FFFFFF"), Hover = B("#40FFFFFF"), Line = B("#3CFFFFFF"), Red = B("#D9C0392B"), Accent = B("#FF8EC5FF"), Smoke = B("#8A0E1826");
    public static readonly FontFamily Text = new("Segoe UI Variable Text, Segoe UI"), Big = new("Segoe UI Variable Display, Segoe UI"), Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");
    public static TextBlock Glyph(string g, double s) => new() { Text = g, FontFamily = Icons, FontSize = s, Foreground = White, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    public static TextBlock Words(string t, double s = 13, bool bold = false, Brush b = null) => new() { Text = t, FontSize = s, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = b ?? White, TextTrimming = TextTrimming.CharacterEllipsis };
    /// Rounded glass that lights up under the mouse. It never takes the keyboard focus.
    public static Button Plain(UIElement content, double radius, Brush bg) {
        var f = new FrameworkElementFactory(typeof(Border), "b"); f.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        foreach (var (to, from) in new[] { (Border.BackgroundProperty, "Background"), (Border.PaddingProperty, "Padding") }) f.SetBinding(to, new System.Windows.Data.Binding(from) { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        f.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter))); var t = new ControlTemplate(typeof(Button)) { VisualTree = f }; var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(Border.BackgroundProperty, Hover, "b")); t.Triggers.Add(h);
        return new Button { Template = t, Content = content, Background = bg, Focusable = false, Cursor = Cursors.Hand };
    }
    public static DoubleAnimation Ease(double to, double ms, bool inOut = false) => new(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new QuinticEase { EasingMode = inOut ? EasingMode.EaseInOut : EasingMode.EaseOut } };
    /// For --shot: the piece on its glass over a picture, saved as png. Position in the middle.
    public static void Save(FrameworkElement e, string file, string backdrop, int w, int h) {
        var g = new Grid { Width = w, Height = h, Children = { new Image { Source = new BitmapImage(new Uri(backdrop)), Stretch = Stretch.UniformToFill }, new Border { Background = B("#B0141E2C"), BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = e } } };
        System.Windows.Documents.TextElement.SetFontFamily(g, Text); System.Windows.Documents.TextElement.SetForeground(g, White);
        for (int i = 0; i < 2; i++) { g.Measure(new Size(w, h)); g.Arrange(new Rect(0, 0, w, h)); g.UpdateLayout(); System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle); }
        var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(g); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using var f = System.IO.File.Create(file); p.Save(f);
    }
    /// --look out.png: a small piece of real glass on the screen for a moment, to see that the blur works.
    public static void Look(string file) {
        var w = new GlassWindow { Content = new Border { Padding = new Thickness(18, 8, 18, 8), Child = Words("Glass", 18, true) } }; var m = Win.Monitors()[0];
        w.Place(m.R - 340, m.B - 140, 300, 70); w.Appear(0, 10); var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        t.Tick += (_, _) => { t.Stop(); Win.Grab(m.R - 380, m.B - 180, 380, 180, file); w.Vanish(() => Application.Current.Shutdown()); }; t.Start(); Application.Current.Run();
    }
}

/// A borderless window of live blurred glass with the round corners of Windows 11. Not in Alt+Tab or a taskbar, on top, takes no focus unless TakesFocus is set before it is shown.
class GlassWindow : Window {
    [StructLayout(LayoutKind.Sequential)] struct ACCENT { public int State, Flags; public uint Color; public int Anim; }
    [StructLayout(LayoutKind.Sequential)] struct DATA { public int Attr; public IntPtr P; public int Size; }
    [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h, ref DATA d);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint f);
    public bool TakesFocus; public IntPtr Handle; public uint Tint = 0x99261A10;     // AABBGGRR
    int x, y, w, h, turn; bool open;
    public GlassWindow() {
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false; Background = Brushes.Transparent; FontFamily = Glass.Text; Foreground = Glass.White; UseLayoutRounding = true; WindowStartupLocation = WindowStartupLocation.Manual; Title = "Glass Desk";
        Left = Top = -9000; Width = Height = 10; Focusable = false;
    }
    protected override void OnSourceInitialized(EventArgs e) {
        base.OnSourceInitialized(e); Handle = new WindowInteropHelper(this).Handle; var s = HwndSource.FromHwnd(Handle); s.CompositionTarget.BackgroundColor = Colors.Transparent; Win.SetWindowLongW(Handle, -20, Win.GetWindowLongW(Handle, -20) | 0x80 | 0x80000 | (TakesFocus ? 0 : 0x08000000)); SetLayeredWindowAttributes(Handle, 0, 255, 2);
        int round = 2, dark = 1; DwmSetWindowAttribute(Handle, 33, ref round, 4); DwmSetWindowAttribute(Handle, 20, ref dark, 4); Blur();
    }
    void Blur() { var a = new ACCENT { State = 4, Flags = 2, Color = Tint }; var p = Marshal.AllocHGlobal(Marshal.SizeOf(a)); Marshal.StructureToPtr(a, p, false); var d = new DATA { Attr = 19, P = p, Size = Marshal.SizeOf(a) }; SetWindowCompositionAttribute(Handle, ref d); Marshal.FreeHGlobal(p); }
    /// Where it belongs, in screen pixels.
    public void Place(int x, int y, int w, int h) { (this.x, this.y, this.w, this.h) = (x, y, w, h); if (Handle == 0) Handle = new WindowInteropHelper(this).EnsureHandle(); if (open) Win.SetWindowPos(Handle, -1, x, y, w, h, 0x10); }
    public bool Open => open;
    static readonly DependencyProperty Way = DependencyProperty.Register("Way", typeof(double), typeof(GlassWindow), new PropertyMetadata(0.0, (o, e) => ((GlassWindow)o).Step((double)e.NewValue))); int fromX, fromY;
    void Step(double q) { SetLayeredWindowAttributes(Handle, 0, (byte)(255 * Math.Clamp(q * 1.4, 0, 1)), 2); Win.SetWindowPos(Handle, -1, x + (int)(fromX * (1 - q)), y + (int)(fromY * (1 - q)), w, h, 0x10); }
    /// Glides in from a few pixels away while it fades in.
    public void Appear(int dx, int dy, double ms = 240) { turn++; (fromX, fromY) = (dx, dy); if (!open) { open = true; Step(0); Show(); Step(0); } if (TakesFocus) { Win.SetForegroundWindow(Handle); Activate(); } BeginAnimation(Way, Glass.Ease(1, ms)); }
    public void Vanish(Action done = null, double ms = 150) { if (!open) { done?.Invoke(); return; } int me = ++turn; open = false; var a = Glass.Ease(0, ms, true); a.Completed += (_, _) => { if (me == turn) { Hide(); done?.Invoke(); } }; BeginAnimation(Way, a); }
}
