using System;using System.IO;using System.Diagnostics;using HearHere;
class T{
 static float[][] Play(Sample s,int note,double on,double off,int rate){var e=new Engine();e.Rate=rate;e.NoteOn(s,note);int n=(int)(on*rate),m=(int)(off*rate);var L=new float[n+m];var R=new float[n+m];
  var l=new float[480];var r=new float[480];bool rel=false;for(int i=0;i<n+m;i+=480){if(!rel&&i>=n){e.NoteOff(note);rel=true;}int c=Math.Min(480,n+m-i);e.Render(l,r,c);Array.Copy(l,0,L,i,c);Array.Copy(r,0,R,i,c);}return new[]{L,R};}
 static void W(string p,float[][] x){using(var b=new BinaryWriter(File.Create(p)))for(int i=0;i<x[0].Length;i++){b.Write(x[0][i]);b.Write(x[1][i]);}}
 static void Main(string[] a){var s=Wav.Load(a[0]);Console.WriteLine("{0} {1} {2} {3} {4} {5}",s.Frames,s.Rate,s.Root,s.Loop,s.LoopStart,s.LoopEnd);
  W("n60_44.raw",Play(s,60,20,1,44100));W("n67_48.raw",Play(s,67,12,1,48000));W("n48_48.raw",Play(s,48,30,1,48000));
  foreach(var f in Directory.GetFiles("fx","*.wav")){try{var q=Wav.Load(f);var o=Play(q,60,3,.3,44100);W(f+".raw",o);Console.WriteLine("{0}: {1} frames root {2} {3} {4}-{5}",f,q.Frames,q.Root,q.Loop,q.LoopStart,q.LoopEnd);}catch(Exception e){Console.WriteLine(f+": "+e.Message);}}
  var en=new Engine();for(int i=0;i<10;i++)en.NoteOn(s,60+i*2);var l=new float[480];var r=new float[480];var w=Stopwatch.StartNew();for(int i=0;i<1000;i++)en.Render(l,r,480);Console.WriteLine("10 voices, 10s audio: "+w.ElapsedMilliseconds+" ms");}
}
