# Changelog

Versions follow [semver](https://semver.org), x.y.z:
- **x**: something people rely on breaks or moves (shortcut, settings, install path, a dropped format)
- **y**: a new feature or format
- **z**: fixes only

The version is set in one place: `App.Version` in `src/App.cs`. Tag each release `vX.Y.Z`.

## 1.0.0 - unreleased
First release.
- Press Win+A, then select a sound file in Explorer or a standard Open window to hear it.
- Plays WAV, AIFF, MP3, M4A (AAC and ALAC), AAC, FLAC, OGG, Opus, WMA and MKA.
- Installer or portable zip, tray icon and settings window.
- Choose the audio output, MIDI keyboard and octave, and whether key velocity counts.
- Choose your own key binding.
- Restarts after a crash, and helps you report problems on GitHub.
- Play the file at pitch from a MIDI keyboard, with the root note and loops stored in WAV and AIFF files.
