using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using D=System.Collections.Generic.Dictionary<string,object>;

partial class Desk {
 void ResizeFrame(int edge){
  if(maxed||fullscreen||edge<1||edge>8||!Held(SystemInformation.MouseButtonsSwapped?2:1))return;
  ReleaseCapture();SendMessageW(Handle,0x112,(IntPtr)(0xF000+edge),IntPtr.Zero);
 }
 string NoteFile{get{return Path.Combine(data,"notebook.txt");}}
 string pendingNote;
 readonly Timer noteWait=new Timer{Interval=350};
 void LoadNote(){
  noteWait.Tick+=(s,e)=>FlushNote();
  try{if(File.Exists(NoteFile))Send("notes",File.ReadAllText(NoteFile));}catch(Exception e){Send("error",e.Message);}
 }
 void SaveNote(string value){
  if(value.Length>60000)return;
  pendingNote=value;noteWait.Stop();noteWait.Start();
 }
 void FlushNote(){
  noteWait.Stop();if(pendingNote==null)return;
  try{
   var tmp=NoteFile+".new";
   File.WriteAllText(tmp,pendingNote,new UTF8Encoding(false));
   if(File.Exists(NoteFile))File.Replace(tmp,NoteFile,null);else File.Move(tmp,NoteFile);
   pendingNote=null;
  }catch(Exception e){Send("error",e.Message);}
 }
 [StructLayout(LayoutKind.Sequential)] struct FrameRect { public int left,top,right,bottom; }
 [StructLayout(LayoutKind.Sequential)] struct WinPlace { public int len,flags,show;public Point min,max;public FrameRect normal; }
 [DllImport("user32")]static extern bool GetWindowPlacement(IntPtr h,ref WinPlace p);
 [DllImport("user32")]static extern bool SetWindowPlacement(IntPtr h,ref WinPlace p);
 [DllImport("user32")]static extern bool GetWindowRect(IntPtr h,out FrameRect r);
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetClassNameW(IntPtr h,StringBuilder name,int count);
 [DllImport("user32",SetLastError=true)]static extern int SetWindowLongW(IntPtr h,int i,int bits);
 [DllImport("user32")]static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32")]static extern IntPtr GetAncestor(IntPtr h,int mode);
 [DllImport("user32")]static extern bool EnumChildWindows(IntPtr h,WindowVisitor visitor,IntPtr data);
 [DllImport("user32")]static extern bool PostMessageW(IntPtr h,int msg,IntPtr w,IntPtr l);
 sealed class BeforeFrame {
  public uint pid;public int style,ex;public WinPlace place;public bool hide,modified,full;
 }
 readonly Dictionary<IntPtr,BeforeFrame> beforeFrame=new Dictionary<IntPtr,BeforeFrame>();
 static string FrameClass(IntPtr h){
  var b=new StringBuilder(256);GetClassNameW(h,b,b.Capacity);return b.ToString();
 }
 static bool SameWindow(IntPtr h,uint id){
  uint now;return IsWindow(h)&&GetWindowThreadProcessId(h,out now)!=0&&id==now;
 }
 bool ManagedHidden(IntPtr h,uint id){
  BeforeFrame x;return beforeFrame.TryGetValue(h,out x)&&x.pid==id&&x.hide;
 }
 object ManagedInfo(IntPtr h,uint id,string text,string name){
  string path="",icon="";
  try{
   using(var p=Process.GetProcessById((int)id))path=p.MainModule.FileName;
   if(!path.StartsWith(@"\\")&&Path.GetExtension(path).Equals(".exe",StringComparison.OrdinalIgnoreCase)){
    var img=ShellImages.Get(new Catalog.Item{path=path,name=name});
    if(img!=null)icon=Convert.ToBase64String(img);
   }
  }catch{}
  FrameRect r;GetWindowRect(h,out r);
  return new {key=h.ToInt64(),pid=id,min=MiniOther(h),max=LargeOther(h),title=text,name,path,icon,cls=FrameClass(h),pin=(GetWindowLongW(h,-20)&8)!=0,
    hidden=!IsWindowVisible(h),left=r.left,top=r.top,w=r.right-r.left,height=r.bottom-r.top};
 }
 // Change frame bits only. Never overwrite application-owned state such as disabled or layered.
 const int FrameMask=0x00C40000,EdgeMask=0x00020301;
 static void FrameBits(IntPtr h,int index,int mask,int want){
  int old=GetWindowLongW(h,index),next=(old&~mask)|(want&mask);
  if(next!=old&&SetWindowLongW(h,index,next)==0&&Marshal.GetLastWin32Error()!=0)throw new System.ComponentModel.Win32Exception();
 }
 void RestoreOne(IntPtr h,BeforeFrame x){
  if(!SameWindow(h,x.pid))return;
  if(x.hide)ShowOther(h,8);
  if(x.modified){FrameBits(h,-16,FrameMask,x.style);FrameBits(h,-20,EdgeMask,x.ex);}
  if(!SetWindowPos(h,new IntPtr((x.ex&8)!=0?-1:-2),0,0,0,0,0x4033))throw new IOException("无法恢复窗口");
  var placement=x.place;placement.flags|=4;
  if(!SetWindowPlacement(h,ref placement))throw new IOException("无法恢复窗口");
  pinned.Remove(h);
 }
 void RestoreManaged(){
  FlushNote();noteWait.Dispose();
  foreach(var pair in beforeFrame)if(pair.Value.hide||pair.Value.modified)try{RestoreOne(pair.Key,pair.Value);}catch{}
 }
 async Task WindowAction(string mode,D q){
  if(mode=="pick"){
   var picked=GetAncestor(WindowFromPoint(Cursor.Position),2);
   WindowsList();
   if(windowIds.ContainsKey(picked))Send("pickedWindow",picked.ToInt64());else Send("error","请选取其他应用窗口");
   return;
  }
  long raw;if(!long.TryParse(Str(q,"key"),out raw))return;
  var h=new IntPtr(raw);uint id;
  if(!windowIds.TryGetValue(h,out id)||!SameWindow(h,id)){WindowsList();Send("error","窗口已关闭");return;}
  if(mode=="tree"){
   var s=new StringBuilder(FrameClass(h));int count=0;
   EnumChildWindows(h,(child,d)=>{
    FrameRect r;GetWindowRect(child,out r);s.AppendLine().Append("   ").Append(FrameClass(child)).Append("   ").Append(r.right-r.left).Append(" × ").Append(r.bottom-r.top);
    return ++count<120;
   },IntPtr.Zero);Send("controlSummary",s.ToString());return;
  }
  if(mode=="close"){
   if(!PostMessageW(h,0x10,IntPtr.Zero,IntPtr.Zero))throw new IOException("窗口拒绝关闭");
  }else{
   BeforeFrame x;
   if(!beforeFrame.TryGetValue(h,out x)||x.pid!=id){
    x=new BeforeFrame{pid=id,style=GetWindowLongW(h,-16),ex=GetWindowLongW(h,-20)};
    x.place.len=Marshal.SizeOf(typeof(WinPlace));if(!GetWindowPlacement(h,ref x.place))return;
    beforeFrame[h]=x;
   }
   if(mode=="undo"){RestoreOne(h,x);beforeFrame.Remove(h);}
   else if(mode=="pin"){SetPinned(h,(GetWindowLongW(h,-20)&8)==0,id);return;}
   else if(mode=="hide"||mode=="show"){
    bool hide=mode=="hide";
    if(!ShowOther(h,hide?0:5))throw new IOException("无法更改窗口状态");
    x.hide=hide;
   }else if(mode=="borderless"||mode=="full"||mode=="normal"){
    if(LargeOther(h)||MiniOther(h)||x.hide){ShowOther(h,9);await Task.Delay(140);if(closing||!SameWindow(h,id))return;}
    x.modified=true;
    FrameBits(h,-16,FrameMask,mode=="normal"?FrameMask:0);
    FrameBits(h,-20,EdgeMask,mode=="normal"?x.ex:0);
    Rectangle r=Screen.FromHandle(h).Bounds;
    if(mode=="normal"||(x.full&&mode=="borderless")){
     var p=x.place;p.show=qa==null?1:0;p.flags=4;if(!SetWindowPlacement(h,ref p))throw new IOException("无法恢复窗口");
    }
    x.full=mode=="full";
    if(!SetWindowPos(h,IntPtr.Zero,r.Left,r.Top,r.Width,r.Height,mode=="full"?0x4034u:0x4037u))throw new IOException("无法更改窗口状态");
   }else if(mode=="min"||mode=="max"||mode=="restore"||mode=="center"||mode=="left"||mode=="right"||mode=="next"){Arrange(raw.ToString(),mode);return;}
  }
  await Task.Delay(170);if(!closing&&qa==null)WindowsList();
 }
}
