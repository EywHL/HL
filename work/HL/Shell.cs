using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
partial class Desk {
 volatile HL.MainWindow widget;
 volatile HL.Reading telemetry;
 EventWaitHandle wake=new EventWaitHandle(false,EventResetMode.AutoReset);
 volatile bool cancelFiles;
 bool scanning,maxed;
 string LoadAppearance(){try{return File.ReadAllText(Path.Combine(data,"theme6.json"));}catch{return "{}";}}
 void StartOverlay(){
  var th=new Thread(()=>{
   try{
    System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
    var app=new System.Windows.Application();
    var w=new HL.MainWindow(qa,wake);
    w.Extra=()=>gpuCache;w.Updated=r=>telemetry=r;
    w.OnState=(pin,visible)=>Send("miniState",new{pin,visible});
    w.ToStudio=png=>UI(()=>{RevealDesktop();Send("shotEdit",png);});
    w.Desktop=k=>UI(()=>{if(k=="search"){ToggleFinder();return;}RevealDesktop();Send("detail",k);});
    w.Quit=()=>UI(()=>{Show();Close();});
    w.Loaded+=delegate{
      widget=w;var cfg=LoadAppearance();ApplyMini(cfg);
      bool show=qa==null;
      try{var prefs=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<MiniOptions>(cfg);if(prefs!=null&&prefs.showBar==false)show=false;}catch{}
      if(!show)w.Hide();else w.ControlHL("bar");
      if(closing)w.Close();
    };
    app.Run(w);
   }catch(Exception e){Send("error","小窗加载失败 · "+e.GetBaseException().Message);}
  });th.IsBackground=true;th.SetApartmentState(ApartmentState.STA);th.Start();
 }
 void FinishOverlay(){cancelFiles=true;var w=widget;if(w!=null)try{w.Dispatcher.Invoke(new Action(w.Close));}catch{}}
 void Mini(string action){
  var w=widget;if(w==null&&action=="state")return;if(w==null)throw new Exception("小窗正在初始化");
  if(action=="switch"&&new[]{"gpu","graphics","both"}.Contains(active))throw new Exception("图形负载测试期间需要保持主窗口可见");
  if(action=="switch"){Raw(false);Hide();action="bar";}
  w.Dispatcher.BeginInvoke(new Action(()=>w.ControlHL(action)));
 }
 void AppendOverlay(List<Hardware.Sensor> s){
  var r=telemetry;if(r==null||(DateTime.Now-r.Time).TotalSeconds>10)return;
  Action<string,string,string,double> add=(key,group,name,value)=>{if(value>=0&&value<1e15)s.Add(new Hardware.Sensor{id="HL"+key,device="HL",group=group,name=name,value=Math.Round(value,3),type=key=="temp"?"Temperature":key=="fps"||key=="low"?"FPS":key=="frametime"?"ms":"Throughput"});};
  if(r.Frequency>0&&r.Frequency<10&&s.Any(x=>x.id=="osclock")){var f=s.First(x=>x.id=="osclock");f.name="Core · 系统估算频率";f.value=Math.Round(r.Frequency*1000);}
  if(r.CpuTemp>0&&!s.Any(x=>x.group=="Cpu"&&x.type=="Temperature"))add("temp","Cpu",r.AdlCpu?"AMD · CPU":"Core (Tctl/Tdie)",r.CpuTemp);
  add("fps","Game","应用帧率",r.Fps);add("low","Game","1% Low",r.Low);add("frametime","Game","帧时间",r.FrameTime);
  add("down","Network","下载",r.Down);add("up","Network","上传",r.Up);add("read","Storage","磁盘读取",r.Read);add("write","Storage","磁盘写入",r.Write);
 }
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 readonly uint pid=(uint)Process.GetCurrentProcess().Id;
 long lastMove,dx,dy,travel;bool registered;
 readonly List<double> gaps=new List<double>();
 protected override void WndProc(ref Message msg){
  if(FrameMessage(ref msg))return;
  if(msg.Msg==255&&registered&&mouse.Enabled){
   uint id;GetWindowThreadProcessId(GetForegroundWindow(),out id);int x,y;
   if(id==pid&&Native.Motion(msg.LParam,out x,out y)){
    long now=Stopwatch.GetTimestamp();double ms=1000d*(now-lastMove)/Stopwatch.Frequency;
    if(lastMove>0&&ms<=500&&gaps.Count<4096)gaps.Add(Math.Round(ms,3));
    lastMove=now;moves++;dx+=x;dy+=y;travel+=Math.Abs((long)x);
   }
  }
  base.WndProc(ref msg);
 }
 void Raw(bool on){
  mouse.Stop();if(registered)Native.Raw(IntPtr.Zero);registered=false;
  moves=dx=dy=lastMove=travel=0;gaps.Clear();clock.Reset();
  if(on){registered=Native.Raw(Handle);clock.Start();mouse.Start();}
 }
 void FlushMotion(){
  double ms=Math.Max(1,clock.Elapsed.TotalMilliseconds);clock.Restart();
  Send("mouse",new {native=registered,hz=Math.Round(1000*moves/ms),count=moves,ms=ms,gaps=gaps.ToArray(),dx=dx,dy=dy,travel=travel});
  moves=dx=dy=travel=0;gaps.Clear();
 }
 void ScanFiles(string root,string query){
  if(scanning)throw new Exception("一次只能扫描一个目录");
  if(root=="pick"){using(var d=new FolderBrowserDialog{ShowNewFolderButton=false,Description=global::Labels.Text("选择要扫描的文件夹")}){if(d.ShowDialog()!=DialogResult.OK)return;root=d.SelectedPath;}}
  else root=Bench.Validate(root).Name;
  if(new DriveInfo(Path.GetPathRoot(root)).DriveType==DriveType.Network)throw new Exception("请选择本地目录");
  scanning=true;cancelFiles=false;Send("files",new{busy=true,root=root,count=0});
  Task.Run(()=>{
   long bytes=0,count=0,matches=0,miss=0;
   var top=new List<Tuple<string,long>>();var sizes=new Dictionary<string,long>();
   var stack=new Stack<Tuple<string,string>>();stack.Push(Tuple.Create(root,"当前目录文件"));var sw=Stopwatch.StartNew();
   try{
    while(!cancelFiles&&stack.Count>0){
     var node=stack.Pop();var di=new DirectoryInfo(node.Item1);
     try{foreach(var f in di.EnumerateFileSystemInfos()){
      if(cancelFiles)break;
      try{
       if((f.Attributes&FileAttributes.ReparsePoint)!=0)continue;
       if(f is DirectoryInfo){stack.Push(Tuple.Create(f.FullName,node.Item1==root?f.Name:node.Item2));continue;}
       long len=((FileInfo)f).Length;count++;bytes+=len;
       if(!sizes.ContainsKey(node.Item2))sizes[node.Item2]=0;sizes[node.Item2]+=len;
       if(query==""||f.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0){
        matches++;
        if(top.Count<150||top[149].Item2<len){top.Add(Tuple.Create(f.FullName,len));if(top.Count>=150){top.Sort((a,b)=>b.Item2.CompareTo(a.Item2));if(top.Count>150)top.RemoveAt(150);}}
       }
      }catch{miss++;}
      if(sw.ElapsedMilliseconds>=550){sw.Restart();Send("files",new{busy=true,count=count,root=root});}
     }}catch{miss++;}
    }
   }finally{
    scanning=false;Send("files",new {busy=false,root=root,stopped=cancelFiles,count=count,bytes=bytes,matches=matches,miss=miss,folders=sizes.OrderByDescending(x=>x.Value).Take(15).ToArray(),top=top.OrderByDescending(x=>x.Item2).ToArray()});
   }
  });
 }
}
partial class Video{
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 [DllImport("nvml.dll")]static extern int nvmlDeviceGetVbiosVersion(IntPtr d,StringBuilder s,uint n);
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 [DllImport("nvml.dll")]static extern int nvmlDeviceGetMaxPcieLinkGeneration(IntPtr d,out uint value);
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 [DllImport("nvml.dll")]static extern int nvmlDeviceGetMaxPcieLinkWidth(IntPtr d,out uint value);
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 [DllImport("nvml.dll")]static extern int nvmlDeviceGetMemoryInfo(IntPtr d,[Out]ulong[] mem);
 public static string Nvidia(){
  var rows=new List<string>();
  try{if(nvmlInit_v2()!=0)return "";
   try{for(uint i=0;i<16;i++){IntPtr d;if(nvmlDeviceGetHandleByIndex_v2(i,out d)!=0)break;
    var name=new StringBuilder(128);var bios=new StringBuilder(128);var mem=new ulong[3];uint gen,width;
    if(nvmlDeviceGetName(d,name,128)!=0||nvmlDeviceGetMemoryInfo(d,mem)!=0)continue;
    nvmlDeviceGetVbiosVersion(d,bios,128);nvmlDeviceGetMaxPcieLinkGeneration(d,out gen);nvmlDeviceGetMaxPcieLinkWidth(d,out width);
    rows.Add(name+","+(mem[0]/1048576)+",,"+gen+","+width+","+bios);
   }}finally{nvmlShutdown();}
  }catch{}return String.Join("\n",rows);
 }
}
