using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
namespace GlassDesk;

/// A thick round slider with its icon and percent inside. Showing a value never counts as moving it: only the mouse raises Moved and Tapped.
class QuickBar : FrameworkElement {
    static readonly Brush back = Glass.B("#24FFFFFF"), lit = Glass.B("#F0F4FAFF"), dull = Glass.B("#70F4FAFF"), dark = Glass.B("#FF16273F"); static readonly Brush over = Glass.B("#14FFFFFF");
    static readonly Typeface icons = new(Glass.Icons, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), words = new(Glass.Text, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    static readonly DependencyProperty Pos = DependencyProperty.Register("Pos", typeof(double), typeof(QuickBar), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public event Action<double> Moved; public event Action Tapped; public Func<double, string> Icon = _ => ""; public BitmapSource Picture; public string Label = ""; public double Notch = .02;
    double value; bool off, held, slid; double startX; DateTime touched;
    public QuickBar(string name) { Height = 44; Cursor = Cursors.Hand; Focusable = false; System.Windows.Automation.AutomationProperties.SetName(this, name); }
    public double Value => value;
    /// From outside: glides there. Ignored while a hand is on it, so it never pulls away from the mouse.
    public void Show(double v, bool muted, bool glide = true) {
        if (held || DateTime.UtcNow - touched < TimeSpan.FromMilliseconds(300)) return; v = Math.Clamp(v, 0, 1); if (v == value && muted == off) return; bool same = v == value; value = v; off = muted; InvalidateVisual();
        if (same) return; if (glide && IsVisible) BeginAnimation(Pos, Glass.Ease(v, 180)); else { BeginAnimation(Pos, null); SetValue(Pos, v); }
    }
    /// The hand moves it.
    public void Move(double v) { v = Math.Round(Math.Clamp(v, 0, 1), 2); touched = DateTime.UtcNow; BeginAnimation(Pos, null); SetValue(Pos, v); if (v == value) return; value = v; off = off && v == 0; InvalidateVisual(); Moved?.Invoke(v); }
    public void Tap() => Tapped?.Invoke();
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { held = true; slid = false; startX = e.GetPosition(this).X; CaptureMouse(); if (startX > 40 || Tapped == null) { slid = true; Move(startX / ActualWidth); } e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (!held) return; double x = e.GetPosition(this).X; if (!slid && Math.Abs(x - startX) > 4) slid = true; if (slid) Move(x / ActualWidth); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!held) return; bool tap = !slid; held = false; ReleaseMouseCapture(); if (tap) Tap(); e.Handled = true; }
    protected override void OnLostMouseCapture(MouseEventArgs e) => held = false;
    protected override void OnMouseWheel(MouseWheelEventArgs e) { Move(value + Notch * e.Delta / 120.0); e.Handled = true; }
    protected override void OnMouseEnter(MouseEventArgs e) => InvalidateVisual(); protected override void OnMouseLeave(MouseEventArgs e) => InvalidateVisual();
    protected override void OnRender(DrawingContext d) {
        double w = ActualWidth, h = ActualHeight, x = w * (double)GetValue(Pos); if (w < 1) return; var all = new Rect(0, 0, w, h); double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        FormattedText T(string s, Typeface f, double size, Brush b) => new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, f, size, b, dpi);
        void Ink(Brush b, Brush soft) {
            double left = h / 2 - 9; if (Picture != null) d.DrawImage(Picture, new Rect(left - 1, h / 2 - 10, 20, 20)); else { var i = T(Icon(off ? -1 : value), icons, 18, b); d.DrawText(i, new Point(left, (h - i.Height) / 2)); }
            var p = T(off ? "Muted" : Math.Round(value * 100) + "%", words, 13, b); d.DrawText(p, new Point(w - p.Width - 16, (h - p.Height) / 2));
            if (Label != "") { var l = T(Label, words, 13, b); l.MaxTextWidth = Math.Max(10, w - p.Width - left - 56); l.MaxLineCount = 1; l.Trimming = TextTrimming.CharacterEllipsis; d.DrawText(l, new Point(left + 30, (h - l.Height) / 2)); }
        }
        var round = new RectangleGeometry(all, h / 2, h / 2); round.Freeze(); d.PushClip(round); d.DrawRectangle(back, null, all); if (IsMouseOver) d.DrawRectangle(over, null, all); d.DrawRectangle(off ? dull : lit, null, new Rect(0, 0, x, h));
        d.PushClip(new RectangleGeometry(new Rect(x, 0, Math.Max(0, w - x), h))); Ink(Glass.White, Glass.Soft); d.Pop(); d.PushClip(new RectangleGeometry(new Rect(0, 0, x, h))); Ink(dark, dark); d.Pop(); d.Pop();      // text turns dark exactly where the light part reaches it
    }
}

