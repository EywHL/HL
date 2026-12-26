using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
using Microsoft.Win32;
using D=System.Collections.Generic.Dictionary<string,object>;
using Timer=System.Windows.Forms.Timer;

partial class Desk:IMessageFilter{
 const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string StartName="HL Desktop";
 [DllImport("user32")]static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint vk);
 [DllImport("user32")]static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("shell32",CharSet=CharSet.Unicode)]static extern bool SHObjectProperties(IntPtr owner,uint type,string name,string page);
 [DllImport("user32")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 [DllImport("user32")]static extern int GetWindowLongW(IntPtr h,int index);
 [DllImport("user32")]static extern bool IsWindow(IntPtr h);
 [DllImport("user32")]static extern bool IsWindowVisible(IntPtr h);
 readonly Timer tapTimer=new Timer{Interval=20};
 Catalog catalog; FinderBox quickBox;
 int searchGeneration,quickGeneration;
 int tap=17,combo=32,mods=3;
 bool comboOK,pinOK,down,interrupted;
 long pressAt,released;
 Catalog.Item[] webFiles=new Catalog.Item[0];
 int webSeq;
 readonly Dictionary<IntPtr,uint> pinned=new Dictionary<IntPtr,uint>();
 string FinderPrefs{get{return Path.Combine(data,"hotkeys8.txt");}}
 static bool AutoStart(){
  using(var k=Registry.CurrentUser.OpenSubKey(RunKey))return k!=null&&String.Equals(k.GetValue(StartName) as string,StartLine,StringComparison.OrdinalIgnoreCase)&&!Disabled(new Registered{sub="Run",name=StartName});
 }
 static string StartLine{get{return "\""+Application.ExecutablePath+"\" --background";}}
 void ConfigureStart(bool on){
  using(var k=Registry.CurrentUser.CreateSubKey(RunKey)){
   if(on){k.SetValue(StartName,StartLine);ChangeStart(new Registered{name=StartName,sub="Run",key=RunKey,cmd=StartLine},true); }
   else if(AutoStart())k.DeleteValue(StartName,false);
  }
  FinderStatus();
 }
 void SetKeys(int ctrl,int key,int mod,bool store){
  if(!new[]{0,17,162,163,16}.Contains(ctrl)||!(key==0||key==32||key>=65&&key<=90||key>=112&&key<=122)||!new[]{3,5,6,9}.Contains(mod))return;
  if(comboOK)UnregisterHotKey(IntPtr.Zero,8131);
  comboOK=key!=0&&RegisterHotKey(IntPtr.Zero,8131,(uint)(mod|0x4000),(uint)key);
  if(store&&!comboOK&&key!=0){
   comboOK=combo!=0&&RegisterHotKey(IntPtr.Zero,8131,(uint)(mods|0x4000),(uint)combo);
   Send("error","组合键被占用，已保留原设置");FinderStatus();return;
  }
  tap=ctrl;combo=key;mods=mod;if(receiver!=null){receiver.Dispose();receiver=null;}if(tap!=0)receiver=new TapReceiver(Gesture);tapTimer.Enabled=receiver!=null&&!receiver.ready;released=0;down=false;
  if(store)File.WriteAllText(FinderPrefs,tap+" "+combo+" "+mods);
  FinderStatus();
 }
 public bool PreFilterMessage(ref Message m){
  if(m.Msg!=0x312||m.HWnd!=IntPtr.Zero)return false;
  int id=m.WParam.ToInt32();if(id!=8131&&id!=8132)return false;
  released=0;interrupted=true;
  if(id==8131)ToggleFinder();else try{PinWindow(GetForegroundWindow());}catch(Exception ex){Send("error",ex.Message);}
  return true;
 }
 struct LastInput{public uint size,time;}
 [DllImport("user32")] static extern bool GetLastInputInfo(ref LastInput info);
 uint pressTime;
 void TapTick(){
  bool now=Held(tap);
  if(!now&&!down)return;
  long t=Stopwatch.GetTimestamp()*1000/Stopwatch.Frequency;
  var info=new LastInput{size=8};GetLastInputInfo(ref info);
  if(now&&!down){pressAt=t;pressTime=info.time;interrupted=false;}
  if(now&&(info.time!=pressTime||Held(18)||Held(91)||Held(92)||Held(tap==16?17:16)))interrupted=true;
  if(!now&&down){
   if(!interrupted&&t-pressAt<320){
    if(released!=0&&t-released<440){released=0;ToggleFinder();}
    else released=t;
   }else released=0;
  }
  down=now;
 }
 void StartFinder(){
  if(qa!=null)return;
  Application.AddMessageFilter(this);
  tapTimer.Tick+=(s,e)=>TapTick();
  pinOK=RegisterHotKey(IntPtr.Zero,8132,0x4003,80);
  try{var a=File.ReadAllText(FinderPrefs).Split(' ').Select(int.Parse).ToArray();if(a.Length==3)SetKeys(a[0],a[1],a[2],false);}catch{}
  if(!tapTimer.Enabled&&receiver==null&&!comboOK&&!File.Exists(FinderPrefs))SetKeys(17,32,3,false);
  catalog=new Catalog(data,DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed&&d.IsReady).Select(d=>d.Name).ToArray());
  catalog.Start();
 }
 void EndFinder(){
  if(qa!=null)return;
  Application.RemoveMessageFilter(this);tapTimer.Dispose();if(receiver!=null)receiver.Dispose();
  if(comboOK)UnregisterHotKey(IntPtr.Zero,8131);if(pinOK)UnregisterHotKey(IntPtr.Zero,8132);
  if(catalog!=null)catalog.Dispose();
  if(quickBox!=null)quickBox.Dispose();
  foreach(var p in pinned.ToArray()){uint id;GetWindowThreadProcessId(p.Key,out id);if(id==p.Value)SetWindowPos(p.Key,new IntPtr(-2),0,0,0,0,0x13);}
 }
 void FinderStatus(){
  if(qa!=null)return;
  Send("finderStatus",new{tap,combo,mods,comboOK,pinOK,auto=AutoStart(),count=catalog==null?0:catalog.count,busy=catalog==null||catalog.busy,miss=catalog==null?0:catalog.miss});
 }
 void ToggleFinder(){
  try{
   if(catalog==null)return;
   if(quickBox==null||quickBox.IsDisposed)quickBox=new FinderBox(this);
   if(quickBox.Visible)quickBox.Hide();else quickBox.Pop();
  }catch(Exception e){Error(e);}
 }
 public void CancelQuickQuery(){quickGeneration++;}
 public void ShowFiles(string text){
  RevealDesktop();SetForegroundWindow(Handle);
  Send("fullSearch",text);
 }
 public async void QueryFiles(Catalog.Request r,int serial){
  if(catalog==null)return;
  int generation=r.quick?++quickGeneration:++searchGeneration;
  Func<bool> stale=()=>closing||generation!=(r.quick?quickGeneration:searchGeneration);
  try{
   var result=await Task.Run(()=>catalog.Search(r,stale));if(stale()||result==null)return;
   if(r.quick){if(quickBox!=null&&quickBox.Visible)quickBox.Results(result);}
   else{webFiles=result.rows;webSeq=serial;Send("found",new{serial,result});WebIcons(webFiles,serial);}
  }catch(Exception e){Send("error",e.Message);}
 }
 static object Peek(Catalog.Item f){
  string p=f.path,ext=Path.GetExtension(p).ToLowerInvariant().TrimStart('.'),note="",image="";
  var attrs=File.GetAttributes(p);
  if((attrs&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.Directory))==0){
   if(new[]{"txt","md","csv","tsv","ini","json","xml","log","css","cs","js","py","html","yaml","yml"}.Contains(ext)){
    using(var fs=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
    using(var rd=new StreamReader(fs,System.Text.Encoding.UTF8,true)){
     char[] buffer=new char[8192];int read=rd.ReadBlock(buffer,0,buffer.Length);
     note=new string(buffer,0,read)+(read==buffer.Length?"\n…":"");
    }
   }else if(new[]{"png","jpg","jpeg","bmp","gif","webp"}.Contains(ext)){
    using(var fs=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
    using(var rd=new BinaryReader(fs)){
     if(fs.Length<=6291456)image="data:image/"+(ext=="jpg"?"jpeg":ext)+";base64,"+Convert.ToBase64String(rd.ReadBytes((int)fs.Length));
     else note="超过 6 MB，仅显示文件信息。";
    }
   }
  }
  return new{f.name,f.date,f.path,f.size,note,image};
 }
 int peekSerial;
 async void ShowPeek(Catalog.Item f){
  int n=++peekSerial;
  try{
   if(!ready)throw new Exception("主界面正在启动，请稍后重试");
   var item=await Task.Run(()=>Peek(f));if(n!=peekSerial||closing)return;
   RevealDesktop();SetForegroundWindow(Handle);Send("peek",item);
  }catch(Exception e){Error(e);}
 }
 public void RunItem(Catalog.Item f,string verb){
  try{
   string p=f.path;
   if(!File.Exists(p)&&!Directory.Exists(p))throw new Exception("此项目已移动或删除，请刷新索引。");
   switch(verb){
    case "star":catalog.Mark(p,"star");Send("notice",catalog.Starred(p)?"已收藏":"已取消收藏");break;
    case "locate":using(Process.Start("explorer.exe","/select,\""+p+"\"")){}break;
    case "properties":if(!SHObjectProperties(IntPtr.Zero,2,p,null))throw new Exception("未能打开文件属性");break;
    case "path":Clipboard.SetText(p);Send("notice","已复制完整路径");break;
    case "copy":var paths=new System.Collections.Specialized.StringCollection();paths.Add(p);Clipboard.SetFileDropList(paths);Send("notice","已复制项目");break;
    case "preview":ShowPeek(f);break;
    case "cut":
     var obj=new DataObject();var cut=new System.Collections.Specialized.StringCollection();cut.Add(p);
     obj.SetFileDropList(cut);obj.SetData("Preferred DropEffect",new MemoryStream(BitConverter.GetBytes(2)));
     Clipboard.SetDataObject(obj,true);Send("notice","已剪切，粘贴时移动");break;
    case "open":
     if(String.Equals(p,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase)){RevealDesktop();}
     else{
      if(Directory.Exists(p)){using(Process.Start("explorer.exe","\""+p+"\"")){}}
      else{
       if(RegexRisk(p)&&MessageBox.Show(global::Labels.Text("运行这个文件？\n")+p,global::Labels.Text("HL · 请核对来源"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
       using(Process.Start(new ProcessStartInfo(p){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(p)})){}
      }
     }
     catalog.Mark(p,"use");break;
   }
  }catch(Exception e){Error(e);}
 }
 static bool RegexRisk(string p){
  string ext=Path.GetExtension(p).ToLowerInvariant();
  return new[]{".cmd",".bat",".ps1",".vbs",".js",".scr",".reg",".com",".msi",".hta",".wsf"}.Contains(ext)||
   (ext==".lnk"||ext==".exe")&&System.Text.RegularExpressions.Regex.IsMatch(p,@"\\(Temp|Downloads|Cache|INetCache)\\",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 }
 public ContextMenuStrip FileMenu(Catalog.Item f,Action<string> run){
  var menu=new ContextMenuStrip{ShowImageMargin=false,Font=new Font("Microsoft YaHei UI",10)};
  string[] actions={"open","locate","preview","star","copy","cut","path","properties"};
  string[] names={"打开","打开所在文件夹","预览",catalog.Starred(f.path)?"取消收藏":"加入收藏","复制文件或文件夹","剪切","复制完整路径","查看属性"};
  for(int i=0;i<names.Length;i++){
   if(i==3||i==7)menu.Items.Add(new ToolStripSeparator());
   string v=actions[i];menu.Items.Add(Labels.Text(names[i])+(i==0?"     Enter":i==2?"     Alt + P":""),null,(s,e)=>run(v));
  }
  Labels.Theme(menu);menu.Closed+=(s,e)=>BeginInvoke(new Action(menu.Dispose));return menu;
 }
 void FileCommand(D q,string v){
  if(v=="show"){ToggleFinder();return;}
  if(v=="status"){FinderStatus();return;}
  if(v=="auto"){ConfigureStart(Num(q,"on",0)==1);return;}
  if(v=="keys"){SetKeys(Num(q,"tap",17),Num(q,"combo",32),Num(q,"mods",3),true);return;}
  if(v=="query"){
   var request=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Catalog.Request>(Str(q,"options"));
   request.page=Math.Max(0,Math.Min(request.page,1000000));request.quick=false;
   QueryFiles(request,Num(q,"serial",0));return;
  }
  if(v=="refresh"){catalog.Refresh();return;}
  if(v=="clear"){catalog.Mark("","clear");return;}
  int i=Num(q,"i",-1);if(i<0||i>=webFiles.Length||Num(q,"serial",-1)!=webSeq)return;
  var f=webFiles[i];if(v=="menu"){ShowFileMenu(this,FileMenu(f,verb=>{RunItem(f,verb);if(verb=="star")Send("reloadFiles",true);}));}
  else RunItem(f,v);
 }
 readonly Dictionary<IntPtr,uint> windowIds=new Dictionary<IntPtr,uint>();
 delegate bool WindowVisitor(IntPtr hwnd,IntPtr data);
 [DllImport("user32")]static extern bool EnumWindows(WindowVisitor cb,IntPtr data);
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetWindowTextW(IntPtr h,System.Text.StringBuilder s,int limit);
 void WindowsList(){
  var rows=new List<object>();windowIds.Clear();uint self=(uint)System.Diagnostics.Process.GetCurrentProcess().Id;
  EnumWindows((h,d)=>{
   
   uint id;GetWindowThreadProcessId(h,out id);if(id==self||(!ManagedHidden(h,id)&&(!IsWindowVisible(h)||(GetWindowLongW(h,-20)&128)!=0)))return true;
   var text=new System.Text.StringBuilder(512);if(GetWindowTextW(h,text,512)==0)return true;
   string name="";try{using(var p=Process.GetProcessById((int)id))name=p.ProcessName;}catch{}
   windowIds[h]=id;rows.Add(ManagedInfo(h,id,text.ToString(),name));return true;
  },IntPtr.Zero);Send("windows",rows);
 }
 void PinWindow(IntPtr h){
  uint id;GetWindowThreadProcessId(h,out id);
  if(!IsWindow(h)||id==(uint)Process.GetCurrentProcess().Id||h==IntPtr.Zero)return;
  bool top=(GetWindowLongW(h,-20)&8)!=0;
  SetPinned(h,!top,id);
 }
 void PinCommand(string value,bool desired){
  if(value=="list"){WindowsList();return;}
  IntPtr h=new IntPtr(long.Parse(value));uint id;GetWindowThreadProcessId(h,out id);
  if(windowIds.ContainsKey(h)&&windowIds[h]==id)SetPinned(h,desired,id);
 }
}
