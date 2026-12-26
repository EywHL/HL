const bytes=n=>n<0?'—':n>1073741823?size(n):n>=1048576?fmt(n/1048576,'MB'):n>=1024?fmt(n/1024,'KB'):n+' B'
const $=s=>document.querySelector(s),$$=s=>[...document.querySelectorAll(s)],send=(cmd,v,more={})=>chrome.webview.postMessage({cmd,v,...more}),esc=s=>String(s??'—').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;').replaceAll("'","&#39;")
let pages={
 home:['综合检测','硬件概览','M3 3h7v8H3z M14 3h7v5h-7z M3 15h7v6H3z M14 12h7v9h-7z'],
 sensor:['传感器','实时监测与日志','M2 12h5l3-8 4 16 3-8h5'],
 cpu:['处理器','CPU 参数与跑分','M5 5h14v14H5z M9 9h6v6H9z M9 2v3m6-3v3M9 19v3m6-3v3M2 9h3m-3 6h3M19 9h3m-3 6h3'],
 ram:['内存','型号与稳定性','M2 6h20v11H2z M5 10v3m4-3v3m6-3v3m4-3v3M5 17v2m4-2v2m6-2v2m4-2v2'],
 gpu:['显卡','图形与视频解码','M3 5h18v13H3z M7 18v2h10v-2 M11 11.5a3 3 0 1 1-6 0 3 3 0 1 1 6 0 M14 10h4m-4 3h3'],
 disk:['硬盘与存储','SMART 与读写性能','M3 14l3-10h12l3 10v6H3z M3 14h18M6 17h1m3 0h1'],
 stress:['烤机与压力','稳定性验证','M12 2c1 6-7 7-7 13a7 7 0 0 0 14 0c0-3-1-6-3-7 0 2-1 3-2 3 1-4 0-7-2-9z M10 21c-2-4 1-6 2-7 0 2 4 4 2 7'],
 input:['键盘与鼠标','按键、映射与回报率','M2 5h20v14H2z M5 9h.1m3.4 0h.1m3.4 0h.1m3.4 0h.1m3.4 0h.1 M5 12h.1m3.4 0h.1m3.4 0h.1m3.4 0h.1m3.4 0h.1 M8 15h8'],
 screen:['显示器','色域、坏点与动态表现','M3 4h18v13H3z M12 17v4m-5 0h10'],
 power:['电池与调校','容量、损耗与电源计划','M2 6h17v12H2z M22 10v4 M6 10v4m4-4v4'],
 tools:['其他工具','本地扩展与在线测试','M14 5l3 3 4-4a6 6 0 0 1-7 8L6 21a2.5 2.5 0 0 1-3-3l9-8a6 6 0 0 1 6-9z'],
 history:['测试记录','本机保存','M4 5v5h5 M4 10a8.5 8.5 0 1 1 1 7 M12 7v5l3 2']
}
const icon=(id,sz=18)=>'<svg width="'+sz+'" height="'+sz+'" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="'+(pages[id]?.[2]||id)+'"/></svg>'
const row=(x,cl='')=>'<div class="row '+cl+'">'+x+'</div>',tag=(s,cl='')=>'<span class="tag '+cl+'">'+esc(s)+'</span>',btn=(s,fn,cl='')=>'<button class="'+cl+'" onclick="'+esc(fn)+'">'+s+'</button>',panel=(title,html,action='',cl='')=>'<div class="panel '+cl+'"><div class="heading"><h2>'+title+'</h2>'+action+'</div>'+html+'</div>',grid=(s,cl='')=>'<div class="grid '+cl+'">'+s+'</div>',stack=s=>'<div class="stack">'+s+'</div>',kv=obj=>Object.entries(obj).map(([k,v])=>'<div class="spec"><span>'+esc(k)+'</span><b>'+esc(v==null||v===''?'—':v)+'</b></div>').join(''),table=(heads,rows)=>'<div class="scroll"><table><thead><tr>'+heads.split('|').map(x=>'<th>'+x+'</th>').join('')+'</tr></thead><tbody>'+rows.map(r=>'<tr>'+r.map(v=>'<td>'+esc(v)+'</td>').join('')+'</tr>').join('')+'</tbody></table></div>'
const list=(id,pairs,def,fn='')=>'<select id="'+id+'" onchange="'+esc(fn)+'">'+pairs.map(x=>{let [v,t]=Array.isArray(x)?x:[x,x];return '<option value="'+esc(v)+'" '+(v==def?'selected':'')+'>'+esc(t)+'</option>'}).join('')+'</select>'
const tip=(s,w=false)=>'<div class="'+(w?'notice':'note')+'">'+s+'</div>',size=(v,unit='GB',base=1073741824)=>v>0?+(v/(base)).toFixed(2)+' '+unit:'—',fmt=(v,u='',places=1)=>v==null||!isFinite(v)?'—':(+v.toFixed(places))+(u?' '+u:''),date=v=>v?String(v).slice(0,8).replace(/(....)(..)(..)/,'$1-$2-$3'):'—'
let page='home',tab='keys',spec={},drv={},prefs={},live=[],hist={},logs=false,active='',problem='',spd=null,period=1,results=[],started=0,measure='load',messageTimer,lastTick=0
const modes={single:'单线程跑分',multi:'多线程跑分',cpu:'CPU 稳定性',latency:'核心间延迟',pi:'圆周率计算',mem:'内存错误检测',ram:'内存压力测试',gpu:'GPU 压力测试',graphics:'图形跑分',both:'CPU + GPU 双烤',speed:'磁盘测速',capacity:'容量校验'}
const units={FPS:'fps',ms:'ms',Load:'%',Clock:'MHz',Temperature:'°C',Power:'W',Voltage:'V',Data:'GB',SmallData:'MB',Fan:'RPM',Control:'%',Current:'A',Energy:'mWh',Level:'%',Throughput:'B/s',Frequency:'Hz',TimeSpan:'s',Humidity:'%'}
const names={FPS:'帧率',ms:'延迟',Load:'占用',Clock:'频率',Temperature:'温度',Power:'功耗',Voltage:'电压',Data:'容量',SmallData:'显存',Fan:'风扇',Control:'控制',Current:'电流',Energy:'电量',Level:'电量',Throughput:'吞吐量',Factor:'倍率',Frequency:'频率',TimeSpan:'时间'}
const typed=s=>fmt(s?.value,units[s?.type]||'',s?.type=='Voltage'?3:1)
function toast(t){$('#toast').hidden=false;$('#toast').innerText=t;clearTimeout(messageTimer);messageTimer=setTimeout(()=>$('#toast').hidden=true,3700)}
function ask(title,msg,fn,ok='开始测试'){
 let d=$('dialog');if(d.open)d.close();$('#dtitle').removeAttribute('translate');$('#message').removeAttribute('translate');$('#dtitle').textContent=title;$('#message').textContent=msg||'';$('#cancel').hidden=!fn;$('#confirm').textContent=fn?ok:'知道了';$('#confirm').onclick=()=>{d.close();fn?.()};d.showModal();(fn?$('#cancel'):$('#confirm')).focus()
}
let gpuChoice=''
function gpuDevices(){return [...new Set([...(spec.cardNames||[]),...live.filter(x=>x.group.startsWith('Gpu')).map(x=>x.device),...(!spec.cardNames?.length ?(spec.gpu||[]).map(g=>g.Name):[])].filter(Boolean))]}
function selectedGpu(){let all=gpuDevices(),pick=gpuChoice||appTheme.gpu;return all.includes(pick)?pick:all.find(n=>/RTX|GTX|Radeon RX|Arc /i.test(n))||all[0]}
function gpuSelector(){let el=$('#gpuSelect');if(!el)return;let a=gpuDevices();el.hidden=a.length<2;if(a.length&&(el.dataset.choices!=a.join()||$('#watchGpu')?.value!==selectedGpu())){el.dataset.choices=a.join();el.innerHTML=row('监测对象'+list('watchGpu',a,selectedGpu(),"chooseGPU(this.value)")+'<small>仅切换读数，测试使用系统分配的渲染器</small>','wrap')}}
function chooseGPU(name){freeze=pan=0;snapshot=cursor=null;write("pausePlot","暂停");gpuChoice=appTheme.gpu=name;send('appearance',JSON.stringify(appTheme));send('card',name);refreshLive()}
function query(type,group,match,device){
 if(group=='Gpu'&&!device)device=selectedGpu()
 let q=live.filter(s=>s.type==type&&s.group.startsWith(group)&&(!device||s.device==device)&&(!match||match.test(s.name)));return q.sort((a,b)=>b.value-a.value)[0]
}
const by=id=>live.find(s=>s.id==id)
function vals(){return {cpu:by('cpu'),ram:by('ram'),ct:query('Temperature','Cpu',/Tctl|Package|Core Max|^CPU$/i)||query('Temperature','Cpu'),cp:query('Power','Cpu',/Package/i),cc:query('Clock','Cpu',/Core/i),cv:query('Voltage','Cpu'),gt:query('Temperature','Gpu',/Core|GPU Temperature/i),gp:query('Power','Gpu',/Package|GPU Power|Board/i),gc:query('Clock','Gpu',/Core/i),gv:query('Voltage','Gpu'),gl:query('Load','Gpu',/Core|D3D 3D/i),dt:query('Temperature','Storage'),free:by('free')}}
let shades=['#a1e6ca','#83b6ff','#be9cff','#efb372']
function metric(id,t,ic,idx){return '<div class="metric" style="--tone:'+shades[idx]+'">'+row(icon(ic)+t)+'<div class="value" id="m'+id+'">—</div><svg class="line" id="l'+id+'" preserveAspectRatio="none" viewBox="0 0 200 45"></svg><div class="sub cut" id="t'+id+'">等待采样</div></div>'}
function line(series,w,h,max,off=0){return series.map((x,i)=>(i?'L':'M')+(i*w/Math.max(1,series.length-1)).toFixed(1)+' '+(off+h-h*Math.min(1,Math.max(0,x/max))).toFixed(2)).join(' ')}
function plot(id,s){
 let el=$('#m'+id);if(!el)return;el.closest('.metric').hidden=!s
 el.innerHTML=s?fmt(s.value,'',s.type=='Voltage'?3:1)+'<small>'+esc(units[s.type])+'</small>':'—'
 let t=$('#t'+id),svg=$('#l'+id)
 if(!s){el.closest('.metric').hidden=true;svg.innerHTML='';return}
 let a=hist[s.id].samples,mx=['Temperature','Load'].includes(s.type)?100:Math.max(.1,...a)*1.2,d=line(a,200,39,mx,3)
 svg.style.width=(a.length/60*100)+'%';svg.style.marginLeft='auto';svg.innerHTML=a.length<2?'':'<defs><linearGradient id="f'+id+'" x2="0" y2="1"><stop stop-color="var(--tone)" stop-opacity=".24"/><stop offset="1" stop-color="var(--tone)" stop-opacity=".02"/></linearGradient></defs><path fill="url(#f'+id+')" d="'+d+' L200 45 L'+0+' 45Z"/><path d="'+d+'" fill="none" stroke="var(--tone)" stroke-width="2" vector-effect="non-scaling-stroke"/>'
 t.textContent=({gl:s.device.replace('NVIDIA GeForce ','').replace(' Laptop GPU',''),used:'物理内存',free:'物理内存',cpu:[vals().cc,vals().cp].filter(Boolean).map(typed).join('  ·  '),ram:'可用 '+typed(vals().free),ct:vals().cp?'封装功耗  '+typed(vals().cp):'',gt:s.device.replace('NVIDIA GeForce ','').replace(' Laptop GPU','')})[id]||s.name
}
function ingest(list){live=list;for(let s of list){let a=hist[s.id]??={samples:[],sum:0,n:0,min:s.value,max:s.value};if(['Load','Temperature','Clock','Voltage','Power','Data','Throughput','FPS'].includes(s.type)){a.points??=[];a.points.push([Date.now(),s.value]);if(a.points.length>3700)a.points.splice(0,90);}a.samples.push(s.value);if(a.samples.length>60)a.samples.shift();a.min=Math.min(a.min,s.value);a.max=Math.max(a.max,s.value);a.sum+=s.value;a.n++}}
function refreshLive(){
 gpuSelector();dashboard();drawMetrics();paintMeters();graph();sensorTable()
 $$('[data-sid]').forEach(e=>{let x=by(e.dataset.sid);if(x){e.innerText=typed(x);if(e.closest('.diskTemp'))e.closest('.diskTemp').querySelector('circle:last-child').setAttribute('stroke-dasharray',Math.max(0,Math.min(100,x.value))+' 100')}if(e.parentNode.classList.contains('channel'))e.parentNode.hidden=!x})
}
const threads=()=>Math.max(1,spec.threads||navigator.hardwareConcurrency||1),choices=n=>Array.from({length:n},(_,i)=>i+1),num=id=>+$('#'+id).value
const selectMem=id=>list(id,[64,256,512,1024,2048,4096,8192].map(n=>[n,n+' MB']),512)
const secs=id=>list(id,[[30,'30 秒'],[60,'1 分钟'],[300,'5 分钟'],[900,'15 分钟'],[1800,'30 分钟'],[3600,'1 小时'],[7200,'2 小时'],[14400,'4 小时'],[28800,'8 小时']],60)
function ramType(r){return ({24:'DDR3',26:'DDR4',30:'LPDDR4',34:'DDR5',35:'LPDDR5'})[r.SMBIOSMemoryType]||'RAM'}
function health(x){return x.smart?.warning?'SMART 警告':({0:'正常',1:'警告',2:'异常',5:'未知'})[x.info?.HealthStatus]||(x.smart?'未报预警':'未报告')}
function bus(d){return ({17:'NVMe',11:'SATA',7:'USB',8:'RAID',12:'SD',13:'MMC',10:'SAS'})[d.info?.BusType]||d.InterfaceType||'—'}
function save(){
 let txt=['HL '+T('硬件报告')+'    '+new Date().toLocaleString(localeCodes[languageIndex()]),'',T('配置概览')]
 for(let k of ['pc','cpu','board','bios','os','ram','gpu','dx','edid'])for(let a of spec[k]||[])txt.push(Object.entries(a).filter(([k])=>!['PNPDeviceID','raw'].includes(k)).map(([k,v])=>k+' = '+v).join('   |   '))
 txt.push('','显存位宽 (bit)',JSON.stringify(spec.width||{}),'','SPD',JSON.stringify(spd||[]),'','存储设备 / SMART',JSON.stringify(drv.disks||[],null,2),'','电池',JSON.stringify(spec.bat||{},(k,v)=>k=='InstanceName'?undefined:v,2),'','传感器快照',...live.map(s=>[s.device,s.name,typed(s)].join('  ')),'','测试记录',...results.map(r=>[r.time,modes[r.mode],r.value].join('  ')))
 send('save',txt.map(v=>typeof v==='string'&&!v.includes(' = ')&&!v.startsWith('[')&&!v.startsWith('{')?T(v):v).join('\r\n'))
}
function persist(){send('history',JSON.stringify(results))}

