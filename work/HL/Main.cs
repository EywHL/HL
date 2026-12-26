using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
using D=System.Collections.Generic.Dictionary<string,object>;
[assembly:AssemblyTitle("HL")]
[assembly:AssemblyProduct("HL")]
[assembly:AssemblyVersion("8.5.0.0")]
partial class Desk:Form{
 WebView2 web=new WebView2();
 Hardware hw=new Hardware();
 volatile bool closing,logging,ready,spdwant,refresh;
 volatile int period=1;
 string data,logpath,qa;
 Bench job;
 volatile string active="";
 object spec,drives;
 List<Hardware.Sensor> latest=new List<Hardware.Sensor>();
 readonly System.Windows.Forms.Timer mouse=new System.Windows.Forms.Timer{Interval=80};
 Stopwatch clock=new Stopwatch();long moves;
 bool fullscreen,scanBusy;
 FormWindowState old;Rectangle bounds;
 static string Json(object o){return new JavaScriptSerializer{MaxJsonLength=96000000}.Serialize(o);}
 static void Error(Exception e){MessageBox.Show(e.GetBaseException().Message,"HL",MessageBoxButtons.OK,MessageBoxIcon.Information);}
 static bool background;
 static EventWaitHandle awaken;
 [STAThread]static void Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  try{int a,b;Guid key;if(args.Length==3&&args[0]=="--meter"&&int.TryParse(args[1],out a)&&Guid.TryParse(args[2],out key)){HL.GameMeter.Collect(a,key);return;}if(args.Length==3&&args[0]=="--map"&&int.TryParse(args[1],out a)&&int.TryParse(args[2],out b)){Native.MapAdmin(a,b);return;}
   if(args.Length==1&&args[0]=="--check-docs"){CheckDocuments(Environment.CurrentDirectory);return;}
   background=args.Length==1&&args[0]=="--background";
   if(args.Length==0||background){
    bool fresh;
    awaken=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\HL.Desktop.85",out fresh);
    if(!fresh){if(!background)awaken.Set();return;}
   }
   measuring=args.Length==1&&args[0]=="--measure";Application.Run(new Desk(measuring||args.Length==1&&args[0]=="--preview"?Environment.CurrentDirectory:null));
  }catch(Exception e){Error(e);}
 }
 Desk(string preview){
  qa=preview;FormBorderStyle=FormBorderStyle.Sizable;Text="HL";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  BackColor=Color.FromArgb(15,19,20);
  var area=Screen.PrimaryScreen.WorkingArea;float scale;using(var g=CreateGraphics())scale=g.DpiX/96f;
  MinimumSize=new Size(Math.Min((int)(478*scale),area.Width),Math.Min((int)(405*scale),area.Height));
  if(qa!=null){ShowInTaskbar=false;Opacity=0;}
  StartPosition=FormStartPosition.Manual;
  var size=new Size(Math.Min((int)((qa==null?1350:1340)*scale),area.Width),Math.Min((int)((qa==null?885:870)*scale),area.Height));
  Bounds=new Rectangle(area.Left+(area.Width-size.Width)/2,area.Top+(area.Height-size.Height)/2,size.Width,size.Height);
  if(background)Opacity=0;
  SetupDesktop();web.Dock=DockStyle.Fill;Controls.Add(web);
  data=PortableData(preview);Labels.Select(LoadAppearance());
  VisibleChanged+=(s,e)=>Visibility();Resize+=(s,e)=>Visibility();
  Shown+=async(s,e)=>{StartOverlay();StartFinder();await Init();if(background){Hide();Opacity=1;}if(awaken!=null)ThreadPool.RegisterWaitForSingleObject(awaken,(a,b)=>UI(()=>{RevealDesktop();}),null,-1,false);};
  Resize+=(s,e)=>{SyncFrame();};
  FormClosing+=(s,e)=>{if(!closing&&active!=""&&qa==null){
    e.Cancel=true;Stop("关闭前已请求停止，请待清理完成后退出");return;}
   if(netJob!=null)netJob.Cancel();CloseFileMenu();RestoreManaged();EndFinder();FinishOverlay();closing=true;ready=false;Raw(false);logging=false;
  };
  mouse.Tick+=(s,e)=>FlushMotion();HandleCreated+=(s,e)=>{if(mouse.Enabled)Raw(true);};
 }
 async Task Init(){
  try{var options=new CoreWebView2EnvironmentOptions();
   options.Language=Labels.Tag=="zh"?"zh-CN":Labels.Tag=="pt"?"pt-BR":Labels.Tag=="es"?"es-ES":Labels.Tag;
   var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(measuring?qa:data,"WebView"),options);
   await web.EnsureCoreWebView2Async(env);var c=web.CoreWebView2;
   c.Settings.AreDevToolsEnabled=false;c.Settings.AreDefaultContextMenusEnabled=false;c.Settings.AreBrowserAcceleratorKeysEnabled=false;
   c.Settings.IsStatusBarEnabled=false;c.Settings.AreHostObjectsAllowed=false;
   c.NewWindowRequested+=(a,b)=>b.Handled=true;c.PermissionRequested+=(a,b)=>b.State=CoreWebView2PermissionState.Deny;
   c.NavigationStarting+=(a,b)=>{if(ready||!(b.Uri=="about:blank"||b.Uri.StartsWith("data:text/html")))b.Cancel=true;};
   c.WebMessageReceived+=(a,b)=>{try{if(!ready||b.Source!="about:blank")return;var msg=new JavaScriptSerializer{MaxJsonLength=3000000}.Deserialize<D>(b.WebMessageAsJson);
    if(Str(msg,"cmd")=="dropDocs"){
     var files=b.AdditionalObjects.OfType<CoreWebView2File>().Select(f=>f.Path).ToArray();
     if(qa!=null){testReceived=files;return;}
     ConvertFiles(Str(msg,"v"),Str(msg,"ocr")=="True",Str(msg,"split")=="True",files);return;
    }
    HandleRequest(msg);}catch(Exception ex){Send("error",ex.GetBaseException().Message);}};
   c.ProcessFailed+=(a,b)=>{Stop("页面渲染中止");if(active=="graphics"||active=="gpu")Finish(active,"图形设备已重置",false);};
   c.NavigationCompleted+=(a,b)=>{if(!b.IsSuccess||ready)return;ready=true;Settings();ReadFont();LoadWallpaper();LoadNote();try{var h=Path.Combine(data,"history.json");if(File.Exists(h))Send("history",File.ReadAllText(h));}catch{}Rescan();Task.Run((Action)MonitorLoop);if(qa!=null)Preview();};
   using(var sr=new StreamReader(new System.IO.Compression.GZipStream(Assembly.GetExecutingAssembly().GetManifestResourceStream("page"),System.IO.Compression.CompressionMode.Decompress))){string html=sr.ReadToEnd();Labels.Load(html);Labels.Select(LoadAppearance());c.NavigateToString(html.Replace("/*launch*/'zh'",Json(Labels.Tag)));}
  }catch(Exception e){if(qa==null)MessageBox.Show(global::Labels.Text("请确认安装 Microsoft Edge WebView2 运行时，并保留 HL 目录内所有 DLL。\n")+e.Message,"HL");else File.WriteAllText(Path.Combine(qa,"init-error.txt"),e.ToString());Close();}
 }
 void Settings(){string c;var plans=Native.Schemes(out c);
  Send("settings",new {path=data,appearance=LoadAppearance(),
   schemes=plans,current=c,keys=Native.KeysMap().ToDictionary(x=>x.Key.ToString(),x=>x.Value),mapping=Native.Mapping()});
 }
 void UI(Action f){if(!closing&&!IsDisposed)try{BeginInvoke((Action)(()=>{if(!closing)f();}));}catch{}}
 void Send(string type,object obj){if(!ready||closing)return;if(InvokeRequired){UI(()=>Send(type,obj));return;}
  try{web.CoreWebView2.PostWebMessageAsJson(Json(new {kind=type,data=obj}));}catch{}}
 void Rescan(){
  if(scanBusy)return;scanBusy=true;
  Task.Run(()=>{try{var d=Hardware.Drives();drives=d;Send("drives",d);
   var a=Hardware.Specs();a["cardNames"]=Video.AdapterNames().Values.ToArray();spec=a;Send("spec",a);}catch(Exception e){Send("error",e.Message);}finally{scanBusy=false;}});
 }
 static string CSV(string s){s=s??"";if(s.TrimStart().Length>0&&"=+-@".Contains(s.TrimStart()[0]))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
 void MonitorLoop(){
  StreamWriter writer=null;long last=0;var extra=new List<Hardware.Sensor>();
  try{hw.Open();while(!closing){try{
   if(spdwant){spdwant=false;try{Send("spd",Native.Spd());}catch{Send("spd",new object[0]);}}
   bool busy=active!="";if(widget!=null)widget.Busy=busy;bool extraGPU=widget!=null&&widget.NeedGraphics&&!busy;hw.Graphics(extraGPU||(wantGPU&&(!dormant||busy)));
   if(dormant&&!logging&&!busy&&!spdwant&&!extraGPU){gpuCache=null;refresh=false;for(int i=0;i<40&&dormant&&!closing&&!refresh&&!logging&&(widget==null||!widget.NeedGraphics);i++)Thread.Sleep(200);continue;}
   var sensors=hw.Read();MergeGpu(sensors);AppendOverlay(sensors);
   if(drives!=null&&Environment.TickCount/1000!=last&& (Math.Abs(Environment.TickCount/1000-last)>=8||last==0)){
    last=Environment.TickCount/1000;extra.Clear();
    foreach(var d in (List<D>)((D)drives)["disks"])if(d.ContainsKey("Index")){
     var sm=Hardware.Smart(Convert.ToInt32(d["Index"]));if(sm!=null&&sm["temp"]!=null)extra.Add(new Hardware.Sensor{id="nvme"+d["Index"],group="Storage",device=d["Model"].ToString(),type="Temperature",name="NVMe 综合温度",value=Convert.ToDouble(sm["temp"])});
    }
   }
   sensors.AddRange(extra);latest=sensors;if(!dormant||busy)Send("live",new {meter=widget==null?"":widget.MeterStatus,rows=sensors,problem=hw.problem,limit=Bench.Limit(),total=Hardware.Memory().total});
   if(sensors.Any(x=>x.type=="Temperature"&&((x.group=="Cpu"&&x.value>=95)||(x.group.StartsWith("Gpu")&&x.name.Contains("Core")&&x.value>=88))))UI(()=>{if(new[]{"cpu","gpu","both","ram","fill","mem","multi","single","graphics","band"}.Contains(active))Stop("监测温度已达 HL 停止值");});
   if(logging){if(writer==null){writer=new StreamWriter(logpath,false,new UTF8Encoding(true));writer.WriteLine("本地时间,设备,传感器,类型,读数,标识");}
    var stamp=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");foreach(var x in sensors)writer.WriteLine(stamp+","+CSV(x.device)+","+CSV(x.name)+","+CSV(x.type)+","+x.value.ToString(System.Globalization.CultureInfo.InvariantCulture)+","+CSV(x.id));writer.Flush();}
   else if(writer!=null){writer.Dispose();writer=null;}
   }catch(Exception e){logging=false;Send("logging",false);Send("error",e.GetBaseException().Message);}
   for(int i=0;i<(active!=""&&!logging?Math.Max(2,period):period)*10&&!closing&&!spdwant&&!refresh;i++)Thread.Sleep(100);refresh=false;
  }}catch(Exception e){Send("error",e.Message);}finally{if(writer!=null)writer.Dispose();hw.Close();}
 }
 void Stop(string why){if(job!=null){job.reason=why;job.stop=true;}if(active=="graphics"||active=="gpu"||active=="both")Send("gpuStop",why);}
 void Finish(string mode,string value,bool ok){
  active="";job=null;Send("end",new {mode=mode,value=value,ok=ok});
 }
 static int Num(D q,string k,int def){int v;return q.ContainsKey(k)&&int.TryParse(Convert.ToString(q[k]),out v)?v:def;}
 static string Str(D q,string k){return q.ContainsKey(k)?Convert.ToString(q[k]):"";}
 string gpuInfo="";
 void Launch(D q){
  if(active!="")throw new Exception("另一项测试正在运行");string mode=Str(q,"mode");
  int sec=Num(q,"sec",30),n=Num(q,"threads",Environment.ProcessorCount),m=Num(q,"mib",256);
  if(!new[]{"single","multi","pi","latency","sweep","band","chase","ram","mem","fill","cpu","speed","capacity","graphics","gpu","both"}.Contains(mode))return;
  if(mode=="single"||mode=="multi")sec=5;if(mode=="graphics")sec=12;
  if(sec<1||sec>28800||n<1||n>Math.Max(4,Environment.ProcessorCount))throw new Exception("测试参数超出范围");
  if(mode=="mem"||mode=="ram"||mode=="fill"){int max=Bench.Limit();if(m<0)m=Math.Max(0,max*(-m)/100/8*8);if(m<64||m>max||m%8!=0)throw new Exception("可用内存已变化，请减小容量或关闭其他程序。");}
  if(mode=="speed"&&!new[]{128,512,1024}.Contains(m))return;
  if(mode=="capacity"&&!new[]{0,256,1024,4096}.Contains(m))return;
  if(mode=="capacity"||mode=="speed"){
    var drive=Bench.Validate(Str(q,"root"));if(mode=="capacity"&&drive.Name==Path.GetPathRoot(Environment.SystemDirectory))throw new Exception("不能对系统盘进行容量校验");
    string text=drive.Name+"  "+drive.VolumeLabel+"  ·  "+(drive.TotalSize/1e9).ToString("F1")+" GB\n"+(mode=="capacity"?"将写入并读回 "+(m==0?"接近全部可用空间":m+" MB")+"。虚标设备可能损坏已有文件，请只使用已备份的空盘。":"将在根目录创建测速文件并额外执行随机写入。")+"\n继续测试这个盘符？";
    if(MessageBox.Show(this,Labels.Text(text),global::Labels.Text("HL · 确认写入"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){Send("cancel",null);return;}
  }
  active=mode;gpuInfo="";Send("start",new{mode=mode,sec=sec,mib=m});
  if(mode=="graphics"||mode=="gpu")return;
  var b=new Bench{pattern=Num(q,"pattern",0),mode=mode,threads=n,seconds=sec,mib=m,root=Str(q,"root"),coreA=Num(q,"a",0),coreB=Num(q,"b",1),
   tick=(p,s)=>Send("progress",new {p=p,text=s})};job=b;
  Task.Run(()=>{bool ok=true;string text;
   try{text=b.Run();}catch(Exception e){ok=false;text=e.GetBaseException().Message;}
   UI(()=>{if(mode=="both"){Send("gpuStop","组合测试已结束");text+="\n"+gpuInfo;}Finish(mode,text,ok);});
  });
 }
 async void HandleRequest(D q){
  try{string cmd=Str(q,"cmd"),v=Str(q,"v");if(cmd=="paletteSync"){Labels.Select(v);if(quickBox!=null&&!quickBox.IsDisposed)quickBox.SyncTheme();return;}if(qa!=null&&cmd!="ping"&&cmd!="dismissMenu")return;
  switch(cmd){
   case "dismissMenu":CloseFileMenu();break;
   case "wall":SaveWallpaper(v);break;
   case "overviewGpu":GpuData();break;
   case "copyNote":if(v.Length>0){Clipboard.SetText(v);Send("notice","已复制");}break;
   case "notes":SaveNote(v);break;
   case "windows83":await WindowAction(v,q);break;
   case "resizeEdge":ResizeFrame(Num(q,"v",0));break;
   case "utility":OpenUtility(Num(q,"v",-1));break;
   case "flags":ExplorerFlags(Num(q,"v",-1),Num(q,"on",-1));break;
   case "optional":Send("optional",await Task.Run(()=>Hardware.Query("Win32_OptionalFeature","Caption Name InstallState").Where(d=>Field(d,"Caption")!="").OrderBy(d=>Field(d,"Caption")).ToArray()));break;
   case "cleanup":CleanFiles(v);break;
   case "verbs":ContextItems(v,Num(q,"on",0)==1);break;
   case "arrange":Arrange(v,Str(q,"mode"));break;
   case "taskAct":TaskAction(Num(q,"pid",0),Str(q,"token"),v=="close");break;
   case "backupDriver":await BackupDriver(v);break;
   case "packageSize":var folder=PackagePath(v);if(folder!=null){var bytes=await Task.Run(()=>PackageFiles(new DirectoryInfo(folder)).Sum(f=>f.Length));Send("packageSize",new{inf=v,path=folder,bytes});}break;
   case "videoRate":var w=widget;int rate=Num(q,"v",0);if(w!=null&&rate>=0&&rate<=100000)await w.Dispatcher.BeginInvoke(new Action(()=>w.VideoTiming(rate/100d)));break;
   case "card":selectedCard=v;refresh=true;break;
   case "font":ChooseFont(v);break;
   case "local":LocalView(v);break;
   case "network":NetworkTest(v,Str(q,"host"),Num(q,"amount",4),Str(q,"site"));break;
   case "find":FileCommand(q,v);break;
   case "pin":PinCommand(v,Num(q,"on",0)==1);break;
   case "manage":ManageItem(v,Num(q,"i",-1));break;
   case "drag":DragHeader();break;
   case "inputWatch":WatchInput(v);break;
   case "locate":RevealResult(Num(q,"v",-1));break;
   case "documents":ConvertFiles(v,Str(q,"ocr")=="True",Str(q,"split")=="True");break;
   case "artCopy":case "artBegin":case "artData":case "artNext":case "artEnd":case "artCancel":Art(cmd,v);break;
   case "page":wantGPU=v=="gpu";if(wantGPU)GpuData();refresh=true;break;
   case "ping":Send("pong",true);break;
   case "history":if(v.Length<500000)File.WriteAllText(Path.Combine(data,"history.json"),v,new UTF8Encoding(false));break;
   case "reload":Rescan();Settings();refresh=true;break;
   case "appearance":if(v.Length<32768){File.WriteAllText(Path.Combine(data,"theme6.json"),v);Labels.Select(v);if(quickBox!=null&&!quickBox.IsDisposed)quickBox.SyncTheme();ApplyMini(v);}break;
   case "spd":if(active!="")Send("error","测试结束后再读取 SPD");else spdwant=true;break;
   case "interval":period=Math.Max(1,Math.Min(5,Num(q,"v",1)));refresh=true;break;
   case "log":if(!logging)logpath=Path.Combine(data,"Sensors-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".csv");logging=!logging;refresh=true;Send("logging",logging);break;
   case "save":using(var dlg=new SaveFileDialog{Filter=global::Labels.Text("文本报告|*.txt"),FileName="HL-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".txt"})if(dlg.ShowDialog()==DialogResult.OK){File.WriteAllText(dlg.FileName,v,new UTF8Encoding(true));Send("notice",global::Labels.Text("报告已保存"));}break;
   case "folder":Process.Start("explorer.exe","\""+data+"\"");break;
   case "copyHex":if(v.Length<=60)Clipboard.SetText(v);break;
   case "games":var games=new List<object>();foreach(var p in Process.GetProcesses())using(p)try{if(p.MainWindowHandle!=IntPtr.Zero && p.Id!=Process.GetCurrentProcess().Id)games.Add(new {id=p.Id,name=p.ProcessName});}catch{}Send("games",games);break;
   case "mini":Mini(v);break;
   case "inspect":Inspect(v);break;
   case "fileScan":ScanFiles(v,Str(q,"filter"));break;
   case "fileStop":cancelFiles=true;break;
   case "max":MaximizeDetail();break;
   case "min":WindowState=FormWindowState.Minimized;break;
   case "exit":Close();break;
   case "power":Native.Change(v);Settings();Send("notice","已切换电源计划");break;
   case "map":var pi=new ProcessStartInfo(Application.ExecutablePath,"--map "+Num(q,"a",-1)+" "+Num(q,"b",-1)){Verb="runas",UseShellExecute=true};using(var p=Process.Start(pi)){await Task.Run(()=>p.WaitForExit());}Settings();break;
   case "raw":Raw(v=="on");break;
   case "full":Full(v=="on");break;
   case "run":Launch(q);break;
   case "stop":Stop("已停止");break;
   case "gfx":if(active=="both"){gpuInfo=v;if(Str(q,"ok")!="yes")Stop(v);}else if(active=="gpu"||active=="graphics")Finish(active,v,Str(q,"ok")=="yes");break;
  }}catch(Exception e){Send("error",e.GetBaseException().Message);}
 }
 void Full(bool on){if(fullscreen==on)return;fullscreen=on;if(on){old=WindowState;bounds=old==FormWindowState.Maximized?RestoreBounds:Bounds;var r=Screen.FromControl(this).Bounds;WindowState=FormWindowState.Normal;Bounds=r;}
  else{Bounds=bounds;WindowState=old;}}
}
