using System;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Forms=System.Windows.Forms;
namespace HL {
sealed class Passive : IDisposable {
 [DllImport("pdh")] static extern uint PdhOpenQueryW(IntPtr source,IntPtr user,out IntPtr query);
 [DllImport("pdh",CharSet=CharSet.Unicode)]static extern uint PdhAddEnglishCounterW(IntPtr query,string name,IntPtr user,out IntPtr counter);
 [DllImport("pdh")]static extern uint PdhCollectQueryData(IntPtr query);
 [DllImport("pdh")]static extern uint PdhGetFormattedCounterArrayW(IntPtr counter,uint format,ref uint size,out uint count,IntPtr buffer);
 [DllImport("pdh")]static extern uint PdhCloseQuery(IntPtr query);
 IntPtr q,c,buf=IntPtr.Zero;
 public int[] filter;
 public Passive(){
  if(PdhOpenQueryW(IntPtr.Zero,IntPtr.Zero,out q)==0)PdhAddEnglishCounterW(q,@"\GPU Engine(*)\Utilization Percentage",IntPtr.Zero,out c);
  buf=Marshal.AllocHGlobal(524288);
 }
 public void Read(Reading r){
  if(c==IntPtr.Zero||PdhCollectQueryData(q)!=0)return;
  uint len=524288,count;
  if(PdhGetFormattedCounterArrayW(c,512,ref len,out count,buf)!=0||count>21845)return;
  var totals=new Dictionary<string,double>();
  for(int i=0;i<count;i++){
   IntPtr row=IntPtr.Add(buf,i*24);
   if(Marshal.ReadInt32(row,8)>1)continue;
   string name=Marshal.PtrToStringUni(Marshal.ReadIntPtr(row));int k=name.IndexOf("luid");
   if(k<0)continue;
   if(filter!=null&&!filter.Any(id=>name.StartsWith("pid_"+id+"_")))continue;
   string key=name.Substring(k).Split('#')[0];double value;
   totals.TryGetValue(key,out value);totals[key]=value+BitConverter.Int64BitsToDouble(Marshal.ReadInt64(row,16));
  }
  foreach(var pair in totals){
   int end=pair.Key.IndexOf("_phys_",StringComparison.OrdinalIgnoreCase);if(end<0||Double.IsNaN(pair.Value))continue;
   string luid=pair.Key.Substring(0,end);double high;
   r.PerGpu.TryGetValue(luid,out high);r.PerGpu[luid]=Math.Min(100,Math.Max(high,pair.Value));
  }
  if(totals.Count>0)r.Gpu=Math.Min(100,totals.Values.Max());
 }
 public void Dispose(){if(q!=IntPtr.Zero)PdhCloseQuery(q);if(buf!=IntPtr.Zero)Marshal.FreeHGlobal(buf);q=c=buf=IntPtr.Zero;}
}
partial class MainWindow {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassNameW(IntPtr h,System.Text.StringBuilder s,int n);
 [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out NativeRect r);
 [StructLayout(LayoutKind.Sequential)]struct NativeRect{public int l,t,r,b;}
 public volatile bool Quiet,Busy,NeedGraphics;
 public Func<Reading> Extra;
 bool autoGame=true;string scene="";
 void Scene(Reading reading){
  var h=CurrentWindow();NativeRect r;
  var screen=Forms.Screen.FromHandle(h);var b=screen.Bounds;
  var name=new System.Text.StringBuilder(128); GetClassNameW(h,name,128);
  bool full=!new[]{"WorkerW","Progman","Shell_TrayWnd"}.Contains(name.ToString())&&h!=IntPtr.Zero&&h!=hwnd&&GetWindowRect(h,out r)&&r.l<=b.Left+2&&r.t<=b.Top+2&&r.r>=b.Right-2&&r.b>=b.Bottom-2;
  bool gaming=full||reading.Fps>=25;
  if(autoGame)face.Gaming=gaming;
  NeedGraphics=IsVisible&&(face.Fields.Contains("W")||face.Fields.Contains("TEMP")||face.Page==1&&face.Tab==0);
  string next=full&&autoGame&&IsVisible&&face.Page==0?screen.DeviceName:"";
  if(scene==next)return;scene=next;
  if(next==""){LayoutAtHome();return;}
  uint dpi=GetDpiForWindow(h);double scale=dpi>0?dpi/96d:factor;
  SetWindowPos(hwnd,face.Pin?new IntPtr(-1):IntPtr.Zero,b.Right-(int)(Width*scale)-20,b.Top+20,0,0,0x11);
 }
 public void Configure(string[] fields,string[] colors,string font,bool automatic,int transparency){
  face.Fields=fields;face.Inks=colors;face.MiniFont=new Typeface(font);
  autoGame=automatic;if(!automatic)face.Gaming=false;
  if(transparency>=0)OpacitySetting(transparency);
  face.InvalidateVisual();Save();
 }
}
}
