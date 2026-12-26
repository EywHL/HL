let trash,verbs,refreshTasks=false,taskTimer,driverMode='',visibleDrivers=[]
const folders=['临时文件','诊断日志','崩溃转储']
const megabytes=n=>n>1073741824?fmt(n/1073741824,'GB',2):n>1048576?fmt(n/1048576,'MB',2):fmt(n/1024,'KB',1)
function areaMap(data){
 const a=data.filter(x=>x.Value>0).sort((x,y)=>y.Value-x.Value).slice(0,20)
 const total=q=>q.reduce((n,x)=>n+x.Value,0)
 function draw(q,w,h){
  if(q.length===1){
   const x=q[0],title=esc(x.Key)+' · '+megabytes(x.Value)
   return `<div class="piece" translate="no" style="--shade:${a.indexOf(x)*49%260}" title="${title}">${title}</div>`
  }
  let i=1;while(i<q.length-1&&total(q.slice(0,i))<total(q)*.45)i++
  let f=total(q.slice(0,i))/total(q)
  return '<div style="display:flex;flex-direction:'+(w>=h?'row':'column')+'">'+[q.slice(0,i),q.slice(i)].map((d,j)=>{let r=j?1-f:f;return '<div style="flex:'+r+'">'+draw(d,w>=h?w*r:w,w<h?h*r:h)+'</div>'}).join('')+'</div>'
 }
 return a.length?'<div class="areaMap">'+draw(a,4,1)+'</div>':''
}
function cleanup(){
 return stack(panel('空间清理','<p>仅扫描用户临时目录和崩溃转储中超过七天的文件。请先核对路径，移到回收站后需清空才能释放空间。</p>'+row(btn('扫描可清理文件',"scanOld('scan')",'solid')+btn('空间分析',"go('files','space')")+btn('系统磁盘清理',"send('utility',5)"),'wrap'))+'<div id="oldFiles"></div>')
}
function scanOld(ids){if(trash==='busy')return;trash='busy';showOld();send('cleanup',ids)}
function showOld(){
 if(!$('#oldFiles')||!trash)return
 if(trash==='busy')return write('oldFiles','正在处理…')
 let {items,ok,bad}=trash
 $('#oldFiles').innerHTML=panel('扫描结果',((ok||bad)?tip('已移入回收站 '+ok+'　跳过 '+bad):'')+areaMap(folders.map((Key,i)=>({Key:T(Key),Value:items.reduce((s,x)=>s+(i===x.kind?x.bytes:0),0)})))+folders.map((k,i)=>{
  let a=items.filter(x=>x.kind===i);if(!a.length)return ''
  return `<details><summary><input type=checkbox value="${i}"> ${k}　${a.length}　${megabytes(a.reduce((n,x)=>n+x.bytes,0))}</summary><div translate="no">${table(T('路径')+'|KB',a.map(x=>[x.path,Math.ceil(x.bytes/1024)]))}</div></details>`
 }).join('')+(items.length?btn('移到回收站','recycleOld()'):'<p>没有符合条件的文件</p>'),tag(megabytes(items.reduce((n,x)=>n+x.bytes,0))))
}
function recycleOld(){
 let s=$$('#oldFiles input:checked').map(e=>+e.value),a=trash.items.filter(x=>s.includes(x.kind))
 if(!s.length)return toast('请先选择项目')
 ask('移到回收站',s.map(i=>T(folders[i])).join(' · ')+'　'+a.length+' 项　'+megabytes(a.reduce((s,x)=>s+x.bytes,0)),()=>scanOld(s.join(',')),'移到回收站')
}
const scopeNames={'*':'所有文件',Directory:'文件夹','Directory\\Background':'文件夹背景',Drive:'驱动器',AllFilesystemObjects:'文件与目录',Folder:'目录',DesktopBackground:'桌面背景'}
function contextView(){
 return panel('右键菜单管理','<p>管理经典菜单和第三方扩展。扩展开关对同一组件的所有位置生效。系统项可能需要管理员权限，重新登录后生效。</p>'+row('<input id="verbQ" placeholder="按关键字筛选" oninput="drawVerbs()">'+list('verbScope',[['','全部类别'],...Object.entries(scopeNames)],'','drawVerbs()')+btn('启用','changeVerbs(true)')+btn('禁用','changeVerbs(false)'),'wrap')+'<div id="verbRows" class="scroll managed">正在从系统读取…</div>',btn('刷新',"send('verbs','')"))
}
function drawVerbs(){
 if(!$('#verbRows')||!verbs)return
 const q=$('#verbQ').value.toLowerCase(),scope=$('#verbScope').value
 $('#verbRows').innerHTML='<table><thead><tr><th><input type=checkbox onchange="for(let e of $$(\'#verbRows tbody input\'))e.checked=this.checked"></th><th>名称</th><th>范围</th><th>类型</th><th>状态</th></tr></thead> <tbody>'+verbs.map((x,i)=>scope&&scope!==x.scope||!x.name.toLowerCase().includes(q)?'':`<tr><td><input type=checkbox value="${i}"></td><td translate="no">${esc(x.name)}</td><td>${scopeNames[x.scope]}</td><td>${x.cls?'扩展':'经典菜单'}</td><td>${tag(x.off?'已禁用':'已启用')}</td></tr>`).join('')+'</tbody></table>'
}
function changeVerbs(on){
 let a=$$('#verbRows tbody input:checked').map(e=>+e.value).filter(i=>verbs[i].off===on)
 if(!a.length)return toast('请先选择项目')
 const title=on?'启用':'禁用'
 ask(title,a.map(i=>verbs[i].name).join('\n'),()=>send('verbs',a.join(','),{on:+on}),title)
}
const systemTools=[
 ['可选功能','启用或关闭虚拟化、旧版组件和系统服务。更改后可能需要重启。'],
 ['性能选项','设置窗口动画、视觉效果和虚拟内存。'],
 ['资源监视器','查看进程的磁盘、内存和网络活动。'],
 ['系统信息','查看固件、启动模式、硬件资源和驱动。'],
 ['字符映射表','查找和复制字体中的特殊字符。'],
 ['磁盘清理','选择系统盘并检查可清理的系统文件。'],
 ['任务管理器','查看启动应用、服务、进程和资源使用量。'],
 ['设备管理器','查看设备状态、驱动和硬件变更。'],
 ['可靠性历史记录','按日期查看应用崩溃、更新和系统故障。']
]
let displayFlags=[]
const explorerPrefs=[
 ['显示扩展名','显示完整文件名，便于区分同名文件。'],
 ['显示隐藏项目','查看隐藏的文件和目录，受保护的系统文件仍保持隐藏。'],
 ['显示状态栏','在资源管理器底部查看项目数量和选择信息。'],
 ['展开当前目录','在导航树中自动展开到当前文件夹。']
]
function renderFlags(){
 if(!$('#explorerPrefs'))return
 $('#explorerPrefs').innerHTML=explorerPrefs.map(([label,hint],i)=>'<div class="prefLine"><div><b>'+label+'</b><small>'+hint+'</small></div>'+(displayFlags[i]==null?'':btn(displayFlags[i]?'已开启':'已关闭','switchFlag('+i+')',displayFlags[i]?'solid':''))+'</div>').join('')
}
function switchFlag(i){
 const on=!displayFlags[i]
 ask(explorerPrefs[i][0],explorerPrefs[i][1]+'\n'+T('更改当前用户的资源管理器设置，重新登录后完全生效。'),()=>send('flags',i,{on:+on}),on?'启用':'禁用')
}
function hiddenView(){
 return stack(panel('文件资源管理器','<div id="explorerPrefs"></div>')+panel('Windows 隐藏功能',grid(systemTools.map(([name,desc],i)=>btn(icon(['tools','gpu','sensor','cpu','input','disk','ram','settings','history'][i],24)+'<div><b>'+name+'</b><small>'+desc+'</small></div>',"send('utility',"+i+")",'quick')).join('')))+
 panel('系统组件','<div id="optionalList">正在从系统读取…</div>',btn('可选功能',"send('utility',0)")))
}
function openDiag(k){
 if(loading)return toast('请等待查询结束')
 inspection=k;order=-1;go('tools','diag')
}
function diagTools(){
 if(inspection==='drivers')return list('driverMode',[['','全部'],['oem','第三方驱动'],['unsigned','未签名']],driverMode,'driverMode=this.value;inspectTable()')+btn('设备管理器',"send('utility',7)")
 if(inspection==='tasks')return btn(refreshTasks?'暂停':'自动刷新','refreshTasks=!refreshTasks;this.textContent=refreshTasks?"暂停":"自动刷新";taskRefresh()')+btn('Windows '+T('任务管理器'),"send('utility',6)")
 return ''
}
function taskRefresh(){
 clearInterval(taskTimer)
 if(refreshTasks&&$('#inspection')&&inspection==='tasks')taskTimer=setInterval(()=>{
  if(document.hidden||loading||$('dialog').open||!$('#inspection')||inspection!=='tasks')return
  send('inspect','tasks')
 },3500)
}
function specialList(el,a){
 let driver=inspection==='drivers'
 if(driver){
  visibleDrivers=a
 }
 const heads=diag[inspection][1].split('|').map((k,i)=>'<th>'+btn(k+(order===i?descending?' ↓':' ↑':''),'sortDiag('+i+')','flat')+'</th>').join('')
 const stats=driver?[['设备',a.length],['驱动包',new Set(a.map(x=>x[6]).filter(Boolean)).size],['第三方驱动',new Set(a.map(x=>x[6]).filter(x=>/^oem/i.test(x))).size],['未签名',a.filter(x=>x[5]==='否').length]]:
 [['进程',a.length],['线程',a.reduce((s,x)=>s+x[4],0)],['工作集',fmt(a.reduce((s,x)=>s+x[2],0)/1024,'GB',2)],['句柄',a.reduce((s,x)=>s+x[5],0)]]
 const scroll=el.querySelector('.managed'),top=scroll?.scrollTop||0,left=scroll?.scrollLeft||0
 el.innerHTML=statRow(stats)+'<div class="scroll managed"><table><thead><tr>'+heads+'<th>操作</th></tr></thead><tbody>'+a.map((x,i)=>{
   let actions=driver?btn('详情','driverInfo('+i+')','flat'):x[6]?btn('目录',"send('taskAct','folder',{pid:"+x[1]+",token:'"+x[6]+"'})",'flat')+(x[7]?btn('关闭','closeTask('+x[1]+')','flat'):''):''
   return '<tr>'+x.slice(0,driver?7:6).map((v,j)=>'<td '+(j===0&&!driver?'translate=no':'')+'>'+(driver&&j==5?tag(v||'—'):driver&&j===4?date(v):esc(v||v===0?v:'—'))+'</td>').join('')+'<td>'+row(actions)+'</td></tr>'
 }).join('')+'</tbody></table></div>'
 el.querySelector('.managed').scrollTo(left,top)
}
const statRow=a=>'<div class="statRow">'+a.map(([k,v])=>'<div><small>'+k+'</small><strong>'+esc(v)+'</strong></div>').join('')+'</div>'
function closeTask(id){
 let x=inspectionData.tasks.rows.find(x=>x[1]===id)
 if(x&&x[7])ask('请求关闭窗口',x[0]+' · PID '+id+'\n请先保存工作。此操作会请求应用正常退出。',()=>send('taskAct','close',{pid:id,token:x[6]}),'关闭')
}
function driverInfo(i){
 const a=visibleDrivers[i]
 ask('驱动管理','')
 $('#message').innerHTML=kv(Object.fromEntries(diag.drivers[1].split('|').map((k,j)=>[k,j===4?date(a[j]):a[j]])))+'<div id="packageSize"></div>'
 if(/^oem[0-9]+\.inf$/i.test(a[6])){
  $('#message').insertAdjacentHTML('beforeend',btn('备份驱动包',"send('backupDriver','"+a[6]+"')"))
  send('packageSize',a[6]);$('#packageSize').dataset.inf=a[6]
 }
}
function suiteMount(){
 taskRefresh()
 if($('#verbRows')){drawVerbs();send('verbs','')}
 if($('#optionalList')){renderFlags();send('flags',-1);send('optional')}
 showOld()
}
function suiteReply(kind,d){
 if(kind==='wall')showWall(d)
 if(kind==='trash'){trash=d;showOld()}
 if(kind==='verbs'){verbs=d;drawVerbs()}
 if(kind==='utilNote')toast(d)
 if(kind==='packageSize'&&$('#packageSize')?.dataset.inf===d.inf)$('#packageSize').innerHTML=detail({'驱动包':megabytes(d.bytes),'路径':d.path})
 if(kind==='flags'){displayFlags=d;renderFlags()}
 if(kind==='optional'&&$('#optionalList'))$('#optionalList').innerHTML=table('名称|组件|状态',d.map(x=>[languageIndex()&&languageIndex()!==1&&han.test(x.Caption)?x.Name:x.Caption,x.Name,({1:'已启用',2:'已禁用',3:'未安装'})[x.InstallState]||'未知']))
 if(kind==='speedSample')meterValue(d)


}
