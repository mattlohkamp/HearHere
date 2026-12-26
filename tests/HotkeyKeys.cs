using System;using System.Runtime.InteropServices;using System.Threading;using HearHere;
class KT{[DllImport("user32.dll")]static extern void keybd_event(byte v,byte s,int f,IntPtr e);[DllImport("user32.dll")]static extern short GetAsyncKeyState(int v);
 static void K(byte v,bool up){keybd_event(v,0,up?2:0,IntPtr.Zero);Thread.Sleep(60);}static bool D(){return GetAsyncKeyState(0x41)<0;}
 static void Main(){int n=0;var h=new Hotkey(()=>n++);h.Start();Thread.Sleep(500);
 K(0x41,false);Console.WriteLine("plain A reaches Windows: "+D());K(0x41,true);Console.WriteLine("released: "+!D());
 K(0x5B,false);K(0x41,false);Console.WriteLine("Win+A blocked: "+!D()+" toggles="+n);K(0x41,true);K(0x5B,true);
 K(0x41,false);Console.WriteLine("plain A after: "+D());K(0x41,true);
 K(0x5B,false);K(0x10,false);K(0x41,false);Console.WriteLine("Win+Shift+A passes: "+D()+" toggles="+n);K(0x41,true);K(0x10,true);K(0x5B,true);Environment.Exit(0);}}
