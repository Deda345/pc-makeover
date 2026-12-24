# PC makeover
A glass look for Windows 11: my own Windows menu, a cinematic welcome and goodbye, a tidy desktop with moving wallpapers. Built with [Claude Code](https://claude.com/claude-code).

## Install (Windows 11)
Glass Start, the menu and the welcome and goodbye animation, has a normal setup: no admin rights, no Windows settings changed, removable in Settings > Apps. It greets you with the name of your Windows account and finds your apps and your Steam and Epic games by itself.

Build the setup with `glass-start\installer\build.ps1` (needs the .NET 9 SDK and Inno Setup 6). It ends up in `glass-start\installer\out`.

The setup is not signed, so Windows SmartScreen may warn about an unknown publisher. The program listens for the Windows key to open its menu; it does not save or send what you type.

Everything else here is still made for one PC. Paths like `C:\Users\dex` are written into it, so change them before you try it, and read the scripts first: some change Windows settings.

The folders stay where they are, because Windows tasks, shortcuts and icons point to them. This small folder only holds the git history (its work tree is `C:\Users\dex`, everything else there is ignored by `.git\info\exclude`).

Use git from inside `C:\Users\dex\pc-makeover`:
- `git status` shows what changed
- `git add -A :/` and `git commit -m "what changed"` saves it

| Folder | What it is |
|---|---|
| `glass-start` | Glass Windows menu, the "Welcome, Dexter" and "Goodbye, Dexter" animations with their sound (`sound.py`, `bye.py`), sign-in setup in `signin`. `turn-off.ps1` undoes the menu, `signin\off.ps1` the sign-in part |
| `glass-desk` | Glass dock, Alt+Tab, notifications and quick settings. In progress |
| `desktop-look` | Desktop boxes, moving wallpapers and the Photo Picker app, folder icons, clock and pins |

Build (needs the .NET 9 SDK): `dotnet build src -c Release -o build2` in `glass-start`, then `restart.ps1`.

Not in here: wallpapers, clips, game covers and libraries made by other people, settings and logs, built programs, one-time clean-up scripts, the raw voice and effect clips (made with ElevenLabs, only the finished mixes are here), backups of Windows settings, and the ElevenLabs key (it is read from the environment variable `ELEVENLABS_API_KEY`).
The Cinzel font in `glass-start\fonts` is under the Open Font License, its text is next to it.

## License
The code is under the [MIT license](../LICENSE): use it, change it and share it, as long as the copyright notice stays in. Two things are not covered by it: the Cinzel font (Open Font License) and the finished sound files (`*.wav` in `glass-start`), whose voice and some effects were made with ElevenLabs.
