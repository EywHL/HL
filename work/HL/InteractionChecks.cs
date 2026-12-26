using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

partial class Desk {
 async Task InteractionChecks(CoreWebView2 core){
  string log=Path.Combine(qa,"interaction.log");
  Func<string,Task<string>> js=s=>core.ExecuteScriptAsync(s);
  Func<string,Task> record=async name=>{
   await Task.Delay(180);
   using(var file=File.Create(Path.Combine(qa,name+".png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
  };
  await Task.Delay(240);
  string result=await js(@"(()=>{
   const old=JSON.parse(JSON.stringify(appTheme))
   try{
    const check=(ok,msg)=>{if(!ok)throw Error(msg)}
    go('settings','theme')
    let test=0
    for(let n=0;n<presets.length;n++){
     $('#themes').value=n;$('#themes').onchange()
     for(let m of ['dark','light','system','dark']){
      $('.scheme.'+m).click()
      const side=(m==='system'?!darkOS.matches:m==='light')?2:1
      check(appTheme.mode===m&&+$('#themes').value===n&&$('.scheme.'+m+'.chosen'),'preset '+n+' '+m)
      check([appTheme.tone,appTheme.back,appTheme.front].join()===presets[n][side].join(),'preset colors')
      check(ratio(appTheme.back,appTheme.front)>4.5&&ratio(appTheme.back,appTheme.tone)>3,'contrast '+n+' '+m)
      test++
     }
    }
    chooseStyle(2,'dark');tint('tone','#a4ebbf');$('.scheme.light').click();$('.scheme.dark').click()
    check(appTheme.tone==='#a4ebbf'&&$('#themes').value==='-1','custom accent')
    let legacy={tone:'#94dec3',back:'#101618',front:'#e8f2ef',mode:'custom'}
    themeColors(legacy);check(legacy.presetId===2&&legacy.mode==='dark','previous palette')
    chooseStyle(2,'light')
    appTheme=JSON.parse(JSON.stringify(appTheme));appearance();render()
    check(+$('#themes').value===2&&appTheme.light,'light reload')
    appTheme.fold=true;syncRail()
    for(let id of ['railAction','railAction','fold','fold']){
     let before=appTheme.fold
     $('#'+id).click()
     check(before!==appTheme.fold&&$('#railAction').textContent===(before?'收起':'展开')&&$('#fold').getAttribute('aria-expanded')===String(before),'rail label '+id)
     check((getComputedStyle($('nav button span')).display==='none')===appTheme.fold,'rail width')
    }
    appTheme.noRail=true;applyNav();$('#fold').click()
    check(!appTheme.fold&&!appTheme.noRail&&!document.body.classList.contains('fold')&&$('#railAction').textContent==='收起','hidden rail')
    appTheme.widgets=['clock','fps']
    go('home','overview')
    $('#wid-clock').click()
    check($('dialog[open]')&&$('#message').textContent.includes('UTC'),'clock popup')
    $('dialog').close();$('#wid-fps').click()
    check(page==='tools'&&areas.tools==='mini'&&$('#gameList'),'fps panel')
    go('media','palette');usePal()
    check(appTheme.presetId===-1&&appTheme.tone===pal.colors.slice().sort((a,b)=>luminance(a)-luminance(b))[3],'palette')
    go('media','docs');docQueue=[];docTarget='';displayDrop()
    check($('#docGo').disabled&&$$('.fmtBtn').length===19,'initial target')
    queueDocs([new File(['[[1]]'],'first.json')])
    check($('[data-fmt=json]').disabled,'same type')
    queueDocs([new File(['image'],'second.jpeg')]);changeQueue(1,-1)
    check(docQueue[0].name==='second.jpeg'&&$$('.queued').length===2,'queue order')
    for(let item of $$('.fmtBtn')){
     item.click()
     check(!$('#docGo').disabled&&item.classList.contains('picked')&&$('#docType').value===item.dataset.fmt,'format '+item.dataset.fmt)
    }
    $('#docBatch').value='split';$('#docBatch').onchange();setFormat('ods');$('#docRead').value='text';$('#docRead').onchange()
    go('cpu','info');go('media','docs')
    check($('#docBatch').value==='split'&&$('#docRead').value==='text'&&$('#docType').value==='ods','conversion settings retained')
    changeQueue(-1);docTarget='';docOcr=false;docBatch='merge'
    check($('#docGo').disabled,'empty queue')
    return 'OK '+test
   }catch(e){return e.stack}
   finally{appTheme=old;applyNav();appearance();go('cpu','tests')}
  })()");
  File.WriteAllText(log,"modes, rail and files "+result+"\n");
  Require(result=="\"OK 40\"","appearance and controls "+result);
  await Task.Delay(200);
  string coords=await js(@"[0,2].flatMap(i=>{const r=$$('#navigate button')[i].getBoundingClientRect();return [Math.round(r.x+r.width/2),Math.round(r.y+r.height/2)]})");
  var xy=coords.Trim('[',']').Split(',').Select(int.Parse).ToArray();
  foreach(string type in new[]{"mousePressed","mouseMoved","mouseReleased"}){
   int i=type=="mousePressed"?0:2;
   await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",Json(new{type=type,x=xy[i],y=xy[i+1],button="left",buttons=type=="mouseReleased"?0:1,clickCount=1}));
   await Task.Delay(60);
  }
  result=await js(@"(()=>{
   const order=()=>$$('#navigate button').map(x=>x.dataset.tab).join()
   if(order()!=='info,history,tests'||areas.cpu!=='tests')return order()
   go('gpu','info');if(order()!=='tests,info,history')return 'gpu'
   appTheme=JSON.parse(JSON.stringify(appTheme));go('cpu','tests')
   if(order()!=='info,history,tests')return 'tab reload'
   const b=$('#navigate button')
   b.dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true}))
   $('#tabLabel').value='HL Test';$('#confirm').click()
   if($('#navigate button').textContent!=='HL Test')return 'label'
   $('#navigate button').click();if(areas.cpu!=='info')return 'identity'
   movePageTab('tests',0)
   delete appTheme.tabLabels['cpu.info'];delete appTheme.tabOrder.cpu
   go('cpu','tests')
   return order()
  })()");
  File.AppendAllText(log,"tab drag, rename and restore "+result+"\n");
  Require(result=="\"tests,info,history\"","tab reorder "+result);
  string sizes=await js(@"(()=>{
   let issues=[],count=0
   const before=appTheme.spacing
   for(let gap of [0,80]){
    appTheme.spacing=gap;showWall()
    for(let p of Object.keys(defaultTabs))for(let [k] of tabset(p)){
     go(p,k)
     let main=$('main')
     if(main.scrollWidth>main.clientWidth+2)issues.push([p,k,gap,main.scrollWidth-main.clientWidth])
     for(let x of $$('main .stack,main .metrics,main .looks,main .studio,main .grid:has(>.panel),main #deck,main #deck article>.tiles,main .diskStats')){
      if(parseInt(getComputedStyle(x).columnGap)!==gap)issues.push([p,k,x.className,getComputedStyle(x).columnGap])
      count++
     }
    }
   }
   appTheme.spacing=before;showWall()
   return {count,issues}
  })()");
  File.AppendAllText(log,"spacing "+sizes+"\n");
  await js("go('settings','theme');chooseStyle(2,'dark');$('#themes').closest('.panel').scrollIntoView({block:'start'});");
  await record("pine");
  await js("$('.scheme.light').click();$('#themes').closest('.panel').scrollIntoView({block:'start'})");
  await record("pineLight");
  await js("chooseStyle(0,'dark');docTarget='';docQueue=[];go('home','overview')");
  Require(sizes.Contains("\"issues\":[]"),"global spacing "+sizes);
 }
}
