# HearHere

Hear sound files as you select them in Windows (or play them with MIDI)

## Install

Get the [latest release](https://github.com/mattlohkamp/HearHere/releases):

- install it normally with **HearHere-Setup** 
- or grab the **HearHere-Portable** version

## Use

Press **Win+A** or click the tray icon while running. (Press **Win+A** again to stop. Double-click the tray icon for settings.)

Select a sound file in Explorer or an Open window to hear it play - or, play it via configured MIDI device

To stop a long file, select something else or turn audition mode off.

![A selected file playing in Explorer, with its root note and loop shown](docs/images/explorer.png)

The tray icon shows whether audition mode is off <img src="docs/images/tray-off.png" width="20" alt="gray keys"> or on <img src="docs/images/tray-on.png" width="20" alt="orange keys">. Right-click it for the menu, double-click for settings.

<img src="docs/images/menu.png" alt="Tray menu" valign="top"> <img src="docs/images/settings.png" width="300" alt="Settings window" valign="top">

## Formats

WAV, AIFF, MP3, M4A, AAC, FLAC, OGG, Opus, WMA and MKA.

WAV and AIFF files should respect root note and loop points. Everything else plays from C5 (MIDI note 60).

## Limits

- Doesn't work on the desktop, or in programs with their own file picker.
- Win+A doesn't work while a program running as administrator is in front (HearHere runs without admin, which disabled catching global key events)
- Plays the first 8 minutes of long compressed files.

## Problems?

Double-click the tray icon and choose **Report a problem**.

## Build

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```
