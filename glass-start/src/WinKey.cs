using System.Runtime.InteropServices;
namespace GlassStart;

/// Decides when a press of the Windows key was "just the Windows key". No Windows calls in here, so it can be tested.
public class WinTap {
    bool down, other; public bool Down => down;
    /// The lock screen keeps the release of the key to itself, so the key would count as held for ever.
    public void Forget() { down = false; other = false; }
    public bool Feed(uint vk, bool isDown, bool ours, bool shift) {
        if (ours) return false;
        bool win = vk is 0x5B or 0x5C;
        if (win && isDown) { if (!down) { down = true; other = shift; } return false; }
        if (win) { bool tap = down && !other && !shift; down = false; return tap; }
        if (isDown && down) other = true;
        return false;
    }
}

/// Listens for the Windows key on its own thread. The listener is removed completely while a game is full screen.
class WinKey {
    readonly Action open; readonly WinTap tap = new(); readonly StartClick click = new(); Native.HookProc proc, mouseProc; IntPtr hook, mouse; uint thread; volatile bool paused;
    /// A key was pressed while the goodbye before a lock is playing: true keeps it.
    public Func<bool> Hold;
    static readonly IntPtr Mark = 0x47535452;
    public WinKey(Action open) {
        Microsoft.Win32.SystemEvents.SessionSwitch += (_, _) => tap.Forget();
        this.open = open; var ready = new ManualResetEventSlim();
        new Thread(() => {
            thread = Native.GetCurrentThreadId(); proc = Hook; mouseProc = Mouse; ready.Set(); Install();
            while (Native.GetMessageW(out var m, IntPtr.Zero, 0, 0) > 0) { if (m.M == 0x8001) { if (m.W != 0) Remove(); else Install(); } }
            Remove();
        }) { IsBackground = true, Priority = ThreadPriority.Highest }.Start();
        ready.Wait();
    }
    void Install() { if (hook == IntPtr.Zero) hook = Native.SetWindowsHookExW(13, proc, IntPtr.Zero, 0); if (mouse == IntPtr.Zero) mouse = Native.SetWindowsHookExW(14, mouseProc, IntPtr.Zero, 0); }
    void Remove() { if (hook != IntPtr.Zero) { Native.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; } if (mouse != IntPtr.Zero) { Native.UnhookWindowsHookEx(mouse); mouse = IntPtr.Zero; } }
    public void Pause(bool on) { if (on == paused) return; paused = on; StartButton.Pause = on; Native.PostThreadMessageW(thread, 0x8001, on ? 1 : 0, 0); }
    /// Only left clicks are looked at, everything else passes straight through.
    IntPtr Mouse(int code, IntPtr w, IntPtr l) {
        if (code == 0 && (w == 0x201 || w == 0x202)) {
            var (keep, go) = click.Feed((int)w, StartButton.Hit(Marshal.ReadInt32(l), Marshal.ReadInt32(l, 4))); if (go) { Native.SendInput(1, [Key(0xE8, 2)], Marshal.SizeOf<Native.INPUT>()); open(); } if (keep) return 1;     // the unused key lets our window take the keyboard
        }
        return Native.CallNextHookEx(IntPtr.Zero, code, w, l);
    }
    IntPtr Hook(int code, IntPtr w, IntPtr l) {
        if (code == 0) {
            var k = Marshal.PtrToStructure<Native.KBD>(l); bool dn = w == 0x100 || w == 0x104;
            if (dn && k.Extra != Mark && Hold?.Invoke() == true) return 1;
            if (k.Extra != Mark && k.Vk is not (0x5B or 0x5C) && tap.Down && (Native.GetAsyncKeyState(0x5B) | Native.GetAsyncKeyState(0x5C)) >= 0) tap.Forget();     // what Windows says about the key counts, not what was heard
            if (tap.Feed(k.Vk, dn, k.Extra == Mark, (Native.GetAsyncKeyState(0x10) & 0x8000) != 0)) {
                // Held back and sent again after an unused key, which stops Windows from opening its own Start menu.
                var i = new[] { Key(0xE8, 0), Key(0xE8, 2), Key((ushort)k.Vk, 3) };
                if (Native.SendInput(3, i, Marshal.SizeOf<Native.INPUT>()) == 3) { open(); return 1; }
            }
        }
        return Native.CallNextHookEx(IntPtr.Zero, code, w, l);
    }
    static Native.INPUT Key(ushort vk, uint f) => new() { Type = 1, Vk = vk, Flags = f, Extra = Mark };
}
