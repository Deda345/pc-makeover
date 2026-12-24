using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace GlassDesk;

/// One window in the grid. Windows draws the live picture on top of everything in the glass, so title, close button and frame are all beside it.
sealed class SwitcherCard {
    static readonly Brush plate = Glass.B("#30081018"), card = Glass.B("#12FFFFFF");
    public IntPtr H, Thumb; public int SrcW, SrcH; public double Aspect = 1.6; public Rect From, To, Now;
    public readonly Grid Face = new() { Background = Brushes.Transparent, Cursor = Cursors.Hand }; public readonly Border Box = new() { Margin = new Thickness(SwitcherGrid.Pad, SwitcherGrid.Head, SwitcherGrid.Pad, SwitcherGrid.Pad), Background = plate };
    public readonly Button X; readonly Image small = new() { Width = 20, Height = 20, Margin = new Thickness(0, 0, 9, 0) }, large; readonly TextBlock title;
    public SwitcherCard(IntPtr h, string name, bool live) {
        H = h; X = Glass.Plain(Glass.Glyph("\uE8BB", 10), 8, Brushes.Transparent); X.Width = X.Height = 26; X.Visibility = Visibility.Hidden; X.VerticalAlignment = VerticalAlignment.Center; System.Windows.Automation.AutomationProperties.SetName(X, "Close window");
        title = Glass.Words(name, 13, false, Glass.Soft); title.VerticalAlignment = VerticalAlignment.Center; RenderOptions.SetBitmapScalingMode(small, BitmapScalingMode.HighQuality);
        var top = new DockPanel { Height = SwitcherGrid.Head, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(SwitcherGrid.Pad + 2, 0, SwitcherGrid.Pad - 4, 0) }; DockPanel.SetDock(X, Dock.Right); top.Children.Add(X); top.Children.Add(small); top.Children.Add(title);
        if (!live) { large = new Image { MaxWidth = 64, MaxHeight = 64, Margin = new Thickness(8), Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly }; RenderOptions.SetBitmapScalingMode(large, BitmapScalingMode.HighQuality); Box.Child = large; Box.Background = Glass.Pane; Box.CornerRadius = new CornerRadius(8); Box.BorderBrush = Glass.Line; Box.BorderThickness = new Thickness(1); }
        Face.Children.Add(new Border { Background = card, CornerRadius = new CornerRadius(12) }); Face.Children.Add(top); Face.Children.Add(Box);
    }
    public BitmapSource Icon { set { small.Source = value; if (large != null) large.Source = value; } }
    public bool On { set { X.Visibility = value ? Visibility.Visible : Visibility.Hidden; title.Foreground = value ? Glass.White : Glass.Soft; } }
    public void Put(Rect r) { Now = r; Canvas.SetLeft(Face, r.X); Canvas.SetTop(Face, r.Y); Face.Width = r.Width; Face.Height = r.Height; }
    /// Where the live picture goes: as large as possible inside its place, never stretched.
    public Rect Picture() { double w = Math.Max(1, Now.Width - 2 * SwitcherGrid.Pad), h = Math.Max(1, Now.Height - SwitcherGrid.Head - SwitcherGrid.Pad), k = Math.Min(w / SrcW, h / SrcH), pw = SrcW * k, ph = SrcH * k; return new(Now.X + SwitcherGrid.Pad + (w - pw) / 2, Now.Y + SwitcherGrid.Head + (h - ph) / 2, pw, ph); }
}

