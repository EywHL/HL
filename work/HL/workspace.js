
pages.files=['文件','','M3 6h7l2 2h9v12H3z M3 6V4h7l2 2h7v2 M9 13a3 3 0 1 1 6 0a3 3 0 1 1-6 0 M14 15l3 3']
areas.files='search'
const navName=k=>appTheme.labels?.[k]||T(pages[k][0])
function navLabels(){
 for(const b of $$('[data-page]')){
  const k=b.dataset.page
  b.title=navName(k)+'　·　'+T('右键重命名')
  b.querySelector('span').textContent=navName(k)
  b.oncontextmenu=e=>{
   e.preventDefault()
   ask('重命名 · '+pages[k][0],'',()=>{
    let value=$('#navLabel').value.trim()
    appTheme.labels??={}
    if(value)appTheme.labels[k]=value;else delete appTheme.labels[k]
    navLabels();send('appearance',JSON.stringify(appTheme))
   },'保存')
   $('#message').innerHTML='<input id="navLabel" maxlength="12" style="width:100%"><small>留空恢复原名，最多 12 个字符</small>'
   if(k!=='settings'){
    let hide=document.createElement('button');hide.textContent=T('隐藏')
    hide.onclick=()=>{appTheme.hidden=[...new Set([...(appTheme.hidden||[]),k])];saveLayout();applyNav();$('dialog').close()}
    $('#message').append(hide)
   }
   let input=$('#navLabel');input.value=navName(k);input.select();input.onkeydown=e=>{if(e.key==='Enter'&&!e.isComposing)$('#confirm').click()}
  }
 }
 $('#title').innerText=navName(page)
}
const guide={
 '4 KB 对齐':'把磁盘想成按 4096 字节排列的一行格子。分区从某个格子的开头开始就是已对齐。起点除以 4096 有余数就显示未对齐，读写一个数据块时可能跨越两格。\n\n先看分区用途。MSR 是 Windows 管理 GPT 磁盘用的保留空间，没有普通文件。它显示未对齐也不代表旁边的 A 盘有问题，不要为了这个提示移动它。\n\n若带盘符的数据分区未对齐，请先备份，再考虑迁移。此页面只读，不会更改磁盘。',
 '搜索语法':'空格隔开多个词，名称要同时包含这些词。勾选路径后可以连目录一起搜，例如 项目 合同。*.pdf 可匹配 PDF，? 表示单个字符。正则模式直接按表达式搜索，例如 ^HL.*\\.exe$。\n\n扩展名可填 jpg,png。大小单位是 MB，1 MB 等于 1048576 字节。左键打开，右键预览、复制文件、剪切、复制路径、查看属性或收藏。Alt + P 预览当前选中项，支持文本片段和 6 MB 以内的常用图片。排名只统计在 HL 中成功打开的项目。',
 '索引':'首次打开会在后台扫描本机固定磁盘，并缓存名称、目录、大小和时间。不开启文件内容索引。回收站、受限目录和链接指向的子树会跳过。重新启动时先加载本机缓存，再核对变化。\n\n增删或改名通常稍后更新。大量变更后如果有遗漏，请重建索引。系统临时文件和没有权限的目录可能使计数有变化。',
 '窗口置顶':'按 Ctrl + Alt + P 切换当前窗口的置顶状态，或在下面按窗口标题选择。置顶让窗口显示在普通窗口上方，无法覆盖独占全屏和系统安全桌面。\n\n退出时 HL 会取消自己添加的置顶。管理员运行的窗口可能会拒绝更改。HL 自己的小窗在设置中单独控制。',
 '启动项':'这里列出当前用户和公共的 Run 注册表项、启动文件夹。禁用后，下次登录会跳过该项，不会结束正在运行的程序。重新启用即可恢复。部分应用还可能通过服务和计划任务启动。\n\n涉及所有用户的项目可能需要管理员权限。请保留不了解的安全软件、输入法和驱动组件。',
 '应用清单':'点击卸载会先显示应用名、卸载程序和参数，确认后调用已登记的卸载器。预计大小和安装日期由软件自行上报。没有卸载登记的便携版可能不会出现。\n\n相关目录检查已登记的安装路径及与软件同名的配置目录。目录可能包含个人文件或共用数据，HL 不会自动删除。',
 '帧率':'跟随前台窗口，尝试从 DXGI、D3D9 交换链及其渲染子进程计算每秒提交的画面数。无需切成全屏。只有受系统支持的程序才能取得数据，首次采样或权限受限时显示横线。\n\n浏览器的多个标签页可能共用渲染进程，呈现频率不等于片源帧率。1% Low 取最慢的 1% 帧间隔的平均值再换算，需至少 100 个间隔，数值过低常提示卡顿。',
 '性能趋势':'曲线按真实时间排列，左侧留白表示还没有采样。滚轮缩放，暂停后可以拖动回看。最小、最大和平均只统计所选时间范围。暂停图表不会停止正在进行的测试或记录。',
 '存储设备':'容量可用十进制 GB 或二进制 GB 表示。健康状态来自设备控制器，并不能预测所有故障。重要文件请保留独立备份。',
 '视频播放帧率':'选择一段本地视频后，按浏览器实际提交的视频画面计数。播放速度、卡顿和跳帧会影响计数。这里统计的是播放表现，无法代表文件编码时写入的标称帧率。',
 '空间分析':'按文件夹遍历大小，按占用量列出前 150 项。选择整个盘符时可能需要较长时间，停止后保留已经统计的部分。跳过权限不足和链接目录，数值可能与系统的磁盘占用不同。',
 '键盘检测':'按下时高亮，松开后保留测试痕迹。若多个按键单独都能响应、一起按却丢失，可能是键盘冲突、系统快捷键或输入法拦截。建议切换到英文输入再复测。',
 '鼠标按键检测':'按下和松开分别记录，按住左右两键时应同时高亮。侧键被驱动重映射后可能只收到快捷键。滚轮计数是系统事件次数，和机械刻度不一定一一对应。',
 '文档互转':'先添加文件，再选择输出格式。多份文件可以按顺序合并，也可以分别转换并打包为 ZIP。文档按内容重排，表格保留文本值。复杂排版、公式、宏和动画不保留。',
 '登录与搜索':'自启只对当前 Windows 用户生效。登录时 HL 驻留托盘，点击托盘图标回到主页。移动程序后应重新开启开关，以更新启动路径。组合键若被占用，保存时会提示。',
 '本机配置':'硬件型号和参数由固件与系统驱动提供。内存标称速率以 MT/s 表示，即每秒百万次传输，和时钟频率 MHz 的数字不一定相同。',
 '小窗布局':'选择四个指标和颜色，点应用并显示。点小窗左侧回到主页，右侧相机开始截图。锁定位置仅防止拖动，鼠标穿透会把点击交给下层窗口。可从托盘右键菜单恢复。'
}
function hint(k){return help(k,guide[k])}
let fsState={tap:17,combo:32,mods:3,auto:false,busy:true,count:0,comboOK:true,pinOK:true}
let fileQ={q:'',sort:'',desc:false,kind:-1,page:0,ext:'',min:'',scope:'',after:''},serial=0,displaySerial=0,found=null,queryTimer,pulse,winRows=[]
const kinds=['应用','文件夹','文档','图片','视频','音频','压缩包','其他']
const find=(v,more={})=>send('find',v,more)
function fileSearch(){
 let r=fileQ
 const toggles=[['sensitive','区分大小写'],['whole','全字'],['matchPath','匹配路径'],['regex','正则表达式'],['star','仅收藏']]
 return stack(panel('文件搜索 '+hint('搜索语法'),`<div class="searchBox">${icon('M17 10a7 7 0 1 1-14 0a7 7 0 1 1 14 0 M15 15l6 6',22)}<input id="searchTerm" class="grow" value="${esc(r.q)}" placeholder="搜索应用、文件和文件夹" oninput="fileQ.q=this.value;queueFind()" onkeydown="if(event.key==='Enter'&&!event.isComposing)queueFind()"><button onclick="fileQ={q:'',sort:'',kind:-1,page:0,ext:'',min:'',scope:'',after:''};render()" class="flat">重置</button></div>
 <div class="facets">${['全部',...kinds].map((n,i)=>btn(n,'setKind('+(i-1)+')',r.kind===i-1?'picked':'flat')).join('')}</div>
 <div class="row wrap opts">${toggles.map(([k,n])=>`<label><input type="checkbox" ${r[k]?'checked':''} onchange="fileQ.${k}=this.checked;queueFind()"> ${n}</label>`).join('')}${list('diskScope',[['','全部位置'],...(drv.volumes||[]).map(v=>[v.root,v.root])],r.scope,'fileQ.scope=this.value;queueFind()')}${btn('高级筛选',"$('#extraSearch').hidden=!$('#extraSearch').hidden",'flat')}</div>
 <div id="extraSearch" class="row wrap" ${r.min||r.after||r.ext?'':'hidden'}>扩展名 <input value="${esc(r.ext)}" placeholder="jpg,png" oninput="fileQ.ext=this.value;queueFind()">至少 <input type="number" min="0" value="${esc(r.min)}" placeholder="MB" oninput="fileQ.min=this.value;queueFind()">修改自 <input type="date" value="${esc(r.after)}" onchange="fileQ.after=this.value;queueFind()"></div>`,row(btn('快捷搜索 ↗',"find('show')",'solid')+btn('快捷键',"go('settings','launcher')",'flat')))+
 panel('<span id="catalogInfo">载入索引…</span> '+hint('索引'),'<div id="fileResults"></div>',row(btn('刷新','queueFind(fileQ.page)','flat')+btn('重建索引',"find('refresh');setTimeout(()=>find('status'),250)",'flat')+btn('按相关度',"fileQ.sort='';fileQ.desc=false;queueFind()",'flat'))))
}
function setKind(k){fileQ.kind=k;$$('.facets button').forEach((b,i)=>b.className=i==k+1?'picked':'flat');queueFind()}
function queueFind(n=0){
 clearTimeout(queryTimer);let s=++serial;fileQ.page=n
 queryTimer=setTimeout(()=>{if($('#fileResults'))find('query',{serial:s,options:JSON.stringify(fileQ)})},28)
}
function fileOp(v,i){if(serial!==displaySerial)return;find(v,{i,serial:displaySerial})}
function sortFiles(k){fileQ.desc=fileQ.sort===k?!fileQ.desc:['date','size'].includes(k);fileQ.sort=k;queueFind()}
function showFound(b){
 const el=$('#fileResults');if(!el)return
 found=b;displaySerial=serial;fileQ.page=b.page
 if(b.error){el.innerHTML=tip(esc(b.error),true);return}
 let pages=Math.ceil(b.total/80)
 let head=[['name','名称'],['kind','类型'],['folder','所在文件夹'],['size','大小'],['date','修改时间']]
 el.innerHTML=`<div class="between matchLine"><small>${b.total.toLocaleString(localeCodes[languageIndex()])} 项匹配　·　${b.ms} ms　　左键打开　右键更多</small>${pages>1?row(btn('‹','queueFind(Math.max(fileQ.page-1,0))')+`<input class="pageNo" type="number" min="1" max="${pages}" value="${b.page+1}" onchange="queueFind(Math.min(${pages-1},Math.max(0,+this.value-1)))"> / ${pages}`+btn('›','queueFind(Math.min(fileQ.page+1,'+(pages-1)+'))')):''}</div>
 <div class="flist"><div class="frow fhead">${head.map(([k,t])=>btn(t+(fileQ.sort===k?fileQ.desc?' ↓':' ↑':''),"sortFiles('"+k+"')",'flat')).join('')}</div>
 ${b.rows.map((f,i)=>`<div class="frow" role="button" tabindex="0" title="${esc(f.path)}" onclick="fileOp('open',${i})" onkeydown="if(event.key==='Enter')this.click();if(event.altKey&&event.key.toLowerCase()==='p')fileOp('preview',${i})" oncontextmenu="event.preventDefault();fileOp('menu',${i})"><b class="cut" translate="no" data-ico="${i}">${icon(f.kind===1?'M2 5h8l3 3h9v12H2z':f.kind===0?'M3 4h18v16H3z M3 9h18 M7 7h1':'M5 3h9l5 5v13H5z M14 3v6h5',16)} ${esc(f.name)}</b><span>${kinds[f.kind]}</span><span class="cut" translate="no">${esc(f.folder)}</span><span>${bytes(f.size)}</span><span>${esc(f.date)}</span></div>`).join('')||'<p>没有匹配项。可以清除筛选条件，或等待索引完成。</p>'}</div>`
}
function launcher(){
 const f=fsState
 return stack(panel('登录与搜索',`<div class="spec"><div>登录后启动 HL<small>在后台启动，通过托盘或搜索快捷键使用</small></div><input type="checkbox" ${f.auto?'checked':''} onchange="find('auto',{on:+this.checked})" id="startHL"></div>
 <div class="spec">连续轻按两次 ${list('tapCode',[[17,'Ctrl'],[162,'左 Ctrl'],[163,'右 Ctrl'],[16,'Shift'],[0,'关闭']],f.tap)}</div>
 <div class="spec">全局组合键 ${row(list('comboMod',[[3,'Ctrl + Alt'],[5,'Alt + Shift'],[6,'Ctrl + Shift'],[9,'Win + Alt']],f.mods)+list('comboKey',[[32,'空格'],...[...'ABCDEFGHIJKLMNOPQRSTUVWXYZ'].map(s=>[s.charCodeAt(0),s]),...Array.from({length:11},(_,i)=>[112+i,'F'+(i+1)]),[0,'关闭']],f.combo))}</div>`+
 row(btn('保存快捷键',"find('keys',{tap:num('tapCode'),mods:num('comboMod'),combo:num('comboKey')})",'solid')+btn('试用搜索',"find('show')")+'<small id="keyNote"></small>','wrap')+'<p>若其他启动器也使用双击 Ctrl，可单独关闭这个入口。用方向键选择，Enter 打开，Shift + Enter 查看全部结果。</p>')+
 panel('本机索引 '+hint('索引'),'<p id="catalogInfo"></p>'+row(btn('打开搜索',"go('files','search')")+btn('清除打开次数',`ask('清除排序记录','保留收藏和索引，只清空 HL 记录的打开次数。',()=>find('clear'),'清除')`))))
}
function drawStatus(d){
 let done=fsState.busy&&!d.busy;fsState=d
 if($('#startHL'))$('#startHL').checked=d.auto
 write('catalogInfo',(d.busy?'索引中　':'已索引　')+d.count.toLocaleString(localeCodes[languageIndex()])+' 项'+(d.miss?'　·　跳过 '+d.miss+' 个目录或事件源':''))
 write('keyNote',d.combo&&!d.comboOK?'组合键被占用，请更换':'快捷键按当前设置生效')
 if($('#fileResults')&&(done||d.busy)&&!fileQ.page)queueFind()
}
function enhance(){
 releaseClip()
 clearInterval(pulse);clearTimeout(queryTimer)
 if($('#fileResults')){queueFind();$('#searchTerm').focus()}
 if($('#winList')){drawWindows();send('pin','list');pulse=setInterval(()=>{if(!document.hidden&&document.hasFocus()&&!$('#pickMenu:not([hidden])')&&!$('#crossSelect.active'))send('pin','list')},2300)}
 if($('#catalogInfo')){find('status');pulse=setInterval(()=>find('status'),1800)}
 for(let h of $$('.heading h2')){
  const k=h.innerText.trim();if(guide[k]&&!h.parentElement.querySelector('.help'))h.insertAdjacentHTML('beforeend',' '+hint(k))
 }
}
function showTrace(d){
 ask('相关目录 · '+d.name,d.paths.length?'仅列出登记位置和同名候选目录，请先核对内容。':'没有找到已登记或同名目录。')
 d.paths.forEach((p,i)=>$('#message').insertAdjacentHTML('beforeend','<br>'+btn(esc(p),"send('manage','trace',{i:"+i+"})",'trace')))
}

