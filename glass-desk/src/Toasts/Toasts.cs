using System.Windows;
using System.Windows.Threading;
namespace GlassDesk;

/// Glass notifications: cards at the top right and a list with a calendar. Windows' own popups are switched off per app while this runs.
partial class Toasts : IModule {
    public string Name => "Toasts";
    ToastsSource source; ToastsHush hush; ToastsCards cards; ToastsPanel panel; List<ToastsNote> notes = []; readonly HashSet<(uint, long)> gone = []; DateTimeOffset seen; Dispatcher ui; bool keptN;

    public void Start() {
        ui = Dispatcher.CurrentDispatcher; var m = Settings.Get<ToastsMemory>("Toasts"); seen = m.Seen == default ? DateTimeOffset.Now : m.Seen; m.Seen = seen; Settings.Set("Toasts", m);     // also writes the exceptions down, so they can be edited
        if (!ToastsSource.Allowed()) { Log.Note("Toasts: Windows does not allow reading notifications (Settings, Privacy, Notifications). Its own popups stay."); PutBack(); return; }
        cards = new() { Opened = c => { Open(c.Last, c.Notes); cards.Remove(c); }, Dismissed = c => { Clear([.. c.Notes]); } }; cards.Warm();
        panel = new(true) { Gone = Seen }; panel.List.Cleared = Clear; panel.List.Opened = n => { panel.Shut(); Open(n, [n]); }; panel.List.Silenced = Hub.SetQuiet; panel.List.Quiet(Settings.P.Quiet, false); panel.Warm();
        Hub.Quiet += Silence; Hub.ToggleHistory = Toggle; Keys.Listen(Ear); source = new(ui, News, Broken); source.Start();
    }
    /// Also right when Start never ran: then it repairs what a crash left behind.
    public void Stop() {
        source?.Stop(); source = null; Keys.Unlisten(Ear); Hub.Quiet -= Silence; if (Hub.ToggleHistory == Toggle) Hub.ToggleHistory = null;
        try { PutBack(); } finally { cards?.Close(); panel?.Close(); cards = null; panel = null; notes = []; Hub.SetUnread(0); }
    }
    void PutBack() { if (Program.Testing) return; (hush ?? new(ToastsBanners.Real, Settings.Get<ToastsMemory>("Toasts").LeaveAlone)).End(); hush = null; }
    void Broken() { if (source == null) return; PutBack(); }      // without the list no cards: Windows must show its own popups again

    void News(ToastsNews n) {
        if (source == null) return; var there = n.All.Select(x => x.Key).ToHashSet(); gone.IntersectWith(there); notes = [.. n.All.Where(x => !gone.Contains(x.Key))];
        if (n.First) { hush = new(ToastsBanners.Real, Settings.Get<ToastsMemory>("Toasts").LeaveAlone); hush.Begin(n.Apps); }
        cards.Keep(there); if (n.Fresh.Any(hush.Covers) && !Settings.P.Quiet && !panel.Showing && !Win.FullscreenApp()) foreach (var x in n.Fresh.Where(hush.Covers)) cards.Add(x);
        hush.Look(n.Apps, DateTimeOffset.Now); Changed();
    }
    void Changed() { Hub.SetUnread(panel.Showing ? 0 : notes.Count(x => x.At > seen)); if (panel.Showing) panel.List.Draw(notes); }
    void Clear(List<ToastsNote> l) {
        if (source == null) return; source.Remove(l); foreach (var n in l) gone.Add(n.Key); notes = [.. notes.Where(n => !gone.Contains(n.Key))]; foreach (var c in cards.Deck.Up.Concat(cards.Deck.Waiting).Where(c => c.Notes.All(n => gone.Contains(n.Key))).ToList()) cards.Remove(c); Changed();
    }
    void Open(ToastsNote n, List<ToastsNote> all) { ToastsApps.Open(n.App); Clear([.. all]); }
    void Silence(bool on) { panel.List.Quiet(on, panel.Showing); if (on) cards.Clear(); }
    void Toggle(Rect anchor) { if (panel == null) return; if (!panel.Showing) { panel.List.Draw(notes); cards.Clear(); source.Refresh(); } panel.Toggle(anchor); if (panel.Showing) Hub.SetUnread(0); }
    void Seen() { seen = DateTimeOffset.Now; var m = Settings.Get<ToastsMemory>("Toasts"); m.Seen = seen; Settings.Set("Toasts", m); }

    /// Win+N opens the list, Esc closes it. Runs on the keyboard thread.
    bool Ear(uint vk, bool down) {
        if (vk == 0x1B && down && panel is { Showing: true }) { ui.BeginInvoke(() => panel?.Shut()); return true; }
        if (vk != 0x4E) return false; if (!down) { bool k = keptN; keptN = false; return k; } if (keptN) return true;      // held down: repeats
        if (!(Keys.Held(0x5B) || Keys.Held(0x5C)) || Keys.Held(0x10) || Keys.Held(0x11) || Keys.Held(0x12)) return false; keptN = true; Keys.Mask(); ui.BeginInvoke(() => Toggle(Rect.Empty)); return true;
    }
}