/// The glass with the cards. One clock moves the window, the cards, the live pictures and the frame, so nothing drifts apart.
sealed class SwitcherPanel : GlassWindow {
    [StructLayout(LayoutKind.Sequential)] struct PROPS { public int Flags; public Win.RECT To, From; public byte Alpha; public int Visible, ClientOnly; }
    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr to, IntPtr from, out IntPtr t);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr t);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr t, ref PROPS p);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr t, out Win.POINT size);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint f);
    const double OpenMs = 180, CloseMs = 150, FlowMs = 190, GlideMs = 170;
    readonly Canvas floor = new() { Background = Brushes.Transparent }; readonly Border frame = Frame(); readonly Stopwatch clock = Stopwatch.StartNew();
    public readonly List<SwitcherCard> Cards = []; public int Chosen, Failed; public static int Alive;      // Alive: live pictures registered now, for the leak check
    public Action<int> Hover, Pick, Close1;
    Win.RECT work; double scale = 1, q, fadeFrom, fadeTo, fadeAt, flowAt = -1e9, glideAt = -1e9; Rect panel, panelFrom, panelTo, glass, glassFrom, glassTo; bool moving; Win.POINT mouse; int cloak = -1;
    public bool Ready, Revealed;

    public SwitcherPanel() {
        Content = floor; int no = 1; Place(-9000, 0, 10, 10); DwmSetWindowAttribute(Handle, 3, ref no, 4); Cloak(true);     // no Windows animation when it is shown or hidden
        floor.MouseMove += (_, e) => { Win.GetCursorPos(out var p); if (Math.Abs(p.X - mouse.X) + Math.Abs(p.Y - mouse.Y) < 4) return; mouse = new() { X = -99999 }; int n = At(e); if (n >= 0 && n != Chosen) Hover?.Invoke(n); };     // cards that slide under a resting mouse do not count
        floor.MouseLeftButtonUp += (_, e) => { int n = At(e); if (n >= 0) Pick?.Invoke(n); }; floor.MouseUp += (_, e) => { int n = At(e); if (n >= 0 && e.ChangedButton == MouseButton.Middle) Close1?.Invoke(n); };
    }
    public static Border Frame() => new() { CornerRadius = new CornerRadius(13), BorderThickness = new Thickness(2.5), BorderBrush = Glass.B("#F2CFE6FF"), Background = Glass.B("#2EBFDcFF"), IsHitTestVisible = false };
    int At(MouseEventArgs e) { var p = e.GetPosition(floor); return Cards.FindIndex(c => c.To.Contains(p)); }
    void Cloak(bool on) { int v = on ? 1 : 0; if (cloak == v) return; cloak = v; DwmSetWindowAttribute(Handle, 13, ref v, 4); }     // really not there, while everything inside can already be drawn

    /// Builds everything without showing it.
    public void Prepare(IReadOnlyList<IntPtr> windows, int chosen, Win.RECT area, double dpi, Func<IntPtr, BitmapSource> icon) {
        Clear(); Cloak(true); (work, scale, q) = (area, dpi, 0); Win.GetCursorPos(out mouse);
        floor.Children.Add(frame); foreach (var h in windows) {
            IntPtr t = 0; Win.POINT s = default; if (!Win.IsIconic(h)) { if (DwmRegisterThumbnail(Handle, h, out t) != 0) { t = 0; Failed++; } else { Alive++; if (DwmQueryThumbnailSourceSize(t, out s) != 0 || s.X < 2 || s.Y < 2) { Unhook(ref t); Failed++; } } }
            var c = new SwitcherCard(h, Win.Title(h), t != 0) { Thumb = t, SrcW = s.X, SrcH = s.Y, Icon = icon(h) }; if (t != 0) c.Aspect = (double)s.X / s.Y; c.X.Click += (_, _) => { int n = Cards.IndexOf(c); if (n >= 0) Close1?.Invoke(n); }; Cards.Add(c); floor.Children.Add(c.Face);
        }
        Arrange(false); Choose(chosen, false); Step(); if (!IsVisible) Show(); Step(); Ready = true;
    }
    public void Reveal() { if (Revealed) return; Revealed = true; Step(); Cloak(false); Fade(1); }
    public void Fold() { Ready = false; if (!Revealed) { Away(); return; } Revealed = false; Fade(0); }
    void Away() { Cloak(true); Hide(); Clear(); }
    void Clear() { foreach (var c in Cards) Unhook(ref c.Thumb); Cards.Clear(); floor.Children.Clear(); Ready = Revealed = false; Move(false); }
    static void Unhook(ref IntPtr t) { if (t == 0) return; DwmUnregisterThumbnail(t); t = 0; Alive--; }
    protected override void OnClosed(EventArgs e) { Clear(); base.OnClosed(e); }

    public void SetIcon(IntPtr h, BitmapSource i) { foreach (var c in Cards) if (c.H == h) c.Icon = i; }
    public void Choose(int n, bool glide = true) {
        if (Cards.Count == 0) return; Chosen = Math.Clamp(n, 0, Cards.Count - 1); for (int i = 0; i < Cards.Count; i++) Cards[i].On = i == Chosen;
        glassFrom = glass; glassTo = Cards[Chosen].To; if (glide) { glideAt = Now; Move(true); } else { glideAt = -1e9; glass = glassTo; Step(); }
    }
    /// Takes cards away; the others close the gap.
    public void Remove(Func<IntPtr, bool> gone, int chosen) {
        foreach (var c in Cards.Where(c => gone(c.H)).ToList()) { Unhook(ref c.Thumb); floor.Children.Remove(c.Face); Cards.Remove(c); }
        if (Cards.Count > 0) { Arrange(Revealed); Choose(chosen, Revealed); }
    }
    void Arrange(bool flow) {
        var (at, size, _) = SwitcherGrid.Fit([.. Cards.Select(c => c.Aspect)], work.W / scale * .88, work.H / scale * .8); for (int i = 0; i < at.Length; i++) { Cards[i].From = Cards[i].Now; Cards[i].To = at[i]; if (!flow) Cards[i].Put(at[i]); }
        double w = Math.Round(size.Width * scale), h = Math.Round(size.Height * scale); panelFrom = panel; panelTo = new(work.L + Math.Floor((work.W - w) / 2), work.T + Math.Floor((work.H - h) / 2), w, h); if (flow) { flowAt = Now; Move(true); } else { flowAt = -1e9; panel = panelTo; }
    }

    double Now => clock.Elapsed.TotalMilliseconds;
    static double Soft(double x) => 1 - Math.Pow(1 - Math.Clamp(x, 0, 1), 4);
    static double Mix(double a, double b, double k) => a + (b - a) * k; static Rect Mix(Rect a, Rect b, double k) => new(Mix(a.X, b.X, k), Mix(a.Y, b.Y, k), Mix(a.Width, b.Width, k), Mix(a.Height, b.Height, k));
    void Fade(double to) { (fadeFrom, fadeTo, fadeAt) = (q, to, Now); Move(true); }
    void Move(bool on) { if (on == moving) return; moving = on; if (on) CompositionTarget.Rendering += Tick; else CompositionTarget.Rendering -= Tick; }     // listening makes WPF draw all the time, so only while something moves
    void Tick(object o, EventArgs e) {
        double now = Now, f = (now - fadeAt) / (fadeTo > 0 ? OpenMs : CloseMs), g = (now - flowAt) / FlowMs, m = (now - glideAt) / GlideMs;
        q = Mix(fadeFrom, fadeTo, fadeTo > 0 ? Soft(f) : Math.Clamp(f, 0, 1)); if (!Revealed && f >= 1) { Away(); return; }
        if (panel != panelTo) { panel = Mix(panelFrom, panelTo, Soft(g)); foreach (var c in Cards) c.Put(Mix(c.From, c.To, Soft(g))); }
        glass = Mix(glassFrom, glassTo, Soft(m)); Step(); if (f >= 1 && g >= 1 && m >= 1) Move(false);
    }
    /// Puts everything where the clock says it is.
    void Step() {
        Canvas.SetLeft(frame, glass.X - 1); Canvas.SetTop(frame, glass.Y - 1); frame.Width = glass.Width + 2; frame.Height = glass.Height + 2; byte a = (byte)Math.Round(255 * q);
        foreach (var c in Cards) if (c.Thumb != 0) { var r = c.Picture(); int L = Px(r.X), T = Px(r.Y); var p = new PROPS { Flags = 1 | 4 | 8, Alpha = a, Visible = 1, To = new() { L = L, T = T, R = L + Math.Max(1, Px(r.Width)), B = T + Math.Max(1, Px(r.Height)) } }; if (DwmUpdateThumbnailProperties(c.Thumb, ref p) != 0 && Win.IsWindow(c.H)) Failed++; }     // a window that was just closed is taken away by the next look
        SetLayeredWindowAttributes(Handle, 0, a, 2); Win.SetWindowPos(Handle, -1, Px1(panel.X), Px1(panel.Y + 10 * scale * (1 - q)), Px1(panel.Width), Px1(panel.Height), 0x10);
    }
    int Px(double d) => (int)Math.Round(d * scale); static int Px1(double d) => (int)Math.Round(d);
}