Object.assign(pages,{home:['主页','',pages.home[2]],cpu:['CPU','',pages.cpu[2]],gpu:['GPU','',pages.gpu[2]],ram:['内存','',pages.ram[2]],disk:['硬盘','',pages.disk[2]],input:['外设','',pages.input[2]],tools:['其他','',pages.tools[2]],settings:['设置','','M4 6h5m4 0h7M4 12h10m4 0h2M4 18h3m4 0h9M9 4h4v4H9z M14 10h4v4h-4z M7 16h4v4H7z']})
Object.assign(modes,{band:'内存带宽',chase:'随机访问延迟',mem:'内存错误检测',fill:'高占用压测',ram:'循环稳定性',cpu:'全核压力',gpu:'GPU 持续渲染',cps:'连点挑战',aim:'瞄准测试',dpi:'DPI 估算',poll:'鼠标回报率',sweep:'核心延迟扫描',vram:'显存读回验证',keyboard:'键盘检测',refresh:'屏幕帧率'})
const groups={cpu:['single','multi','sweep','pi','latency','cpu','both'],gpu:['graphics','gpu','vram','both'],ram:['mem','ram','fill','band','chase'],disk:['speed','capacity'],input:['cps','aim','dpi','poll','keyboard','refresh']}
let areas={home:'overview',cpu:'tests',gpu:'tests',ram:'tests',disk:'info',input:'mouse',tools:'shot',settings:'theme'},maxRAM=0,total=0,lastFiles=null,appTheme={lang:/*launch*/'zh',tone:'#ffb449',light:false,fold:true},historyFilter='cpu',maxed=false
const css=n=>getComputedStyle(document.documentElement).getPropertyValue(n).trim()
const tabs=(arr,active,cmd)=>'<div class="tabs">'+arr.map(([k,n])=>btn(n,cmd+"('"+k+"')",k==active?'on':'')).join('')+'</div>'
const defaultTabs={media:[['edit','图片编辑'],['join','拼接'],['split','分割'],['palette','配色'],['docs','文档互转']],home:[['overview','概览'],['live','全部读数']],cpu:[['tests','性能测试'],['info','硬件参数'],['history','测试记录']],gpu:[['tests','性能测试'],['info','显卡与解码'],['history','测试记录']],ram:[['tests','性能测试'],['info','内存条与颗粒'],['history','测试记录']],disk:[['info','健康与分区'],['tests','速度与容量'],['history','测试记录']],input:[['mouse','鼠标'],['keys','键盘'],['screen','显示器'],['history','测试记录']],files:[['search','搜索'],['space','空间分析'],['cleanup','空间清理']],tools:[['shot','截图与小窗'],['mini','小窗布局'],['network','网络'],['pins','窗口管理'],['power','电池与调校'],['diag','系统管理'],['context','右键菜单管理'],['hidden','Windows 隐藏功能']],settings:[['theme','外观'],['launcher','启动与搜索'],['data','采集与导出'],['history','测试记录']]}
function tabset(p){
 const items=defaultTabs[p],order=appTheme.tabOrder?.[p]
 if(!items||!Array.isArray(order))return items
 const rank=new Map(order.map((k,i)=>[k,i]))
 return items.slice().sort((a,b)=>(rank.get(a[0])??Infinity)-(rank.get(b[0])??Infinity))
}
function appearance(){paintTheme();send('paletteSync',JSON.stringify(appTheme))}
function setting(k,v){appTheme[k]=v;appearance();send('appearance',JSON.stringify(appTheme));if(k!=='fold')render()}
function collapse(){if(appTheme.noRail){appTheme.noRail=false;appTheme.fold=false;applyNav();saveLayout()}else setting('fold',!appTheme.fold);setTimeout(()=>{graph();if(page=='input')redraw()},180)}
function go(p,a){
 if(runMedia)return toast('正在导出图片，请稍候');if(!tabset(p))return
 if(['gpu','both','graphics','vram'].includes(active))return toast('请先结束当前图形测试')
 if(page=='input')leaveInput();if(p=='input'&&a=='mouse'&&page=='home')sub='path'
 visit(p,a||areas[p]);page=p;send('page',p);if(a)areas[p]=a
 $$('[data-page]').forEach(el=>el.classList.toggle('on',el.dataset.page==p))
 $('#title').innerText=navName(page)
 bindPageTabs();$('#navigate button.on')?.scrollIntoView({block:'nearest',inline:'nearest'});render();$('main').scrollTop=0
 if(!active&&!matchMedia('(prefers-reduced-motion: reduce)').matches)$('main').animate([{opacity:.72,transform:'translateY(3px)'},{opacity:1,transform:'translateY(0)'}],{duration:115,easing:'ease-out'})
}
function switchPage(a){go(page,a)}
function render(){
 const noteSel=document.activeElement?.id==='note83'?[document.activeElement.selectionStart,document.activeElement.selectionEnd,document.activeElement.scrollTop]:null
 let hold=$('main').scrollTop,a=areas[page]
 let content=a==='cleanup'?cleanup():a==='context'?contextView():a==='hidden'?hiddenView():a=='history'?historyView():a=='info'&&page!='disk'?info():({files:()=>a==='space'?spaceView():fileSearch(),media:studio,home:home,cpu:cpu,gpu:gpu,ram:ram,disk:disk,input:inputView,tools:tools,settings:settings})[page]()
 $('main').innerHTML=content;$('main').scrollTop=hold
 suiteMount();if($('#wallAlign'))placeWall();mountDashboard(noteSel);mountConnection();mountDesktop(a);enhance();if(page==="tools"&&a==="mini")send("games");if(page=="media"){if(a==="palette")drawPalette();else mountStudio()};refreshLive();if($('#gfx')&&!active){let r=startGraphics({mode:'graphics',sec:12},true);let blocked=r.startsWith('failed ');$('#gfxInfo').textContent=blocked?r.slice(7):r;$('#gfxReady').hidden=!blocked;if(blocked)$('#gfxReady').textContent='3D 环境不可用'}if(page=='input')mountInput();if($('#inspection')){if(!loading&&!inspectionData[inspection])inspectStart(inspection);else inspectTable()}
}
function detail(o){return kv(Object.fromEntries(Object.entries(o).filter(([k,v])=>v!=null&&v!==''&&v!='—'&&!String(v).includes('undefined')&&!String(v).includes('NaN'))))}
function help(title,text){return btn('?', 'ask('+JSON.stringify(title)+','+JSON.stringify(text)+')','help')}
function cards(keys){return '<div class="metrics" data-keys="'+keys+'"></div>'}
const metrics={cpu:['CPU 占用','cpu'],ram:['内存占用','ram'],ct:['CPU 温度','sensor'],gt:['GPU 温度','gpu'],gl:['GPU 占用','gpu'],cc:['核心频率','cpu'],cp:['封装功耗','power'],cv:['CPU 电压','power'],gp:['GPU 功耗','power'],gc:['显卡频率','gpu'],gv:['GPU 电压','power'],dt:['硬盘温度','disk'],free:['可用内存','ram'],used:['已用内存','ram'],vm:['专用显存占用','gpu'],read:['磁盘读取','disk'],write:['磁盘写入','disk']}
const original=vals
function extended(){let v=original();v.used=by('used')||query('Data','Memory',/^Memory Used$/i);v.vm=query('SmallData','Gpu',/GPU Memory Used|D3D Dedicated Memory Used/i);v.read=by('HLread');v.write=by('HLwrite');return v}
function drawMetrics(){
 let v=extended()
 $$('.metrics').forEach(el=>{
  let ks=el.dataset.keys.split(',').filter(k=>v[k]).slice(0,4)
  if(el.dataset.current!==ks.join()){
   el.dataset.current=ks.join();el.hidden=!ks.length
   el.innerHTML=ks.map((k,i)=>metric(k,metrics[k][0],metrics[k][1],i)).join('')
  }
  ks.forEach(k=>plot(k,v[k]))
 })
}
function paintMeters(){
 let v=vals()
 for(let el of $$('[data-meter]')){let x=v[el.dataset.meter];el.hidden=!x;if(x)el.innerText=typed(x)}
 if($('#memoryPlan')&&!['ram','fill','mem'].includes(active)){
  let m=num('amount'),picked=m<0?Math.floor(-m*maxRAM/800)*8:m
  $('#memoryPlan').innerText='选定容量约 '+fmt(picked/1024,'GB',2)+'　·　最大压测可分配 '+fmt(maxRAM/1024,'GB',2)
  $('#ramBar').style.width=Math.min(100,(v.ram?.value||0))+'%'
  $('#requested').style.width=Math.min(100,picked*104857600/Math.max(1,total))+'%'
 }
 if($('#legend')&&$('#graphTabs')){
  let list=[['load','占用'],['temp','温度'],['power','功耗'],['clock','频率'],['voltage','电压']].filter(([k])=>k=='load'||({temp:v.ct||v.gt||v.dt,power:v.cp||v.gp,clock:v.cc||v.gc,voltage:v.cv||v.gv})[k])
  if(!list.some(x=>x[0]==measure))measure='load'
  if($('#graphTabs').dataset.n!=list.join()){ $('#graphTabs').dataset.n=list.join();$('#graphTabs').innerHTML=tabs(list,measure,'pickMeasure')}
 }
}
function pickMeasure(m){measure=m;$('#graphTabs').dataset.n='';paintMeters();graph()}
function home(){
 if(areas.home=='live')return sensor()
 let b=spec.board?.[0],c=spec.cpu?.[0],g=spec.gpu||[],r=spec.ram||[],o=spec.os?.[0]
 let desc=detail({'处理器':c?.Name,'主板':b?.Product,'内存':r.length?size(r.reduce((a,x)=>a+x.Capacity,0))+' · '+r.length+' 条 '+ramType(r[0])+' · '+r[0].ConfiguredClockSpeed+' MT/s':'','显卡':g.map(x=>x.Name).join('\n'),'操作系统':o?.Caption})
 let store=(drv.disks||[]).map(x=>'<div class="between space"><div><b>'+esc(x.Model)+'</b><div class="sub">'+size(x.Size)+' · '+esc(bus(x))+'</div></div>'+tag(health(x))+(x.smart?.temp?'<b data-sid="nvme'+x.Index+'">'+fmt(x.smart.temp,'°C')+'</b>':'')+'</div>').join('')
 return widgetHome(desc,store)
}
function sensor(){
 return panel('实时数据',row('<input id="needle" placeholder="搜索设备或读数" oninput="sensorTable()">'+list('st',[['','全部类型'],...Object.entries(names).filter(([k])=>live.some(x=>x.type==k))],'','sensorTable()')+list('sortSensor',[['','默认顺序'],['device','按设备'],['name','按项目'],['type','按类别'],['value','按当前值降序']],'','sensorTable()')+btn('重置极值','hist={};ingest(live);refreshLive()'),'wrap')+'<div id="sensorTable"></div>',help('采样','只显示有效读数。极值和均值从启动或上次重置开始计算。采样间隔、日志和报告位于设置。'))
}
function sensorTable(){
 let el=$('#sensorTable');if(!el)return
 let key=$('#needle').value.toLowerCase(),type=$('#st').value
 let rows=live.filter(s=>(!type||type==s.type)&&[s.device,s.name,s.group,names[s.type],T(s.name),T(names[s.type])].join(' ').toLowerCase().includes(key))
 let k=$('#sortSensor').value;if(k)rows.sort((a,b)=>k==='value'?b.value-a.value:String(a[k]).localeCompare(String(b[k]),localeCodes[languageIndex()],{numeric:true}))
 el.innerHTML=table('设备|项目|类型|当前|最小|最大|平均',rows.map(s=>{let a=hist[s.id];return [s.device,s.name,names[s.type]||s.type,typed(s),...[a.min,a.max,a.sum/a.n].map(v=>fmt(v,'',s.type=='Voltage'?3:1))]}))
}
const threadList=id=>list(id,choices(threads()).map(i=>[i,i+' 线程']),threads())
const test=(mode,txt,opts='',action='',label='开始测试')=>panel(modes[mode],'<p>'+txt+'</p>'+row(opts+btn(label,action||"run('"+mode+"')",'solid'),'wrap'),help(modes[mode],txt+'\n\n'+(limits[mode]||'请使用相同电源模式比较结果。后台程序、温度和节能设置会影响成绩。')),'test')
const limits={ram:'只验证当前分配区域，不能替代开机前的全内存检测。',mem:'异常可能来自内存控制器、超频、插槽或内存条。',speed:'涉及写盘，先备份。不同容量和队列深度的分数不能直接比较。',capacity:'只在已备份的空盘操作，虚标盘可能覆盖原有数据。',latency:'逻辑线程共享核心和系统调度都会影响结果。',chase:'包含缓存、TLB 和操作系统调度影响。'}
function cpu(){
 let c=spec.cpu?.[0]||{},l=choices(Math.min(64,threads())).map(i=>[i-1,'CPU '+(i-1)])
 return stack(cards('cpu,cc,ct,cp,cv')+
 panel('CPU 压力测试','<p>'+esc(c.Name||'处理器')+'　·　'+threads()+' 个逻辑处理器。所有线程持续执行浮点运算并逐轮验证，适合观察峰值负载和稳定性。</p>'+
 row(threadList('workers')+secs('secs')+btn('全线程满载',"run('cpu',{threads:threads(),sec:num('secs')})",'solid')+btn('按选定线程测试',"run('cpu',{threads:num('workers'),sec:num('secs')})"),'wrap'),help('压力测试','满载使用所有逻辑处理器。CPU 厂商的功耗限制、其他软件和调度策略都会影响实际负载。注意温度，出现异常立即停止。'))+
 grid(test('single','单线程持续计算 5 秒，比较一个逻辑处理器的吞吐量。')+test('multi','同一组运算并行 5 秒，观察增加线程后吞吐量的变化。',threadList('mt'),"run('multi',{threads:num('mt')})")+
 test('latency','选择两个逻辑处理器，测量线程握手半往返延迟。取 11 批中位数。',list('ca',l,0)+' ⇄ '+list('cb',l,Math.min(2,l.length-1)),"run('latency',{a:num('ca'),b:num('cb')})")+
 test('sweep','以一个逻辑处理器为起点，逐个测试与其余逻辑处理器的通信延迟，报告半往返中位数。',list('baseCore',l,0),"run('sweep',{a:num('baseCore')})")+
 test('pi','计算圆周率并核对前缀，同位数用时越短越好。',list('digits',[2000,5000,10000].map(i=>[i,i+' 位']),5000),"run('pi',{mib:num('digits')})"),'stretch'))
}
function ram(){
 return stack(cards('ram,used,free')+
 panel('内存压力与校验','<div class="between wrap"><b id="memoryPlan"></b><small>已使用　<span class="marker">■</span> 选择容量</small></div><div class="track memory"><i id="ramBar"></i><i id="requested"></i></div><p>按可用量自动分配。保留至少 1.5 GB 或物理内存的 6.25% 给系统，取较大值。若可用量过低会停止并释放。</p>'+
 row(list('amount',[[-100,'最大可用'],[-80,'可用的 80%'],[-50,'可用的 50%'],[-25,'可用的 25%'],...[64,256,512,1024,2048,4096,8192,16384,24576,32768,65536].filter(n=>n<=maxRAM).map(n=>[n,n<1024?n+' MB':n/1024+' GB'])],-80,'paintMeters()')+threadList('workers')+secs('secs')+
 list('pattern',['自动轮换 6 种模式','地址随机','随机反码','交替位','循环单比特','全零与全一','地址异或'].map((x,i)=>[i,x]),0),'wrap')+
 '<div class="space"></div>'+row(btn('最大占用压测',"runMem('fill')",'solid')+btn('按选定容量循环',"runMem('ram')")+btn('单轮错误检测',"runMem('mem')"),'wrap')+'<p>最大占用自动使用当前可分配上限。循环测试按时长重复写入和逐字读回。单轮检测在完成一次读回后结束。</p>',
 help('内存测试','单轮检测适合快速检查。长测建议用自动轮换模式，观察不同数据模式下的错误。最大占用会让其他程序变慢，可能发生分页。测得的 0 错误仅适用于已验证的区段。'))+
 grid(test('band','并行测试读取、写入和复制带宽。复制只计有效数据，设备缓存可能影响结果。',threadList('bt'),"run('band',{threads:num('bt')})")+
 test('chase','在 32 KB 至 128 MB 的工作区随机访问，比较缓存和大容量内存的访问延迟。'),'stretch'))
}
function runMem(k){run(k,{mib:k=='fill'?-100:num('amount'),threads:num('workers'),sec:num('secs'),pattern:num('pattern')})}
function gpu(){
 return stack('<div id="gpuSelect" hidden></div>'+cards('gl,gt,gp,gc,gv,vm')+
 panel('GPU 压力与跑分',row(secs('secs')+list('resolution',[[960,'960 × 540'],[1280,'1280 × 720'],[1920,'1920 × 1080'],[2560,'2560 × 1440']],1920)+
 btn('GPU 满载',"run('gpu',{sec:num('secs')})",'solid')+btn('CPU + GPU 双烤',"run('both',{sec:num('secs'),threads:threads()})")+btn('图形跑分 · 12 秒',"run('graphics')"),'wrap')+
 '<p>连续渲染离屏 3D 场景，按实际完成的渲染次数计分。压力测试按所选分辨率运行，标准跑分固定为 960 × 540。运行时保持窗口可见。</p>',
 help('GPU 负载','高性能渲染器由系统分配。页面显示实际使用的设备。GPU 满载会尽量持续提交工作，实际利用率受系统调度、垂直同步和功耗限制影响。'))+
 grid(panel('渲染预览','<div class="stage"><canvas id="gfx" width="960" height="540"></canvas><b id="gfxReady">HL　 /　 3D</b></div><div class="sub" id="gfxInfo">开始后显示渲染设备和吞吐量</div>')+
 stack(test('vram','将分块图案上传至图形纹理，逐块读回比对。驱动可能在显存与系统内存间迁移，结果只代表测试区域。',list('vsz',[64,128,256,512].map(n=>[n,n+' MB']),128),"runVRAM()")+
 panel('系统显卡',detail(Object.fromEntries((spec.gpu||[]).map((x,i)=>['适配器 '+(i+1),x.Name]))),btn('查看硬解码 →',"switchPage('info')",'flat')))))
}
function info(){
 if(page=='cpu'){let c=spec.cpu?.[0]||{},b=spec.board?.[0]||{},bios=spec.bios?.[0]||{}
 return stack(cards('cpu,cc,ct,cp,cv')+grid(panel('处理器',detail({'名称':c.Name,'厂商':c.Manufacturer,'物理核心':c.NumberOfCores,'逻辑线程':c.NumberOfLogicalProcessors,'插槽':c.SocketDesignation,'固件频率':fmt(c.MaxClockSpeed,'MHz'),'L2 缓存':fmt(c.L2CacheSize,'KB'),'L3 缓存':fmt(c.L3CacheSize,'KB'),'固件虚拟化':c.VirtualizationFirmwareEnabled==null?null:c.VirtualizationFirmwareEnabled?'已开启':'已关闭'}))+panel('主板与 BIOS',detail({'厂商':b.Manufacturer,'主板':b.Product,'版本':b.Version,'固件厂商':bios.Manufacturer,'BIOS':bios.SMBIOSBIOSVersion,'日期':date(bios.ReleaseDate)})))+deviceTable('Cpu'))}
 if(page=='ram')return stack(grid((spec.ram||[]).map((x,i)=>panel('内存条 '+(i+1),detail({'模组厂商':x.Manufacturer,型号:x.PartNumber,容量:size(x.Capacity),位置:[x.BankLabel,x.DeviceLocator].join(' '),'标称速率':fmt(x.Speed,'MT/s'),'配置速率':fmt(x.ConfiguredClockSpeed,'MT/s'),'配置电压':x.ConfiguredVoltage?fmt(x.ConfiguredVoltage/1000,'V',3):null,'数据位宽':fmt(x.DataWidth,'bit'),'Rank':x.Attributes&15||null}),tag(ramType(x)))).join(''))+'<div id="spd">'+spdView()+'</div>'+deviceTable('Memory'))
 return stack(grid((spec.gpu||[]).map(x=>{
 let v=spec.dx?.find(t=>t.name.toLowerCase()==x.Name.toLowerCase()),nv=spec.nv?.split('\n').map(l=>l.split(',').map(s=>s.trim())).find(a=>a[0]==x.Name)
 return panel(esc(x.Name),detail({'处理器':x.VideoProcessor,'专用显存':nv?nv[1]+' MB':size(v?.vram),'显存位宽':fmt(spec.width?.[x.Name],'bit'),'共享上限':size(v?.shared),'PCI 设备 ID':v?.pci,'PCIe 总线':nv&&+nv[3]?'最高 Gen '+nv[3]+' ×'+nv[4]:null,'驱动版本':x.DriverVersion,'驱动日期':date(x.DriverDate),'VBIOS':nv?.[5],'当前输出':x.CurrentHorizontalResolution?x.CurrentHorizontalResolution+' × '+x.CurrentVerticalResolution+' · '+x.CurrentRefreshRate+' Hz':null})+
 (v?.codecs?.length?'<div class="space"><h3>视频硬解码</h3></div>'+row(v.codecs.map(x=>tag(x)).join(''),'wrap')+'<details class="space"><summary>Direct3D 11 配置 ID</summary><code>'+esc(v.raw.join('\n'))+'</code></details>':''),help('硬件解码','由显示驱动枚举解码配置。具体视频的位深和分辨率仍可能影响播放。'))
 }).join(''))+deviceTable('Gpu'))
}
function deviceTable(group){
 let rows=live.filter(s=>s.group.startsWith(group))
 return !rows.length?'':panel('各通道读数',rows.map(s=>'<div class="between channel"><small>'+esc(s.device)+'　·　'+esc(s.name)+'</small><b data-sid="'+esc(s.id)+'">'+typed(s)+'</b></div>').join(''))
}
function spdView(){return spd?.length?panel('SPD 颗粒识别',table('地址|内存类型|模组厂商|颗粒厂商|编号',spd.map(x=>[x.slot,x.type,x.module,x.chip,x.part]))):''}

