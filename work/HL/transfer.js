const docGroups=[
 ['常用文档',[['docx','Word'],['xlsx','Excel'],['pptx','PowerPoint'],['pdf','PDF']]],
 ['OpenDocument',[['odt','ODT'],['ods','ODS'],['odp','ODP']]],
 ['文本与网页',[['md','Markdown'],['txt','纯文本'],['html','HTML'],['rtf','RTF']]],
 ['表格与数据',[['csv','CSV'],['tsv','TSV'],['json','JSON']]],
 ['图片',[['png','PNG'],['jpg','JPEG'],['tiff','TIFF'],['bmp','BMP'],['gif','GIF']]]
]
const formats=Object.fromEntries(docGroups.flatMap(x=>x[1]))
const photoFormat=t=>['png','jpg','tiff','bmp','gif'].includes(t)
const sourceType=f=>{
 const ext=f.name.split('.').pop().toLowerCase()
 return ({htm:'html',jpeg:'jpg',tif:'tiff'})[ext]||ext
}
let docTarget='',docBatch='merge',docOcr=false,docBusy=false,docFeedback=''
function docView(){
 let groups=docGroups.map(([name,arr],i)=>`<div class="formatGroup group${i}"><small>${name}</small>
 <div class="docTypes">${arr.map(([ext,label])=>`<button type="button" class="fmtBtn" data-fmt="${ext}" onclick="setFormat('${ext}')">
 <i aria-hidden="true"></i>${label}${label===ext.toUpperCase()?'':'<small>'+ext.toUpperCase()+'</small>'}</button>`).join('')}</div></div>`).join('')
 let source=panel('文档互转','<div id="dropHere"></div><div id="docList"></div>','<small>'+T('最多 80 个文件，每个 100 MB')+'</small>','docSource')
 let target=panel('输出格式','<input id="docType" type="hidden"><div id="formatGroups">'+groups+'</div>','','docFormats')
 let batch=field('多文件处理',list('docBatch',[['merge','按顺序合并'],['split','分别转换并打包为 ZIP']],docBatch,'docBatch=this.value;updateConversion()'))
 let ocr=field('图像内容',list('docRead',[['page','保留页面外观'],['text','提取文字 · OCR']],docOcr?'text':'page',`docOcr=this.value==='text';updateConversion()`))
 let actions=`<div id="docActions" class="panel"><div class="row wrap">
  <div class="grow"><b id="docSummary"></b><small id="docHelp"></small></div>
  <div id="docBatchField">${batch}</div><div id="docReadField">${ocr}</div>
  <button id="docGo" class="solid" onclick="convertDocs()">${T('开始转换')}</button>
  </div><div role="status" id="docState"></div></div>`
 return '<div class="stack transfer">'+source+target+actions+'</div>'
}
function queueDocs(files){
 if(docBusy)return
 let n=docQueue.length
 for(const file of files){
  if(!file.name.includes('.')||!Object.hasOwn(formats,sourceType(file))||file.size>100000000||docQueue.length>=80)continue
  docQueue.push(file)
 }
 if(docQueue.length-n!==files.length)toast('已跳过不支持的格式或过大的文件，单个上限 100 MB，最多 80 个')
 docFeedback=''
 displayDrop()
}
function changeQueue(i,step){
 if(docBusy)return
 if(i<0)docQueue=[]
 else{
  const file=docQueue.splice(i,1)[0]
  if(step)docQueue.splice(i+step,0,file)
 }
 docFeedback=''
 displayDrop()
}
function displayDrop(){
 let el=$('#dropHere');if(!el)return
 let accept=[...Object.keys(formats),'tif','htm','jpeg'].map(x=>'.'+x).join(',')
 el.innerHTML=`<div class="row wrap">
  <input id="docFiles" type="file" multiple hidden accept="${accept}" onchange="queueDocs(this.files);this.value=''">
  <button id="docPick" class="grow flat" onclick="$('#docFiles').click()">
   ${icon('M12 16V3m-5 5 5-5 5 5M4 14v6h16v-6',23)}
   <span>${T(docQueue.length?'添加文件':'拖入文档或图片')}<small>${T('按列表顺序转换，可追加多份文件')}</small></span>
  </button>
  ${docQueue.length?btn('清空','changeQueue(-1)','flat'):btn('添加文件',"$('#docFiles').click()")}
 </div>`
 const act=(i,step,glyph,name)=>`<button class="flat" title="${T(name)}" aria-label="${T(name)}" onclick="changeQueue(${i},${step})">${glyph}</button>`
 $('#docList').innerHTML=docQueue.map((f,i)=>row(`<small>${i+1}</small><bdi class="grow cut" title="${esc(f.name)}" translate="no">${esc(f.name)}</bdi><small>${bytes(f.size)}</small>${i?act(i,-1,'↑','上移'):''}${i+1<docQueue.length?act(i,1,'↓','下移'):''}${act(i,0,'×','移除')}`,'queued')).join('')
 el.ondragover=e=>{e.preventDefault();el.classList.add('hover')}
 el.ondragleave=el.ondrop=()=>el.classList.remove('hover')
 updateConversion()
}
function setFormat(value){
 if(docBusy||!Object.hasOwn(formats,value))return
 docTarget=value;docFeedback=''
 updateConversion()
 if(docQueue.length)$('#docActions').scrollIntoView({block:'nearest'})
}
function updateConversion(){
 if(!$('#docType'))return
 let sources=[...new Set(docQueue.map(sourceType))],n=docQueue.length
 let same=n===1?sources[0]:''
 if(docTarget===same)docTarget=''
 let v=docTarget
 $('#docType').value=v
 $$('.fmtBtn').forEach(b=>{
  let picked=b.dataset.fmt===v
  b.disabled=b.dataset.fmt===same
  b.classList.toggle('picked',picked)
  b.setAttribute('aria-pressed',String(picked))
 })
 let scans=sources.some(s=>s==='pdf'||photoFormat(s)),text=['md','txt','csv','tsv','rtf','html','json'].includes(v)
 $('#docBatchField').hidden=n<2
 $('#docReadField').hidden=!v||!scans||text||photoFormat(v)
 let help=text&&scans?'提取文字 · OCR':photoFormat(v)?'每页生成一张图片。多页自动打包为 ZIP。':'文档按内容重排，表格保留文本值。复杂排版、公式、宏和动画不保留。'
 let summary=n?sources.join(' + ').toUpperCase():''
 write('docSummary',(summary?summary+'  →  ':'')+(v?T(formats[v])+(formats[v]===v.toUpperCase()?'':'  (.'+v+')'):T('请选择输出格式')))
 write('docHelp',T(help))
 write('docState',docFeedback)
 write('docGo',T(docBusy?'正在转换':'开始转换')+(n?' · '+n:''))
 $('#docGo').disabled=!v||!n||docBusy
 for(let e of $$('.transfer .docSource,.transfer .docFormats,#docBatchField,#docReadField'))e.inert=docBusy
}
function convertDocs(){
 if(!docTarget||!docQueue.length||docBusy)return
 let v=docTarget,split=docQueue.length>1&&docBatch==='split',ocr=docOcr&&!$('#docReadField').hidden
 docFeedback=T('正在读取文件')+'…';docBusy=true;updateConversion()
 try{chrome.webview.postMessageWithAdditionalObjects({cmd:'dropDocs',v,ocr,split},docQueue)}
 catch{send('documents',v,{ocr,split});toast('当前 WebView 不支持拖入传输，请使用文件选择窗口')}
}
