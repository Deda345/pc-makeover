# Glass Desk: rules for everybody who builds a piece
Dex (Windows 11 Pro 26300, two 1920x1080 180 Hz monitors at 100% scale, main one left at 0,0, right one at 1920,-3) wants parts of Windows replaced by clean glass versions that match his glass Windows menu. That menu is a separate, finished program in C:\Users\dex\glass-start (read src\Launcher.cs for the look and the quality expected; never change anything there). He cares about: looks completely different from built-in Windows, clean, smooth (180 fps feel), never in the way.

The core is done: `src\Core\Core.cs` (IModule, Hub, Settings, Log, Keys, Program), `src\Core\Glass.cs` (look, buttons, GlassWindow with live blur), `src\Core\Win.cs` (windows, icons, taskbars). Read all three first and use them. Do NOT edit Core: other builders work at the same time. If Core has a bug or misses something, work around it in your own folder and say so in your report.
Your piece lives only in `src\<Name>\*.cs`, namespace GlassDesk, one public-less class implementing IModule plus whatever helpers you need (prefix helper names with your piece to avoid clashes). No extra NuGet packages. The project already targets the Windows SDK projection, so WinRT (Windows.*) can be used directly.
Build: `cd /c/Users/dex/glass-desk && dotnet build src -c Release -o out/<Name> -p:Only=<Name>`; run `out/<Name>/GlassDesk.exe --check <Name>` (result in check-<Name>.txt) and `--shot <Name> out.png backdrop.jpg`. A backdrop: C:/Users/dex/desktop-look/photos/scenery/BlackForest.jpg. Look at your own pictures with Read and improve until it is really beautiful. Put several states in one picture. Scratch files go into C:\Users\dex\AppData\Local\Temp\claude\s\555007598057\scratchpad.

## Hard limits: Dex is using this PC right now
- Never show a window on a visible part of a screen, never take the focus, never send keys or mouse, no screenshots of his screen, no sound. For live tests put windows at x = -9000.
- Never hide the taskbar, change volume, Wi-Fi, Bluetooth, brightness, notification settings, registry or any other setting of the real PC in a test. Reading is fine. Those paths are reviewed by reading and switched on later by the lead.
- Never start GlassDesk.exe without --check or --shot, never stop processes you did not start.
- Never write notification text, window titles or other private content into logs, check files, reports or pictures: use made-up examples in --shot, and only counts in --check.
- No injection into other programs, no patching of Windows files: his games have anti-cheat.
- Stop() must put everything back exactly as it was. Remember the old state on disk (settings.json through Settings.Set) if a crash could lose it, and restore it at the next Start/Stop.

## Quality
- Nothing slow on the UI thread (COM, WinRT, icons, process lookups go to a background thread). No polling faster than needed: idle processor use should be close to zero. Long-lived objects must not leak (event handlers, HICON, HBITMAP, COM).
- Compact, readable code in the style of Core, short plain-English comments that say why.
- Text a person sees: plain simple English, no em or en dashes.
- Do not use subagents. Finish with a report of at most 250 words: files, what works and how you checked it, what could not be checked without touching the real PC, anything in Core that needs a change (exact lines).
