let noteText='',noteDirty=false
function syncNote(){
 const el=$('#note83')
 if(el&&el.value!==noteText)el.value=noteText
}
function wireMove(el,k,seq,commit){
 const grip=el.querySelector('.reorder')
 let root=el.parentElement
 grip.ondragstart=e=>{
  root.dataset.move=k
  e.dataTransfer.effectAllowed='move'
  e.dataTransfer.setData('text/x-hl-card',k)
  el.classList.add('moving')
 }
 function clear(){
  delete root.dataset.move
  root.querySelectorAll('.insertAt,.moving').forEach(x=>x.classList.remove('insertAt','moving'))
 }
 grip.ondragend=clear
 el.ondragover=e=>{
  if(!root.dataset.move||k===root.dataset.move)return
  e.preventDefault();e.dataTransfer.dropEffect='move';el.classList.add('insertAt')
  const box=root.closest('main,dialog')
  if(box){let r=box.getBoundingClientRect();if(e.clientY<r.top+60)box.scrollTop-=24;else if(e.clientY>r.bottom-60)box.scrollTop+=24}
 }
 el.ondragleave=e=>{if(!el.contains(e.relatedTarget))el.classList.remove('insertAt')}
 el.ondrop=e=>{
  let from=seq.indexOf(root.dataset.move),to=seq.indexOf(k)
  if(from===-1||to===-1||from===to)return
  e.preventDefault();e.stopPropagation()
  clear();seq.splice(to,0,seq.splice(from,1)[0]);commit()
 }
}
function mountDashboard(sel){
 if(!$('#deck'))return
 const seq=shown()
 for(let el of $$('#deck>[data-card]')){
  const k=el.dataset.card
  el.insertAdjacentHTML('afterbegin','<span class="reorder" title="拖动排序" draggable="true">⠿</span>')
  wireMove(el,k,seq,()=>{appTheme.widgets=seq;appTheme.layout84=true;saveLayout();render()})
  if(k==='overview'){
   el.tabIndex=0
   el.onclick=e=>{if(!e.target.closest('button,.reorder'))openOverview()}
   el.onkeydown=e=>{if(e.target===el&&e.key==='Enter')openOverview()}
  }
 }
 const a=$('#note83')
 if(a){
  syncNote()
  a.oninput=()=>{noteDirty=true;noteText=a.value;send('notes',noteText)}
  if(sel){a.focus({preventScroll:true});a.setSelectionRange(sel[0],sel[1]);a.scrollTop=sel[2]}
 }
}
function openOverview(){
 if($('#hardwareModal'))return
 const d=document.createElement('dialog')
 d.id='hardwareModal'
 d.innerHTML='<div class="between"><h2>硬件概览</h2><button class="flat" autofocus>×</button></div><div id="hardwareSheet"></div>'
 document.body.append(d)
 d.querySelector('button').onclick=()=>d.close()
 d.onclose=()=>d.remove()
 d.onclick=e=>{if(e.target===d){let r=d.getBoundingClientRect();if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)d.close()}}
 populateOverview();d.showModal();send('overviewGpu')
}
function populateOverview(){
 const sheet=$('#hardwareSheet')
 if(!sheet)return
 const join=(...a)=>a.filter(Boolean).join(' · ')
 const lines=(list,f)=>list?.map(f).filter(Boolean).join('\n')
 const battery=spec.bat,cap=battery?.design?.[0],full=battery?.full?.[0]?.FullChargedCapacity
 const os=spec.os?.[0],pc=spec.pc?.[0],bios=spec.bios?.[0],board=spec.board?.[0]
 const d=Math.floor((spec.uptime||0)/60)
 const info={
 '处理器':lines(spec.cpu,x=>join(x.Name,x.NumberOfCores+' '+T('核心'),x.NumberOfLogicalProcessors+' '+T('逻辑线程'),...['L2','L3'].map(k=>x[k+'CacheSize']?k+' '+x[k+'CacheSize']/1024+' MB':''))),
 '显卡':lines(spec.gpu,x=>{let m=spec.dx?.find(y=>y.name.toLowerCase()===x.Name.toLowerCase());return join(x.Name,m?.vram&&T('专用显存')+' '+size(m.vram),m?.shared&&T('共享上限')+' '+size(m.shared))}),
 '内存':lines(spec.ram,x=>join(x.Manufacturer,x.PartNumber?.trim(),size(x.Capacity),ramType(x),x.ConfiguredClockSpeed&&x.ConfiguredClockSpeed+' MT/s',x.DeviceLocator)),
 '主板':join(board?.Manufacturer,board?.Product),
 '硬盘':lines(drv.disks,x=>join(x.Model,size(x.Size))),
 '显示器':join(lines(spec.edid,x=>join(x.name,x.width&&x.height&&(Math.hypot(x.width,x.height)/2.54).toFixed(1)+'″')),lines(spec.gpu,x=>x.CurrentHorizontalResolution&&join(x.CurrentHorizontalResolution+' × '+x.CurrentVerticalResolution,x.CurrentRefreshRate&&x.CurrentRefreshRate+' Hz'))),
 '设备型号':join(pc?.Manufacturer,pc?.Model),'BIOS':join(bios?.Manufacturer,bios?.SMBIOSBIOSVersion),
 '操作系统':join(os?.Caption,os?.OSArchitecture,os?.Version),
 '运行时间':d?Math.floor(d/60)+' h '+d%60+' min':'',
 '电池':join(cap?.DeviceName||battery?.basic?.[0]?.Name,cap?.DesignedCapacity&&T('设计容量')+' '+cap.DesignedCapacity/1000+' Wh',full&&T('充满容量')+' '+full/1000+' Wh',cap?.DesignedCapacity&&full&&T('健康度')+' '+Math.round(full*100/cap.DesignedCapacity)+'%',battery?.cycles?.length?T('循环次数')+' '+battery.cycles[0].CycleCount:''),
 '声卡':lines(spec.sound,x=>x.Name),'网卡':lines(spec.links,x=>x.Name)}
 sheet.innerHTML=Object.entries(info).filter(([k,v])=>v).map(([k,v])=>'<div><span>'+esc(T(k))+'</span><div translate="no">'+esc(v)+'</div></div>').join('')||tip('正在识别设备…')
}
