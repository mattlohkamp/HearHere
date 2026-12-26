# HearHere plan

## Where things stand

HearHere 1.0.0 is the first real release. WavKeys was its prototype.

- Done: split into one file per part, and plays WAV, AIFF, MP3, AAC, ALAC, FLAC, Ogg Vorbis, Opus, WMA and MKA.
- The test programs pass for every format, including damaged files.
- Done: installer, portable zip, one-time window after installing, click and double-click on the tray icon, settings window, app icon, and a
  GitHub workflow that builds everything and publishes releases. The workflow has not run yet.
- Not yet tried by hand under the new name: Explorer, Open windows, Win+A and a real MIDI keyboard.

## Decided

- The app is MIT and contains no third-party code. Windows does the decoding.
- No VGM in the release. libvgm has no license yet, so its renderer can't be shared
  ([#43](https://github.com/ValleyBell/libvgm/issues/43), [#129](https://github.com/ValleyBell/libvgm/issues/129)).
  It stays in `native/` as an add-on to build yourself, and `build.ps1` leaves it out unless given `-Vgm`.

- README and CHANGELOG are for users: terse, readable at a glance, only what they need. Everything else goes here.
- Versions are semver. x: something people rely on breaks or moves. y: a new feature or format. z: fixes only.

## 1.0.0

**Must have**
- [ ] Try it by hand: Explorer with several tabs, an Open window, Win+A, the MIDI keyboard menu, unplugging and replugging a keyboard
- [ ] Try real files of each format, not only generated ones
- [ ] Try Ogg Vorbis on a fresh Windows 11, to confirm it comes with Web Media Extensions
- [ ] Try the installer and windows at 150% display scaling, and with two screens at different scaling
- [ ] Try it on Windows 10, or say it needs Windows 11
- [ ] Put the date in CHANGELOG.md, then publish (below)

**Should have**
- [ ] Try Open windows on a Windows that isn't in English
- [ ] One command that builds and runs the tests, checks the results instead of only printing them, and also runs in GitHub Actions
- [ ] Note names: choose whether MIDI 60 is C3, C4 or C5
- [ ] Say in the release notes that the exe is unsigned, so SmartScreen will warn. An unsigned program with a keyboard hook may also set off antivirus

## Publishing a release

1. Set `App.Version` in `src/App.cs` and add its notes to `CHANGELOG.md`, on `main`.
2. On GitHub: **Actions**, **Build**, **Run workflow**, tick **Publish a release**, run.

That builds the installer and portable zip, tags the commit `vX.Y.Z` and publishes both files with the notes. It fails if the version is already out.

## After that

- **Compressed WAV**, such as ADPCM. Refused for now; Windows may be able to decode it.
- **Loops in more formats.** Some games store loop points in Ogg tags (`LOOPSTART`, `LOOPLENGTH`), and FLAC can carry a WAV `smpl` chunk.
- **Game music.** VGM once libvgm has a license. NSF, SPC and GBS would need another library, such as Game_Music_Emu.
- **Modern C#.** Move to an SDK-style project targeting `net48`: still nothing extra for users to install, but building
  would need the .NET SDK.
- **Replay on click.** Clicking a file that is already selected does nothing.
- **Pitch detection.** Many files have a wrong or default root note.
- **Keep notes out of other programs.** A tracker that reads the keyboard itself also hears notes played while
  auditioning. Fix: own the keyboard and pass notes to a virtual MIDI port only when not auditioning. Needs a loopback
  port, and must never listen to its own.
- **Preview in Furnace itself.** Its sample picker has an unfilled slot for a preview callback (`src/gui/gui.cpp`,
  `GUI_FILE_SAMPLE_OPEN`). A pull request there would help everyone.

## How it works

| File in `src/` | Job |
|---|---|
| `Formats.cs` | Every file type and what reads it. New formats are added here |
| `Sample.cs` | A loaded sound: audio, root note, loop |
| `Wav.cs`, `Aiff.cs` | Read those files directly, with root note and loops |
| `WindowsAudio.cs` | Everything Windows decodes, through Media Foundation. Plays while the rest loads |
| `Ogg.cs` | Repacks Ogg audio in memory as Matroska or FLAC, because Windows won't open Ogg files for programs like this one |
| `Vgm.cs` | The optional VGM add-on |
| `Voice.cs`, `Engine.cs` | Resampling, loops, fades, mixing, limiter |
| `AudioOut.cs` | WASAPI output, to the chosen device or the Windows default. Uses the default while the chosen one is missing, and stops when idle so the PC can sleep |
| `MidiIn.cs` | MIDI input, held only while auditioning |
| `Explorer.cs` | The selected file in Explorer's active tab |
| `OpenWindow.cs` | The selected file in an Open window, read from its address bar and File name box |
| `Hotkey.cs` | Keyboard hook for the key binding, and for choosing one |
| `Log.cs` | The log, and reporting a problem on GitHub. File names and the user folder are kept out |
| `Hud.cs` | The on-screen label |
| `Windows.cs` | The window shown the first time, and settings |
| `Program.cs` | Start-up. A second copy signals the first one to open settings, or to exit |
| `App.cs` | Tray icon and menu, stored settings, and a 60 ms timer that ties it all together |
| `Native.cs` | Windows API declarations |

### Behaviour worth knowing

- Ogg Vorbis needs Microsoft's Web Media Extensions, which normally come with Windows 11. "N" editions need the Media Feature Pack.
- Search results in Open windows are not supported.
- Settings are in `HKCU\Software\HearHere`, for the portable version too. If its folder moves, running it once updates the
  "Start with Windows" entry.
- The log is `%LOCALAPPDATA%\HearHere\log.txt`: versions, screen size, device names and errors, never sound file names.
- `build.ps1` uses the C# compiler in Windows, and downloads Inno Setup into `tools/`. Output goes to `dist/`.

### Easy to break

- **The in-box compiler only knows C# 5:** no `$""`, `?.` or `nameof`.
- **The hotkey has its own thread.** Explorer calls can stall, and a stalled keyboard hook delays typing everywhere.
- **A key binding with Win or Alt sends a dummy key (0xE8).** Without it, Windows sees Win or Alt pressed alone and opens Start or a menu.
- **A double-click on the tray icon arrives as a click first.** The click toggles at once, and the double-click undoes it.
- **Windows 11 tabs share one window handle.** The active tab is the first `ShellTabWindowClass` child, matched through `IShellBrowser`.
- **`Sample.L` and `R` can be swapped for longer or shorter arrays while a file loads.** Take one copy of each per use, as `Voice.Mix` does.
- **VGM runs in a separate process on purpose.** Damaged files can crash or hang libvgm.
- **VGM loops are rendered twice** and the second pass is repeated, so notes ringing across the loop point survive.
- **`smpl` loop ends are inclusive.**

## Tests

`FormatLoad` and `TrayUi` check their own results and exit with the number of failures. The others are rough, and print results to read by eye. Compile each one together with
`src/*.cs`, using `/main:` to pick its class, and run it from `tests/out`, which git ignores.

| File | Class | Covers |
|---|---|---|
| `FormatLoad.cs`, `make_audio_fixtures.py` (needs ffmpeg) | `FormatLoad` | Every audio format: length, pitch, level, channels, damaged files, playing while loading |
| `EngineRender.cs`, `make_wav_fixtures.py` (needs numpy) | `T` | WAV formats, pitch, loops |
| `VgmLoad.cs`, `make_vgm_fixtures.py` | `V` | VGM loading, loops, damaged files. Needs `vgmrender.exe` beside it |
| `TrayUi.cs` | `TrayUi` | Tray clicks, menu, windows, key binding, notes, outputs, start and exit signals. Set `HEARHERE_TEST=Test` first |
| `Crash.cs` | `Crash` | Restarting after a crash. Set `HEARHERE_TEST=Test` first |
| `Screenshots.cs` | `Screenshots` | Not a test: retakes the README pictures in `docs/images`. Set `HEARHERE_TEST=Test` first |
| `HotkeyKeys.cs` | `KT` | Win+A is blocked, plain A and Win+Shift+A pass. Presses real keys, so close HearHere first |
| `AppMock.cs`, `fakemidi.c` | `DT` | The whole app with a mock Open window and fake keyboards. Needs `winmm.dll` in `src` swapped for `fakemidi.dll` |
