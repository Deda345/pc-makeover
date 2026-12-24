namespace GlassDesk;

class ToastsCard { public readonly List<ToastsNote> Notes = []; public double Left; public ToastsNote Last => Notes[^1]; public string App => Last.App; }

/// Which cards are up and for how long. No windows and no clock of its own, so it can be checked.
class ToastsDeck {
    public const double Life = 6000, Grace = 2000; public const int Most = 4;
    public readonly List<ToastsCard> Up = [], Waiting = []; double last; public bool Held { get; private set; }
    /// Another message of an app that has a card joins that card.
    public ToastsCard Add(ToastsNote n, double now) {
        Tick(now, Held); var c = Up.Concat(Waiting).FirstOrDefault(x => x.App == n.App && n.App != ""); if (c != null) { c.Notes.Add(n); c.Left = Life; return c; }
        c = new() { Left = Life }; c.Notes.Add(n); if (Up.Count < Most) Up.Add(c); else { Waiting.Add(c); if (Waiting.Count > Most) Waiting.RemoveAt(0); } return c;     // in a flood the oldest waiting one is only in the list
    }
    /// Time passes. While the mouse is over a card all of them stay, so nothing moves away under it. True if a card went or came.
    public bool Tick(double now, bool held) {
        double d = Math.Max(0, now - last); last = now; if (Held && !held) foreach (var c in Up) c.Left = Math.Max(c.Left, Grace); bool still = Held && held; Held = held; if (still || held) return false;
        foreach (var c in Up) c.Left -= d; int gone = Up.RemoveAll(c => c.Left <= 0); Fill(); return gone > 0;
    }
    void Fill() { while (Up.Count < Most && Waiting.Count > 0) { Up.Add(Waiting[0]); Waiting.RemoveAt(0); } }
    public void Remove(ToastsCard c) { Up.Remove(c); Waiting.Remove(c); Fill(); }
    public void Clear() { Up.Clear(); Waiting.Clear(); Held = false; }
    /// The app took messages back, for example because they were read on the phone. True if a card changed.
    public bool Keep(HashSet<(uint, long)> there) { int n = 0; foreach (var c in Up.Concat(Waiting).ToList()) { int k = c.Notes.RemoveAll(x => !there.Contains(x.Key)); n += k; if (c.Notes.Count == 0) Remove(c); } return n > 0; }
}
