using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
partial class Desk{
 string[] testReceived;
 // Exercise the same File objects used after a drop against the app's test documents.
 async Task CheckTransfer(CoreWebView2 core){
  var files=new[]{"check.docx","check.xlsx","check.md"}.Select(n=>Path.Combine(qa,n)).ToArray();
  var js=new JavaScriptSerializer();
  await core.ExecuteScriptAsync("docQueue=[];displayDrop()");
  var doc=js.Deserialize<System.Collections.Generic.Dictionary<string,object>>(await core.CallDevToolsProtocolMethodAsync("DOM.getDocument","{}"));
  int root=(int)((System.Collections.Generic.Dictionary<string,object>)doc["root"])["nodeId"];
  var el=js.Deserialize<System.Collections.Generic.Dictionary<string,object>>(await core.CallDevToolsProtocolMethodAsync("DOM.querySelector",Json(new{nodeId=root,selector="#docFiles"})));
  await core.CallDevToolsProtocolMethodAsync("DOM.setFileInputFiles",Json(new{nodeId=(int)el["nodeId"],files}));
  string result=await core.ExecuteScriptAsync("(()=>{let n=docQueue.length;if(n){setFormat('docx');convertDocs();}return n;})()");
  for(int i=0;testReceived==null&&i<25;i++)await Task.Delay(60);
  Require(result=="3"&&testReceived!=null&&files.SequenceEqual(testReceived,StringComparer.OrdinalIgnoreCase),"WebView file transfer "+result);
  RememberResult(files[2],false);
  await core.ExecuteScriptAsync("docBusy=false;docFeedback='';updateConversion()");
  await Task.Delay(150);
  Require(await core.ExecuteScriptAsync("!!$('#savedResult button')&&$('#savedResult').innerText.includes('check.md')")=="true","output row");
 }
 static void Require(bool ok,string label){if(!ok)throw new Exception(label);}
 async Task MoreChecks(CoreWebView2 core,string log){
  Action<string> note=s=>File.AppendAllText(log,s+Environment.NewLine);
  note("inputs "+await core.ExecuteScriptAsync("testDesktop()"));
  await Task.Delay(300);
  try{await CheckTransfer(core);note("native file objects and saved result OK");}catch(Exception e){note("file test "+e.Message);throw;}
  if(widget!=null)widget.Dispatcher.Invoke(new Action(widget.CheckBar));
  note("mini pin and replay OK");
  using(var f=File.Create(Path.Combine(qa,"drop.png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
  await core.ExecuteScriptAsync("docQueue=[];demo('disk');go('disk','info')");
  await Task.Delay(200);
  note("partitions "+await core.ExecuteScriptAsync("Array.from(document.querySelectorAll('.partRow')).map(e=>e.innerText)"));
  using(var f=File.Create(Path.Combine(qa,"disk.png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
  Require((GetWindowLongW(Handle,-16)&DesktopStyles)==DesktopStyles,"window styles");
  using(var bmp=new Bitmap(700,1500)){
   var rnd=new Random(258);
   using(var g=Graphics.FromImage(bmp))using(var font=new Font("Microsoft YaHei UI",42,GraphicsUnit.Pixel)){
    g.Clear(Color.FromArgb(234,236,238));
    for(int y=0;y<1500;y+=94){
     using(var b=new SolidBrush(Color.FromArgb(rnd.Next(15,85),rnd.Next(56,110),rnd.Next(104,142))))g.FillRectangle(b,6,y,688,89);
     g.DrawString("HL    /    滚动拼接    "+(1+y/94).ToString("00"),font,Brushes.White,30,y+12);
    }
   }
   Func<int,Bitmap> tile=y=>bmp.Clone(new Rectangle(0,y,700,600),PixelFormat.Format32bppRgb);
   using(var one=tile(0))using(var two=tile(186))using(var three=tile(402))using(var stack=new ScrollStack(one)){
    using(var autoStack=new ScrollStack(one))using(var simPanel=new ScrollPanel(new Rectangle(0,0,700,600),autoStack)){
     int pageNo=0;Require(simPanel.CheckScroll(()=>tile(pageNo==0?0:pageNo==1?186:402),()=>pageNo++),"automatic scroll");note("auto scroll, pause, resume, end OK");
    }
    int a=stack.Append(two,global::Capture.Rows(two)),b=stack.Append(three,global::Capture.Rows(three));note("scroll "+a+" "+b+" "+stack.Height);
    Require(a==186&&b==216&&stack.Height==1002,"stitch offset");
    Require(stack.Append(three,global::Capture.Rows(three))==0,"duplicate");
    using(var output=stack.Output()){
     for(int y=0;y<output.Height;y+=7)for(int x=0;x<700;x+=7)Require(output.GetPixel(x,y)==bmp.GetPixel(x,y),"stitch rows");
    }
    using(var win=new ScrollPanel(new Rectangle(0,0,700,600),stack))using(var panel=new Bitmap(win.Width,win.Height)){
     win.Opacity=0;win.Show();win.DrawToBitmap(panel,win.ClientRectangle);win.Close();panel.Save(Path.Combine(qa,"scroll.png"),ImageFormat.Png);
    }
    stack.Undo();Require(stack.Height==786,"stitch undo");note("scroll pixels, duplicate, undo ok");
   }
  }
  using(var p=new Bitmap(440,240)){
   using(var g=Graphics.FromImage(p))using(var brush=new SolidBrush(Color.FromArgb(43,43,48))){
    g.Clear(Color.FromArgb(31,31,36));g.FillRectangle(brush,40,30,320,180);
    g.DrawLine(Pens.White,150,110,155,110);
   }
   Require(Overlay.PanelAt(p,new Point(126,110),new Rectangle(Point.Empty,p.Size))==new Rectangle(40,30,320,180),"dark panel");
  }
  var pattern=Enumerable.Range(0,600*32).Select(i=>(byte)(i/32%25*10)).ToArray();
  var shifted=pattern.Skip(10*32).Concat(pattern.Take(10*32)).ToArray();
  Require(global::Capture.Shift(pattern,shifted)<0,"ambiguous strip");
  note("dark panel and ambiguous strip OK");
  var test=new[]{new OCR.Word("中",0,0,18,20),new OCR.Word("文",20,0,18,20),new OCR.Word("测",46,0,18,20),new OCR.Word("试",66,0,18,20)};
  Require(OCR.JoinLine(test,false)=="中文 测试","OCR spacing");
  var pair=new[]{new OCR.Word("你",0,0,20,20),new OCR.Word("？",20,0,9,19),new OCR.Word("好",52,0,20,20)};
  Require(OCR.JoinLine(pair,false)=="你？  好","OCR punctuation");
  var digits=new[]{new OCR.Word("1",0,0,8,20),new OCR.Word("1",15,0,8,20),new OCR.Word("0",34,0,12,20)};
  Require(OCR.JoinLine(digits,false)=="11 0","OCR digits");
  note("OCR spacing / punctuation / narrow digits OK");
  foreach(bool dark in new[]{false,true}){
   using(var b=new Bitmap(940,192)){
    using(var g=Graphics.FromImage(b))using(var font=new Font("Microsoft YaHei UI",26,FontStyle.Regular,GraphicsUnit.Pixel)){
     g.Clear(dark?Color.FromArgb(25,25,28):Color.White);
     string[] lines={"中文连续文字   空格测试","Windows 11   Hardware Monitor   CPU 98%","图片识别文字 测试空格","English words together    ABC123"};
     for(int i=0;i<lines.Length;i++)g.DrawString(lines[i],font,dark?Brushes.White:Brushes.Black,15,7+i*45);
    }
    try{var res=await OCR.Analyze(b);note("dark "+dark+" original "+res.Original+"\nsmart "+res.Smart);}
    catch(Exception e){note("OCR unavailable "+e.Message);}
   }
  }
  note("routes "+await core.ExecuteScriptAsync("testRoutes()"));
  await CheckEight(core,note);
  note("end "+await core.ExecuteScriptAsync("JSON.stringify([faults,typeof chrome.webview.postMessageWithAdditionalObjects])"));
 }
}


namespace HL{
 partial class MainWindow{
  public void CheckBar(){
   if(!testing)return;
   ControlHL("bar");ControlHL("pin");ControlHL("pin");
   if(!IsVisible||!Topmost||!face.Pin||face.W!=298||face.H!=48)throw new Exception("mini pin");
   face.Record(new Reading{Fps=120,Game="Test"});
   face.Record(new Reading());
   if(!face.Replay||face.LatestFps.Fps!=120)throw new Exception("mini replay");
   SaveImage("mini-replay",0,0);SaveImage("fps",1,3);
   ControlHL("toggle");if(IsVisible)throw new Exception("mini hide");
   face.ClearFrames();
  }
 }
}
