#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdio.h>
#include <wchar.h>
#define X __declspec(dllexport)
typedef void(CALLBACK*CB)(void*,UINT,DWORD_PTR,DWORD_PTR,DWORD_PTR);
static int n=2;static const wchar_t*nm[]={L"Keystation 61",L"Pads & Knobs",L"Third"};static CB cb[4];static int busy=-1;
X int midiInGetNumDevs(void){return n;}
X int midiInGetDevCapsW(UINT_PTR i,char*c,UINT z){wcscpy((wchar_t*)(c+8),nm[i]);return 0;}
X int midiInOpen(void**h,UINT_PTR i,CB c,DWORD_PTR d,DWORD f){if((int)i==busy)return 4;cb[i]=c;*h=(void*)(i+1);return 0;}
X int midiInStart(void*h){return 0;}X int midiInReset(void*h){return 0;}X int midiInClose(void*h){cb[(INT_PTR)h-1]=0;return 0;}
X void fSet(int c,int b){n=c;busy=b;}X int fOpen(void){return(cb[0]?1:0)|(cb[1]?2:0)|(cb[2]?4:0);}
X void fPlay(int i,int m){if(cb[i])cb[i]((void*)(INT_PTR)(i+1),0x3C3,0,m,0);}
