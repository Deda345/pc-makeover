using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
namespace GlassStart;

/// The whole intro on one screen. The words are only on the screen where the dot stops, the others show Galaxy.cs meanwhile. Everything depends only on the time, so any moment can be drawn on its own and the sound can be made to match.
/// 0.2 "Welcome," forms   1.9 the name rises from the bottom and lands at 2.65   2.95 light sweeps across   3.9 pulled into the middle
/// 4.35 hit: the words are gone   4.75 the dot flies in and arrives at 6.85   7.0 and 7.3 heartbeats   7.6 it opens over all screens. sound.py uses the same times.
partial class Curtain {
    public const double Rise = 1.9, Land = 2.65, Sweep = 2.95, SweepEnd = 3.75, Pull = 3.9, Hit = 4.35, Fly = 4.75, Arrive = 6.85, Beat1 = 7.0, Beat2 = 7.3, Open = 7.6, End = 9.0;
    record Letter(Pic Sharp, Pic Glow, double X, double Scale, double Delay, bool Second);
    static readonly Paint warmDust = new(new SolidColorBrush(Color.FromRgb(255, 214, 160))), iceDust = new(new SolidColorBrush(Color.FromRgb(150, 205, 255)));
    record Dust(double X, double Y, double Z, double Size, double Phase, Paint B);
    record Spark(double Born, Vector Go, double Life, double Size, Paint B);
    readonly Flight way; readonly double ox, oy, k; readonly List<Spark> sparks = []; static readonly Paint white = new(Brushes.White);
    readonly double w, h; readonly List<Letter> letters = []; readonly List<Dust> dust = []; double t;
    static readonly Color Ice = Color.FromRgb(150, 205, 255), Warm = Color.FromRgb(255, 214, 160);
    static readonly Paint glowBall = Radial(Colors.White, .0, Ice, .18, Color.FromArgb(60, 110, 170, 255), .45, Color.FromArgb(0, 80, 140, 255), 1);
    static readonly Paint warmBall = Radial(Color.FromArgb(200, 255, 240, 220), 0, Color.FromArgb(90, 255, 200, 140), .3, Color.FromArgb(26, 255, 160, 90), .6, Color.FromArgb(0, 255, 140, 70), 1);
    static readonly Paint streak = Streak();
    static Paint Radial(Color a, double p, Color b, double q, Color c, double r, Color d, double s) { var x = new RadialGradientBrush(new GradientStopCollection { new(a, p), new(b, q), new(c, r), new(d, s) }); return new Paint(x); }
    static Paint Streak() { var x = new RadialGradientBrush(new GradientStopCollection { new(Color.FromArgb(255, 235, 246, 255), 0), new(Color.FromArgb(170, 150, 205, 255), .12), new(Color.FromArgb(50, 90, 150, 255), .45), new(Color.FromArgb(0, 60, 120, 255), 1) }); return new Paint(x); }

