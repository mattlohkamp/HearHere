using System;using System.Diagnostics;using System.IO;using HearHere;
class V{static void Main(string[] a){var ff=Directory.GetFiles(a[0]);Array.Sort(ff);int ok=0,bad=0;foreach(var f in ff){bool z=Path.GetFileName(f).StartsWith("fz");var w=Stopwatch.StartNew();Sample s=null;string e=null;var t0=new System.Threading.Timer(_=>Vgm.Cancel(),null,8000,-1);try{s=Vgm.Load(f);}catch(Exception x){e=x.Message;}
 t0.Dispose();long t1=w.ElapsedMilliseconds;var tm=new System.Threading.Timer(_=>Vgm.Cancel(),null,z?4000:60000,-1);if(s!=null&&s.Finish!=null)s.Finish(()=>z&&w.ElapsedMilliseconds>2000);tm.Dispose();if(e==null)ok++;else bad++;
 if(!z){Console.WriteLine(Path.GetFileName(f)+": "+(e??(s.Frames+" "+s.Loop+" "+s.LoopStart+"-"+s.LoopEnd+" ready "+t1+" ms, all "+w.ElapsedMilliseconds+" ms")));
 if(s!=null&&s.Frames<1000000){var en=new Engine();en.Rate=44100;en.NoteOn(s,60);int n=s.Frames*2;var l=new float[441];var r=new float[441];using(var b=new BinaryWriter(File.Create(Path.GetFileName(f)+".raw")))for(int i=0;i<n;i+=441){en.Render(l,r,441);foreach(var q in l)b.Write(q);}}}}
 Console.WriteLine("ok "+ok+" rejected "+bad+", no crash");}}
