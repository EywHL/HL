using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
partial class Desk{
 async Task SuiteChecks(CoreWebView2 webCore,Action<string> note){
  await webCore.ExecuteScriptAsync("go('settings','theme')");
  await Task.Delay(275);
  for(int i=0;i<3;i++){
   string select="$$('.wallSlide input')["+i+"]";
   string points=await webCore.ExecuteScriptAsync("(()=>{let b="+select+".getBoundingClientRect();return [b.left+2,b.right-2,b.top+b.height/2].map(Math.round)})()");
   var xy=points.Trim('[',']').Split(',').Select(int.Parse).ToArray();
   foreach(bool right in new[]{true,false}){
    int a=right?0:1,b=1-a;
    foreach(string type in new[]{"mousePressed","mouseMoved","mouseReleased"}){
     await webCore.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",Json(new{type=type,x=xy[type=="mousePressed"?a:b],y=xy[2],button="left",buttons=type=="mouseReleased"?0:1,clickCount=1}));
    }
    var measured=await webCore.ExecuteScriptAsync(select+".value==="+select+(right?".max":".min"));
    Require(measured=="true","pointer "+i+" "+right+" "+points);
   }
  }
  note("Three sliders, both endpoints via pointer OK");
  await webCore.ExecuteScriptAsync("Object.assign(appTheme,{veil:64,opacity:92,spacing:14});showWall();go('home','overview')");
  var background=File.ReadAllBytes(Path.Combine(qa,"newHome.png"));
  using(var img=System.Drawing.Image.FromStream(new MemoryStream(background)))
  using(var jpeg=new MemoryStream()){
   img.Save(jpeg,System.Drawing.Imaging.ImageFormat.Jpeg);
   SaveWallpaper(Convert.ToBase64String(jpeg.ToArray()));
   Require(File.ReadAllBytes(Wallpaper).SequenceEqual(jpeg.ToArray()),"wall round trip");
   await Task.Delay(150);
   Require(await webCore.ExecuteScriptAsync("document.body.classList.contains('photo')")=="true","wall applied");
   Require(await webCore.ExecuteScriptAsync("['header','aside','main','#navigate'].every(k=>getComputedStyle($(k)).backgroundColor==='rgba(0, 0, 0, 0)')&&getComputedStyle(document.body).backgroundImage.includes('data:image')")=="true","full wallpaper");
   string alignment=await webCore.ExecuteScriptAsync(@"(()=>{
    go('settings','theme')
    const modes={fill:'cover',fit:'contain',stretch:'100% 100%',center:'auto',free:'100% auto'}
    for(let [v,size] of Object.entries(modes)){
     let el=$('#wallAlign');el.value=v;el.onchange()
     if(document.body.style.getPropertyValue('--wall-size')!==size)return v
    }
    panWall(22,-14);$('#zoomBG').value=128;$('#zoomBG').oninput();render()
    if($('#freeAlign').hidden||$('#zoomBG').value!=='128'||appTheme.wallX!==22)return 'free'
    resetWall();$('#wallAlign').value='fill';$('#wallAlign').onchange()
    go('tools','mini');if(!$('#field0'))return 'mini'
    go('tools','context');if(!$('#verbQ'))return 'context'
    if(tabset('settings').some(t=>['mini','context'].includes(t[0])))return 'duplicate'
    go('disk','info')
    if(!$('.diskTotals')||$$('.driveCard').length!==drv.disks.length)return 'disks'
    let model=storageRows({disks:[{Index:1},{Index:2}],parts:[{DiskNumber:2,DriveLetter:'Y'}],volumes:[{root:'Y:',size:100,free:60},{root:'X:',size:500,free:200}]})
    if(model[0].volumes.length||model[1].volumes[0].used!==40)return 'mount'
    return 'OK'
   })()");
   note("alignment, tabs and volumes "+alignment);Require(alignment=="\"OK\"","layout 8.4");
   SaveWallpaper("");Require(!File.Exists(Wallpaper),"wall clear");
  }
  string dir=Directory.CreateDirectory(Path.Combine(qa,"TestTemp")).FullName;
  foreach(string name in new[]{"active.tmp","old.tmp","keep.txt","old.log","old.etl"}){
   string f=Path.Combine(dir,name);File.WriteAllText(f,"demo");
   if(name!="active.tmp")File.SetLastWriteTimeUtc(f,DateTime.UtcNow.AddDays(-10));
  }
  var rows=ScanOld(dir,Path.Combine(qa,"no-dumps"));
  Require(rows.Count==3&&rows.All(r=>r.bytes==4),"cleanup scope");
  var tasks=await Task.Run(()=>Tasks());
  Require(tasks.Length>0,"tasks");
  var menu=await Task.Run(()=>ReadVerbs());
  var inf=await Task.Run(()=>Hardware.Query("Win32_PnPSignedDriver","InfName").Select(d=>Field(d,"InfName")).Where(s=>s.StartsWith("oem",StringComparison.OrdinalIgnoreCase)).Distinct().Select(i=>PackagePath(i)).FirstOrDefault(x=>x!=null));
  note("Files "+rows.Count+" processes "+tasks.Length+" menu "+menu.Count+" driver store "+(inf!=null));

