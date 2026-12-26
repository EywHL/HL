const saveLayout=()=>send('appearance',JSON.stringify(appTheme))
let draggedKey=''
function foldSmallRail(){
 if(innerWidth<=740&&!appTheme.fold&&!appTheme.noRail)collapse()
}
function applyNav(){
 $('#foot button')?.addEventListener('click',foldSmallRail)
 const nav=$('nav'),hidden=appTheme.hidden||[]
 for(const key of appTheme.order||[]){
  const b=[...nav.children].find(b=>b.dataset.page===key)
  if(b)nav.append(b)
 }
 for(let b of nav.children){
  const k=b.dataset.page
  b.hidden=hidden.includes(k)
  b.draggable=true
  b.addEventListener('click',foldSmallRail)
  b.ondragstart=e=>{draggedKey=k;e.dataTransfer.setData('text/plain',k);e.dataTransfer.effectAllowed='move'}
  b.ondragover=e=>{if(draggedKey&&k!==draggedKey){e.preventDefault();b.classList.add('dropHere')}}
  b.ondragleave=()=>b.classList.remove('dropHere')
  b.ondragend=()=>{draggedKey='';$$('.dropHere').forEach(x=>x.classList.remove('dropHere'))}
  b.ondrop=e=>{
   e.preventDefault();b.classList.remove('dropHere')
   let el=[...nav.children].find(x=>x.dataset.page===draggedKey)
   if(!el||el===b)return
   nav.insertBefore(el,e.clientY>b.getBoundingClientRect().top+b.offsetHeight/2?b.nextSibling:b)
   appTheme.order=[...nav.children].map(x=>x.dataset.page);saveLayout()
  }
 }
 document.body.classList.toggle('noRail',!!appTheme.noRail)
 navLabels();bindPageTabs();syncRail();setLocale();translateTree(document.body)
}
function manageNav(){
 ask('导航栏','',()=>{
  appTheme.hidden=$$('#message [data-module]').filter(x=>!x.checked).map(x=>x.dataset.module)
  appTheme.noRail=$('#hideRail').checked;saveLayout();applyNav()
 },'保存')
 $('#message').innerHTML='<div class="checkGrid">'+[...$('nav').children].map(b=>'<label><input type="checkbox" data-module="'+b.dataset.page+'" '+(!b.hidden?'checked':'')+'> <bdi translate=no>'+esc(navName(b.dataset.page))+'</bdi></label>').join('')+'</div><label><input id="hideRail" type="checkbox" '+(appTheme.noRail?'checked':'')+'> 隐藏整个侧栏</label><small>点击左上角 ☰ 可恢复侧栏。拖动左侧图标可调整顺序。</small>'
}
function movePageTab(k,to){
 const keys=tabset(page).map(([key])=>key),from=keys.indexOf(k)
 if(from<0||to<0||to>=keys.length||from===to)return
 keys.splice(to,0,keys.splice(from,1)[0])
 appTheme.tabOrder??={}
 appTheme.tabOrder[page]=keys
 saveLayout();bindPageTabs()
 const item=$$('#navigate button')[to]
 item.scrollIntoView({block:'nearest',inline:'nearest'})
 item.focus({preventScroll:true})
}
function sortableTab(b,k,index){
 const rtl=document.documentElement.dir==='rtl'
 b.onkeydown=e=>{
  if(!e.altKey||!e.shiftKey||!['ArrowLeft','ArrowRight'].includes(e.key))return
  e.preventDefault()
  movePageTab(k,index+((e.key==='ArrowRight')!==rtl?1:-1))
 }
 b.onpointerdown=e=>{
  if(e.button!==0||!e.isPrimary)return
  const bar=b.parentElement,buttons=[...bar.children]
  let moving=false,target=index
  const clear=()=>buttons.forEach(x=>x.classList.remove('tabBefore','tabAfter','tabMoving'))
  const end=()=>{
   clear()
   b.onpointerup=b.onpointermove=b.onpointercancel=b.onlostpointercapture=null
   document.removeEventListener('keydown',cancel,true)
   if(b.hasPointerCapture(e.pointerId))b.releasePointerCapture(e.pointerId)
  }
  const cancel=p=>{if(p.key==='Escape')end()}
  document.addEventListener('keydown',cancel,true)
  b.setPointerCapture(e.pointerId)
  b.onlostpointercapture=end
  b.onpointercancel=end
  b.onpointermove=p=>{
   if(p.pointerId!==e.pointerId||!moving&&Math.abs(p.clientX-e.clientX)<6)return
   moving=true
   const r=bar.getBoundingClientRect()
   if(p.clientX<r.left+24)bar.scrollLeft-=22
   if(p.clientX>r.right-24)bar.scrollLeft+=22
   target=buttons.findIndex(el=>{
    const rect=el.getBoundingClientRect()
    return rtl?p.clientX>rect.left:p.clientX<rect.right
   })
   if(target<0)target=buttons.length-1
   clear();b.classList.add('tabMoving')
   if(index!==target)buttons[target].classList.add(target>index?'tabAfter':'tabBefore')
  }
  b.onpointerup=p=>{
   if(p.pointerId!==e.pointerId)return
   end()
   if(!moving)return
   const block=event=>{event.preventDefault();event.stopImmediatePropagation()}
   b.addEventListener('click',block,{capture:true,once:true})
   setTimeout(()=>b.removeEventListener('click',block,true),0)
   movePageTab(k,target)
  }
 }
}
function bindPageTabs(){
 drawTabs83()
 const entries=tabset(page)
 const host=$('#navigate'),scroll=host.firstElementChild?.scrollLeft||0
 host.innerHTML=tabs(entries,areas[page],'switchPage')
 host.firstElementChild.scrollLeft=scroll
 $$('#navigate button').forEach((b,i)=>{
  if(!entries[i])return
  const [key,name]=entries[i],id=page+'.'+key
  b.textContent=appTheme.tabLabels?.[id]||T(name)
  b.title=T('拖动排序')+' · '+T('右键重命名')+' · Alt + Shift + ← / →'
  b.dataset.tab=key
  sortableTab(b,key,i)
  b.oncontextmenu=e=>{
   e.preventDefault()
   ask('重命名 · '+T(name),'',()=>{
    let v=$('#tabLabel').value.trim()
    appTheme.tabLabels??={}
    if(v)appTheme.tabLabels[id]=v;else delete appTheme.tabLabels[id]
    saveLayout();bindPageTabs()
   },'保存')
   $('#message').innerHTML='<input id="tabLabel" maxlength="28" style="width:100%"><small>留空恢复原名</small>'
   let x=$('#tabLabel');x.value=b.textContent;x.select();x.onkeydown=e=>{if(e.key==='Enter'&&!e.isComposing)$('#confirm').click()}
  }
 })
}
const quickCatalog=[
 ['cpu','tests','CPU 满载','多线程计算与校验'],['gpu','tests','GPU 压力','持续 3D 渲染'],['ram','tests','内存压测','高占用与错误检测'],['input','mouse','鼠标回报率','轨迹、间隔与波动'],
 ['disk','tests','硬盘测速','速度与容量'],['tools','network','网络测速','下载、上传与延迟'],['input','screen','显示器','色彩与动态表现'],['input','keys','键盘测试','按键与组合键'],
 ['cpu','tests','单线程跑分','处理器性能','single'],['cpu','tests','多线程跑分','处理器性能','multi'],['cpu','tests','核心延迟','处理器性能','latency'],['ram','tests','内存带宽','读写与复制','band'],['gpu','tests','图形跑分','渲染性能','graphics']
]
function shortcuts(){return (appTheme.quick||[0,1,2,3]).filter(i=>quickCatalog[i])}
function setQuick(){
 ask('快速测试','',()=>{
  appTheme.quick=$$('#message [data-quick]:checked').map(b=>+b.dataset.quick);saveLayout();render()
 },'保存')
 $('#message').innerHTML='<div class="checkGrid">'+quickCatalog.map((a,i)=>'<label><input type="checkbox" data-quick="'+i+'" '+(shortcuts().includes(i)?'checked':'')+'> '+T(a[2])+'</label>').join('')+'</div>'
}
function selectQuick(i){
 const [p,a,,,mode]=quickCatalog[i]
 if(i===3)sub='path'
 go(p,a)
 if(mode){
  const el=$$('main [onclick]').find(x=>x.getAttribute('onclick').includes("'"+mode+"'"))
  if(el){el.scrollIntoView({block:'center'});el.focus({preventScroll:true})}
 }
}
function quickView(){
 return panel('快速测试',grid(shortcuts().map(i=>{
  let [k,,t,n]=quickCatalog[i]
  return btn(icon(k)+'<div><b>'+T(t)+'</b><small>'+T(n)+'</small></div>','selectQuick('+i+')','quick')
 }).join('')),btn('自定义','setQuick()','flat'))
}
let importedName='',faceFile
async function useFont(d){
 try{
  if(!d){if(faceFile)document.fonts.delete(faceFile);faceFile=null;importedName='';document.body.classList.remove('ownFont')}
  else{
   let font=new FontFace('HLUser','url(data:font/ttf;base64,'+d.encoded+')')
   await font.load()
   if(faceFile)document.fonts.delete(faceFile)
   faceFile=font;importedName=d.name;document.fonts.add(font);document.body.classList.add('ownFont')
  }
  if($('#fontName'))$('#fontName').textContent=importedName||T('原始字体')
 }catch{toast('无法加载此字体，请更换字体文件')}
}
function layoutPanel(){
 const a=appTheme
 return panel('语言与布局',row('<span class="grow">'+T('语言')+'</span>'+list('language',languageChoices(),appTheme.lang||'zh','changeLanguage(this.value)'),'prefsRow')+
 row('<span class="grow">'+T('界面字体')+'　<small id="fontName">'+esc(importedName||T('原始字体'))+'</small></span>'+btn('导入字体',"send('font','pick')")+btn('恢复默认',"send('font','reset')",'flat'),'prefsRow wrap')+
 row('<span class="grow">'+T('导航栏')+'<small>'+T('收起后只显示图标')+'</small></span>'+btn(a.fold||a.noRail?'展开':'收起','collapse()').replace('<button','<button id="railAction" aria-expanded="'+(!a.fold&&!a.noRail)+'"')+btn('显示与隐藏','manageNav()'),'prefsRow wrap')+
 row('<span class="grow">'+T('快速测试')+'</span>'+btn('自定义','setQuick()'),'prefsRow wrap'))
}
