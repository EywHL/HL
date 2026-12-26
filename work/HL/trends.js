let range=60,freeze=0,cursor=null,pan=0,anchor=null,snapshot=null
const series={temp:['ct','gt','dt'],load:['cpu','gl','ram'],power:['cp','gp'],clock:['cc','gc'],voltage:['cv','gv']}
function dataLines(){
 const v=vals()
 return series[measure].map((k,i)=>v[k]&&({name:k[0]=='c'?'CPU':k[0]=='g'?'GPU':k=='dt'?'硬盘':'内存',color:shades[i],unit:units[v[k].type],points:hist[v[k].id]?.points||[]})).filter(Boolean)
}
function chartUI(){
 return '<div class="between wrap">'+row(list('span',[[15,'15 秒'],[60,'1 分钟'],[300,'5 分钟'],[900,'15 分钟'],[1800,'30 分钟'],[3600,'1 小时']],range,"setRange(+this.value)")+btn('−','zoomPlot(1)')+btn('+','zoomPlot(-1)')+btn(freeze?'继续':'暂停','holdPlot()').replace('<button','<button id="pausePlot"'))+'<small id="coverage"></small></div><div class="plot"><canvas id="graph"></canvas><div hidden id="hoverVal"></div></div><div id="legend"></div><small>悬停查看读数　滚轮缩放　暂停后拖动回看</small>'
}
function setRange(n){range=n;$('#span').value=n;cursor=null;graph()}
function zoomPlot(dir){let a=[15,60,300,900,1800,3600];setRange(a[Math.max(0,Math.min(5,a.indexOf(range)+dir))])}
function holdPlot(){
 if(!freeze){freeze=Date.now();snapshot=Object.fromEntries(Object.keys(series).map(k=>[k,seriesSnapshot(k)]))}
 else{freeze=0;pan=0;snapshot=null}
 $('#pausePlot').innerText=freeze?'继续':'暂停';graph()
}
function seriesSnapshot(k){let saved=measure;measure=k;let a=dataLines().map(l=>({...l,points:l.points.slice()}));measure=saved;return a}
let graphFrame=0
function queueGraph(){if(!graphFrame)graphFrame=requestAnimationFrame(()=>{graphFrame=0;graph()})}
function graph(){
 let g=$('#graph');if(!g)return
 let d=devicePixelRatio,w=g.clientWidth,h=g.clientHeight;if(w<60)return
 let end=(freeze||Date.now())-pan,start=end-range*1000,L=47,W=w-L-6,H=h-36
 let lines=(snapshot?.[measure]||dataLines()).map(l=>({...l,a:l.points.filter(p=>p[0]>=start&&p[0]<=end)})).filter(l=>l.a.length)
 let max=Math.max(['load','temp'].includes(measure)?100:1,...lines.map(l=>Math.max(...l.a.map(a=>a[1])))),x=t=>L+(t-start)*W/(range*1000),y=v=>9+H*(1-v/max)
 if(g.width!==Math.round(w*d))g.width=Math.round(w*d);if(g.height!==Math.round(h*d))g.height=Math.round(h*d);let c=g.getContext('2d');c.setTransform(d,0,0,d,0,0);c.clearRect(0,0,w,h);c.font='11px Segoe UI';c.fillStyle=css('--sub')
 const stamp=t=>new Date(t).toLocaleTimeString(localeCodes[languageIndex()],{hour12:false})
 for(let i=0;i<5;i++){let v=i*max/4;c.fillText(fmt(v,'',max<=5?2:0),0,y(v)+4);c.strokeStyle=getComputedStyle(document.body).getPropertyValue('--line');c.beginPath();c.moveTo(L,y(v));c.lineTo(w,y(v));c.stroke();if(i%2==0)c.fillText(stamp(start+i*range*250),L+(W-49)*i/4,h-4)}
 let pos=cursor==null?null:start+Math.max(0,Math.min(1,(cursor-L)/W))*range*1000,tip=[],n=0
 $('#legend').innerHTML=lines.map(l=>{
 let vals=l.a.map(p=>p[1]);n=Math.max(n,vals.length);c.strokeStyle=c.fillStyle=l.color;c.lineWidth=1.8;c.beginPath()
 l.a.forEach(([t,v],i)=>{if(!i||t-l.a[i-1][0]>Math.max(2600,period*2100))c.moveTo(x(t),y(v));else c.lineTo(x(t),y(v))});c.stroke()
 function dot(a){c.beginPath();c.arc(x(a[0]),y(a[1]),3,0,Math.PI*2);c.fill()}
 dot(l.a.at(-1))
 if(pos!=null&&pos>=l.a[0][0]-1200){let p=l.a.reduce((a,b)=>Math.abs(b[0]-pos)<Math.abs(a[0]-pos)?b:a);if(Math.abs(p[0]-pos)<Math.max(1500,period*1200)){dot(p);tip.push(stamp(p[0])+'　'+l.name+'　'+fmt(p[1],l.unit,3))}}
 let f=v=>fmt(v,'',max<5?3:1)
 return '<div class="legendLine"><b style="color:'+l.color+'">● '+l.name+' '+f(vals.at(-1))+' '+l.unit+'</b><span>最低 '+f(Math.min(...vals))+'</span><span>最高 '+f(Math.max(...vals))+'</span><span>平均 '+f(vals.reduce((a,b)=>a+b,0)/vals.length)+'</span></div>'
 }).join('')
 $('#coverage').innerText=(freeze?'已暂停 · ':'')+n+' 次采样'
 let pop=$('#hoverVal');pop.hidden=pos==null;if(pos!=null){c.fillStyle=css('--sub');c.fillRect(x(pos),9,1,H);pop.textContent=tip.join('\n')||'此时没有采样';pop.style.left=Math.min(w-192,Math.max(0,cursor+10))+'px'}
 g.onwheel=e=>{e.preventDefault();zoomPlot(Math.sign(e.deltaY))}
 g.onpointerdown=e=>{if(freeze){anchor=[e.offsetX,pan];g.setPointerCapture(e.pointerId)}}
 g.onpointerup=g.onlostpointercapture=()=>anchor=null
 g.onpointermove=e=>{cursor=e.offsetX;if(anchor)pan=Math.max(0,Math.min(3600000-range*1000,anchor[1]+(cursor-anchor[0])*range*1000/W));queueGraph()}
 g.onpointerleave=()=>{cursor=null;queueGraph()}
}
