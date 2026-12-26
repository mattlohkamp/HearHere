// VGM renderer for HearHere, built on libvgm (https://github.com/ValleyBell/libvgm).
// Reads a VGM/VGZ file from stdin and writes to stdout: "VGMR", int32 samples in one pass, int32 samples in
// the loop (0 if none), then stereo 32-bit float audio at 44100 Hz until the song ends or the pipe closes.
// It is a separate program so that a damaged file cannot crash HearHere.
#include <windows.h>
#include <fcntl.h>
#include <io.h>
#include <stdio.h>
#include <string.h>
#include <vector>
#include "stdtype.h"
#include "utils/DataLoader.h"
#include "utils/MemoryLoader.h"
#include "player/playera.hpp"
#include "player/vgmplayer.hpp"

int main()
{
	SetErrorMode(SEM_FAILCRITICALERRORS | SEM_NOGPFAULTERRORBOX);
	_setmode(_fileno(stdin), _O_BINARY);
	_setmode(_fileno(stdout), _O_BINARY);
	std::vector<UINT8> file;
	UINT8 tmp[65536];
	size_t got;
	while ((got = fread(tmp, 1, sizeof tmp, stdin)) > 0) file.insert(file.end(), tmp, tmp + got);
	if (file.size() < 0x40) return 1;

	PlayerA player;
	player.RegisterPlayerEngine(new VGMPlayer);
	if (player.SetOutputSettings(44100, 2, 32, 2048)) return 1;
	PlayerA::Config c = player.GetConfiguration();
	c.masterVol = 0x10000;
	c.loopCount = 0;          // loop for ever: HearHere stops reading when it has enough
	c.fadeSmpls = 0;
	c.endSilenceSmpls = 0;
	c.pbSpeed = 1.0;
	player.SetConfiguration(c);
	DATA_LOADER* loader = MemoryLoader_Init(file.data(), (UINT32)file.size());
	if (!loader) return 1;
	DataLoader_SetPreloadBytes(loader, 0x100);
	if (DataLoader_Load(loader) || player.LoadFile(loader) || player.Start()) return 1;

	PlayerBase* p = player.GetPlayer();
	INT32 head[3];
	memcpy(head, "VGMR", 4);
	head[1] = (INT32)p->Tick2Sample(p->GetTotalTicks());
	head[2] = (INT32)p->Tick2Sample(p->GetLoopTicks());
	fwrite(head, 4, 3, stdout);
	fflush(stdout);

	static INT32 in[4096];
	static float out[4096];
	while (!(player.GetState() & PLAYSTATE_FIN))
	{
		int n = (int)player.Render(sizeof in, in) / 8;
		if (n <= 0) break;
		for (int i = 0; i < n * 2; i++) out[i] = in[i] / 2147483648.f;
		if (fwrite(out, 8, n, stdout) != (size_t)n || fflush(stdout)) break;
	}
	fflush(stdout);
	TerminateProcess(GetCurrentProcess(), 0);
}
