using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
partial class Desk {
 [System.Runtime.InteropServices.DllImport("psapi.dll")]static extern bool GetProcessMemoryInfo(IntPtr process,byte[] data,int length);
 static bool measuring;
 static DateTime launched=Process.GetCurrentProcess().StartTime;
 double elapsed{get{return (DateTime.Now-launched).TotalMilliseconds;}}
 async Task Performance(){
  string file=Path.Combine(qa,"perf.txt");
  File.WriteAllText(file,"navigation "+elapsed+"\n");
  for(int i=0;i<250&&(latest.Count<2||spec==null||widget==null);i++)await Task.Delay(100);
  File.AppendAllText(file,"ready "+elapsed+" "+SystemInformation.PowerStatus.PowerLineStatus+" "+SystemInformation.PowerStatus.BatteryLifePercent+"\n");
  await Task.Delay(3300);
  using(var monitor=new HL.Passive()){
   foreach(string state in new[]{"home","mini","hidden"}){
    if(state=="mini"){Hide();if(widget!=null)widget.Dispatcher.Invoke(new Action(()=>widget.Show()));await Task.Delay(3000);}
    if(state=="hidden"){if(widget!=null)widget.Dispatcher.Invoke(new Action(()=>widget.Hide()));await Task.Delay(3000);}
    var ids=web.CoreWebView2.Environment.GetProcessInfos().Select(i=>i.ProcessId).Concat(new[]{Process.GetCurrentProcess().Id}).Distinct().ToArray();
    monitor.filter=ids;var old=new Dictionary<int,double>();var time=Stopwatch.StartNew();
    for(int i=0;i<=15;i++){
     var r=new HL.Reading();monitor.Read(r);
     double dt=time.Elapsed.TotalMilliseconds;time.Restart();
     double cpu=0,ws=0,priv=0,res=0;
     foreach(int id in ids)try{using(var p=Process.GetProcessById(id)){
      double ms=p.TotalProcessorTime.TotalMilliseconds;
      if(old.ContainsKey(id))cpu+=ms-old[id];old[id]=ms;
      var mem=new byte[96];if(GetProcessMemoryInfo(p.Handle,mem,96))res+=BitConverter.ToInt64(mem,80)/1048576d;
      ws+=p.WorkingSet64/1048576d;priv+=p.PrivateMemorySize64/1048576d;
     }}catch{}
     if(i>0)File.AppendAllText(file,String.Format("{0} {1:F3} {2:F3} {3:F1} {4:F1} {5:F1} {6:F1} {7} {8:F2}\n",state,cpu*100/dt/Environment.ProcessorCount,r.Gpu,ws,priv,r.Fps,telemetry==null?-2:telemetry.Fps,ids.Length,res));
     if(i<15)await Task.Delay(1000);
    }
   }
  }
  File.AppendAllText(file,"end "+SystemInformation.PowerStatus.PowerLineStatus+" "+SystemInformation.PowerStatus.BatteryLifePercent+"\n");
 }
 static async Task DocCheck(string path){
  string note=Path.Combine(path,"docs.log");
  string md=Path.Combine(path,"check.md");File.WriteAllText(md,"| 产品 | 型号 |\n|---|---|\n| HL | 8.0 |");
  var input=new List<Docs.Page>();await Docs.Read(md,input,false);
  await Docs.Read(Path.Combine(path,"mini.png"),input,false);
  foreach(string fmt in new[]{"docx","xlsx","pptx","pdf"}){
   string t=fmt;string outFile=Path.Combine(path,"check."+t);
   File.WriteAllBytes(outFile,Docs.Export(input,ref t));
   var pages=new List<Docs.Page>();await Docs.Read(outFile,pages,false);
   File.AppendAllText(note,fmt+" reimport="+pages.Count+" text="+pages.Any(p=>p.text.Contains("HL"))+" images="+pages.Count(p=>p.png!=null)+"\n");
  }
File.AppendAllText(note,HL.Frames.TestSamples()+"\n");
  var textOnly=input.Where(x=>x.png==null).ToList();
  foreach(string fmt in new[]{"pdf","rtf","csv","tsv","json","html","jpg","tiff","bmp","gif","png","txt","md"}){
   string t=fmt;string pathOut=Path.Combine(path,"test."+fmt);
   var b=Docs.Export(textOnly,ref t);File.WriteAllBytes(pathOut,b);
   var pages=new List<Docs.Page>();
   if(fmt=="json"){if(!File.ReadAllText(pathOut).Contains("HL"))throw new Exception("JSON output");}
   else{await Docs.Read(pathOut,pages,fmt=="pdf");
    if(!pages.Any(p=>p.png!=null||p.text.Contains("HL")))throw new Exception("Output "+fmt);
   }
   File.AppendAllText(note,"ok "+fmt+" "+b.Length+"\n");
  }

 }
}
