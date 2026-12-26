using System;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using System.Collections.Generic;
partial class Desk {
 volatile bool dormant,wantGPU,scanningGPU;
 volatile HL.Reading gpuCache;
 object gpuMeta;
 async void Visibility(){dormant=!Visible||WindowState==FormWindowState.Minimized;refresh=true;if(widget!=null)widget.Quiet=dormant;
  if(ready&&!closing)try{var c=web.CoreWebView2;if(dormant&&active==""&&!converting&&!scanning){c.MemoryUsageTargetLevel=Microsoft.Web.WebView2.Core.CoreWebView2MemoryUsageTargetLevel.Low;await c.TrySuspendAsync();if(!dormant)c.Resume();}else{c.Resume();c.MemoryUsageTargetLevel=Microsoft.Web.WebView2.Core.CoreWebView2MemoryUsageTargetLevel.Normal;}}catch{}
 }
 void GpuData(){
  if(gpuMeta!=null){Send("adapter",gpuMeta);return;}
  if(scanningGPU)return;
  scanningGPU=true;
  Task.Run(()=>{try{gpuMeta=new {dx=Video.Scan(),width=Video.Width(),nv=Video.Nvidia()};Send("adapter",gpuMeta);}finally{scanningGPU=false;}});
 }
 void ApplyMini(string json){
  var w=widget;if(w==null||qa!=null||String.IsNullOrEmpty(json))return;
  try{
   var o=new JavaScriptSerializer().Deserialize<MiniOptions>(json);
   if(o.fields==null||o.fields.Length!=4||o.inks.Length!=4||!o.inks.All(x=>Regex.IsMatch(x,"^#[A-Fa-f0-9]{6}$")))return;
   if(!new[]{"Segoe UI Semibold","Bahnschrift","Consolas","Arial"}.Contains(o.font))return;
   w.Dispatcher.BeginInvoke(new Action(()=>w.Configure(o.fields,o.inks,o.font,o.auto,o.alpha??-1)));
  }catch{}
 }
 class MiniOptions {public bool? showBar{get;set;} public string[] fields{get;set;}public string[] inks{get;set;}public string font{get;set;} public bool auto{get;set;} public int? alpha{get;set;}}
 Dictionary<string,string> adapterNames;
 volatile string selectedCard="";
 void MergeGpu(List<Hardware.Sensor> sensors){
  var sample=telemetry;
  if(adapterNames==null)adapterNames=Video.AdapterNames();
  if(sample!=null)foreach(var card in adapterNames){
   double load;
   if(sample.PerGpu.TryGetValue(card.Key,out load)&&!sensors.Any(x=>x.device==card.Value&&x.type=="Load"&&(x.name.Contains("Core")||x.name.Contains("D3D 3D"))))
    sensors.Add(new Hardware.Sensor{id="engine."+card.Key,device=card.Value,group="GpuOS",type="Load",name="GPU Core",value=Math.Round(load,1)});
  }
  var gpu=sensors.Where(x=>x.group.StartsWith("Gpu")).ToList();
  if(gpu.Count==0){
   gpuCache=null;
   return;
  }
  var device=gpu.FirstOrDefault(x=>x.device==selectedCard)??gpu.FirstOrDefault(x=>x.device.Contains("NVIDIA"))??gpu[0];
  Func<string,string,double> get=(type,key)=>gpu.Where(x=>x.device==device.device&&x.type==type&&x.name.Contains(key)).Select(x=>x.value).DefaultIfEmpty(-1).Max();
  gpuCache=new HL.Reading{Gpu=get("Load","Core"),Watts=get("Power","Package"),Temp=get("Temperature","Core"),Clock=get("Clock","Core"),Vram=get("SmallData","Memory Used")/1024,Vtotal=get("SmallData","Memory Total")/1024};
 }
}
