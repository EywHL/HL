// Each workspace holds navigation state, not detached pages or background test timers.
const spaces=[]
let currentSpace=0,switchingSpace=false
function visit(p,a){
 const prev=spaces[currentSpace]
 if(!prev){spaces.push({p,a,back:[],scroll:0});return}
 if(switchingSpace||prev.p===p&&prev.a===a)return
 prev.back.push({p:prev.p,a:prev.a,scroll:$('main').scrollTop})
 if(prev.back.length>80)prev.back.shift()
 Object.assign(prev,{p,a,scroll:0})
}
function canNavigate(){return !runMedia&&!['gpu','both','graphics','vram'].includes(active)}
function resumeSpace(){
 const t=spaces[currentSpace]
 switchingSpace=true
 try{go(t.p,t.a);$('main').scrollTop=t.scroll}finally{switchingSpace=false}
}
function goBack(){
 const t=spaces[currentSpace]
 if(!canNavigate()||!t?.back.length)return
 Object.assign(t,t.back.pop());resumeSpace()
}
function changeSpace(i,close=false){
 if(!canNavigate()||i<0||i>spaces.length||close&&spaces.length===1)return
 if(spaces[currentSpace])spaces[currentSpace].scroll=$('main').scrollTop
 if(close){
  spaces.splice(i,1)
  if(i!==currentSpace){if(i<currentSpace)currentSpace--;drawTabs83();return}
  i=Math.min(i,spaces.length-1)
 }else if(i===spaces.length)spaces.push({p:'home',a:'overview',back:[],scroll:0})
 currentSpace=i;resumeSpace()
}
function drawTabs83(){
 const bar=$('#spaces')
 if(!bar)return
 const back=$('#navBack'),host=$(appTheme.noRail?'#hd':'#brand')
 if(back.parentElement!==host)host.prepend(back)
 $('#navBack').disabled=!spaces[currentSpace]?.back.length||!canNavigate()
 bar.innerHTML=spaces.map((t,i)=>`<div class="workTab ${i===currentSpace?'chosen':''}"><button title="${esc(navName(t.p))}" onclick="changeSpace(${i})">${esc(navName(t.p))}</button>${spaces.length>1?btn('×','changeSpace('+i+',true)'):''}</div>`).join('')
 const item=bar.children[currentSpace]
 if(item)item.scrollIntoView({inline:'nearest',block:'nearest'})
}
function initFrame(){
 $('#brand').insertAdjacentHTML('afterbegin','<button id="navBack" onclick="goBack()" title="Alt + ←">'+icon('M11 5l-7 7 7 7M4 12h16')+'</button>')
 $('#hd').insertAdjacentHTML('beforeend','<div id="spaces" translate="no"></div><button id="newSpace" title="新建标签页" onclick="changeSpace(spaces.length)">+</button>')
 for(let i=1;i<=8;i++){
  let b=document.createElement('i');b.className='frameEdge e'+i
  b.onpointerdown=e=>{if(e.button===0)send('resizeEdge',i)}
  document.body.appendChild(b)
 }
 document.addEventListener('keydown',e=>{
  if(e.defaultPrevented||$('dialog[open]')||page==='input'&&areas.input==='keys'||!$('#full').hidden)return
  if(e.altKey&&e.code==='ArrowLeft')goBack()
  else if(e.ctrlKey&&!e.altKey&&e.code==='KeyT')changeSpace(spaces.length)
  else if(e.ctrlKey&&!e.altKey&&e.code==='KeyW')changeSpace(currentSpace,true)
  else if(e.ctrlKey&&e.code==='Tab')changeSpace((currentSpace+(e.shiftKey?-1:1)+spaces.length)%spaces.length)
  else return
  e.preventDefault()
 })
 drawTabs83()
}