function showManager(){
 if(loading)return toast('请等待查询结束')
 inspection='programs';go('tools','diag')
}
function categoryCol(){return {startup:2,programs:2,drivers:1,events:1}[inspection]}
function diagFilter(){
 let s=categoryCol()!=null?'<select id="groupBy" onchange="inspectTable()"></select>':''
 if(['startup','programs'].includes(inspection))s+=btn('Windows 设置',"send('manage','"+(inspection=='startup'?'startupSettings':'appSettings')+"')",'flat')
 return s
}
function fillCategories(){
 let el=$('#groupBy');if(!el||el.options.length)return
 el.add(new Option('全部类别',''))
 for(let label of [...new Set((inspectionData[inspection]?.rows||[]).map(x=>x[categoryCol()]).filter(Boolean))].sort())el.add(new Option(label,label))
}
function managementTable(rows){
 const startup=inspection==='startup'
 let heads=diag[inspection][1].split('|').map((k,i)=>'<th>'+btn(k+(order===i?descending?' ↓':' ↑':''),'sortDiag('+i+')','flat')+'</th>').join('')
 return '<div class="scroll managed"><table><thead><tr>'+heads+'<th>操作</th></tr></thead><tbody>'+rows.map(x=>{
 let id=x.at(-1),act=(n,k)=>btn(n,"send('manage','"+k+"',{i:"+id+"})",'flat')
 return '<tr>'+x.slice(0,-1).map((v,i)=>'<td '+(i===0||startup&&i===3?'translate=no ':'')+'title="'+esc(v)+'">'+esc(v)+'</td>').join('')+'<td>'+row(startup?act(x[2]==='已启用'?'禁用':'启用','startup'):act('目录','check')+act('卸载','uninstall'))+'</td></tr>'
 }).join('')+'</tbody></table></div>'
}

