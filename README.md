# HearHere

Hear sound files while you're picking them. HearHere is a small Windows tray app that plays the file you select in
File Explorer, or in any program's standard Open window. Plug in a MIDI keyboard and you can play it at pitch too.

## Install

Download **HearHere-Setup** from [Releases](https://github.com/mattlohkamp/HearHere/releases) and run it. It goes in
Program Files unless you pick another folder. HearHere runs in the
system tray, next to the clock.

The installer isn't signed, so Windows may warn you about it. Choose **More info**, then **Run anyway**.

**Portable version:** download **HearHere-Portable** instead, unzip it wherever you keep programs, and run `HearHere.exe`.
Tick **Start with Windows** if you want that, in the window that opens the first time or in settings. If you move the folder later, run
it once from the new place and it carries on starting with Windows. Settings are kept in the registry, not the folder.

> **Status:** the first release isn't out yet.

## Use

1. Click the tray icon, or press **Win+A**, to turn audition mode on. The icon's keys turn orange.
2. Select a sound file in Explorer or an Open window. It plays at once.
3. Play it from a MIDI keyboard, if you have one.
4. Click the icon or press **Win+A** again when you're done.

A label on the window shows the file's root note and loop, or why it can't be played.

**While HearHere runs, Win+A no longer opens Quick Settings.** You can still click the network, sound and battery
icons on the taskbar, or choose another key binding in settings.

| Tray icon | |
|---|---|
| Click | Turn audition mode on or off |
| Double-click | Settings: key binding, audio output, MIDI keyboard, octave shift, key velocity, fade and more |
| Right-click | Menu: audition mode, MIDI keyboard, settings, exit |

## What it plays

| Format | Files |
|---|---|
| WAV | `.wav` `.wave`, uncompressed |
| AIFF | `.aif` `.aiff` `.aifc`, uncompressed |
| MP3 | `.mp3` |
| AAC and ALAC | `.m4a` `.aac` |
| FLAC | `.flac` |
| Ogg Vorbis, Opus | `.ogg` `.oga` `.opus` |
| Windows Media | `.wma` |
| Matroska audio | `.mka` |

WAV and AIFF files play at the root note and loop points stored in them. The other formats play from C5, without loops.

Good to know:
- Files other than WAV and AIFF play for up to 8 minutes.
- Windows does the decoding for everything but WAV and AIFF. Ogg Vorbis needs Microsoft's free Web Media Extensions,
  which normally come with Windows 11. "N" editions of Windows also need the Media Feature Pack.
- Middle C (MIDI note 60) is shown as **C5**, as in FL Studio. Some programs call it C4 or C3.
- A file with no root note is assumed to be C5.
- Every note plays at the same level unless you turn on key velocity in settings.
- The MIDI keyboard is only held while you're auditioning, so your DAW can use it the rest of the time.

## Limits

- It doesn't work on the desktop, in search results in Open windows, or in programs with their own custom file picker.
- When a program running as administrator is in front, the key binding doesn't reach HearHere.

## Privacy

Shortcuts such as Win+A belong to Windows, so the only way to use them is a keyboard hook. The hook looks for your key
binding and passes everything else on ([`src/Hotkey.cs`](src/Hotkey.cs)). HearHere never records what you type and never
uses the network.

It keeps a small log in `%LOCALAPPDATA%\HearHere\log.txt`: versions, screen size, audio and MIDI device names, and
errors, but not your file names. The log stays on your PC unless you post it.

## Problems

Choose **Report a problem** in settings. It copies the log and opens a new issue on GitHub, where you can look it over
before posting. If HearHere crashes, it restarts and offers the same.

## Build

Every push to `main` is built on GitHub, and the results are under [Actions](https://github.com/mattlohkamp/HearHere/actions).

To build it yourself you need 64-bit Windows. The app is compiled with the C# compiler that ships in Windows, and the
script downloads [Inno Setup](https://jrsoftware.org/isinfo.php) for the installer.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The app, its installer and the portable zip land in `dist\`.

## Project layout

| Path | What's there |
|---|---|
| `src/` | The app, in C# |
| `installer/` | The Inno Setup script |
| `native/` | An optional add-on for VGM game music, not part of releases |
| `tests/` | Test programs and fixture generators |
| `docs/PLAN.md` | Release checklist, roadmap and design notes |
| `dist/` | Build output, not in git |

## License

[MIT](LICENSE)
