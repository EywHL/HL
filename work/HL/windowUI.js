let selectedWin=''
const winIcon=w=>w?.icon?'<img width="25" height="25" alt="" src="data:image/png;base64,'+w.icon+'">':icon('M3 5h18v14H3zM3 9h18')
function pinsView(){
 return stack(panel('窗口管理 '+hint('窗口置顶'),
  row('<button id="crossSelect">'+icon('M12 2v20M2 12h20M20 12a8 8 0 1 1-16 0 8 8 0 1 1 16 0')+'</button><div><b>拖动十字到目标窗口，松开选择</b><br><small>Esc · '+T('取消')+'　 Ctrl + Alt + P · '+T('切换前台窗口置顶')+'</small></div>')+
  '<div class="appChoose"><button id="windowSelect" aria-haspopup="listbox" aria-expanded="false" onclick="toggleWindows()"></button>'+btn('刷新列表',"send('pin','list')")+
  '<div hidden id="pickMenu">'+row('<input id="winSearch" class="grow" placeholder="筛选窗口或进程" oninput="drawWindows()">'+list('windowFilter',[['','全部'],['pin','置顶'],['min','最小化'],['max','最大化'],['hidden','隐藏']],'','drawWindows()'))+'<div id="winChoices" role="listbox"></div></div></div>')+'<div id="winList"></div>')
}
function toggleWindows(open=$('#pickMenu')?.hidden){
 let el=$('#pickMenu');if(!el)return
 el.hidden=!open;$('#windowSelect').setAttribute('aria-expanded',String(!!open))
 if(open){send('pin','list');drawWindows();$('#winSearch').focus()}
}
document.addEventListener('pointerdown',e=>{if($('#pickMenu:not([hidden])')&&!e.target.closest('.appChoose'))toggleWindows(false)})
document.addEventListener('keydown',e=>{
 if(e.key==='Escape'){
  toggleWindows(false)
  $('#crossSelect')?.classList.remove('active')
 }
 if(e.key==='Enter'&&e.target.id==='winSearch')$('#winChoices button')?.click()
})
function chooseWin(key){selectedWin=String(key);toggleWindows(false);drawWindows()}
function winDo(mode){
 const key=selectedWin
 const act=()=>send('windows83',mode,{key})
 if(mode==='close')ask('关闭窗口',winRows.find(w=>w.key==key)?.title,act,'关闭')
 else act()
}
function drawWindows(){
 const menu=$('#windowSelect')
 if(!menu)return
 const picker=$('#crossSelect')
 picker.onpointerdown=e=>{if(e.button===0){picker.setPointerCapture(e.pointerId);picker.classList.add('active')}}
 picker.onpointerup=()=>{if(picker.classList.contains('active')){picker.classList.remove('active');send('windows83','pick')}}
 picker.onlostpointercapture=()=>picker.classList.remove('active')
 const item=w=>winIcon(w)+'<span class="cut grow" translate="no" dir="auto">'+esc(w.title)+' · '+esc(w.name)+' ('+(w.pid??'—')+')</span>'+(w.pin?tag('置顶'):'')+(w.hidden?tag('隐藏'):'')
 const cur=winRows.find(w=>w.key==selectedWin)||winRows[0],q=$('#winSearch').value.trim().toLowerCase(),filter=$('#windowFilter').value
 selectedWin=cur?String(cur.key):''
 menu.innerHTML=(cur?item(cur):'<span class="grow">应用窗口</span>')+'⌄'
 const box=$('#winList')
 if(!$('#pickMenu').hidden)$('#winChoices').innerHTML=winRows.filter(w=>(!filter||w[filter])&&[w.title,w.name,w.pid].join(' ').toLowerCase().includes(q)).map(w=>`<button role="option" aria-selected="${cur===w}" onclick="chooseWin(${Number(w.key)})">${item(w)}</button>`).join('')||tip('暂无数据')
 if(!cur){box.innerHTML=tip('暂无数据');return}
 const fields={'标题':cur.title,'进程':cur.name+'  (PID '+cur.pid+')','类名':cur.cls,'程序路径':cur.path,'句柄':'0x'+Number(cur.key).toString(16).toUpperCase(),'位置':cur.left!=null?cur.left+', '+cur.top+'　 '+cur.w+' × '+cur.height:null,'状态':[cur.hidden?'隐藏':cur.min?'最小化':cur.max?'最大化':'可见',cur.pin?'置顶':'未置顶'].map(T).join(' · ')}
 const actions=[['borderless','无边框窗口化'],['full','无边框全屏'],['normal','普通窗口'],['max','最大化'],['min','最小化'],['restore','还原'],['pin',cur.pin?'取消置顶':'置顶'],[cur.hidden?'show':'hide',cur.hidden?'显示':'隐藏'],['undo','恢复操作前状态'],['left','左半屏'],['right','右半屏'],['center','居中'],['next','下一显示器'],['tree','查看控件结构'],['close','关闭窗口']]
 box.innerHTML=panel(winIcon(cur)+' 窗口信息','<div id="winSpecs">'+Object.entries(fields).filter(([,v])=>v!=null&&v!=='').map(([k,v])=>'<div class="spec"><span>'+T(k)+'</span><b translate=no>'+esc(v)+'</b></div>').join('')+'</div>'+row(actions.map(([m,t])=>btn(t,"winDo('"+m+"')",m==='close'?'danger':m==='pin'&&cur.pin?'solid':'')).join(''),'wrap')+'<p>无边框全屏覆盖目标显示器。恢复时使用首次操作前的边框、位置和置顶状态。部分应用限制外部控制。</p>',btn('复制信息',"send('copyNote',$('#winSpecs').innerText)",'flat'))
}

