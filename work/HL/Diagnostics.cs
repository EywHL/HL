using System;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
partial class Desk {
 bool inspectorBusy;
 static object[] EventRows(){
  var list=new List<object>();
  string query="*[System[Provider[@Name='Microsoft-Windows-MemoryDiagnostics-Results' or @Name='Microsoft-Windows-WHEA-Logger' or @Name='Microsoft-Windows-WER-SystemErrorReporting' or @Name='disk' or @Name='stornvme' or @Name='Display' or @Name='Microsoft-Windows-Kernel-Power'] and (Level<=3 or EventID=1201 or EventID=1101)]]";
  using(var log=new EventLogReader(new EventLogQuery("System",PathType.LogName,query){ReverseDirection=true})){
    while(list.Count<100){using(var e=log.ReadEvent()){
      if(e==null)break;string note="";
      try{note=e.FormatDescription()??"";}catch{}
      if(note.Length>650)note=note.Substring(0,650)+"…";
      list.Add(new object[]{e.TimeCreated.GetValueOrDefault().ToString("yyyy-MM-dd HH:mm"),e.ProviderName.Replace("Microsoft-Windows-",""),e.Id,note.Trim()});
    }}
  }
  return list.ToArray();
 }
 static object[] Tasks(){
  var prev=new Dictionary<int,double>();var rows=new List<object[]>();
  var sw=Stopwatch.StartNew();
  foreach(var p in Process.GetProcesses())using(p)try{prev[p.Id]=p.TotalProcessorTime.TotalMilliseconds;}catch{}
  Thread.Sleep(700);
  foreach(var p in Process.GetProcesses())using(p)try{
   if(p.Id==0)continue;double m=p.WorkingSet64/1048576d;long id=p.Id;string name=p.ProcessName;
   double old;string v="";
   try{if(prev.TryGetValue(p.Id,out old))v=Math.Min(100,Math.Max(0,(p.TotalProcessorTime.TotalMilliseconds-old)*100/sw.Elapsed.TotalMilliseconds/Environment.ProcessorCount)).ToString("F2");}catch{}
   string token="";bool window=false;
   try{token=p.StartTime.ToFileTimeUtc().ToString();window=p.MainWindowHandle!=IntPtr.Zero&&id!=Process.GetCurrentProcess().Id;}catch{}
   rows.Add(new object[]{name,id,Math.Round(m,1),v,p.Threads.Count,p.HandleCount,token,window});
  }catch{}
  return rows.OrderByDescending(x=>(double)x[2]).ToArray();
 }
 void Inspect(string topic){
  if(inspectorBusy){Send("error","上次查询尚未结束");return;}
  inspectorBusy=true;
  Task.Run(()=>{
   object rows=null;string fail="";
   try{
    switch(topic){
     case "events":rows=EventRows();break;
     case "tasks":rows=Tasks();break;
     case "programs":rows=RegistryRows(false);break;
     case "drivers":rows=Hardware.Query("Win32_PnPSignedDriver","DeviceName DeviceClass DriverVersion DriverProviderName DriverDate IsSigned InfName").Where(d=>d.ContainsKey("DeviceName")).Select(d=>new object[]{d["DeviceName"],d.ContainsKey("DeviceClass")?d["DeviceClass"]:"",d.ContainsKey("DriverVersion")?d["DriverVersion"]:"",d.ContainsKey("DriverProviderName")?d["DriverProviderName"]:"",d.ContainsKey("DriverDate")?Convert.ToString(d["DriverDate"]).Split('.')[0].PadRight(8).Substring(0,8):"",d.ContainsKey("IsSigned")?((bool)d["IsSigned"]?"是":"否"):"",Field(d,"InfName")}).ToArray();break;
     case "startup":rows=RegistryRows(true);break;
    }
   }catch(Exception e){fail=e.GetBaseException().Message;}
   UI(()=>{inspectorBusy=false;Send("inspection",new{topic=topic,rows=rows,fail=fail});});
  });
 }
}
