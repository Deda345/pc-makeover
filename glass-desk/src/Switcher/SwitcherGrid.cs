using System.Windows;
namespace GlassDesk;

/// Where the cards go. Every preview has the same height and the width its window needs. Works for any count: the previews get smaller until all fit.
static class SwitcherGrid {
    public const double Edge = 20, Gap = 8, Pad = 10, Head = 38;     // glass around everything, between cards, around a preview, icon and title above it
    public static double Shape(double aspect) => Math.Clamp(double.IsFinite(aspect) && aspect > 0 ? aspect : 1.6, .7, 2.4);
    public static (Rect[] cards, Size panel, double tall) Fit(IReadOnlyList<double> aspects, double maxW, double maxH) {
        double inW = maxW - 2 * Edge, inH = maxH - 2 * Edge, tall = Math.Round(Math.Clamp(maxH * .34, 60, 340)); double[] w = []; List<int> rows = [];
        for (; tall >= 24; tall -= 2) {
            w = [.. aspects.Select(a => Math.Max(Math.Round(Shape(a) * tall), 100) + 2 * Pad)]; if (w.Any(x => x > inW)) continue;
            rows = Break(w, inW); if (rows.Count * (tall + Head + Pad + Gap) - Gap <= inH) break;
        }
        // The same number of rows, but as even as possible: no single card left alone in the last one.
        double lo = w.DefaultIfEmpty(0).Max(), hi = inW; while (hi - lo > 1) { double mid = (lo + hi) / 2; if (Break(w, mid).Count <= rows.Count) hi = mid; else lo = mid; } rows = Break(w, hi);
        var cards = new Rect[w.Length]; double high = tall + Head + Pad, wide = 0; int k = 0; foreach (int n in rows) { wide = Math.Max(wide, w.Skip(k).Take(n).Sum() + (n - 1) * Gap); k += n; }
        k = 0; double y = Edge; foreach (int n in rows) { double x = Edge + Math.Round((wide - w.Skip(k).Take(n).Sum() - (n - 1) * Gap) / 2); for (int i = 0; i < n; i++, k++) { cards[k] = new Rect(x, y, w[k], high); x += w[k] + Gap; } y += high + Gap; }
        return (cards, new Size(wide + 2 * Edge, y - Gap + Edge), tall);
    }
    static List<int> Break(double[] w, double max) { var rows = new List<int>(); double x = 0; foreach (var c in w) { if (rows.Count == 0 || x + c > max) { rows.Add(0); x = 0; } rows[^1]++; x += c + Gap; } return rows; }
    /// The card in the next row up or down that is closest to straight above or below.
    public static int Row(IReadOnlyList<Rect> c, int at, bool down) {
        double Mid(Rect r) => r.X + r.Width / 2; var y = c.Where(r => down ? r.Y > c[at].Y + 1 : r.Y < c[at].Y - 1).Select(r => r.Y).DefaultIfEmpty(-1).Aggregate((a, b) => down == a < b ? a : b); if (y < 0) return at;
        return Enumerable.Range(0, c.Count).Where(i => c[i].Y == y).MinBy(i => Math.Abs(Mid(c[i]) - Mid(c[at])));
    }
}
