using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
partial class Desk {
 async Task FrameChecks(CoreWebView2 core){
  if(qa==null||Opacity!=0)return;
  string log=Path.Combine(qa,"frame.log");
  Action<string> note=t=>File.AppendAllText(log,t+Environment.NewLine);
  Require((GetWindowLongW(Handle,-16)&DesktopStyles)==DesktopStyles,"caption styles");
  var screen=Screen.FromHandle(Handle);
  var initial=Bounds;
  MaximizeDetail();await Task.Delay(160);
  var client=RectangleToScreen(ClientRectangle);
  var target=MaxClient(screen);
  note("maximize "+client+" work "+screen.WorkingArea+" expected "+target);
  Require(maxed&&client==target,"maximize client");
  SendMessageW(Handle,0x112,(IntPtr)0xf020,IntPtr.Zero);
  await Task.Delay(90);
  Require(WindowState==FormWindowState.Minimized&&maxed,"system minimize");
  SendMessageW(Handle,0x112,(IntPtr)0xf120,IntPtr.Zero);
  await Task.Delay(140);
  if(WindowState==FormWindowState.Maximized)MaximizeDetail();
  await Task.Delay(120);note("restore "+Bounds+" initial "+initial);
  Require(Bounds==initial&&!maxed&&WindowState==FormWindowState.Normal,"system restore");
  MaximizeDetail();await Task.Delay(90);MaximizeDetail();await Task.Delay(120);
  note("second restore "+Bounds);
  Require(Bounds==initial,"restored window rectangle");
  SendMessageW(Handle,0x112,(IntPtr)0xf020,IntPtr.Zero);await Task.Delay(100);
  SendMessageW(Handle,0x112,(IntPtr)0xf120,IntPtr.Zero);await Task.Delay(120);
  note("min restore "+Bounds+" state "+WindowState+" maxed "+maxed);
  Require(Bounds==initial&&!maxed&&WindowState==FormWindowState.Normal,"minimize and restore");
  var tmp=new ContextMenuStrip{Opacity=0};
  bool ran=false;
  tmp.Items.Add("Check",null,(s,e)=>ran=true);
  ShowFileMenu(this,tmp);
  await Task.Delay(90);
  Require(tmp.Visible,"menu opened");
  await core.ExecuteScriptAsync("document.body.dispatchEvent(new PointerEvent('pointerdown',{bubbles:true}))");
  await Task.Delay(120);
  Require(!tmp.Visible&&!ran&&fileMenu==null,"click-away");
  tmp.Dispose();note("native frame and click-away OK");
  await core.ExecuteScriptAsync("go('home','overview')");
  await Task.Delay(120);
  Require(await core.ExecuteScriptAsync("(()=>{const a=$('.heroBox').getBoundingClientRect(),b=$('.paper83').getBoundingClientRect();return Math.abs(a.y-b.y)<1&&Math.abs(a.width-b.width)<2&&!$('.heroBox button')})()")=="true","paired cards");
  var before=Size;Size=new Size(MinimumSize.Width,Math.Max(MinimumSize.Height,before.Height));
  await Task.Delay(280);
  var result=await core.ExecuteScriptAsync(@"(()=>{let x=[];for(const [p,a] of [['home','overview'],['disk','info'],['tools','pins'],['tools','mini'],['settings','theme']]){
   try{go(p,a)}catch(e){x.push([p,a,e.message]);continue}if($('main').scrollWidth>$('main').clientWidth+2)x.push([p,a,$('main').scrollWidth,$('main').clientWidth]);
  }return x})()");
  note("narrow overflow "+result);Require(result=="[]","narrow overflow");
  Size=before;await Task.Delay(140);
  await core.ExecuteScriptAsync("go('home','overview')");
 }
}