function disk(){
 if(areas.disk==='info')return storagePage()
 let vols=(drv.volumes||[]).map(x=>[x.root,x.root+' '+x.label+' · '+T('可用')+' '+size(x.free)])
 return stack(
 panel('读写性能与容量校验',row('<label>目标盘</label>'+list('drive',vols,'')+btn('刷新盘符',"send('reload')"),'wrap')+'<p>选择目标后测试会在该盘根目录建立唯一临时目录，结束后清理。请先备份，故障盘和需要恢复数据的盘不要测速。</p>'+grid(
 test('speed','顺序 1 MB 与随机 4 KB 读写，输出 MB/s 和每次 I/O 平均延迟。使用无缓冲、写穿和异步重叠 I/O。HL 存储分为四项 MB/s 的几何平均值乘 10，仅用于相同设置间比较。',list('sz',[[128,'128 MB'],[512,'512 MB'],[1024,'1 GB']],512)+list('qd',[[1,'QD1 单路'],[4,'QD4 重叠']],1),"run('speed',{root:$('#drive').value,mib:num('sz'),threads:num('qd')})")+
 test('capacity','适合空 U 盘或存储卡。先写入再完整读回，检查虚标容量和错位数据。全范围模式保留 256 MB 空间，无法覆盖已有文件。',list('cap',[[256,'256 MB 抽查'],[1024,'1 GB 抽查'],[4096,'4 GB 抽查'],[0,'可用空间全测']],256),"run('capacity',{root:$('#drive').value,mib:num('cap')})"),'stretch')))
}

