using System.Windows;
namespace GlassStart;

/// The way of the dot over all screens together, in screen pixels: in at the top right corner of the right screen, one loop, across, and to a stop in the middle of the left screen.
class Flight {
    const int N = 900; readonly Point[] way = new Point[N + 1]; public readonly Point Stop; public readonly double Reach; readonly Native.RECT[] all;
    public Flight(IReadOnlyList<Native.RECT> screens) {
        all = [.. screens.OrderBy(r => r.L)]; var a = all[0]; var b = all[^1]; double bw = b.R - b.L, bh = b.B - b.T, r = bh * .25;
        Stop = new Point((a.L + a.R) / 2.0, (a.T + a.B) / 2.0); var start = new Point(b.R + 50, b.T - 50); var c = new Point(b.L + bw * .47, b.T + bh * .5); var low = new Point(c.X, c.Y + r);
        var raw = new List<Point>();
        for (int i = 0; i < 300; i++) raw.Add(Bend(start, start + new Vector(-bw * .16, bh * .62), low + new Vector(bw * .24, 0), low, i / 300.0));
        for (int i = 0; i < 400; i++) { double w = Math.PI / 2 + i / 400.0 * 2 * Math.PI; raw.Add(new Point(c.X + r * Math.Cos(w), c.Y + r * Math.Sin(w))); }     // left along the bottom, up, over the top and down again
        double far = low.X - Stop.X; for (int i = 0; i <= 500; i++) raw.Add(Bend(low, low + new Vector(-far * .42, 0), Stop + new Vector(far * .30, -bh * .42), Stop, i / 500.0));
        var sum = new double[raw.Count]; for (int i = 1; i < raw.Count; i++) sum[i] = sum[i - 1] + (raw[i] - raw[i - 1]).Length;
        for (int i = 0, k = 0; i <= N; i++) { double want = sum[^1] * i / N; while (k < raw.Count - 2 && sum[k + 1] < want) k++; double q = (want - sum[k]) / Math.Max(1e-9, sum[k + 1] - sum[k]); way[i] = raw[k] + (raw[k + 1] - raw[k]) * Math.Clamp(q, 0, 1); }
        Reach = all.SelectMany(s => new[] { new Point(s.L, s.T), new Point(s.R, s.T), new Point(s.L, s.B), new Point(s.R, s.B) }).Max(p => (p - Stop).Length) + 4;
    }
    static Point Bend(Point a, Point b, Point c, Point d, double t) { double u = 1 - t; return new Point(u * u * u * a.X + 3 * u * u * t * b.X + 3 * u * t * t * c.X + t * t * t * d.X, u * u * u * a.Y + 3 * u * u * t * b.Y + 3 * u * t * t * c.Y + t * t * t * d.Y); }
    /// Where the dot is at a time. Even speed first, then it brakes softly into the middle.
    public static double Along(double t) { double q = Math.Clamp((t - Curtain.Fly) / (Curtain.Arrive - Curtain.Fly), 0, 1); const double k = .62, v = 1 / (k + (1 - k) / 2.6); return q < k ? q * v : k * v + (1 - k) * v / 2.6 * (1 - Math.Pow(1 - (q - k) / (1 - k), 2.6)); }
    public Point At(double t) { double x = Along(t) * N; int i = Math.Min(N - 1, (int)x); return way[i] + (way[i + 1] - way[i]) * (x - i); }
}
