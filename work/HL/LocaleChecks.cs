using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
partial class Desk{
 async Task LocaleChecks(CoreWebView2 core){
  string file=Path.Combine(qa,"locale.log");
  Func<string,Task> shot=async name=>{await Task.Delay(160);using(var f=File.Create(Path.Combine(qa,name+".png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);};
  await core.ExecuteScriptAsync("appTheme.fold=false;appTheme.labels={};appTheme.tabLabels={};appTheme.hidden=[];chooseStyle(0);go('home','overview');");
  foreach(string tag in new[]{"en","ar","ru","de","es","es-419","pt","fr","it","ja","ko","zh-TW","zh"}){
   string script=@"(()=>{
    try{
     changeLanguage('"+tag+@"')
     const leaks=new Set(),overflow=[],hits=[],langs=$('#language')?.options.length
     const capture=(code)=>{
      translateTree(document.body)
      const main=$('main')
      if(main.scrollWidth>main.clientWidth+2)overflow.push(code+' '+(main.scrollWidth-main.clientWidth))
      if(!['zh','zh-TW','ja'].includes(appTheme.lang)){
       let w=document.createTreeWalker(document.body,NodeFilter.SHOW_TEXT)
       while(w.nextNode()){
        let el=w.currentNode.parentElement
        if(el.closest('script,style,pre,[translate=no]'))continue
        for(let k of w.currentNode.data.match(/[\u3400-\u9fff]+/g)||[])leaks.add(code+':'+k)
       }
       for(let el of $$('[title],[placeholder],[alt]'))if(!el.closest('[translate=no]'))for(let k of [el.title,el.placeholder,el.alt])if(k&&han.test(k))leaks.add(k.slice(0,32))
      }
      hits.push(code)
     }
     let choices=0;displayFlags=[true,false,true,false]
     inspectionData.tasks={rows:[['HL',845,132.3,'1.25',20,350,'555',true]]}
     inspectionData.drivers={rows:[['HD Audio','MEDIA','12.2','HD','20250304','是','oem21.inf']]}
     winRows=[{name:'HL',title:'Example',pid:1,key:1,pin:true,min:true}]
     verbs=[{scope:'*',name:'HL',path:'HL',off:false}]
     trash={items:[{path:'old.tmp',kind:0,bytes:1000}],ok:1,bad:0}
     for(let p of ['home','cpu','gpu','ram','disk','input','files','media','tools','settings']){
      for(let [k] of tabset(p)){
       go(p,k);if(p==='settings'&&k==='theme')choices=$('#language').options.length
       capture(p+'/'+k)
      }
     }
     for(const mode of Object.keys(diag)){inspection=mode;loading='';go('tools','diag');capture('diag/'+mode)}
     go('media','docs')
     queueDocs([new File(['1'],'table.json'),new File(['1'],'example.png')])
     setFormat('odt');capture('docQueue')
     setFormat('json');capture('docText')
     docQueue=[];docTarget=''
     go('tools','network')
     go('home','overview');openOverview();capture('hardware');$('#hardwareModal').remove()
     go('tools','pins');toggleWindows(true);capture('windowPicker');toggleWindows(false)
     loading='';openDiag('drivers');if(!$('#inspection .managed'))throw Error('Drivers');driverInfo(0);capture('driverInfo');$('dialog').close()
     go('home','overview');editWidgets();capture('widgets');$('dialog').close()
     const oldW=appTheme.widgets;appTheme.widgets=Object.keys(widgets);render();capture('extended');appTheme.widgets=oldW
     for(const k in guide){ask(k,guide[k]);capture('help');$('dialog').close()}
     go('home','overview');setQuick();capture('quick');$('dialog').close()
     go('settings','theme');manageNav();capture('layout');$('dialog').close()
     go('settings','theme');capture('return')
     return {lang:appTheme.lang,dir:document.documentElement.dir,title:$('#title').textContent,choices,routes:hits.length,leaks:[...leaks].slice(0,160),overflow,errors:faults}
    }catch(e){return e.stack}
   })()";
   string report=await core.ExecuteScriptAsync(script);
   File.AppendAllText(file,report+"\n");
   Require(report.StartsWith("{")&&report.Contains("\"errors\":[]")&&report.Contains("\"leaks\":[]")&&report.Contains("\"overflow\":[]"),"locale "+tag);
   if(tag=="en"||tag=="ar"||tag=="de"||tag=="zh-TW"){
    await shot(tag+"Settings");
    await core.ExecuteScriptAsync("go('home','overview')");await shot(tag+"Home");
    if(tag=="ar"||tag=="en"){await core.ExecuteScriptAsync("go('tools','network')");await shot(tag+"Net");await core.ExecuteScriptAsync("openDiag('drivers')");await shot(tag+"Drivers");}
    await core.ExecuteScriptAsync("go('files','search')");await shot(tag+"Files");
   }
  }
  await core.ExecuteScriptAsync("changeLanguage('en');go('home','overview');appTheme.labels={media:'我的创作'};appTheme.tabLabels={'home.live':'我的传感器'};applyNav()");
  string kept=await core.ExecuteScriptAsync("navName('media')==='我的创作'&&$('#navigate button:last-child').textContent==='我的传感器'");
  if(kept!="true")throw new InvalidOperationException("Custom label loss");
  await core.ExecuteScriptAsync("appTheme.labels={};appTheme.tabLabels={};changeLanguage('zh');go('home','overview')");

 }
}
