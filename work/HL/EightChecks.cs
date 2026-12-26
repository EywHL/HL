using System;using System.Linq;using System.IO;using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
partial class Desk{
 async Task CheckEight(CoreWebView2 core,Action<string> note){
  string dir=Directory.CreateDirectory(Path.Combine(qa,"Shelf")).FullName;
  var files=new[]{"HL-说明.txt","HL-计划.xlsx","HL-8.0.zip","HL-设计稿.png","HL-手册.pdf","HL-明细.csv","HL-工作笔记.md","HL-剪辑.mp4","HL-演示.pptx","HL-命令.txt","Demo.txt"};
  foreach(var f in files)File.WriteAllText(Path.Combine(dir,f),"Example");
  Directory.CreateDirectory(Path.Combine(dir,"HL 资料"));
  File.Copy(System.Windows.Forms.Application.ExecutablePath,Path.Combine(dir,"HL.exe"),true);
  using(var c=new Catalog(qa,new[]{dir})){
   c.Start();for(int i=0;i<60&&c.busy;i++)await Task.Delay(100);
   Func<Catalog.Request,Catalog.Batch> run=r=>c.Search(r,()=>false);
   var hits=run(new Catalog.Request{q="HL",quick=true});
   Require(hits.rows.Length==9&&hits.rows[0].name=="HL.exe","ranking");
   string file=Path.Combine(dir,files[0]);c.Mark(file,"use");c.Mark(file,"use");
   Require(run(new Catalog.Request{q="hl",kind=2}).rows[0].path==file,"usage");
   c.Mark(file,"star");Require(run(new Catalog.Request{star=true}).total==1,"favorite");c.Mark(file,"star");
   Require(run(new Catalog.Request{q="hl",sensitive=true}).total==0,"case");
   Require(run(new Catalog.Request{q="*.txt"}).total==3,"glob");
   Require(run(new Catalog.Request{q="^HL-.*txt$",regex=true}).total==2,"regex");
   Require(run(new Catalog.Request{q="[",regex=true}).error!="","bad regex");
   Require(run(new Catalog.Request{ext="png csv"}).total==2,"ext");
   Require(run(new Catalog.Request{q="Shelf",matchPath=true}).total==13,"path");
   Require(run(new Catalog.Request{q="HL",whole=true}).total==12,"whole");
   Require(run(new Catalog.Request{q="HL",sort="size",desc=true}).rows[0].name=="HL.exe","size");
   Require(c.Search(new Catalog.Request(),()=>true)==null,"stale");
   await core.ExecuteScriptAsync("peekFile("+Json(Peek(hits.rows.FirstOrDefault(x=>x.path==file)??new Catalog.Item{path=file,name=files[0]}))+")");
   Require(await core.ExecuteScriptAsync("$('#message pre')?.innerText==='Example'")=="true","preview text");
   await core.ExecuteScriptAsync("$('dialog').close()");note("query filters ranking cancellation preview OK");
   using(var box=new FinderBox(this))await box.TestDraw(qa,hits);
   foreach(string tag in new[]{"en","ar"}){
    Labels.Select(Json(new{lang=tag,back=tag=="ar"?"#101821":"#f3f6fb",front=tag=="ar"?"#eef6ff":"#162236",tone=tag=="ar"?"#79bdff":"#2969c6"}));
    using(var box=new FinderBox(this))await box.TestDraw(Directory.CreateDirectory(Path.Combine(qa,tag)).FullName,hits);
   }
   Labels.Select("{}");
   string f1=Path.Combine(dir,"probe01.txt"),f2=Path.Combine(dir,"probe02.txt");
   File.WriteAllText(f1,"local test");
   await Task.Delay(1540);Require(run(new Catalog.Request{q="probe01"}).total==1,"create");
   File.Move(f1,f2);await Task.Delay(1540);Require(run(new Catalog.Request{q="probe02"}).total==1&&run(new Catalog.Request{q="probe01"}).total==0,"rename");
   File.Delete(f2);await Task.Delay(1550);Require(run(new Catalog.Request{q="probe02"}).total==0,"delete");
   note("watcher create rename delete OK");
   Func<string,Task> shot=async name=>{await Task.Delay(220);using(var f=File.Create(Path.Combine(qa,name+".png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);};
   await core.ExecuteScriptAsync("go('settings','launcher');drawStatus({...fsState,busy:false,auto:true,count:13})");await shot("launcher");
   await core.ExecuteScriptAsync("go('files','search');drawStatus({...fsState,busy:false,count:13});fileQ.q='HL';$('#searchTerm').value='HL';showFound("+Json(run(new Catalog.Request{q="HL"}))+")");await shot("search");
   var inventory=await Task.Run(()=>new[]{RegistryRows(false).Length,RegistryRows(true).Length});
   note("registered "+inventory[0]+" startup "+inventory[1]);
   await core.ExecuteScriptAsync("loading=\x27\x27;inspectionData.programs={rows:[['HL 示例','8.0','HL','20261223','12','当前用户',0]]};showManager();inspectTable()");
   Require(await core.ExecuteScriptAsync("!!$(\x27.managed\x27)&&$(\x27.managed\x27).innerText.includes(\x27卸载\x27)")=="true","uninstall UI");await shot("manager");
   await core.ExecuteScriptAsync("inspectionData.startup={rows:[['HL Desktop','当前用户','已启用','HL.exe --background',0]]};inspection='startup';render();inspectTable()");Require(await core.ExecuteScriptAsync("!!$(\x27.managed\x27)&&$(\x27.managed\x27).innerText.includes(\x27禁用\x27)")=="true","startup UI");await shot("startup");
   await core.ExecuteScriptAsync("go('tools','pins');winRows=[{key:1,pin:true,title:'工作笔记',name:'Notepad',pid:42,cls:'Notepad',path:'Notepad.exe',left:160,top:100,w:960,height:640},{key:2,pin:false,pid:7,title:'Example',name:'Test'}];drawWindows();toggleWindows(true);received({kind:'pickedWindow',data:2})");
   Require(await core.ExecuteScriptAsync("selectedWin==='2'&&$('#windowSelect').textContent.includes('Example')&&$('#pickMenu').hidden")=="true","crosshair selection");
   await core.ExecuteScriptAsync("chooseWin(1)");await shot("pins");
   var cards=await Task.Run(()=>Adapters());
   note("adapters "+cards.Count);
   await core.ExecuteScriptAsync("go('home','overview');openOverview()");
   Require(await core.ExecuteScriptAsync("!!$('#hardwareSheet div')")=="true","hardware inventory");await shot("devices");await core.ExecuteScriptAsync("$('#hardwareModal').close()");
   await core.ExecuteScriptAsync("netCards="+Json(cards)+";go('tools','network')");
   Require(await core.ExecuteScriptAsync("!!$('#cardPick')&&!!$('#netDetail')")=="true","adapters");await shot("network");
   await core.ExecuteScriptAsync("netHost='127.0.0.1';go('tools','network');netRun('ping')");
   NetworkTest("ping","127.0.0.1",4);
   for(int i=0;i<80&&netJob!=null;i++)await Task.Delay(100);
   await Task.Delay(220);
   await shot("ping");note(await core.ExecuteScriptAsync("JSON.stringify(netOutput)"));Require(await core.ExecuteScriptAsync("$('#netOutput').innerText.includes('0 / 10')")=="true","local ping");
   note("network loopback OK");
   var map=Video.AdapterNames();
   note("DXGI adapters "+map.Count);
   await core.ExecuteScriptAsync("go('home','overview');gpuSelector();");
   Require(await core.ExecuteScriptAsync("(()=>{const all=gpuDevices();if(!all.length)return true;return all.every(n=>{chooseGPU(n);let s=vals().gl;return selectedGpu()===n&&(!s||s.device===n)})})()")=="true","GPU isolation");
   note("GPU choices "+await core.ExecuteScriptAsync("JSON.stringify(gpuDevices())"));
   await shot("newHome");await SuiteChecks(core,note);await LocaleChecks(core);
   note("Languages "+await core.ExecuteScriptAsync("JSON.stringify(['en','fr','de','es','pt','ko','ja','zh'].map(l=>{changeLanguage(l);return $('#title').innerText}))"));
   await core.ExecuteScriptAsync("go('settings','theme');changeLanguage('en')");await shot("english");
   await core.ExecuteScriptAsync("changeLanguage('zh');go('home','overview');setQuick()");await shot("quickEdit");
   await core.ExecuteScriptAsync("$('dialog').close();$('#navigate button').oncontextmenu({preventDefault(){}});$('#tabLabel').value='我的电脑';$('#confirm').click()");
   Require(await core.ExecuteScriptAsync("$('#navigate button').innerText==='我的电脑'")=="true","rename tab");
   await core.ExecuteScriptAsync("manageNav();$('#hideRail').checked=true;$('#confirm').click()");
   Require(await core.ExecuteScriptAsync("getComputedStyle($('aside')).display==='none'")=="true","hide side");
   await core.ExecuteScriptAsync("collapse();go('settings','theme')");await shot("personal");
   note("customization OK");
   Labels.Select(Json(new{lang="en"}));Require(Labels.Text("全部结果")=="All results","native labels");Labels.Select("{}");
   var font=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts),"arial.ttf");
   if(File.Exists(font)){
    var testFont=new{name="test.ttf",encoded=Convert.ToBase64String(File.ReadAllBytes(font))};
    await core.ExecuteScriptAsync("useFont("+Json(testFont)+");true");
    for(int i=0;i<25&&await core.ExecuteScriptAsync("!!faceFile")!="true";i++)await Task.Delay(100);
    Require(await core.ExecuteScriptAsync("!!faceFile")=="true","font");
    await core.ExecuteScriptAsync("useFont(null)");note("temporary font load/reset OK");
   }
   using(var dummy=new System.Windows.Forms.Form()){
    IntPtr h=dummy.Handle;
    Require(SetWindowPos(h,new IntPtr(-1),0,0,0,0,0x4013)&&(GetWindowLongW(h,-20)&8)!=0,"pin window");
    Require(SetWindowPos(h,new IntPtr(-2),0,0,0,0,0x4013)&&(GetWindowLongW(h,-20)&8)==0,"unpin window");
    note("native window pin and unpin OK");
    uint owner;GetWindowThreadProcessId(h,out owner);
    int orig=GetWindowLongW(h,-16)&FrameMask;
    var opts=new System.Collections.Generic.Dictionary<string,object>{{"key",h.ToInt64()}};
    foreach(var mode in new[]{"borderless","full","normal","undo"}){
     windowIds[h]=owner;await WindowAction(mode,opts);
     if(mode=="full"){
      FrameRect pos;GetWindowRect(h,out pos);var monitor=System.Windows.Forms.Screen.FromHandle(h).Bounds;
      Require(pos.right-pos.left==monitor.Width&&pos.bottom-pos.top==monitor.Height,"fullscreen bounds");
     }
     Require((GetWindowLongW(h,-16)&FrameMask)==(mode=="undo"?orig:mode=="normal"?FrameMask:0),"window frame "+mode);
    }
    windowIds.Remove(h);note("native borderless, full screen, normal, undo OK");
   }
   int gestureCount=0;
   gestureTest=()=>gestureCount++;
   Gesture(162,true,120);Gesture(162,false,128);Gesture(162,true,215);Gesture(162,false,226);
   Gesture(162,true,400);Gesture(67,true,416);Gesture(162,false,438);Gesture(162,true,515);Gesture(162,false,529);
   gestureTest=null;Require(gestureCount==1,"quick key timing");note("fast tap and chord suppression OK");
   note("rename "+await core.ExecuteScriptAsync("(()=>{let b=$('[data-page=files]');b.oncontextmenu({preventDefault(){}});$('#navLabel').value='查找';$('#confirm').click();return b.querySelector('span').textContent})()"));
  }
 }
}