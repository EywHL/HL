let lastGameFps=null
function fpsCell(value){
 const live=Number.isFinite(value)&&value>=0
 if(live)lastGameFps=value
 const replay=!live&&lastGameFps!=null
 return '<div id="fpsLive"'+(replay?' class="replay"':'')+' title="'+(replay?'最近一次有效读数，当前没有新帧':'前台应用呈现帧率')+'">'+(replay?'上次 FPS':'FPS')+'<b>'+(lastGameFps==null?'—':fmt(lastGameFps,'',0))+'</b><i style="width:'+(live?Math.min(100,value*100/144):0)+'%"></i></div>'
}
let lastSaved=null,docQueue=[],miniState={pin:true,visible:true},heldMask=0
function bindHeader(){
 const head=$('header')
 let start
 head.addEventListener('pointerdown',e=>{
  if(e.button!==0||e.target.closest('button,input,a,select'))return
  head.setPointerCapture(e.pointerId);start=[e.screenX,e.screenY]
 })
 head.addEventListener('lostpointercapture',()=>start=null)
 head.addEventListener('pointermove',e=>{
  if(!start||!(e.buttons&1)||Math.hypot(e.screenX-start[0],e.screenY-start[1])<5)return
  start=null;head.releasePointerCapture(e.pointerId);send('drag')
 })
}
function partitionLine(p){
 const raw=p.Offset??p.StartingOffset,n=Number(raw),guid=(p.GptType||'').replace(/[{}]/g,'').toLowerCase()
 const msr=guid==='e3c9e316-0b5c-4db8-817d-f92df00215ae'||/^(Microsoft )?Reserved$|微软保留/i.test(p.Type||'')
 const letter=String(p.DriveLetter||'').replace(/[^a-z]/ig,'')
 const desc=msr?'微软保留 · MSR':letter?letter+':':({'c12a7328-f81f-11d2-ba4b-00a0c93ec93b':'EFI 系统','de94bba4-06d1-4d40-a16a-bfd50179d6ac':'恢复'}[guid]||'')
 const valid=raw!=null&&raw!==''&&Number.isSafeInteger(n)&&n>=0
 const result=!valid?'未提供偏移':n%4096?'未对齐':'已对齐'
 return '<div class="between partRow"><small>分区 '+esc(p.PartitionNumber??p.Index)+'　'+esc(desc)+' · '+(p.Size<1073741824?fmt(p.Size/1048576,'MB',2):size(p.Size))+(valid?' · 起始 '+n/1024+' KB':'')+'</small>'+row((msr||result==='未对齐'?hint('4 KB 对齐'):'')+tag(result,result==='已对齐'?'':'muted'))+'</div>'
}
function mountDesktop(a){
 heldMask=0
 send('inputWatch',isKeys()?'keys':isMouse()&&sub==='button'&&!paused?'button':'')
 if(page==='media'||page==='tools'&&a==='shot'){
  $('main').insertAdjacentHTML('afterbegin','<div id="savedResult" hidden></div>')
  showSaved()
 }
 if(page==='tools'&&a==='mini')send('mini','state')
 showMiniState(miniState)
}
function showSaved(){
 let el=$('#savedResult')
 if(!lastSaved||!el)return
 el.hidden=false
 el.innerHTML=row(icon('M5 3h10l4 4v14H5z M15 3v5h4')+'<div class="grow cut">已保存　<bdi translate=no>'+esc(lastSaved.name)+'</bdi></div>'+btn(icon('M2 5h8l2 2h10v13H2z M3 11h18')+'所在文件夹','send("locate",'+lastSaved.id+')')+btn('×','lastSaved=null;$("#savedResult").hidden=true','flat'))
}
function showMiniState(d){
 miniState=d
 write('pinButton',d.pin?'✓ 小窗置顶':'小窗置顶')
 $('#pinButton')?.classList.toggle('solid',d.pin)
 let b=$('#miniToggle')
 if(b){b.classList.toggle('shown',d.visible);b.title=d.visible?'隐藏小窗':'同时显示小窗'}
}
const btnBits=[1,4,2,8,16]
function mouseMask(mask){
 heldMask=mask
 btnBits.forEach((bit,i)=>document.getElementById('mb'+i)?.parentNode.classList.toggle('held',!!(mask&bit)))
}
function buttonEvent(e){
 e.preventDefault()
 if(paused||e.button<0||e.button>4)return
 buttons[e.button]++;mouseMask(e.buttons|btnBits[e.button]);showButtons()
}
function physicalInput({kind,mask}){
 if(kind==='button'&&isMouse()&&sub==='button'&&!paused)mouseMask(heldMask&mask)
 if(kind==='keys'&&isKeys()&&!$('dialog').open){
  for(let [code,bit] of [['ShiftLeft',1],['ShiftRight',2]])showKey(code,!!(mask&bit))
 }
}
document.addEventListener('mouseup',e=>{if(heldMask)mouseMask(heldMask&e.buttons)},true)
document.addEventListener('mousemove',e=>{if(heldMask&&heldMask!==(heldMask&e.buttons))mouseMask(heldMask&e.buttons)},true)
document.addEventListener('pointercancel',()=>mouseMask(0))
window.addEventListener('blur',()=>mouseMask(0))
document.addEventListener('visibilitychange',()=>{if(document.hidden){mouseMask(0);pressed.clear();$$('.pressed').forEach(e=>e.classList.remove('pressed'));write('downKeys',0)}})
