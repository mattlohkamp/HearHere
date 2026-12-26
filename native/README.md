# VGM add-on

Optional, for your own use, and not part of HearHere releases. With `vgmrender.exe` next to `HearHere.exe`, HearHere
also plays `.vgm` and `.vgz` game music, with its loops, up to 8 minutes. Without it, those files are ignored.

It is built from [`vgmrender.cpp`](vgmrender.cpp) and [libvgm](https://github.com/ValleyBell/libvgm) by Valley Bell and
contributors. **Don't share the built program:** libvgm as a whole has no license yet
([#129](https://github.com/ValleyBell/libvgm/issues/129)). Its emulators have their own, a mix of BSD, MIT, LGPL and
GPL, and a few state none.

With MinGW-w64 and zlib, build libvgm's `emu`, `player` and `utils` libraries (last tested with commit `faa326b`), then
from the repo root:

```
g++ -O2 -static -s -Ilibvgm -o native/bin/vgmrender.exe native/vgmrender.cpp -lvgm-player -lvgm-emu -lvgm-utils -lz
powershell -ExecutionPolicy Bypass -File build.ps1 -Vgm
```
