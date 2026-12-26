using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

// Receive make/break events for the double-tap gesture. No text translation or keystroke storage.
sealed class TapReceiver:NativeWindow,IDisposable {
 [StructLayout(LayoutKind.Sequential)]struct Device{public ushort page,usage;public uint flags;public IntPtr window;}
 [DllImport("user32")]static extern bool RegisterRawInputDevices(Device[] devices,uint n,uint size);
 [DllImport("user32")]static extern uint GetRawInputData(IntPtr input,uint command,IntPtr data,ref uint bytes,uint header);
 [DllImport("user32")]static extern uint GetMessageTime();
 readonly Action<int,bool,uint> press;
 IntPtr bytes=Marshal.AllocHGlobal(64);
 public bool ready;
 public TapReceiver(Action<int,bool,uint> callback){
  press=callback;CreateHandle(new CreateParams{Parent=new IntPtr(-3)});
  ready=Enable(true);
 }
 bool Enable(bool on){var d=new Device{page=1,usage=6,flags=on?256u:1u,window=on?Handle:IntPtr.Zero};return RegisterRawInputDevices(new[]{d},1,(uint)Marshal.SizeOf(d));}
 protected override void WndProc(ref Message m){
  if(m.Msg==255&&ready){
   uint n=64;
   if(GetRawInputData(m.LParam,0x10000003,bytes,ref n,24)==40&&Marshal.ReadInt32(bytes)==1){
    int vk=Marshal.ReadInt16(bytes,30),flags=Marshal.ReadInt16(bytes,26);
    if(vk==17)vk=(flags&2)!=0?163:162;
    if(vk==160||vk==161)vk=16;
    press(vk,(flags&1)==0,GetMessageTime());
   }
  }
  base.WndProc(ref m);
 }
 public void Dispose(){if(ready)Enable(false);ready=false;DestroyHandle();Marshal.FreeHGlobal(bytes);}
}
partial class Desk {
 TapReceiver receiver;
 Action gestureTest;
 void Gesture(int vk,bool make,uint ms){
  bool match=vk==tap||tap==17&&(vk==162||vk==163);
  if(!match){if(make){interrupted=true;released=0;}return;}
  if(make){
   if(!down){down=true;pressAt=ms;interrupted=gestureTest==null&&(Held(18)||Held(91)||Held(92)||Held(tap==16?17:16));}
   return;
  }
  if(!down)return;
  down=false;
  if(interrupted||ms-pressAt>390){released=0;return;}
  if(released>0&&ms>=released&&ms-released<510){released=0;if(gestureTest!=null)gestureTest();else UI(ToggleFinder);}else released=ms;
 }
 [DllImport("user32")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32")]static extern bool ShowWindowAsync(IntPtr h,int cmd);
 async void SetPinned(IntPtr h,bool top,uint id){
  if(top&&IsIconic(h))ShowWindowAsync(h,9);
  if(!SetWindowPos(h,new IntPtr(top?-1:-2),0,0,0,0,0x4013)){Send("error","窗口拒绝更改置顶状态");WindowsList();return;}
  if(top){pinned[h]=id;SetForegroundWindow(h);}else pinned.Remove(h);
  Send("changedPin",new{key=h.ToInt64(),pin=top});
  foreach(int ms in new[]{70,210,420}){
   await Task.Delay(ms);if(closing)return;
   uint live;GetWindowThreadProcessId(h,out live);if(live!=id)break;
   if(((GetWindowLongW(h,-20)&8)!=0)==top){
    if(!top&&Visible&&!IsIconic(Handle)&&GetForegroundWindow()==Handle)
      SetWindowPos(h,Handle,0,0,0,0,0x4013);
    break;
   }
  }
  WindowsList();
 }
 async void WebIcons(Catalog.Item[] items,int sequence){
  var icons=new List<object>();
  for(int i=0;i<items.Length;i++){
   if(closing||sequence!=webSeq)return;
   var f=items[i];var png=await Task.Run(()=>ShellImages.Get(f));
   if(png!=null)icons.Add(new{i,image=Convert.ToBase64String(png)});
   if(i%10==9||i==items.Length-1){Send("fileIcons",new{sequence,icons});icons=new List<object>();}
  }
 }
}
static class ShellImages{
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Info{
  public IntPtr icon;public int index;public uint attributes;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string name;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string type;
 }
 [DllImport("shell32",CharSet=CharSet.Unicode)]static extern IntPtr SHGetFileInfoW(string path,uint attr,out Info info,uint size,uint flags);
 [DllImport("user32")]static extern bool DestroyIcon(IntPtr h);
 static readonly Dictionary<string,byte[]> cache=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
 public static byte[] Get(Catalog.Item f){
  try{
   string ext=Path.GetExtension(f.path).ToLowerInvariant();
   bool exact=ext==".exe"||ext==".lnk"||ext==".ico";
   string key=f.kind==1?"folder":exact?f.path:"type"+ext;byte[] b;
   lock(cache)if(cache.TryGetValue(key,out b))return b;
   Info info;
   if(SHGetFileInfoW(exact?f.path:"file"+ext,f.kind==1?16u:128u,out info,(uint)Marshal.SizeOf(typeof(Info)),exact?256u:272u)==IntPtr.Zero||info.icon==IntPtr.Zero)return null;
   try{using(var ico=Icon.FromHandle(info.icon))using(var img=ico.ToBitmap())using(var s=new MemoryStream()){img.Save(s,System.Drawing.Imaging.ImageFormat.Png);b=s.ToArray();}}finally{DestroyIcon(info.icon);}
   lock(cache){if(cache.Count>480)cache.Clear();cache[key]=b;}return b;
  }catch{return null;}
 }
}