  note("CPU temperature: "+await webCore.ExecuteScriptAsync("JSON.stringify(vals().ct)"));
  SaveNote("HL\n便笺 + 42");FlushNote();
  Require(File.ReadAllText(NoteFile)=="HL\n便笺 + 42","notes persisted");
  var test=await webCore.ExecuteScriptAsync(@"(()=>{
   try{
    let ok=(x,n)=>{if(!x)throw Error(n)}
    go('home','overview');editWidgets()
    $('[data-wid=clock] [data-show]').click();$('#confirm').click()
    ok($('#wid-clock')&&$('#graph'),'widgets')
    editWidgets();$('#resetW').click();$('#confirm').click();ok(!$('#wid-clock'),'reset')
    go('tools','network');meterValue({up:false,pct:50,value:40.2});ok($('#meter').textContent.includes('40.2'),'meter');speedState={}
    for(const [k] of keyLayouts){appTheme.keyLayout=k;go('input','keys');ok($('.kb'+k+' [data-code=ShiftRight]'),'layout '+k);let codes=$$('.keyboard .key:not(.gap)').map(b=>b.dataset.code);ok((!['96','98'].includes(k)||codes.length===(k==='98'?98:100))&&new Set(codes).size===codes.length&&codes.includes('ShiftLeft')&&codes.includes('ArrowUp')&&codes.includes('NumpadEnter')===['100','98','96'].includes(k)&&codes.includes('F12')===(k!=='65'),'keys '+k)}
    go('home','overview');ok($('#note83')&&$('#deck .reorder'),'dashboard')
    let ev=new DataTransfer(),fire=(e,t)=>e.dispatchEvent(new DragEvent(t,{dataTransfer:ev,bubbles:true,cancelable:true}))
    fire($('#wid-cpu .reorder'),'dragstart');fire($('#wid-ram'),'dragover');fire($('#wid-ram'),'drop')
    ok(shown()[4]==='cpu'&&$('#deck').children[4].id==='wid-cpu','drag reorder')
    editWidgets();$('#resetW').click();$('#confirm').click()
    changeSpace(spaces.length);go('tools','pins');goBack();ok(page==='home','back');changeSpace(currentSpace,true)
    go('settings','theme');ok($$('.wallSlide input').length===3,'appearance')
    for(let a of $$('.wallSlide input')){let previous=a.value;for(let v of [a.min,a.max,previous]){a.value=v;a.dispatchEvent(new Event('input'));ok(a.nextElementSibling.value===v,'range input')}}
    go('home','overview')
    inspectionData.tasks={rows:"+Json(tasks.Take(5))+@"};loading='';openDiag('tasks')
    ok($('#inspection .managed')&&$('#inspection tbody tr'),'processes')
    return 'OK'
   }catch(e){return e.message+e.stack}
  })()");
  note("Suite "+test);Require(test=="\"OK\"","suite UI");
 }
}
