using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
partial class Desk {
 
async Task TestEditors(CoreWebView2 core){
  string log=Path.Combine(qa,"edit.log");
  await core.ExecuteScriptAsync("chooseStyle(0,'dark');demo('media');photoDialog(true);");
  await Task.Delay(180);
  string drag=await core.ExecuteScriptAsync(@"(()=>{
   let wrap=$('#zoomPhoto'),r=wrap.getBoundingClientRect();wrap.setPointerCapture=()=>{};
   let p=(x,y)=>({clientX:r.left+r.width*x,clientY:r.top+r.height*y});
   wrap.onpointerdown(p(.05,.1));wrap.onpointermove(p(.8,.85));return $('#zoomNote').innerText})()");
  File.WriteAllText(log,"Drag "+drag+"\n");
  using(var f=File.Create(Path.Combine(qa,"crop.png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
  await core.ExecuteScriptAsync("$('#finish').click()");
  await Task.Delay(190);
  using(var f=File.Create(Path.Combine(qa,"media.png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
  var encoded=Overlay.CheckStudio(Path.Combine(qa,"toolbar.png"));
  Send("shotEdit",encoded);await Task.Delay(500);
  File.AppendAllText(log,await core.ExecuteScriptAsync("JSON.stringify(['studio',page,areas.media,photos[pick].img.width,photos[pick].img.height])")+"\n");
  await MoreChecks(core,log);
 }

 static unsafe bool TestMotion(){byte* p=stackalloc byte[48];for(int i=0;i<48;i++)p[i]=0;*(int*)(p+36)=-15;*(int*)(p+40)=21;int x,y;return Native.DecodeMotion(p,48,out x,out y)&&x==-15&&y==21&&!Native.DecodeMotion(p,42,out x,out y);}
 async void Preview(){
  try{
   if(measuring){await Performance();return;}
   for(int i=0;i<38&&(spec==null||latest.Count<5||widget==null);i++)await Task.Delay(1000);
   await Task.Delay(2400);
   if(widget!=null)widget.Dispatcher.Invoke(new Action(()=>widget.SaveDemo(qa)));
   var core=web.CoreWebView2;
   await FrameChecks(core);
   if(File.Exists(Path.Combine(qa,"LocaleQA.flag"))){float z;using(var g=CreateGraphics())z=g.DpiX/96f;Size=new System.Drawing.Size((int)(885*z),(int)(625*z));await core.ExecuteScriptAsync("netCards="+Json(Adapters())+";true");await InteractionChecks(core);await LocaleChecks(core);return;}
   await InteractionChecks(core);
   File.WriteAllText(Path.Combine(qa,"check.txt"),"RawInput parser "+TestMotion()+Environment.NewLine);
   foreach(var page in new[]{"home","sensor","cpu","gpu","ram","disk","keys","mouse","click","dpi","aim","screen","tools","power","settings","history","cpuInfo","gpuInfo","ramInfo","diskTest","files","data","diag","media","join","split","docs","miniUI","theme","palette"}){
    var first=await core.ExecuteScriptAsync("demo('"+page+"')");
    await Task.Delay(page=="gpu"?490:210);
    var status=await core.ExecuteScriptAsync("JSON.stringify([window.connected,document.querySelector('main').scrollWidth,document.querySelector('main').clientWidth,window.faults,document.querySelector('main').innerText.slice(0,60),[...document.querySelectorAll('[onclick]')].filter(x=>typeof x.onclick!='function').length])");
    File.AppendAllText(Path.Combine(qa,"check.txt"),page+" "+status+Environment.NewLine);
    using(var f=File.Create(Path.Combine(qa,page+".png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
   }
   foreach(string view in new[]{"wcg","ufo"}){await core.ExecuteScriptAsync("demo(\x27screen\x27);startScreen(\x27"+view+"\x27)");await Task.Delay(view=="ufo"?1240:320);using(var f=File.Create(Path.Combine(qa,view+".png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);await core.ExecuteScriptAsync("closeFull()");}
   await core.ExecuteScriptAsync("demo(\x27home\x27);chooseStyle(3,'light');collapse()");await Task.Delay(260);using(var f=File.Create(Path.Combine(qa,"light.png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
   File.AppendAllText(Path.Combine(qa,"check.txt"),"test "+await core.ExecuteScriptAsync("smoke()")+"\n");
   File.AppendAllText(Path.Combine(qa,"check.txt"),"images "+await core.ExecuteScriptAsync("(()=>{try{return artChecks()}catch(e){return e.message}})()")+"\n");
   await Task.Delay(280);using(var f=File.Create(Path.Combine(qa,"stitch.png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
   using(var b=new System.Drawing.Bitmap(500,300))using(var g=System.Drawing.Graphics.FromImage(b)){g.Clear(System.Drawing.Color.Black);g.FillRectangle(System.Drawing.Brushes.White,40,30,240,120);File.AppendAllText(Path.Combine(qa,"check.txt"),"panel "+Overlay.PanelAt(b,new System.Drawing.Point(91,77),new System.Drawing.Rectangle(0,0,500,300))+"\n");}
   await core.ExecuteScriptAsync("chooseStyle(0,'dark');collapse();demo(\"home\")");await Task.Delay(580);using(var f=File.Create(Path.Combine(qa,"home.png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
   await DocCheck(qa);
   await TestEditors(core);
  }catch(Exception e){File.WriteAllText(Path.Combine(qa,"failure.txt"),e.ToString());}finally{Close();}
 }
}
namespace HL{partial class MainWindow{
 public void SaveDemo(string dest){SaveImage("mini",0,0);SaveImage("overview",1,0);SaveImage("preferences",2,0);}
}}
