using System;using System.Collections.Generic;using System.Drawing;using System.Reflection;using System.Runtime.InteropServices;using System.Text;using System.Threading;using System.Windows.Forms;using HearHere;
class DT{
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct WC{public int style;public IntPtr proc;public int a,b;public IntPtr inst,icon,cur,bg;public string menu,name;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern ushort RegisterClassW(ref WC w);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowExW(int ex,string c,string t,int st,int x,int y,int w,int h,IntPtr p,IntPtr id,IntPtr inst,IntPtr l);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool SetWindowTextW(IntPtr h,string t);[DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);[DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("kernel32.dll")]static extern IntPtr GetModuleHandleA(string s);[DllImport("kernel32.dll")]static extern IntPtr GetProcAddress(IntPtr m,string s);
 [DllImport("comctl32.dll")]static extern bool InitCommonControlsEx(int[] i);
 static void P(int ms){for(int i=0;i<ms/20;i++){Application.DoEvents();Thread.Sleep(20);}}
 static object F(object o,string n){return o.GetType().GetField(n,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(o);}
 [STAThread]static void Main(string[] a){string dir=a[0];
  var ic=new int[]{8,0x204};InitCommonControlsEx(ic);
  var w=new WC{name="Breadcrumb Parent",proc=GetProcAddress(GetModuleHandleA("user32.dll"),"DefWindowProcW"),inst=GetModuleHandleA(null)};RegisterClassW(ref w);
  var h=CreateWindowExW(0,"#32770","Open",0x10CF0000,100,50,800,600,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
  var br=CreateWindowExW(0,"Breadcrumb Parent","",0x50000000,100,5,500,30,h,IntPtr.Zero,w.inst,IntPtr.Zero);
  var bar=CreateWindowExW(0,"ToolbarWindow32","Address: "+dir,0x50000000,0,0,500,30,br,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
  var cx=CreateWindowExW(0,"ComboBoxEx32","",0x50000002,100,480,500,200,h,(IntPtr)0x47C,IntPtr.Zero,IntPtr.Zero);
  var cb=Native0("ComboBox",cx);var ed=Native0("Edit",cb);Console.WriteLine("mock bar/combo/edit "+(bar!=IntPtr.Zero)+(cx!=IntPtr.Zero)+(ed!=IntPtr.Zero));
  SetForegroundWindow(h);P(300);Console.WriteLine("fg ok "+(GetForegroundWindow()==h)+" is="+OpenWindow.Is(h));
  var ap=new App(true, false);P(500);Console.WriteLine("remembered: '"+((MidiIn)F(ap,"midi")).Device+"'");SetForegroundWindow(h);P(300);Console.WriteLine("fg again "+(GetForegroundWindow()==h));var en=(Engine)F(ap,"engine");
  Action<string> R=l=>{var hud=(Form)F(ap,"hud");Console.WriteLine(l+": sound="+en.Active+" hud="+hud.Visible+" @"+hud.Location+" | "+F(hud,"line1")+" | "+F(hud,"line2"));};
  typeof(App).GetMethod("Toggle",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(ap,null);SetWindowTextW(ed,"loop.vgm");P(500);
  var cm=((NotifyIcon)F(ap,"tray")).ContextMenuStrip;Func<ToolStripMenuItem> M=()=>{typeof(ToolStripDropDown).GetMethod("OnOpening",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(cm,new object[]{new System.ComponentModel.CancelEventArgs()});return (ToolStripMenuItem)cm.Items[1];};
  Action<string> L=l=>{var d=M();var t="";foreach(ToolStripItem i in d.DropDownItems)if(i is ToolStripMenuItem)t+=(((ToolStripMenuItem)i).Checked?"[x] ":"[ ] ")+i.Text+"; ";Console.WriteLine(l+": open="+fOpen()+" status='"+((MidiIn)F(ap,"midi")).Status+"' menu: "+t);};
  Action<int> C=i=>{M().DropDownItems[i].PerformClick();P(300);};
  Func<int,bool> K=i=>{en.AllOff();P(400);fPlay(i,0x64<<16|64<<8|0x90);P(100);bool x=en.Active;fPlay(i,64<<8|0x80);P(300);return x;};
  M();Console.WriteLine("header: "+cm.Items[0].Text);var t1="";foreach(ToolStripItem i in cm.Items)t1+=i.Text+" | ";Console.WriteLine(t1);
  L("default all");Console.WriteLine("dev0 plays "+K(0)+", dev1 plays "+K(1));
  C(2);L("picked first");Console.WriteLine("dev0 plays "+K(0)+", dev1 plays "+K(1));
  C(3);L("picked second");Console.WriteLine("dev0 plays "+K(0)+", dev1 plays "+K(1));
  fSet(1,-1);P(300);L("second unplugged");R("label");fSet(2,-1);P(300);L("replugged");
  fSet(2,1);C(3);L("in use elsewhere");fSet(2,-1);P(2300);L("freed");
  if(a.Length>1){Environment.Exit(0);}
  C(0);L("back to all");Environment.Exit(0);}
 [DllImport("fakemidi.dll")]static extern void fSet(int c,int b);[DllImport("fakemidi.dll")]static extern int fOpen();[DllImport("fakemidi.dll")]static extern void fPlay(int i,int m);
 static IntPtr Native0(string c,IntPtr p){return FindWindowExW(p,IntPtr.Zero,c,null);}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowExW(IntPtr p,IntPtr a,string c,string t);
}
