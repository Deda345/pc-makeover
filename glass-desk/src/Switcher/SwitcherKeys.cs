namespace GlassDesk;

enum SwitcherAct { None, Open, OpenBack, Next, Back, Left, Right, Up, Down, CloseOne, Cancel, Go }
/// What to do with one key: Keep it away from Windows, send the unused Mask key first, and what the grid should do.
readonly record struct SwitcherKey(bool Keep, bool Mask = false, SwitcherAct Act = SwitcherAct.None, bool Repeat = false);

/// The key logic without any Windows call, so it can be fed with made-up sequences. Which modifiers are down is always asked from outside and never remembered: key-ups can get lost while the hook is paused.
sealed class SwitcherKeys(Func<int, bool> held) {
    public const int Alt = 0x12, Shift = 0x10, Ctrl = 0x11, Tab = 9; const double Fresh = 1200, Pace = 85;     // ms: a repeat never comes later than Fresh; a held Tab moves on every Pace
    readonly object one = new(); readonly Dictionary<uint, double> eaten = []; double stepped; bool open, used;
    public bool Open { get { lock (one) return open; } }
    /// The grid was closed by something other than a key (mouse, safety timer).
    public void Reset() { lock (one) open = false; }

    public SwitcherKey Key(uint vk, bool down, double ms) { if (vk == 0xE8) return default; lock (one) return down ? Down(vk, ms) : Up(vk); }

    SwitcherKey Down(uint vk, double ms) {
        // Still held since we kept its first press. Windows never heard of it, so it must not hear the repeats either, also when Alt is up again and Tab is still down.
        bool again = eaten.TryGetValue(vk, out var last) && ms - last < Fresh; if (!again) eaten.Remove(vk);
        if (open && !held(Alt)) { open = false; if (!again) return new(false, Act: SwitcherAct.Cancel); eaten[vk] = ms; return new(true, Act: SwitcherAct.Cancel); }     // the release of Alt got lost: close, and let the person type
        if (!open) {
            if (again) { eaten[vk] = ms; return new(true); }
            if (vk != Tab || !held(Alt) || held(Ctrl) || held(0x5B) || held(0x5C)) return default;
            open = used = true; eaten[vk] = stepped = ms; return new(true, true, held(Shift) ? SwitcherAct.OpenBack : SwitcherAct.Open);
        }
        if (vk is 0x10 or 0x11 or 0x12 or 0x2C or >= 0xA0 and <= 0xB7) return default;     // modifiers, Print Screen, volume and media keys
        eaten[vk] = ms;       // everything else is kept: the program in front still has the focus, and Alt+F4 or Alt+letter must not reach it
        var act = vk switch { Tab => held(Shift) ? SwitcherAct.Back : SwitcherAct.Next, 0x25 => SwitcherAct.Left, 0x26 => SwitcherAct.Up, 0x27 => SwitcherAct.Right, 0x28 => SwitcherAct.Down, 0x1B => SwitcherAct.Cancel, 0x0D or 0x20 => SwitcherAct.Go, 0x2E => SwitcherAct.CloseOne, _ => SwitcherAct.None };
        if (again) { if (act is SwitcherAct.CloseOne or SwitcherAct.Go or SwitcherAct.Cancel || ms - stepped < Pace) return new(true); }
        if (act is SwitcherAct.Cancel or SwitcherAct.Go) open = false; stepped = ms; return new(true, !again, act, again);
    }
    SwitcherKey Up(uint vk) {
        // Mask before Alt or Shift comes up: Windows then sees a key in between, so no menu bar opens and Alt+Shift does not change the keyboard language.
        if (vk is Alt or 0xA4 or 0xA5) { bool go = open, mask = used; open = used = false; return new(false, mask, go ? SwitcherAct.Go : SwitcherAct.None); }
        if (vk is Shift or 0xA0 or 0xA1) return new(false, open);
        return new(eaten.Remove(vk));
    }
}
