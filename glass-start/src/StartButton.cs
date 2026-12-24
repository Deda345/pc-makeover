using System.Windows.Automation;
namespace GlassStart;

/// Decides which mouse clicks belong to the Start button. No Windows calls in here, so it can be tested.
public class StartClick {
    bool held;
    /// Returns (keep the click away from Windows, open the menu).
    public (bool keep, bool open) Feed(int message, bool onButton) {
        if (message == 0x201) { held = onButton; return (onButton, false); }
        if (message == 0x202 && held) { held = false; return (true, onButton); }
        return (false, false);
    }
}

/// Knows where the Start buttons are on every taskbar. They move when apps open or close, so the places are read again every half second.
static class StartButton {
    static volatile System.Windows.Rect[] places = []; static readonly List<AutomationElement> buttons = []; static int age, bars;
    public static volatile bool Pause;
    public static System.Windows.Rect[] Places => places;
    public static bool Hit(int x, int y) { foreach (var r in places) if (r.Contains(x, y)) return Native.TaskbarAt(x, y); return false; }
    public static void Watch() => new Thread(() => { while (true) { if (!Pause) Read(); Thread.Sleep(500); } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
    public static void Read() {
        try {
            if (buttons.Count == 0 || buttons.Count < bars || ++age > 60) {     // a busy taskbar sometimes does not answer, so look again until every bar has its button
                age = bars = 0; buttons.Clear();
                foreach (var c in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
                    foreach (AutomationElement bar in AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ClassNameProperty, c))) {
                        bars++; if (bar.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "StartButton")) is { } b) buttons.Add(b);
                    }
            }
            places = [.. buttons.Select(b => b.Current.BoundingRectangle).Where(r => !r.IsEmpty && r.Width is > 10 and < 200)];
        } catch { buttons.Clear(); places = []; }
    }
}
