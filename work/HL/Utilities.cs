using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.VisualBasic.FileIO;
using D=System.Collections.Generic.Dictionary<string,object>;
partial class Desk{
 string Wallpaper{get{return Path.Combine(data,"background.jpg");}}
 void LoadWallpaper(){
  if(!File.Exists(Wallpaper))return;
  Task.Run(()=>{try{if(new FileInfo(Wallpaper).Length<2050000)Send("wall",Convert.ToBase64String(File.ReadAllBytes(Wallpaper)));}catch{}});
 }
 void SaveWallpaper(string v){
  if(v.Length==0)File.Delete(Wallpaper);
  else{
   if(v.Length>2700000||!v.StartsWith("/9j/"))throw new IOException("无法加载背景图片");
   File.WriteAllBytes(Wallpaper+".new",Convert.FromBase64String(v));
   if(File.Exists(Wallpaper))File.Replace(Wallpaper+".new",Wallpaper,null);else File.Move(Wallpaper+".new",Wallpaper);
  }
  Send("wall",v);
 }
 [DllImport("user32.dll",EntryPoint="ShowWindowAsync")]static extern bool ShowOther(IntPtr handle,int cmd);
 [DllImport("user32.dll",EntryPoint="IsIconic")]static extern bool MiniOther(IntPtr handle);
 [DllImport("user32.dll",EntryPoint="IsZoomed")]static extern bool LargeOther(IntPtr handle);
 async void Arrange(string key,string mode){
  long raw;if(!long.TryParse(key,out raw))return;
  var h=new IntPtr(raw);uint id,prev;GetWindowThreadProcessId(h,out id);
  if(!windowIds.TryGetValue(h,out prev)||prev!=id)return;
  if(mode=="min"||mode=="max"||mode=="restore")ShowOther(h,mode=="min"?6:mode=="max"?3:9);
  else{
   var sc=Screen.FromHandle(h);var area=sc.WorkingArea;
   if(mode=="next"){
    var list=Screen.AllScreens;
    area=list[(Array.FindIndex(list,x=>x.DeviceName==sc.DeviceName)+1)%list.Length].WorkingArea;
   }
   if(LargeOther(h)||MiniOther(h)){ShowOther(h,9);await Task.Delay(130);}
   GetWindowThreadProcessId(h,out prev);if(prev!=id||closing)return;
   int w=mode=="next"||mode=="center"?area.Width*4/5:area.Width/2,ht=w==area.Width/2?area.Height:area.Height*4/5;
   if(!SetWindowPos(h,IntPtr.Zero,area.Left+(mode=="left"?0:mode=="right"?area.Width-w:(area.Width-w)/2),area.Top+(area.Height-ht)/2,w,ht,0x4014))Send("error","窗口拒绝更改位置");
  }
  await Task.Delay(170);if(!closing)WindowsList();
 }
 static readonly string[] Utilities={"OptionalFeatures.exe","SystemPropertiesPerformance.exe","resmon.exe","msinfo32.exe","charmap.exe","cleanmgr.exe","taskmgr.exe","devmgmt.msc","perfmon.exe","mobsync.exe"};
 static void OpenUtility(int i){
  if(i<0||i>=Utilities.Length)return;
  Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,Utilities[i]),i==8?"/rel":""){UseShellExecute=true});
 }
 static void TaskAction(int pid,string token,bool close){
  using(var p=Process.GetProcessById(pid)){
   if(pid<=4||pid==Process.GetCurrentProcess().Id||p.StartTime.ToFileTimeUtc().ToString()!=token||p.SessionId!=Process.GetCurrentProcess().SessionId)throw new InvalidOperationException("进程已变化或不可访问");
   if(close){if(p.MainWindowHandle==IntPtr.Zero||!p.CloseMainWindow())throw new InvalidOperationException("此进程没有可关闭的窗口");}
   else Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"/select,\""+p.MainModule.FileName+"\""){UseShellExecute=true});
  }
 }
 static readonly string[] explorerKeys={"HideFileExt","Hidden","ShowStatusBar","NavPaneExpandToCurrentFolder"};
 void ExplorerFlags(int i,int value){
  const string sub=@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
  int[] yes={0,1,1,1},no={1,2,0,0},defaults={1,2,1,0};
  if(i>=0&&i<explorerKeys.Length&&(value==0||value==1)){
   using(var key=Registry.CurrentUser.CreateSubKey(sub))
    key.SetValue(explorerKeys[i],value==1?yes[i]:no[i],RegistryValueKind.DWord);
   SHChangeNotify(0x8000000,0,IntPtr.Zero,IntPtr.Zero);
  }
  using(var key=Registry.CurrentUser.OpenSubKey(sub))
   Send("flags",explorerKeys.Select((name,n)=>Convert.ToInt32(key==null?defaults[n]:key.GetValue(name,defaults[n]))==yes[n]).ToArray());
 }
 class Candidate{public string path;public int kind;public long bytes,stamp;}
 List<Candidate> candidates=new List<Candidate>();
 bool cleaning;
 static bool SafeDir(DirectoryInfo d){for(;d!=null;d=d.Parent)if((d.Attributes&FileAttributes.ReparsePoint)!=0)return false;return true;}
 static bool Eligible(FileInfo f){
  return f.Exists&&f.Length>0&&f.LastWriteTimeUtc<DateTime.UtcNow.AddDays(-7)&&(f.Attributes&(FileAttributes.System|FileAttributes.ReadOnly|FileAttributes.ReparsePoint|FileAttributes.Offline))==0;
 }
 static List<Candidate> ScanOld(string temp,string crash){
  var list=new List<Candidate>();
  foreach(var path in new[]{temp,crash})try{
   var dir=new DirectoryInfo(path);if(!dir.Exists||dir.Parent==null||!SafeDir(dir))continue;
   foreach(var f in dir.EnumerateFiles())try{
    string ext=f.Extension.ToLowerInvariant();
    int kind=path==crash?(ext==".dmp"?2:-1):ext==".tmp"?0:ext==".log"||ext==".etl"?1:-1;
    if(kind>=0&&Eligible(f))list.Add(new Candidate{path=f.FullName,bytes=f.Length,stamp=f.LastWriteTimeUtc.Ticks,kind=kind});
   }catch{}
  }catch{}
  return list.OrderByDescending(x=>x.bytes).ToList();
 }
 async void CleanFiles(string choice){
  if(cleaning)return;cleaning=true;
  try{
   var temp=Path.GetTempPath();string crash=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CrashDumps");
   var selected=new HashSet<string>(choice.Split(','));
   int ok=0,bad=0;
   if(choice!="scan"){
    foreach(var x in candidates.Where(c=>selected.Contains(c.kind.ToString()))){
     if(closing)break;
     try{
      var f=new FileInfo(x.path);
      if(!Eligible(f)||!SafeDir(f.Directory)||f.Length!=x.bytes||f.LastWriteTimeUtc.Ticks!=x.stamp){bad++;continue;}
      using(var held=f.Open(FileMode.Open,FileAccess.Read,FileShare.None)){}
      FileSystem.DeleteFile(x.path,UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);
      ok++;
     }catch(OperationCanceledException){break;}catch{bad++;}
     if((bad+ok)%10==0)await Task.Delay(5);
    }
   }
   candidates=await Task.Run(()=>ScanOld(temp,crash));
   Send("trash",new{ok,bad,items=candidates.Select(c=>new{c.path,c.bytes,c.kind})});
  }catch(Exception e){Send("error",e.Message);Send("trash",null);}finally{cleaning=false;}
 }
 const string Blocked=@"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked";
 class Verb{public string name,scope,path,cls;public bool off;}
 List<Verb> verbs=new List<Verb>();
 static string ClsId(RegistryKey k){
  Guid g;return Guid.TryParse(k.GetValue("") as string,out g)?"{"+g.ToString().ToUpperInvariant()+"}":null;
 }
 static List<Verb> ReadVerbs(){
  var found=new List<Verb>();
  using(var blocks=Registry.CurrentUser.OpenSubKey(Blocked)){
   foreach(var scope in new[]{"*","Directory",@"Directory\Background","Drive","AllFilesystemObjects","Folder","DesktopBackground"})foreach(bool handler in new[]{false,true}){
    var basePath=scope+(handler?@"\shellex\ContextMenuHandlers":@"\shell");
    using(var root=Registry.ClassesRoot.OpenSubKey(basePath)){
     if(root==null)continue;
     foreach(string id in root.GetSubKeyNames())try{
      if(!handler&&new[]{"open","runas","find","explore","opennewwindow","opennewprocess","cmd","powershell","print","printto","properties"}.Contains(id.ToLowerInvariant()))continue;
      using(var k=root.OpenSubKey(id)){
       if(k==null)continue;string cls=handler?ClsId(k):null;
       if(handler&&cls==null)continue;
       string name=handler?id:Convert.ToString(k.GetValue("MUIVerb")??k.GetValue(""));
       if(string.IsNullOrWhiteSpace(name)||name.StartsWith("@"))name=id;
       if(handler){
        using(var c=Registry.ClassesRoot.OpenSubKey(@"CLSID\"+cls)){
         if(c==null)continue;
         string label=c.GetValue("") as string;if(id.StartsWith("{")&&!String.IsNullOrWhiteSpace(label))name=label;
         using(var lib=c.OpenSubKey("InProcServer32")){
          string dll=lib==null?null:lib.GetValue("") as string;
          if(String.IsNullOrEmpty(dll)||!Path.IsPathRooted(dll)||dll.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows),StringComparison.OrdinalIgnoreCase))continue;
         }
        }
       }
       if(!handler&&k.GetValue("ProgrammaticAccessOnly")!=null)continue;
       found.Add(new Verb{name=name.Replace("&",""),scope=scope,path=basePath+"\\"+id,cls=cls,off=handler?blocks!=null&&blocks.GetValue(cls)!=null:k.GetValue("LegacyDisable")!=null});
      }
     }catch{}
    }
   }
  }
  return found;
 }
 [DllImport("shell32.dll")]static extern void SHChangeNotify(uint ev,uint flags,IntPtr a,IntPtr b);
 void ContextItems(string ids,bool enable){
  if(!String.IsNullOrEmpty(ids)){
   int failed=0;
   foreach(string item in ids.Split(','))try{
    int n;if(!int.TryParse(item,out n)||n<0||n>=verbs.Count)continue;
    var v=verbs[n];if(v.off!=enable)continue;
    if(v.cls!=null){
     using(var b=Registry.CurrentUser.CreateSubKey(Blocked)){
      if(enable)b.DeleteValue(v.cls,false);else b.SetValue(v.cls,"HL");
     }
    }else{
     string key=@"Software\Classes\"+v.path;
     using(var user=Registry.CurrentUser.OpenSubKey(key,true))
     using(var machine=user==null?Registry.LocalMachine.OpenSubKey(key,true):null){
      var shell=user??machine;if(shell==null){failed++;continue;}
      if(enable)shell.DeleteValue("LegacyDisable",false);else shell.SetValue("LegacyDisable","");
     }
    }
   }catch{failed++;}
   SHChangeNotify(0x8000000,0,IntPtr.Zero,IntPtr.Zero);
   if(failed>0)Send("error","部分项目需要管理员权限");
  }
  verbs=ReadVerbs();Send("verbs",verbs);
 }
 [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool SetupGetInfDriverStoreLocationW(string inf,IntPtr platform,string locale,StringBuilder store,int size,out int required);
 static string PackagePath(string inf){
  if(!System.Text.RegularExpressions.Regex.IsMatch(inf,@"^oem[0-9]+\.inf$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))return null;
  var sb=new StringBuilder(1024);int n;
  if(!SetupGetInfDriverStoreLocationW(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"INF",inf),IntPtr.Zero,null,sb,sb.Capacity,out n))return null;
  string path=Path.GetDirectoryName(sb.ToString());
  return path.StartsWith(Path.Combine(Environment.SystemDirectory,@"DriverStore\FileRepository\"),StringComparison.OrdinalIgnoreCase)&&SafeDir(new DirectoryInfo(path))?path:null;
 }
 static IEnumerable<FileInfo> PackageFiles(DirectoryInfo dir){
  foreach(var f in dir.GetFiles())if((f.Attributes&FileAttributes.ReparsePoint)==0)yield return f;
  foreach(var d in dir.GetDirectories())if((d.Attributes&FileAttributes.ReparsePoint)==0)foreach(var f in PackageFiles(d))yield return f;
 }
 async Task BackupDriver(string inf){
  var path=PackagePath(inf);if(path==null)throw new IOException("无法读取驱动包");
  using(var pick=new FolderBrowserDialog()){
   if(pick.ShowDialog(this)!=DialogResult.OK)return;
   var dest=Path.Combine(pick.SelectedPath,Path.GetFileName(path)+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
   if(Directory.Exists(dest)||dest.StartsWith(path,StringComparison.OrdinalIgnoreCase))throw new IOException("请选择其他位置");
   await Task.Run(()=>{
    foreach(FileInfo f in PackageFiles(new DirectoryInfo(path))){
     string file=Path.Combine(dest,f.FullName.Substring(path.Length+1));Directory.CreateDirectory(Path.GetDirectoryName(file));f.CopyTo(file,false);
    }
   });
   Send("utilNote","备份完成");
  }
 }
}