let clipSource=''
function videoProbe(){
 return panel('视频播放帧率','<input type="file" accept="video/*" onchange="readClip(this.files[0])"><p>本机视频可直接测播放帧率。网页或外部播放器只统计其窗口的呈现频率。</p><b id="clipFps"></b><video muted playsinline controls hidden id="clipSample" style="max-width:100%;max-height:280px"></video>')
}
function releaseClip(){
 if(clipSource){URL.revokeObjectURL(clipSource);clipSource='';send('videoRate',0)}
}
function readClip(f){
 if(!f)return
 releaseClip()
 let v=$('#clipSample'),u=clipSource=URL.createObjectURL(f),old
 v.hidden=false;v.src=u
 v.onerror=()=>write('clipFps','当前解码器无法播放该格式')
 v.onpause=v.onseeking=()=>{old=null;send('videoRate',0)}
 function sample(t,m){
  if(u!==clipSource||!v.isConnected)return
  if(!old)old={t,n:m.presentedFrames}
  if(t-old.t>700){
   let rate=1000*(m.presentedFrames-old.n)/(t-old.t)
   write('clipFps',fmt(rate,'FPS')+'　·　'+m.width+' × '+m.height+'　　 ')
   if(!document.hidden)send('videoRate',Math.round(rate*100));old=null
  }
  v.requestVideoFrameCallback(sample)
 }
 if(v.requestVideoFrameCallback)v.requestVideoFrameCallback(sample)
 else write('clipFps','此 WebView 版本不支持视频帧计数')
 v.play().catch(()=>{})
}

function peekFile(d){
 ask(d.name,d.path+'\n'+[d.date,d.size>=0?d.size.toLocaleString()+T(' 字节'):''].filter(Boolean).join('　'))
 const box=$('#message');box.setAttribute('translate','no');$('#dtitle').setAttribute('translate','no')
 if(d.image){
  const image=new Image()
  image.src=d.image;image.alt='预览图片';image.style='display:block;max-width:100%;margin:16px auto 0'
  box.append(image)
 }
 if(d.note){
  let p=document.createElement('pre');p.textContent=d.note
  p.style='white-space:pre-wrap;overflow-wrap:anywhere;color:var(--ink);font:13px/1.65 Consolas,monospace'
  box.append(p)
 }
}

let fileMenuVisible=false
function dismissFileMenu(){
 if(fileMenuVisible){fileMenuVisible=false;send('dismissMenu')}
}
for(const event of ['pointerdown','wheel','scroll'])document.addEventListener(event,dismissFileMenu,{capture:true,passive:true})
document.addEventListener('keydown',e=>{if(e.key==='Escape')dismissFileMenu()})
