const diskTone=['#49b6f1','#2486dc','#25b8ae','#9673e3']
const volumeSize=n=>n>=2**40?fmt(n/2**40,'TB',2):fmt(n/2**30,'GB',2)
const pctDisk=(used,total)=>total>0?Math.round(used/total*100):null
function diskGauge(value,label,color,cl='',sensor='',content=''){
 const progress=value==null?0:Math.max(0,Math.min(100,value))
 const mark=sensor?' data-sid="nvme'+sensor+'"':''
 return `<div class="driveGauge ${cl}" style="--meterColor:${color}">
  <svg viewBox="0 0 100 100" aria-hidden="true"><circle cx="50" cy="50" r="45"/><circle cx="50" cy="50" r="45" pathLength="100" stroke-dasharray="${progress} 100" transform="rotate(-90 50 50)"/></svg>
  <div><strong${mark}>${fmt(value,sensor?'°C':'%',0)}</strong><small>${label}</small>${content}</div></div>`
}
function storageRows(d){
 const disks=d.disks||[],letter=p=>String(p.DriveLetter||'').trim().toUpperCase(),taken=new Set()
 return disks.map((x,i)=>{
  const parts=(d.parts||[]).filter(p=>(p.DiskNumber??p.DiskIndex)==x.Index)
  const volumes=(d.volumes||[]).filter(v=>{
   let ch=v.root[0].toUpperCase()
   if(taken.has(ch)||!v.size||!parts.some(p=>letter(p)===ch))return false
   taken.add(ch);return true
  }).map(v=>({...v,used:Math.max(0,v.size-(v.totalFree??v.free))}))
  const state=health(x)
  const grade=state==='异常'?'异常':state==='正常'||state==='未报预警'?'正常':state.includes('警告')?'警告':'未知'
  return {x,parts,volumes,state,grade,tone:diskTone[i%diskTone.length]}
 })
}
function storageSummary(rows){
 const colors={'正常':'var(--goodDisk)','警告':'#e99721','异常':'#f16e78','未知':'var(--sub)'}
 const stats=['磁盘总数','正常','警告','异常']
 if(rows.some(d=>d.grade==='未知'))stats.push('未知')
 const bar=`<div class="panel diskTotals">${stats.map(n=>`<div><strong style="color:${colors[n]||'var(--skyDisk)'}">${n==='磁盘总数'?rows.length:rows.filter(d=>d.grade===n).length}</strong><small>${n}</small></div>`).join('')}</div>`
 const all=rows.flatMap(d=>d.volumes.map(v=>({...v,name:d.x.Model,tone:d.tone})))
 if(!all.length)return bar
 const sum=all.reduce((n,v)=>n+v.size,0),used=all.reduce((n,v)=>n+v.used,0)
 const gauge=diskGauge(pctDisk(used,sum),'已用 '+volumeSize(used),'var(--skyDisk)','diskBig','','<small>容量 '+volumeSize(sum)+'</small>')
 return bar+'<div class="panel usageSummary">'+gauge+'<div><h2>各分区容量占用</h2>'+all.map(v=>{
  let pct=pctDisk(v.used,v.size)
  return `<div class="usageLine"><b class="cut" title="${esc(v.name)}">${esc(v.root.slice(0,2))} · ${esc(v.name)}</b><div class="driveBar"><i style="width:${pct}%;background:${v.tone}"></i></div><div><strong style="color:${v.tone}">${pct}%</strong><small>${volumeSize(v.used)} / ${volumeSize(v.size)}</small></div></div>`
 }).join('')+'</div></div>'
}
function storageCard({x,parts,volumes,state,grade,tone}){
 const s=x.smart,ok=grade==='正常',color=ok?'var(--goodDisk)':grade==='未知'?'var(--sub)':grade==='异常'?'#f16e78':'#e99721'
 const life=s?.used==null?null:Math.max(0,100-s.used)
 const temp=s?.temp
 const tags=[bus(x),({4:'SSD',3:'HDD'})[x.info?.MediaType],parts.some(p=>p.GptType)?'GPT':'',x.InterfaceType,volumes.some(v=>v.system)?'系统盘':'']
 const heading=diskGauge(life,'寿命估计',color)+'<div class="grow"><h2>'+esc(x.Model)+'</h2><small>磁盘 '+x.Index+' · '+size(x.Size)+'</small>'+row('<span class="diskStatus" style="color:'+color+'">'+esc(state)+'</span>'+[...new Set(tags.filter(Boolean))].map(t=>tag(t)).join(''),'wrap')+'</div>'+diskGauge(temp,'温度','var(--green)','diskTemp',String(x.Index))
 const volumesUI=volumes.map(v=>{
  const pct=pctDisk(v.used,v.size)
  return `<div class="volumeInfo">${diskGauge(pct,'',tone,'diskMini')}<div class="grow"><b>${esc(v.root.slice(0,2))}　${esc(v.format)}</b><small>${volumeSize(v.used)} / ${volumeSize(v.size)}</small></div><span>可用 ${volumeSize(v.free)}</span></div>`
 }).join('')
 const stat=(label,text)=>'<div><small>'+label+'</small><b>'+text+'</b></div>'
 const io=key=>'<div class="diskIO"><span>'+T(key==='readTB'?'累计读取':'累计写入')+' '+fmt(s[key],'TB',2)+'</span><div class="driveBar"><i style="width:'+100*s[key]/Math.max(.001,s.readTB,s.writeTB)+'%;background:'+(key==='readTB'?'var(--skyDisk)':tone)+'"></i></div></div>'
 const metrics=s?'<div class="diskStats">'+stat('通电时间',s.hours.toLocaleString()+' '+T('小时'))+stat('通电次数',s.cycles.toLocaleString())+'<div>'+io('readTB')+io('writeTB')+'</div>'+stat('运行状态','<span style="color:'+color+'">'+state+'</span>')+'</div>':''
 const attrs=kv({'固件版本':x.FirmwareRevision,'逻辑 / 物理扇区':fmt(x.info?.LogicalSectorSize??x.BytesPerSector,'B')+' / '+fmt(x.info?.PhysicalSectorSize,'B')})+(s?kv({'关键警告':'0x'+s.warning.toString(16),'已用寿命':s.used+'%','备用空间 / 阈值':s.spare+'% / '+s.threshold+'%','累计读取':s.readTB+' TB','累计写入':s.writeTB+' TB','通电时间':s.hours+' 小时','通电次数':s.cycles,'异常关机':s.unsafe,'介质与数据错误':s.errors,'错误日志条目':s.logs}):'')
 return '<section class="panel driveCard"><div class="driveHead">'+heading+'</div>'+volumesUI+metrics+
  '<details><summary>'+(s?'NVMe SMART · ':'')+'查看全部属性</summary>'+attrs+'</details>'+
  '<div class="summary">4 KB 对齐 · 按分区起始偏移判断 '+hint('4 KB 对齐')+'</div>'+parts.map(partitionLine).join('')+'</section>'
}
function storagePage(){
 const disks=storageRows(drv)
 const ata=(drv.ata||[]).map(x=>panel('ATA SMART · '+esc(x.name),table('属性 ID|当前|最差|原始值',x.attrs.map(a=>[a.id,a.value,a.worst,a.raw])))).join('')
 return '<div class="stack storageBoard">'+(disks.length?storageSummary(disks)+disks.map(storageCard).join(''):tip('正读取存储设备，请稍候。'))+ata+tip('寿命估计根据设备上报的已用百分比计算。健康状态和错误日志计数不能单独预测故障。')+'</div>'
}
