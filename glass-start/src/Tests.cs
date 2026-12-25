namespace GlassStart;
static class Tests {
    public static int Run() {
        int bad = 0; var log = new System.Text.StringBuilder(); void T(string n, bool ok) { log.AppendLine((ok ? "ok   " : "FAIL ") + n); if (!ok) bad++; }
        const uint Win = 0x5B, E = 0x45, Shift = 0xA0;
        WinTap t = new(); T("press and release opens", !t.Feed(Win, true, false, false) && t.Feed(Win, false, false, false));
        T("held key repeats still open once", !t.Feed(Win, true, false, false) && !t.Feed(Win, true, false, false) && t.Feed(Win, false, false, false) && !t.Feed(Win, false, false, false));
        t.Feed(Win, true, false, false); t.Feed(E, true, false, false); t.Feed(E, false, false, false); T("Win+E does not open", !t.Feed(Win, false, false, false));
        t.Feed(Win, true, false, false); t.Feed(Shift, true, false, true); T("Win+Shift does not open", !t.Feed(Win, false, false, true));
        t.Feed(Win, true, false, false); T("knows that Win is held", t.Down); t.Feed(0x4C, true, false, false); T("Win+L does not open", !t.Feed(Win, false, false, false) && !t.Down);
        t.Feed(Win, true, false, false); t.Forget(); T("release lost on the lock screen: not held any more", !t.Down && !t.Feed(Win, false, false, false));
        T("own keys are ignored", !t.Feed(Win, true, true, false) && !t.Feed(Win, false, true, false));
        T("release without press does nothing", !t.Feed(Win, false, false, false));
        T("opens again afterwards", !t.Feed(Win, true, false, false) && t.Feed(Win, false, false, false));
        StartClick k = new(); T("Start button click opens", k.Feed(0x201, true) == (true, false) && k.Feed(0x202, true) == (true, true));
        T("click elsewhere is left alone", k.Feed(0x201, false) == (false, false) && k.Feed(0x202, false) == (false, false) && k.Feed(0x201, false) == (false, false) && k.Feed(0x202, true) == (false, false));
        T("sliding off the button cancels", k.Feed(0x201, true) == (true, false) && k.Feed(0x202, false) == (true, false) && k.Feed(0x202, true) == (false, false));
        for (int n = 0; n < 6 && StartButton.Places.Length < 2; n++) { StartButton.Read(); Thread.Sleep(200); } var clock = System.Diagnostics.Stopwatch.StartNew(); StartButton.Read(); log.AppendLine($"     reading the button places takes {clock.Elapsed.TotalMilliseconds:0.0} ms");
        T("Start buttons found: " + string.Join(" and ", StartButton.Places), StartButton.Places.Length > 0);
        T("middle of the button counts", StartButton.Places.All(r => !Native.TaskbarAt((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2)) || StartButton.Hit((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2)))); T("middle of the screen does not", !StartButton.Hit(960, 500));
        T("names: " + Greeting.Name(), Greeting.Clean("", "sam") == "Sam" && Greeting.Clean("sam Example", "sam") == "Sam Example" && Greeting.Clean(" ", "") == "Friend" && Greeting.Name() != "" && Greeting.Text.Contains('|'));
        T("the normal desktop is recognised", Welcome.DesktopShowing());
        T("INPUT is 40 bytes", System.Runtime.InteropServices.Marshal.SizeOf<Native.INPUT>() == 40);
        T("search order", Library.Score("Rocket League", "rocket") > Library.Score("Rocket League", "league") && Library.Score("Rocket League", "rl") > 0 && Library.Score("Rocket League", "xyz") == 0);
        Library.Load(); T("games found " + Library.Games.Count, Library.Games.All(g => g.Name != "" && g.Path != "")); T("apps found " + Library.Apps.Count, Library.Apps.Count > 50);
        T("no launcher in games", Library.Games.All(g => g.Name != "Epic Games Launcher")); T("dead shortcuts left out", Library.Launchers.Concat(Library.Games).All(g => g.Name != "Google Play Games"));
        T("search finds Discord", Library.Apps.All(x => x.Name != "Discord") || Library.Find("disc").FirstOrDefault()?.Name == "Discord"); T("quotes cannot break file search", Library.Files("a'\" OR 1=1") != null);
        var f = Library.Files("project"); T("file search finds " + f.Count, f.All(x => x.Path.StartsWith(Library.User, StringComparison.OrdinalIgnoreCase)));
        T("missing pinned apps: " + string.Join(", ", Library.P.PinnedApps.Except(Library.Apps.Select(a => a.Name))), Library.Pinned().Count >= 3);
        T("Windows says unlocked right now: " + Welcome.Locked(), Welcome.Locked() == false);
        System.IO.File.WriteAllText(System.IO.Path.Combine(Library.Data, "test-result.txt"), log.ToString()); return bad;
    }
}
