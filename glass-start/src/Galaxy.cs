using System.Windows;
using System.Windows.Media;
namespace GlassStart;

/// What the other screens show while the first one says the words: stars swirl in and become a galaxy. It answers the same moments of the sound:
/// a wave of light runs through it when the name lands, it is wound up and pulled into the middle with the words, and the hit throws the stars out.
partial class Curtain {
    record Star(double Far, double Turn, double Off, double Size, double Light, double Wait, Paint B);
    readonly bool side; readonly List<Star> stars = []; readonly List<Star> clouds = []; const double Lean = -.30, Flat = .40;
    static readonly Paint cloud = Radial(Color.FromArgb(120, 90, 140, 255), 0, Color.FromArgb(60, 70, 110, 240), .35, Color.FromArgb(18, 70, 90, 220), .7, Color.FromArgb(0, 60, 80, 200), 1);
    static readonly Paint rose = Radial(Color.FromArgb(150, 255, 110, 190), 0, Color.FromArgb(70, 200, 80, 220), .35, Color.FromArgb(16, 130, 70, 220), .7, Color.FromArgb(0, 90, 60, 200), 1);
    void Scatter() {
        var r = new Random(23); double Bell() => (r.NextDouble() + r.NextDouble() + r.NextDouble() - 1.5) / 1.5;
        for (int i = 0; i < 1100; i++) {
            bool core = i % 6 == 0; double far = core ? Math.Abs(Bell()) * .2 : .1 + .9 * Math.Pow(r.NextDouble(), .8), turn = core ? r.NextDouble() * 6.28 : i % 2 * Math.PI + far * 5.2 + Bell() * (.75 - .35 * far);
            stars.Add(new(far, turn, Bell() * .035, .9 + Math.Pow(r.NextDouble(), 5) * 3.4, .45 + r.NextDouble() * .55, r.NextDouble(), r.NextDouble() < .75 - far * 1.1 ? warmDust : r.NextDouble() < .25 ? white : iceDust));
        }
        const int n = 76; for (int i = 0; i < n; i++) { double far = .1 + .86 * i / n; clouds.Add(new(far, i % 2 * Math.PI + far * 5.2 + Bell() * .22, Bell() * .02, 55 + 60 * far + r.NextDouble() * 50, (.45 + r.NextDouble() * .55) * (1.15 - .75 * far), i / (double)n, i % 7 == 3 ? rose : cloud)); }
    }
    void Galaxy(Painter d, double cx, double cy, double u) {
        double size = w * .45, pull = InC(P(t, Pull - .1, Hit)), gone = 1 - P(t, Arrive - .5, Arrive + .7), show = OutQ(P(t, .1, 1.8)), land = Kick(t, Land, .2); if (gone <= 0) return;
        double ca = Math.Cos(Lean), sa = Math.Sin(Lean);
        (double x, double y, double o) Place(Star s, double at) {
            double e = OutQ(P(at, .1 + s.Wait * .5, 1.5 + s.Wait * .9)), q = InC(P(at, Pull - .1, Hit)), far = s.Far * (1 + 2.4 * (1 - e)) * (1 - q), a = s.Turn + at * .42 + (2.2 * q + 1.2 * (e - 1)) / (.4 + s.Far) + .10 * at * (1 - s.Far);
            if (at >= Hit) { far = OutQ(P(at, Hit, Hit + 2.2)) * (.12 + s.Wait * 1.25) + .012 * (at - Hit); a = s.Turn * 3; }
            double x = Math.Cos(a) * far * size, y = Math.Sin(a) * far * size * (at >= Hit ? .8 : Flat) + s.Off * size * (1 - q); return (cx + x * ca - y * sa, cy + x * sa + y * ca, e);
        }
        if (t < Hit) {
            Ball(d, warmBall, cx, cy, size * .75, size * .42, .7 * show * (1 - pull) + .4 * land);
            foreach (var c in clouds) { var (x, y, e) = Place(c, t); double s = c.Size * u * (1 - .8 * pull); Ball(d, c.B, x, y, s * 1.5, s, .62 * c.Light * e * show * (1 + .5 * land)); }
        }
        // The wave of light: one from the landing, a softer one with the sweep over the name.
        double Wave(double at, double far) => t < at ? 0 : Math.Exp(-Math.Pow((far - (t - at) * 1.5) / .1, 2)); double fast = P(t, Pull, Hit);
        for (int i = 0; i < stars.Count; i++) {
            var s = stars[i]; var (x, y, e) = Place(s, t); double lit = t < Hit ? Wave(Land, s.Far) + .6 * Wave(Sweep + .25, s.Far) : 0, o = (s.Light * (.75 + .25 * Math.Sin(t * 3 + s.Wait * 40)) + lit) * (t < Hit ? e : gone * (.35 + .65 * Math.Exp(-(t - Hit) * 1.4))), z = s.Size * u * (1 + .9 * lit);
            if (i % 3 == 0 && (t < Hit ? e < .98 || fast > 0 : t < Hit + .7)) { var (bx, by, _) = Place(s, t < Hit ? t - .05 : Math.Max(Hit, t - .045)); d.Line(s.B, o * .45, z * 1.3, new Point(bx, by), new Point(x, y)); }     // moving fast they draw lines
            Ball(d, s.B, x, y, z, z, o);
        }
        if (t < Hit) { double heart = (70 + 60 * land + 40 * pull) * u; Ball(d, glowBall, cx, cy, heart * 1.5, heart, show * (.8 + .2 * Math.Sin(t * 2.3))); Ball(d, streak, cx, cy, w * (.12 + .3 * land + .12 * pull) * show, (2 + 5 * land) * u, .5 * show + land); }
    }
    /// The goodbye, the other way round: the galaxy unfolds out of one point, the name sends its wave of light through it, then all the stars drain into the middle and the last one goes out.
    void GalaxyBye(Painter d, double cx, double cy, double u) {
        if (t < Shut) return; double size = w * .45, land = Kick(t, NameLand, .2), ca = Math.Cos(-Lean), sa = Math.Sin(-Lean), drain = InC(P(t, Out - .15, Dark)), show = OutQ(P(t, Shut, 1.5));
        (double x, double y, double e, double left) Place(Star s, double at) {
            double e = OutQ(P(at, Shut + s.Wait * .25, Shut + 1.1 + s.Wait * .5)), q = InC(P(at, Out - .15 + s.Far * .12, Dark - .1 + s.Far * .12)), far = s.Far * e * (1 - q), a = -s.Turn - at * .42 + (2.4 * (1 - e) - 3.4 * q) / (.4 + s.Far) - .10 * at * (1 - s.Far);
            double x = Math.Cos(a) * far * size, y = Math.Sin(a) * far * size * Flat + s.Off * size * e * (1 - q); return (cx + x * ca - y * sa, cy + x * sa + y * ca, e, 1 - q);
        }
        Ball(d, warmBall, cx, cy, size * .75, size * .42, .7 * show * (1 - drain) + .4 * land);
        foreach (var c in clouds) { var (x, y, e, left) = Place(c, t); double s = c.Size * u * (.25 + .75 * e) * (.2 + .8 * left); Ball(d, c.B, x, y, s * 1.5, s, .62 * c.Light * e * left * show * (1 + .5 * land)); }
        for (int i = 0; i < stars.Count; i++) {
            var s = stars[i]; var (x, y, e, left) = Place(s, t); if (left <= 0) continue; double lit = t < NameLand ? 0 : Math.Exp(-Math.Pow((s.Far - (t - NameLand) * 1.5) / .1, 2)), o = (s.Light * (.75 + .25 * Math.Sin(t * 3 + s.Wait * 40)) + lit) * Math.Min(1, e * 3) * Math.Min(1, left * 4), z = s.Size * u * (1 + .9 * lit);
            if (i % 3 == 0 && (e < .97 || left < 1)) { var (bx, by, _, _) = Place(s, Math.Max(Shut, t - .05)); d.Line(s.B, o * .45, z * 1.3, new Point(bx, by), new Point(x, y)); }
            Ball(d, s.B, x, y, z, z, o);
        }
        double last = 1 - P(t, Dark - .05, ByeEnd - .05), gulp = Math.Sin(Math.PI * P(t, Out, ByeEnd - .05)), heart = (70 + 60 * land + 50 * gulp) * u * (.3 + .7 * last); if (last <= 0) return;
        Ball(d, glowBall, cx, cy, heart * 1.5, heart, show * last); Ball(d, streak, cx, cy, w * (.12 + .3 * land + .1 * gulp) * show * last, (2 + 5 * land + 3 * gulp) * u, (.5 * show + land + .4 * gulp) * last);
        if (t > Out) Ball(d, white, cx, cy, 9 * u * gulp, 9 * u * gulp, last);
    }
}
