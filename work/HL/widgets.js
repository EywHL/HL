let wallData=''
function showWall(src){
 placeWall()
 if(src!==undefined && src!==wallData){
 wallData=src
 document.body.style.setProperty('--photo',src?'url(data:image/jpeg;base64,'+src+')':'none')
 document.body.classList.toggle('photo',!!src)
 }
 if($('#veilHint'))$('#veilHint').hidden=!(wallData&&appTheme.veil===100)
 document.body.style.setProperty('--veil',(appTheme.veil??64)+'%')
 document.body.style.setProperty('--opacity',(appTheme.opacity??92)+'%')
 document.body.style.setProperty('--spacing',(appTheme.spacing??14)+'px')
}
async function pickPhoto(input){
 let f=input.files[0];if(!f)return
 try{
  const bmp=await createImageBitmap(f),r=Math.min(1,2560/Math.max(bmp.width,bmp.height)),c=document.createElement('canvas')
  c.width=Math.round(bmp.width*r);c.height=Math.round(bmp.height*r)
  c.getContext('2d').drawImage(bmp,0,0,c.width,c.height);bmp.close()
  let jpeg=c.toDataURL('image/jpeg',.87)
  if(jpeg.length>2650000)jpeg=c.toDataURL('image/jpeg',.62)
  if(jpeg.length>2650000||!jpeg.includes('base64,'))throw Error()
  send('wall',jpeg.split(',')[1])
 }catch{toast('无法加载背景图片')}finally{input.value=''}
}
function photoControls(){
 const slide=(k,name,min,max,v)=>'<label class="wallSlide"><span>'+name+'</span><input type=range min="'+min+'" max="'+max+'" step="1" value="'+(appTheme[k]??v)+'" oninput="appTheme.'+k+'=+this.value;this.nextElementSibling.value=this.value;showWall()" onchange="saveLayout()"><output>'+(appTheme[k]??v)+'</output>'+(k==='spacing'?'px':'%')+'</label>'
 return row('<input hidden type=file accept="image/*" id="wallFile" onchange="pickPhoto(this)">'+btn('选择背景图片',"$('#wallFile').click()")+btn('清除背景',"send('wall','')",'flat')+slide('veil','背景遮罩',0,100,64)+slide('opacity','卡片不透明度',0,100,92)+slide('spacing','全局卡片间距',0,80,14),'wrap')+alignmentControls()
}
const widgets={
 overview:['硬件概览'],note:['便笺'],
 cpu:['CPU','cpu,cc,ct,cp,cv,threads','cpu','tests'],gpu:['GPU','gl,gc,gt,gp,vm,gv,driver','gpu','tests'],ram:['内存','ram,used,free','ram','tests'],
 disk:['硬盘','read,write,dt','disk','info'],fps:['游戏监控','fps,gl,gt,ram','tools','mini'],power:['功耗','cp,gp,ct,gt','tools','power'],clock:['时钟','time,day'],
 trend:['性能趋势'],storage:['存储设备'],quick:['快速测试'],links:['快捷操作']
}
const wNames={threads:'逻辑线程',driver:'驱动版本',up:'网络上传',down:'网络下载',fps:'帧率',time:'时间',day:'日期'}
const wDefault=['overview','note','cpu','gpu','ram','trend','quick','storage','links']
function shown(){
 if(!Array.isArray(appTheme.widgets))return wDefault.slice()
 let seq=[...new Set(appTheme.widgets.filter(k=>Object.hasOwn(widgets,k)))]
 if(!appTheme.layout84)seq=['overview','note',...seq]
 return [...new Set(seq)]
}
const keysFor=k=>widgets[k][1]?.split(',')||[]
const labelFor=id=>metrics[id]?.[0]||wNames[id]
function editWidgets(){
 let seq=shown(),picks=structuredClone(appTheme.picks||{}),colors={...appTheme.colors}
 ask('编辑首页','',()=>{appTheme.layout84=true;appTheme.widgets=seq;appTheme.picks=picks;appTheme.colors=colors;saveLayout();render()},'保存')
 const box=$('#message')
 function sync(){
  box.innerHTML='<div class="widgetEdit">'+[...seq,...Object.keys(widgets).filter(k=>!seq.includes(k))].map((k,i)=>{
   const on=i<seq.length
   return `<div data-wid="${k}"><div class="between"><label><input type=checkbox data-show ${on?'checked':''}> ${widgets[k][0]}</label>${on?row((keysFor(k).length?`<input type=color data-tone value="${validHex(colors[k])?colors[k]:appTheme.tone}">`:'')+'<span class="reorder" draggable="true">⠿</span>'):''}</div>${on?row(keysFor(k).map(id=>`<label><input type=checkbox value="${id}" data-key ${(picks[k]||keysFor(k)).includes(id)?'checked':''}> ${labelFor(id)}</label>`).join(''),'wrap'):''}</div>`
  }).join('')+'<button id="resetW">恢复默认</button></div>'
  $('#resetW').onclick=()=>{seq=wDefault.slice();picks={};colors={};sync()}
  for(let div of $$('[data-wid]')){
   const k=div.dataset.wid,i=seq.indexOf(k)
   div.querySelector('[data-show]').onchange=e=>{if(e.target.checked)seq.push(k);else seq.splice(i,1);sync()}
   if(i>=0)wireMove(div,k,seq,sync)
   for(let b of div.querySelectorAll('[data-key]'))b.onchange=()=>{
    const a=[...div.querySelectorAll('[data-key]:checked')].map(x=>x.value);if(!a.length){b.checked=true;return}picks[k]=a
   }
   let tone=div.querySelector('[data-tone]');if(tone)tone.oninput=()=>colors[k]=tone.value
  }
 }
 sync()
}
function widgetAction(k){
 if(k==='clock'){
  const now=new Date(),locale=localeCodes[languageIndex()]
  const local=now.toLocaleString(locale,{dateStyle:'full',timeStyle:'long'})
  const stamp=now.toISOString()
  const message=[local,Intl.DateTimeFormat().resolvedOptions().timeZone,'UTC  '+stamp.slice(0,19).replace('T',' ')].join('\n')
  ask(T('本地时间'),message,()=>send('copyNote',message),T('复制'))
  $('#message').setAttribute('translate','no')
  return
 }
 go(widgets[k][2],widgets[k][3])
 if(k==='fps')$('#gameList')?.closest('.panel')?.scrollIntoView({block:'start'})
}
function widgetHome(desc,store){
 const extra={
  overview:()=>panel('硬件概览',desc,'','heroBox'),
  note:()=>panel('便笺','<textarea id="note83" spellcheck="false" maxlength="60000" placeholder="'+esc(T("粘贴或输入文字，自动保存在本机"))+'"></textarea>',btn('复制',"send('copyNote',noteText)",'flat'),'paper83'),
  trend:()=>panel('性能趋势',chartUI(),'<div id="graphTabs"></div>','trendBox'),
  quick:quickView,storage:()=>panel('存储设备',store||'<small>正在识别设备…</small>',btn('查看硬盘 →',"go('disk','info')",'flat')),
  links:()=>panel('快捷操作',row([['files','搜索文件与应用',"find('show')"],['tools','任务管理器',"openDiag('tasks')"],['disk','空间清理',"go('files','cleanup')"],['tools','驱动管理',"openDiag('drivers')"],['gpu','窗口管理',"go('tools','pins')"],['sensor','网络测速',"go('tools','network')"]].map(([ic,n,fn])=>btn(icon(ic)+' '+n,fn)).join(''),'wrap'))
 }
 return stack('<div class="between wrap"><div class="row gpuPick" id="gpuSelect" hidden></div>'+btn(icon('settings')+' 编辑首页','editWidgets()','editHome')+'</div><div id="deck">'+shown().map(k=>{
  let body=extra[k]?extra[k]():`<article role="button" tabindex="0" id="wid-${k}" onclick="if(!event.target.closest('.reorder'))widgetAction('${k}')" onkeydown="if(event.key==='Enter'||event.code==='Space'){event.preventDefault();this.click()}"></article>`
  return body.replace('class="', 'data-card="'+k+'" class="').replace('<article role=', '<article data-card="'+k+'" role=')
 }).join('')+'</div>')
}
function fillWidgets(v,base){
 const locale=localeCodes[languageIndex()],now=Date.now(),date=new Date(now)
 Object.assign(v,{threads:{label:threads()},driver:{label:spec.gpu?.find(g=>g.Name===selectedGpu())?.DriverVersion},fps:by('HLfps'),time:{label:date.toLocaleTimeString(locale)},day:{label:date.toLocaleDateString(locale)}})
 const display=x=>x.label??(x.type==='Throughput'?fmt(x.value/1048576,'MB/s',2):typed(x))
 for(let k of shown()){
  let el=$('#wid-'+k);if(!el)continue
  let ids=keysFor(k).filter(id=>((appTheme.picks?.[k]||keysFor(k)).includes(id))&&(v[id]?.label!=null||v[id]?.value!=null))
  const s=v[ids[0]],pts=hist[s?.id]?.points?.slice(-110).filter(t=>now-t[0]<60000)||[]
  const max=s?.type==='Load'?100:Math.max(.001,...pts.map(x=>x[1]))*1.12
  const path=pts.map(([t,y],i)=>(i?'L':'M')+(300-(now-t)/200).toFixed(1)+' '+(63-59*y/max).toFixed(1)).join(' ')
  const plot=pts.length?`<svg viewBox="0 0 300 65" preserveAspectRatio="none"><defs><linearGradient id="g${k}" x2="0" y2="1"><stop stop-color="currentColor" stop-opacity=".28"/><stop offset="1" stop-color="currentColor" stop-opacity=".01"/></linearGradient></defs><path fill="url(#g${k})" d="${path} L300 65 L${300-(now-pts[0][0])/200} 65Z"/><path stroke="currentColor" fill="none" stroke-width="2" vector-effect="non-scaling-stroke" d="${path}"/></svg>`:''
  const name=base.find(x=>x[0]===k)?.[2]||''
  if(validHex(appTheme.colors?.[k]))el.style.setProperty('--lineTone',appTheme.colors[k])
  const grip=el.querySelector(".reorder");if(grip?.matches(":hover")||el.classList.contains("moving"))continue
  el.innerHTML=`<div class="between"><b>${icon(({net:'sensor',fps:'screen',clock:'history'})[k]||k)} ${widgets[k][0]}</b><strong>${s?esc(display(s)):'↗'}</strong></div><small class="cut">${esc(name)}</small><small>${s?labelFor(ids[0]):'查看详情'}</small>${plot}<div class="tiles">${ids.slice(1).map(id=>'<div><small>'+labelFor(id)+'</small><b>'+esc(display(v[id]))+'</b></div>').join('')}</div>`
  if(grip)el.prepend(grip)
 }
}