/// Buttons and rows in the look of the panel.
static class QuickUi {
    public static readonly Brush Ink = Glass.B("#FF16273F"), InkSoft = Glass.B("#B016273F"), Tile = Glass.B("#1FFFFFFF"), Blue = Glass.B("#FF2C7BE0"), Veil = Glass.B("#18FFFFFF"); static readonly Dictionary<double, ControlTemplate> looks = [];
    /// Like Glass.Plain, but the light under the mouse lies on top of the colour, so a lit button stays lit.
    public static Button Push(UIElement content, double radius, Brush bg, string name, Action act) {
        if (!looks.TryGetValue(radius, out var t)) {
            var g = new FrameworkElementFactory(typeof(Grid)); var b = new FrameworkElementFactory(typeof(Border)); b.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius)); b.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var o = new FrameworkElementFactory(typeof(Border), "over"); o.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius)); o.SetValue(Border.BackgroundProperty, Veil); o.SetValue(UIElement.OpacityProperty, 0.0); g.AppendChild(b); g.AppendChild(o); g.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            t = new ControlTemplate(typeof(Button)) { VisualTree = g }; var h = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true }; h.Setters.Add(new Setter(UIElement.OpacityProperty, 1.0, "over")); t.Triggers.Add(h); looks[radius] = t;
        }
        var x = new Button { Template = t, Content = content, Background = bg, Focusable = false, Cursor = Cursors.Hand }; System.Windows.Automation.AutomationProperties.SetName(x, name); x.Click += (_, _) => act(); return x;
    }
    public static Button Round(string glyph, double size, string name, Action act, Brush bg = null) { var b = Push(Glass.Glyph(glyph, size * .38), size / 2, bg ?? Tile, name, act); b.Width = b.Height = size; return b; }
    public static Button Text(string t, Action act, Brush bg = null, Brush ink = null) { var b = Push(new Border { Padding = new Thickness(14, 7, 14, 8), Child = Glass.Words(t, 13, true, ink) }, 16, bg ?? Tile, t, act); b.HorizontalAlignment = HorizontalAlignment.Left; return b; }
    /// One line of a list: icon, name, small text below, something at the right end.
    public static FrameworkElement Row(string glyph, string name, string sub, UIElement end, bool lit, Action act) {
        var d = new DockPanel { Margin = new Thickness(10, 7, 12, 7) }; var i = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Background = lit ? Blue : Tile, Child = Glass.Glyph(glyph, 16), Margin = new Thickness(0, 0, 12, 0) }; d.Children.Add(i);
        if (end != null) { DockPanel.SetDock(end, Dock.Right); d.Children.Add(end); } var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; s.Children.Add(Glass.Words(name, 14, lit)); if (sub != "") s.Children.Add(Glass.Words(sub, 12, false, Glass.Soft)); d.Children.Add(s);
        var back = lit ? Veil : Brushes.Transparent; FrameworkElement r = act == null ? new Border { CornerRadius = new CornerRadius(16), Child = d, Background = back } : Push(d, 16, back, name, act); r.Margin = new Thickness(0, 0, 0, 3); return r;
    }
}

/// A big tile that lights up when its thing is on. Wide with an own small button for more, or small with the name below the icon.
class QuickTile : Grid {
    static readonly Color cold = Color.FromArgb(0x1F, 255, 255, 255), warm = Color.FromArgb(0xF0, 0xF4, 0xFA, 0xFF);
    readonly SolidColorBrush face = new(cold); readonly TextBlock icon, name, sub, arrow; readonly Border dot; readonly bool wide; public readonly Button Main, More; bool lit; string said;
    public QuickTile(string glyph, string title, bool wide, Action act, Action more = null) {
        this.wide = wide; Height = wide ? 64 : 68; icon = Glass.Glyph(glyph, wide ? 17 : 19); name = Glass.Words(title, wide ? 13.5 : 12, true); sub = Glass.Words("", 12, false, Glass.Soft); said = title;
        if (wide) {
            dot = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(19), Background = QuickUi.Tile, Child = icon, Margin = new Thickness(12, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            var d = new DockPanel { Children = { dot, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, more == null ? 8 : 32, 0), Children = { name, sub } } } }; Children.Add(Main = QuickUi.Push(d, 20, face, title, act));
            if (more != null) { arrow = Glass.Glyph("\uE76C", 11); More = QuickUi.Push(arrow, 14, Brushes.Transparent, "More about " + title, more); More.Width = 28; More.Height = 44; More.HorizontalAlignment = HorizontalAlignment.Right; More.Margin = new Thickness(0, 0, 6, 0); Children.Add(More); }
        } else { icon.Margin = new Thickness(0, 0, 0, 7); name.HorizontalAlignment = HorizontalAlignment.Center; Children.Add(Main = QuickUi.Push(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { icon, name } }, 20, face, title, act)); }
    }
    /// A small sign in the corner: this one opens the settings of Windows instead of switching.
    public QuickTile Away() { var g = Glass.Glyph("\uE8A7", 10); g.HorizontalAlignment = HorizontalAlignment.Right; g.VerticalAlignment = VerticalAlignment.Top; g.Margin = new Thickness(0, 10, 11, 0); g.Opacity = .75; g.IsHitTestVisible = false; Children.Add(g); return this; }
    public bool Lit => lit; public string Sub => sub.Text; public string Title => name.Text;
    public void Set(bool on, string text, string title = null, string glyph = null) {
        sub.Text = text; if (title != null) name.Text = said = title; if (glyph != null) icon.Text = glyph; System.Windows.Automation.AutomationProperties.SetName(Main, text == "" ? said : said + ", " + text); if (on == lit) return; lit = on;
        var to = on ? warm : cold; if (IsVisible) face.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(to, TimeSpan.FromMilliseconds(160))); else { face.BeginAnimation(SolidColorBrush.ColorProperty, null); face.Color = to; }
        name.Foreground = on ? QuickUi.Ink : Glass.White; sub.Foreground = on ? QuickUi.InkSoft : Glass.Soft; if (arrow != null) arrow.Foreground = on ? QuickUi.Ink : Glass.White; if (wide) dot.Background = on ? QuickUi.Blue : QuickUi.Tile; else icon.Foreground = on ? QuickUi.Ink : Glass.White;
        foreach (var c in Children.OfType<TextBlock>()) c.Foreground = on ? QuickUi.Ink : Glass.White;
    }
}