function power(){
 let a=spec.bat||{},x=a.basic?.[0]||{},listB=a.design||[],plans=Object.entries(prefs.schemes||{})
 return stack('<div id="battery">'+(listB.length?listB.map((b,i)=>{
 let get=k=>a[k]?.find(d=>d.InstanceName==b.InstanceName)||{},full=get('full').FullChargedCapacity,design=b.DesignedCapacity,ratio=full&&design?full/design*100:null,now=get('now')
 return panel(esc(b.DeviceName||x.Name||'电池 '+(i+1)),grid(detail({'厂商':b.ManufactureName,'设计容量':fmt(design,'mWh'),'满充容量':fmt(full,'mWh'),'剩余容量':fmt(now.RemainingCapacity,'mWh'),'循环次数':get('cycles').CycleCount})+detail({'容量损耗':ratio?fmt(Math.max(0,100-ratio),'%'):null,'当前电压':now.Voltage?fmt(now.Voltage/1000,'V',3):null,'充电功率':fmt(now.ChargeRate,'mW'),'放电功率':fmt(now.DischargeRate,'mW'),'外部电源':now.PowerOnline==null?null:now.PowerOnline?'已接入':'未接入'}))+'<p>损耗按满充容量与设计容量估算，可能受校准影响。在设置里刷新可更新此快照。</p>',tag('当前电量 '+fmt(x.EstimatedChargeRemaining,'%')))
 }).join('')+btn('导出电池报告','batteryExport()'):'')+'</div>'+panel('电源调校','<p>切换 Windows 的电源计划，对比待机功耗和满载表现。变更会保留到下次切换，不修改固件和电压。</p>'+(plans.length?row(list('scheme',plans,prefs.current)+btn('应用计划',"send('power',$('#scheme').value)",'solid'),'wrap'):tip('系统未开放可切换的电源计划'))))
}
function historyView(){
 const k=page=='settings'?historyFilter:page
 const t=page=='settings'?tabs(Object.keys(groups).map(n=>[n,pages[n][0]]),k,'historyGroup'):''
 let r=results.filter(x=>groups[k].includes(x.mode))
 return stack(t+panel(pages[k][0]+' · 测试记录',r.length?r.map(x=>'<div class="space">'+row(tag(modes[x.mode])+tag(x.ok?'完成':'中止或异常',x.ok?'':'muted')+'<small>'+esc(x.time)+'</small>')+'<div class="result">'+esc(x.value)+'</div></div>').join('<div class="summary"></div>'):'<p>完成测试后，成绩、时间和异常会保存在这里。</p>',r.length?btn('清除此分类',"clearGroup('"+k+"')"):'' ))
}
function historyGroup(k){historyFilter=k;render()}
function clearGroup(k){ask('清除记录','移除此分类的本机记录，双烤记录在 CPU 和 GPU 两页共用。',()=>{results=results.filter(x=>!groups[k].includes(x.mode));persist();render()},'清除')}
function record(mode,value,ok=true){results.unshift({mode,value,ok,time:new Date().toLocaleString(localeCodes[languageIndex()])});results.length=Math.min(results.length,300);persist()}
function settings(){
 if(areas.settings==='launcher')return launcher()
 if(areas.settings=='theme')return themeView()
 return stack(panel('监测与日志',row('采样间隔'+list('period',[[1,'1 秒'],[2,'2 秒'],[3,'3 秒'],[5,'5 秒']],period,"period=num('period');send('interval',period)")+btn(logs?'停止记录':'记录日志',"send('log')",logs?'danger':'solid')+btn('打开数据目录',"send('folder')"),'wrap')+'<p>传感器数据按采样间隔追加到本机 CSV。记得在长测后停止记录。</p>')+panel('硬件报告',row(btn('刷新设备',"send('reload');toast('正在更新设备信息')")+btn('导出报告','save()','solid'))+'<p>报告包含硬件配置、传感器快照和分类测试结果。分享前请检查设备信息。</p>'))
}
function spaceView(){return stack(panel('空间分析',row(list('root',[['pick','选择文件夹'],...(drv.volumes||[]).map(v=>[v.root,v.root+' '+v.label])],'pick')+'<input id="filter" placeholder="文件名包含…　可留空">'+btn('开始扫描',"send('fileScan',$('#root').value,{filter:$('#filter').value})",'solid')+btn('停止',"send('fileStop')"),'wrap')+'<p>只读遍历所选目录，按大小列出最大的 150 项匹配文件和一级目录占用。自动跳过无权限的目录和链接。</p>')+'<div id="files">'+fileStats()+'</div>')}
function tools(){
 if(areas.tools==='mini')return miniSettings()
 if(areas.tools==='network')return netView()
 if(areas.tools=='diag')return inspectView()
 if(areas.tools=='power')return power()
 if(areas.tools=='pins')return pinsView()
 const action=(t,v,desc)=>panel(t,'<p>'+desc+'</p>'+btn(t,"send('mini','"+v+"')",'solid'))
 return stack(panel('悬浮小窗','<p>保持置顶监测。拖动小窗可调整位置，点击左端回到详细页面，点击指标展开趋势，点击相机截图。</p>'+row([['switch','切到小窗'],['bar','同时显示'],['trend','展开趋势'],['prefs','小窗设置'],['bind','快捷键'],['hide','隐藏小窗']].map(([k,n],i)=>btn(n,"send('mini','"+k+"')",!i?'solid':'')).join(''),'wrap'))+grid(action('区域截图','shot','框选屏幕区域，标注、复制、保存或贴到桌面。')+action('滚动长截图','scroll','框选正文后自动滚动，侧栏可预览、暂停或切换手动。固定栏和动画可能影响拼接。')+action('文字识别','ocr','框选屏幕文字后使用系统 OCR 识别。支持的语言取决于已安装的系统语言包。'),'stretch three'))
}
function fileStats(){
 let a=lastFiles;if(!a)return ''
 if(a.busy)return tip('正在扫描 '+esc(a.root)+'　已找到 '+a.count+' 个文件')
 return stack(panel(a.stopped?'已停止':'扫描结果',esc(a.root)+'　'+a.count+' 个文件　'+size(a.bytes)+'　匹配 '+a.matches+'　跳过 '+a.miss+areaMap(a.folders)+table('目录|MB',a.folders.map(x=>[x.Key,(x.Value/1048576).toFixed(2)])))+panel('大文件',table('文件|MB',a.top.map(x=>[x.Item1,(x.Item2/1048576).toFixed(2)]))))
}
function batteryExport(){send('save','HL '+T('电池报告')+'　'+new Date().toLocaleString(localeCodes[languageIndex()])+'\r\n'+$('#battery').innerText+'\r\n'+JSON.stringify(spec.bat,(k,v)=>k=='InstanceName'?undefined:v,2))}
function run(mode,opt={}){
 if(active)return toast('请先结束当前测试')
 let cmd=()=>send('run',null,{mode,...opt})
 if(['cpu','multi','graphics','gpu','ram','both','mem','fill'].includes(mode)){
 let m=opt.mib<0?Math.floor(maxRAM*-opt.mib/800)*8:opt.mib
 let note=mode=='mem'?'单轮读回校验':'时长 '+(mode=='multi'?5:mode=='graphics'?12:opt.sec)+' 秒'
 ask(modes[mode],note+(m?'，计划分配 '+m+' MB':'')+'。负载、功耗和温度会升高，请保存工作并保持散热。可随时停止。\n\n只有检测到对应温度时才会触发温控停止，请留意运行情况。',cmd)
 }else cmd()
}
let vrStop=false
function stop(){if(active=='vram')vrStop=true;else send('stop')}
function progress(p,s){$('#rdesc').textContent=s;$('#bar').style.width=Math.max(0,Math.min(100,p*100))+'%'}
function setRunning(mode){active=mode;started=performance.now();$('#running').hidden=false;document.body.classList.add('busy');$('#rtitle').textContent=modes[active];progress(0,'准备测试…')}
function finish(d){
 active='';$('#running').hidden=true;document.body.classList.remove('busy');record(d.mode,d.value,d.ok)
 if(areas[page]=='history')render()
 if(!$('#full').hidden)closeFull()
 ask(modes[d.mode]+(d.ok?' · 已完成':' · 已中止'),d.value)
}
function controls(){
 $('#controls').innerHTML=btn(icon('M3 7h5l2-3h4l2 3h5v13H3z M16 13a4 4 0 1 1-8 0 4 4 0 1 1 8 0'),"send('mini','shot')").replace('<button','<button title="截图"')+btn(icon('M3 4h18v16H3z M11 11h7v6h-7z')+'小窗',"send('mini','toggle')").replace('<button','<button id="miniToggle"')+btn(icon('M5 12h14'),"send('min')")+btn(icon(maxed?'M5 8h11v11H5zM9 8V5h10v10h-3':'M5 5h14v14H5z'),"send('max')")+btn(icon('M6 6l12 12M6 18L18 6'),"send('exit')",'closeHL');document.body.classList.toggle('maxed',maxed);drawTabs83()
}
function received({kind,data:d}){
 if(kind=="games"&&$("#gameList")){if(window.gamePID&&!d.some(x=>x.id==gamePID)){window.gamePID=0;send("mini","lock:0")}$("#gameList").innerHTML=list("lockGame",[[0,"自动跟随前台窗口"],...d.map(x=>[x.id,x.name+" · "+x.id])],window.gamePID||0,"window.gamePID=+this.value;lastGameFps=null;send('mini','lock:'+this.value)");return}
 suiteReply(kind,d);switch(kind){
 case 'adapters':netCards=d.sort((a,b)=>b.online-a.online||a.name.localeCompare(b.name));drawCards();break
 case 'netStep':netOutput[d.k]=d.v;drawNetTest();break
 case 'netEnd':finishNet();break
 case 'peek':peekFile(d);break
 case 'finderStatus':drawStatus(d);break
 case 'fileMenu':fileMenuVisible=d;break
 case 'found':if(d.serial===serial)showFound(d.result);break
 case 'reloadFiles':if($('#fileResults'))queueFind(fileQ.page);break
 case 'fullSearch':fileQ={q:d,kind:-1,page:0,scope:'',after:'',ext:'',min:'',sort:''};go('files','search');break
 case 'fileIcons':if(displaySerial===d.sequence)for(const item of d.icons){let svg=$('[data-ico="'+item.i+'"] svg');if(svg){let img=new Image(18,18);img.src='data:image/png;base64,'+item.image;img.style='vertical-align:middle';svg.replaceWith(img)}}break
 case 'pickedWindow':chooseWin(d);break
 case 'controlSummary':ask('控件结构',d);break
 case 'notes':if(!noteDirty){noteText=d;syncNote()}break
 case 'changedPin':{let w=winRows.find(x=>x.key===d.key);if(w)w.pin=d.pin;drawWindows();break}
 case 'windows':if(!$('#windowSelect')?.childElementCount||JSON.stringify(winRows)!==JSON.stringify(d)){winRows=d;drawWindows()}break
 case 'traces':showTrace(d);break
 case "saved":lastSaved=d;showSaved();break
 case "physical":physicalInput(d);break
 case "miniState":showMiniState(d);break
 case "shotEdit":openShot(d);break
 case 'mediaStatus':
  if(docBusy){docFeedback=d;write('docState',d);if(!$('#docState'))toast(d)}
  else{write('artState',d);toast(d)}
  break
 case 'docComplete':docBusy=false;updateConversion();break
 case 'pong':window.connected=true;break
 case 'interfaceFont':useFont(d);break
 case 'settings':prefs=d;try{delete appTheme.presetId;Object.assign(appTheme,JSON.parse(d.appearance))}catch{}if(appTheme.tabLabels)for(let k of ['mini','context']){let names=appTheme.tabLabels;if(names['settings.'+k]){names['tools.'+k]??=names['settings.'+k];delete names['settings.'+k]}}if(appTheme.gpu)send("card",appTheme.gpu);if(!appTheme.temp83){let a=appTheme.picks?.cpu;if(Array.isArray(a)&&!a.includes("ct"))a.push("ct");appTheme.temp83=true}appearance();navLabels();applyNav();controls();showMiniState(miniState);if((page=='home'||page=='settings'||page=='tools'&&areas.tools=='power'||page=='input'&&areas.input=='keys')&&!active)render();break
 case 'adapter':Object.assign(spec,d);if($('#hardwareSheet'))populateOverview();if(page=='gpu'&&areas.gpu=='info')render();break
 case 'spec':spec={...spec,...d};if($('#hardwareSheet'))populateOverview();if(!active&&(['home','gpu','ram','cpu'].includes(page)||page=='tools'&&areas.tools=='power'||page=='input'&&areas.input=='screen')&&$('#full').hidden)render();if(d.pawn&&!active)send('spd');break
 case 'drives':drv=d;if($('#hardwareSheet'))populateOverview();if(areas.home=='overview'&&page=='home'||page=='disk'&&!active||page=='files'&&areas.files=='space'&&!lastFiles)render();break
 case 'live':write('meterStatus',d.meter);if($('#meterGrant'))$('#meterGrant').hidden=!d.meter?.includes('系统限制');lastTick=Date.now();problem=d.problem;maxRAM=d.limit;total=d.total;ingest(d.rows);refreshLive();break
 case 'spd':spd=d;if($('#spd'))$('#spd').innerHTML=spdView();break
 case 'logging':logs=d;if(page=='settings')render();toast(d?'已开始记录传感器日志':'已停止记录');break
 case 'start':if(['gpu','both','graphics'].includes(d.mode)&&!$('#gfx'))go('gpu','tests');setRunning(d.mode);if($('#memoryPlan')&&['ram','fill','mem'].includes(active)){$('#memoryPlan').innerText='本次目标 '+d.mib+' MB';$('#requested').style.width=(d.mib*104857600/total)+'%'}if(['gpu','both','graphics'].includes(active))startGraphics(d);break
 case 'progress':progress(d.p,d.text);break
 case 'end':finish(d);break
 case 'history':try{results=JSON.parse(d).filter(x=>modes[x.mode]).slice(0,300);if(areas[page]=='history')render()}catch{}break
 case 'gpuStop':gfxEnd?.(false,d);break
 case 'mouse':mouseRate(d);break
 case 'max':maxed=d;controls();showMiniState(miniState);break
 case 'detail':if(isMouse())send('raw','on');if(!active)go(['cpu','ram','gpu'].includes(d)?d:'home');break
 case 'inspection':loading='';inspectionData[d.topic]=d;inspectTable();break
 case 'files':lastFiles=d;if($('#files'))$('#files').innerHTML=fileStats();break
 case 'error':case 'notice':toast(d);break
 }
}
function init(){
 const nav=k=>'<button title="'+pages[k][0]+'" data-page="'+k+'" onclick="go(\''+k+'\')">'+icon(k,20)+'<span>'+pages[k][0]+'</span></button>'
 $('nav').innerHTML=['home','cpu','gpu','ram','disk','input','files','media','tools'].map(nav).join('')
 $('#foot').innerHTML=nav('settings');navLabels();controls();applyNav();paintTheme();watchLanguage();initFrame()
 bindHeader();$('header').ondblclick=e=>{if(!e.target.closest('button'))send('max')}
 window.addEventListener('resize',()=>{graph();redraw()})
 chrome.webview.addEventListener('message',e=>received(e.data))
 go('home');send('ping');send("mini","state")
}