    public Curtain(double w, double h, string text, Flight way, Native.RECT on) {
        this.way = way; ox = on.L; oy = on.T; k = w / (on.R - on.L); var rs = new Random(5);
        for (int i = 0; i < 110; i++) { double a = rs.NextDouble() * 6.28, v = 30 + rs.NextDouble() * 190; sparks.Add(new Spark(Fly + (Arrive - Fly) * Math.Pow(i / 110.0, .9), new Vector(Math.Cos(a) * v, Math.Sin(a) * v), .35 + rs.NextDouble() * .6, 1.1 + rs.NextDouble() * 2.2, rs.NextDouble() < .4 ? warmDust : iceDust)); }
        this.w = w; this.h = h; var parts = text.Split('|'); var r = new Random(11);
        Line(parts[0], parts.Length > 1 ? h / 15 : h / 9, false, r); if (parts.Length > 1) Line(parts[1], h / 5, true, r);
        for (int i = 0; i < 150; i++) { var warm = r.NextDouble() < .35; var b = warm ? warmDust : iceDust; dust.Add(new Dust((r.NextDouble() - .5) * w * 1.1, (r.NextDouble() - .5) * h * 1.1, .3 + r.NextDouble() * .7, h / 1080 * (.8 + r.NextDouble() * 1.9), r.NextDouble() * 6.28, b)); }
        side = way.Stop.X < on.L || way.Stop.X >= on.R; if (side) Scatter();     // only the screen where the dot stops says the words
        At(0);
    }
    /// Letters keep the spacing the font was designed with, so words stay together.
    void Line(string text, double size, bool second, Random r) {
        var face = new Typeface(new FontFamily(new Uri("file:///" + Library.Home.Replace('\\', '/') + "/fonts/"), "./#Cinzel Intro, Times New Roman"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        FormattedText F(string x) => new(x, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Brushes.White, 1);
        double full = F(text).WidthIncludingTrailingWhitespace, fit = Math.Min(1, w * .84 / full);
        for (int i = 0; i < text.Length; i++) {
            if (text[i] == ' ') continue; var f = F(text[i].ToString()); double x = (F(text[..(i + 1)]).WidthIncludingTrailingWhitespace - f.WidthIncludingTrailingWhitespace / 2 - full / 2) * fit, far = Math.Abs(x) / (full * fit / 2);
            letters.Add(new Letter(Made(text[i], size, 0, f), Made(text[i], size, size * .3, f), x, fit, second ? far * .22 + r.NextDouble() * .05 : (x / (full * fit) + .5) * .45, second));
        }
    }
    /// Every letter is drawn once and kept, so the second screen and the next time are ready at once.
    static readonly Dictionary<(char, double, double), Pic> made = []; static Pic Made(char c, double size, double blur, FormattedText f) => made.TryGetValue((c, size, blur), out var p) ? p : made[(c, size, blur)] = Draw(f, blur);
    const double Pad = 90;
    static Pic Draw(FormattedText f, double blur) {
        var v = new DrawingVisual(); using (var d = v.RenderOpen()) d.DrawText(f, new Point(Pad, Pad)); if (blur > 0) v.Effect = new BlurEffect { Radius = blur, RenderingBias = RenderingBias.Performance };
        var host = new ContainerVisual(); host.Children.Add(v); var b = new RenderTargetBitmap((int)(f.WidthIncludingTrailingWhitespace + Pad * 2 + 1), (int)(f.Height + Pad * 2 + 1), 96, 96, PixelFormats.Pbgra32); b.Render(host); b.Freeze(); return new Pic(b);
    }

    static double P(double t, double a, double b) => Math.Clamp((t - a) / (b - a), 0, 1);
    static double OutQ(double x) => 1 - Math.Pow(1 - x, 4); static double InC(double x) => x * x * x;
    static double InOut(double x) => x < .5 ? 8 * x * x * x * x : 1 - Math.Pow(-2 * x + 2, 4) / 2;
    static double Kick(double t, double at, double fall) => t < at ? 0 : Math.Exp(-(t - at) / fall) * Math.Min(1, (t - at) / .02);
    public void At(double time) { t = time; }
    static void Ball(Painter d, Paint b, double x, double y, double rx, double ry, double o) { if (o <= .003 || rx <= 0) return; d.Oval(b, o, x, y, rx, ry); }
    Point Here(Point g) => new((g.X - ox) * k, (g.Y - oy) * k);

    public static string Test = "";
    /// Draws this screen into the big window. L and T: the corner of all screens together.
    public void Draw(Painter d, int L, int T) { d.On(ox - L, oy - T, w / k, h / k, 1 / k); if (Test == "empty") d.Night(w, h, new Point(), 0); else Paint(d); d.Off(); }
    void Paint(Painter d) {
        double cx = w / 2, cy = h / 2, u = h / 1080, full = way.Reach * k; var stop = Here(way.Stop); double tx = stop.X, ty = stop.Y;
        double small = 9 * u, beat = Kick(t, Beat1, .11) + 1.25 * Kick(t, Beat2, .12), squeeze = 1 - .55 * InOut(P(t, Beat2 + .12, Open));
        double open = InOut(P(t, Open, End - .08)), dot = (t < Arrive ? 0 : small * (1 + beat * .9 + 1.4 * Kick(t, Arrive, .1)) * squeeze), r = open > 0 ? dot + (full - dot) * open : 0;

        // Black with the opening in it.
        d.Night(w, h, stop, r);
        // The impact shakes the picture a little.
        double shake = 9 * u * (Kick(t, Hit, .13) + .35 * Kick(t, Arrive, .1) + .55 * Kick(t, Open + .25, .2) + .5 * Kick(t, Land, .12)); d.Shift(Math.Sin(t * 97) * shake, Math.Cos(t * 83) * shake);

        double pull = InC(P(t, Pull, Hit)), show = OutQ(P(t, .1, 1.6));
        if (side) Galaxy(d, cx, cy, u); else Ball(d, warmBall, cx, cy + h * .02, w * .42, h * .26, .32 * show * (1 - P(t, Pull, Hit)) * (.9 + .1 * Math.Sin(t * 2.1)));

        // Dust drifts, is pulled into the middle, then thrown out again.
        double burst = OutQ(P(t, Hit, Hit + 1.5)), fade = 1 - P(t, Hit + .4, Hit + 1.4);
        foreach (var p in dust) {
            double x = p.X + Math.Sin(t * .5 + p.Phase) * 26 * u * p.Z + t * 9 * u * p.Z, y = p.Y + Math.Cos(t * .4 + p.Phase) * 18 * u * p.Z - t * 14 * u * p.Z, o = show * p.Z * (.45 + .4 * Math.Sin(t * 2.6 + p.Phase)), s = p.Size;
            if (t < Hit) { double q = InC(P(t, Pull - .25 * p.Z, Hit)); double a = q * 1.3, c = Math.Cos(a), n = Math.Sin(a); (x, y) = ((x * c - y * n) * (1 - q), (x * n + y * c) * (1 - q)); o += q * .6; }
            else { double dist = burst * (.18 + p.Z * .5) * w * .6, a = p.Phase * 3; (x, y) = (Math.Cos(a) * dist, Math.Sin(a) * dist * .8); o = fade * p.Z; s *= 1.25; }
            if (t < Open) Ball(d, p.B, cx + x, cy + y, s, s, o);
        }

        // "Welcome," comes out of the light, then makes room. The name shoots up from the bottom with a trail and lands.
        double sw = P(t, Sweep, SweepEnd), so = Math.Sin(sw * Math.PI), fx = (sw * 1.3 - .65) * w, room = InOut(P(t, Rise + .1, Land + .1)), land = Kick(t, Land, .2);
        if (t < Hit && !side) foreach (var l in letters) {
            double q = l.Second ? P(t, Rise + l.Delay, Land + l.Delay * .35) : P(t, .2 + l.Delay, .85 + l.Delay), e = OutQ(q); if (q <= 0) continue;
            double sweep = l.Second ? Math.Exp(-Math.Pow((l.X - fx) / (w * .07), 2)) : 0, drift = 1 + .03 * P(t, l.Second ? Land : .2, Pull), grow = l.Second ? 1 + .04 * land : 1 + .5 * (1 - e);
            double y = l.Second ? (h * .62) * (1 - e) + h * .035 : -h * .135 * room, x = l.X * drift * (l.Second ? 1 + .12 * (1 - e) : 1 + .15 * (1 - e)), dim = l.Second ? 1 : 1 - .25 * room;
            x *= 1 - pull; y *= 1 - pull; double sx = grow * (1 + 1.3 * pull) * (1 - .93 * pull), sy = grow * (1 - .97 * pull);
            void Pic(Pic b, double o, double k, double dy = 0, double tall = 1) { if (o <= .003) return; double bw = b.W * l.Scale * sx * k, bh = b.H * l.Scale * sy * k * tall; d.Image(b, o, new Rect(cx + x - bw / 2, cy + y + dy - bh / 2, bw, bh)); }
            if (l.Second && q < 1) for (int g = 1; g <= 5; g++) { double back = P(t - g * .028, Rise + l.Delay, Land + l.Delay * .35); Pic(l.Glow, .34 * (1 - g * .16) * (1 - e * .6), 1, h * .62 * (OutQ(q) - OutQ(back)), 1 + g * .25); }
            Pic(l.Glow, ((1 - e) * q * 2.4 + .34 + .9 * sweep + (l.Second ? .9 * land : 0)) * dim + pull, 1 + .1 * sweep); Pic(l.Sharp, Math.Min(1, q * (l.Second ? 3 : 1.4)) * dim, 1); if (sweep > .05) Pic(l.Glow, sweep * .9, 1);
        }
        // The landing: a floor of light under the word and sparks of dust.
        if (!side) {
        Ball(d, streak, cx, cy + h * .115, w * (.2 + .28 * OutQ(P(t, Land, Land + .5))), (2 + 6 * land) * u, land + .25 * P(t, Land, Land + .1) * (1 - P(t, Pull, Hit - .1)));
        Ball(d, warmBall, cx, cy + h * .06, w * .5, h * .3, land * .7); Ball(d, glowBall, cx, h * 1.02, w * .45, h * .3, .55 * Math.Sin(Math.PI * P(t, Rise - .1, Land + .1)));
        // Lens flare: a sweep across the title, then a flash on the hit and on the opening.
        Ball(d, streak, cx + fx, cy + h * .035, w * .34, 3.2 * u, so * .8); Ball(d, glowBall, cx + fx, cy + h * .035, 70 * u, 70 * u, so * .45);
        }
        double flash = Kick(t, Hit, .16), glint = .55 * Kick(t, Arrive, .16) + .3 * beat + 1.1 * Kick(t, Open + .05, .22);
        void Flash(double x, double y, double f) { Ball(d, streak, x, y, w * (.25 + .45 * Math.Min(1, f)), (3 + 9 * f) * u, f); if (open <= .1) Ball(d, glowBall, x, y, (120 + 520 * Math.Min(1.2, f)) * u, (120 + 520 * Math.Min(1.2, f)) * u, f * .8); }
        if (!side) Flash(cx, cy, flash); else { Ball(d, streak, cx, cy, w * .6 * Math.Min(1, flash * 1.4), (3 + 7 * flash) * u, flash); Ball(d, warmBall, cx, cy, (500 + 500 * (1 - flash)) * u, (300 + 300 * (1 - flash)) * u, flash * 1.2); Ball(d, white, cx, cy, 26 * u * flash, 26 * u * flash, flash); }
        Flash(tx, ty, glint);

        // The flight: a white-hot dot with a tail of light and sparks. Each screen draws the part that is over it, so it crosses from one to the other in one piece.
        if (t > Fly && t < Arrive + 1.2) {
            foreach (var p in sparks) { double a = t - p.Born; if (a < 0 || a > p.Life) continue; double q = 1 - a / p.Life, slow = (1 - Math.Exp(-a * 3)) / 3; var g = Here(way.At(p.Born)); Ball(d, p.B, g.X + p.Go.X * slow * u, g.Y + (p.Go.Y * slow + 90 * a * a) * u, p.Size * u * (.5 + q * .5), p.Size * u * (.5 + q * .5), q); }
            const int bits = 34; const double tail = .34; var from = Here(way.At(t));
            for (int i = 1; i <= bits; i++) {
                var to = Here(way.At(t - tail * i / bits)); double q = 1 - (double)i / bits; if ((to - from).Length < .2) { from = to; continue; }
                void Stroke(Paint c, double thick, double o) { d.Line(c, o, thick * u, from, to); }
                Stroke(iceDust, 30 * q * q, .05 + .07 * q); Stroke(iceDust, 13 * q, .22 * q); Stroke(white, 6.5 * q, .85 * q * q); from = to;
            }
            if (t < Arrive) { var g = Here(way.At(t)); double wink = 1 + .12 * Math.Sin(t * 41); Ball(d, glowBall, g.X, g.Y, 150 * u * wink, 150 * u * wink, .55); Ball(d, streak, g.X, g.Y, 260 * u, 3 * u, .6); Ball(d, white, g.X, g.Y, small, small, 1); }
        }

        // Shock rings from the hit, the heartbeats and the opening.
        void Ring(double at, double len, double reach, double thick, double o, double x, double y) { double q = P(t, at, at + len); if (q <= 0 || q >= 1) return; double rr = OutQ(q) * reach * w; if (rr < r) return; d.Circle(iceDust, o * (1 - q), thick * u * (1 - q) + .5, x, y, rr); }
        if (!side) Ring(Hit, .9, .5, 6, .6, cx, cy); Ring(Arrive, .8, .2, 5, .7, tx, ty); Ring(Beat1, .7, .14, 3, .5, tx, ty); Ring(Beat2, .8, .2, 4, .6, tx, ty); Ring(Open + .3, .9, 1.5, 9, .5, tx, ty);

        // The dot, then the glowing edge around the opening.
        if (dot > 0 && open < .02) { Ball(d, glowBall, tx, ty, dot * 6.5, dot * 6.5, .75); d.Oval(white, 1, tx, ty, dot, dot); }
        if (r > 0 && open < 1) {
            double left = Math.Pow(1 - open, .7), band = (26 + 150 * Math.Sin(Math.PI * Math.Min(1, open * 1.15))) * u, R = r + band, q = r / R;
            byte A(double a) => (byte)(a * left); d.Edge([(Math.Max(0, q - .012), Color.FromArgb(0, 255, 255, 255)), (q, Color.FromArgb(A(255), 255, 255, 255)), (q + (1 - q) * .12, Color.FromArgb(A(190), 160, 212, 255)), (q + (1 - q) * .45, Color.FromArgb(A(60), 90, 150, 255)), (1, Color.FromArgb(0, 60, 110, 255))], stop, R);
            Ball(d, white, tx, ty, r, r, .95 * (1 - P(open, 0, .1)));
        }
    }
}
