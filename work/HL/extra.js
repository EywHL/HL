let recentHz=[],sub='path',paused=false,points=[],gaps=[],lastRaw=0,peakHz=0,sampleCount=0,currentHz=0,browserTimes=[],rawMode='',lastPointer=0,buttons=[0,0,0,0,0],wheel=[0,0],pressTimes=[],intervals=[],previous=[],began=0,endAt=0,limitSec=10,clicks=0,hit=0,peakCps=0,aimPoint=[.5,.5],trackDpi=false,dist=0,net=0,cm=10,repaint=0,mouseFull=false
const isMouse=()=>page=='input'&&areas.input=='mouse'
const isKeys=()=>page=='input'&&areas.input=='keys'
const stat=(n,id,v='0')=>'<div class="stat"><small>'+n+'</small><strong id="'+id+'">'+v+'</strong></div>'
function write(id,s){let x=document.getElementById(id);if(x&&x.textContent!=String(s))x.textContent=s}
function inputView(){
 if(isKeys())return keyboardView()
 if(!isMouse())return screenView()
 let play=sub=='click'||sub=='aim'
 let top='<div class="between wrap">'+tabs([['path','轨迹测试'],['aim','瞄准测试'],['click','点击测试'],['dpi','DPI / Hz'],['button','按键与滚轮']],sub,'mouseTab')+row(btn(paused?'继续　Space':'暂停　Space','pauseMouse()')+btn('清空　C','resetMouse()')+btn(mouseFull?'退出全屏':'全屏 ↗','expandMouse()'))+'</div>'
 let metrics=row(stat('当前回报率 · Hz','hz')+stat('峰值 · Hz','peakHz')+stat('采样点','samples')+stat('最近间隔 · ms','latest')+stat('最大间隔 · ms','maxGap')+stat('频率波动 · %','jitter'),'statrow wrap')
 let action=row(tag('持续移动鼠标')+'<small id="source">正在监听设备</small>'+btn('保存结果','savePoll()','flat'),'wrap')
 let graph=panel('采样间隔分布','<canvas class="chart" id="distribution"></canvas>'+row(stat('平均间隔 · ms','average')+stat('标准差 · ms','sd'),'statrow')+'<p>波动为最近 60 个非空采样窗的变异系数。间隔分布保留 4,096 项，排除超过 500 ms 的停顿。请持续匀速画圈。</p>',list('range',[[2,'0 – 2 ms'],[8,'0 – 8 ms'],[16,'0 – 16 ms'],[32,'0 – 32 ms']],16,'redraw()'))
 let path='<div id="arena"><canvas id="trace"></canvas><span id="moveTip">在这里持续画圈，观察轨迹与采样率</span></div>'
 if(play){
 let aiming=sub=='aim'
 let box=panel(aiming?'瞄准挑战':'连点挑战','<div class="between"><small>'+(aiming?'点击圆心开始，记录命中率':'首次按下开始，统计左右键')+'</small><b id="leftTime">'+limitSec+'.0 s</b></div><div class="track"><i id="elapsed"></i></div><div id="play" onmousedown="pressPlay(event)">'+(aiming?'<b id="target"></b>':'<strong id="clicks">0</strong><span>点击此处</span>')+'</div>'+row(stat(aiming?'总点击':'平均 CPS','cps')+stat(aiming?'命中':'峰值 CPS','peak')+stat(aiming?'命中率':'疑似连击','miss'),'statrow')+'<canvas id="timeline" class="chart"></canvas>',row(list('duration',[5,10,15,30,60].map(n=>[n,n+' 秒']),limitSec,"limitSec=num('duration');resetMouse()")+btn('再测一次','resetMouse()','solid')))
 return stack(top+grid(box+panel('同键点击间隔','<canvas class="chart" id="clickChart"></canvas>'+row(stat('最短间隔 · ms','minimum')+stat('中位数 · ms','median'),'statrow')+'<div class="summary">异常样本</div><div id="odd"></div><p>小于 10 ms 的同键间隔会被标记。短间隔也可能来自正常的快速点击，不能单凭结果判定微动故障。</p>'),'stretch'))
 }
 if(sub=='button')return stack(top+panel('鼠标按键检测','<div id="zone" onmousedown="buttonEvent(event)" onwheel="wheelEvent(event)">'+['左键','中键','右键','后退','前进'].map((k,i)=>stat(k,'mb'+i)).join('')+stat('滚轮上','wu')+stat('滚轮下','wd')+'</div><p>在测试区按住或松开按键，观察高亮与次数。滚轮显示收到的滚动事件数。侧键是否可用取决于驱动映射。</p>'))
 if(sub=='dpi')path=panel('DPI 估算',row('实际距离'+list('cm',[2.54,5,10,15,20,25.4].map(x=>[x,x+' cm']),cm,"cm=num('cm')")+btn(trackDpi?'结束测量':'开始测量','dpiToggle()','solid'),'wrap')+'<p>将鼠标对齐尺子，按 D 开始，水平平移所选距离后停住，再按 D 结束。只使用原始输入的累计水平位移。</p>'+row(stat('净位移 · counts','counts')+stat('估算 DPI','dpiValue','—'),'statrow')+'<div class="summary">持续画圈可测试回报率。窗口事件估值可能低于硬件回报率。</div>')
 return stack(top+panel('鼠标采样',metrics,action)+grid(path+graph,'wide stretch'))
}
function mouseTab(t){sub=t;resetMouse()}
function mountInput(){
 if(!isMouse())return
 let m=$('main');m.oncontextmenu=e=>e.preventDefault();m.onauxclick=e=>e.preventDefault()
 send('raw',paused?'off':'on')
 redraw();updateMouse();if(sub=='button')showButtons()
}
function leaveInput(){
 $('main').oncontextmenu=$('main').onauxclick=null
 if(isMouse()){send('raw','off');began=0;trackDpi=false;paused=false;if(mouseFull)expandMouse(false)}
 pressed.clear()
}
function expandMouse(change=true){mouseFull=!mouseFull;document.body.classList.toggle('hideUI',mouseFull);send('full',mouseFull?'on':'off');if(change)render()}
function resetMouse(){
 points=[];gaps=[];recentHz=[];browserTimes=[];sampleCount=peakHz=lastRaw=currentHz=lastPointer=began=endAt=clicks=hit=peakCps=net=dist=0;pressTimes=[];intervals=[];previous=[];buttons.fill(0);wheel.fill(0);rawMode='';paused=trackDpi=false;aimPoint=[.5,.5];render()
}
function pauseMouse(){
 if(began&&!endAt){endAt=performance.now();completePlay(false)}
 paused=!paused;trackDpi=false;lastPointer=lastRaw=0;browserTimes=[];render()
}
function acceptSample(n,hz,a,label){
 if(label!=rawMode){gaps=[];recentHz=[];peakHz=sampleCount=0;rawMode=label}
 if(n>0){sampleCount+=n;currentHz=hz;recentHz.push(hz);if(recentHz.length>60)recentHz.shift();peakHz=Math.max(peakHz,hz);gaps=gaps.concat(a).slice(-4096);updateMouse();redraw()}
}
function mouseRate(d){
 if(!isMouse()||paused)return
 if(d.native&&d.count){
  lastRaw=performance.now();browserTimes=[]
  if(trackDpi){net+=d.dx;dist+=d.travel}
  acceptSample(d.count,d.hz,d.gaps,'Windows 原始输入')
 }
}
function updateMouse(){
 let mean=recentHz.reduce((x,y)=>x+y,0)/(recentHz.length||1),cv=mean>0?100*Math.sqrt(recentHz.reduce((s,x)=>s+(x-mean)**2,0)/recentHz.length)/mean:0;write('jitter',recentHz.length>=3?cv.toFixed(1):'采样中');let avg=gaps.reduce((a,b)=>a+b,0)/(gaps.length||1),dev=Math.sqrt(gaps.reduce((s,x)=>s+(x-avg)**2,0)/(gaps.length||1))
 for(let [id,v] of Object.entries({hz:currentHz,peakHz,samples:sampleCount,latest:(gaps.at(-1)||0).toFixed(3),maxGap:Math.max(0,...gaps).toFixed(2),average:avg.toFixed(3),sd:dev.toFixed(3),counts:Math.abs(net),dpiValue:net?Math.round(Math.abs(net)*2.54/cm):'—',source:paused?'已暂停':rawMode||'移动鼠标开始采样'}))write(id,v)
}
function savePoll(){if(!sampleCount)return toast('请先持续移动鼠标');record('poll',rawMode+' · '+currentHz+' Hz · 峰值 '+peakHz+' Hz · '+sampleCount+' 个采样点');toast('已保存至外设记录')}
function dpiToggle(){
 if(paused)return
 if(!trackDpi){net=dist=0;trackDpi=true;send('raw','on');toast('开始水平平移，按 D 停止')}
 else{trackDpi=false;if(!net)toast('未收到原始位移，请使用物理鼠标水平移动');else{record('dpi',Math.round(Math.abs(net)*2.54/cm)+' DPI · '+net+' counts · '+cm+' cm');toast(dist>Math.abs(net)*1.08?'存在反向位移，建议重新测量':'已保存 DPI 估算')}}
 render()
}
let lastFallback=performance.now()
setInterval(()=>{
 let t=performance.now(),span=t-lastFallback;lastFallback=t
 if(!isMouse()||paused)return
 if(browserTimes.length&&(!lastRaw||t-lastRaw>400)){
  let stamps=browserTimes,a=[];for(let x of stamps){let dt=x-lastPointer;if(lastPointer&&dt>0&&dt<=500)a.push(dt);lastPointer=x}
  acceptSample(stamps.length,Math.round(stamps.length*1000/span),a,'窗口事件估算')
 }
 browserTimes=[]
},300)
function movement(e){
 if(!isMouse()||paused||e.pointerType!='mouse')return
 let events=e.getCoalescedEvents?.();if(!events?.length)events=[e]
 let pad=$('#trace'),r=pad?.getBoundingClientRect()
 for(let p of events){
  browserTimes.push(p.timeStamp)
  if(r&&p.clientX>=r.left&&p.clientX<r.right&&p.clientY>=r.top&&p.clientY<r.bottom)points.push([p.clientX-r.left,p.clientY-r.top,p.timeStamp])
 }
 if(points.length>2600)points=points.slice(-2300)
 if(pad&&!repaint)repaint=requestAnimationFrame(()=>{repaint=0;drawPath()})
}
document.addEventListener('pointermove',movement,{passive:true})
function ctx(id){
 let el=document.getElementById(id);if(!el)return []
 let w=el.clientWidth,h=el.clientHeight,d=devicePixelRatio
 if(!w||!h)return []
 if(el.width!=Math.round(w*d)||el.height!=Math.round(h*d)){el.width=w*d;el.height=h*d}
 let c=el.getContext('2d');c.setTransform(d,0,0,d,0,0);c.clearRect(0,0,w,h);return [c,w,h]
}
function drawPath(){
 let [c,w,h]=ctx('trace');if(!c)return
 $('#moveTip').hidden=!!points.length
 let color=css('--accent')
 c.strokeStyle=color;c.fillStyle=color;c.lineWidth=1.4;c.globalAlpha=.4;c.beginPath()
 for(let [i,[x,y,t]] of points.entries()){if(!i||t-points[i-1][2]>75)c.moveTo(x,y);else c.lineTo(x,y)}c.stroke()
 for(let i=0;i<points.length;i++){let [x,y]=points[i];c.globalAlpha=.14+.86*i/points.length;c.beginPath();c.arc(x,y,1.9,0,Math.PI*2);c.fill()}
}
function distribution(id,a,max){
 let [c,w,h]=ctx(id);if(!c)return
 let n=32,bins=Array(n+1).fill(0);a.forEach(x=>bins[Math.min(n,Math.floor(x/max*n))]++)
 let peak=Math.max(1,...bins),dx=(w-32)/(n+1)
 c.fillStyle=css('--sub');c.font='11px Segoe UI'
 for(let i=0;i<=4;i++){let y=14+(h-40)*i/4;c.fillText(Math.round(peak*(4-i)/4),0,y+3);c.fillRect(29+i*8*dx,h-23,1,3);c.fillText((i==4?'≥':'')+max*i/4,26+i*8*dx-(i==4?12:0),h-5);c.fillStyle=css('--line');c.fillRect(28,y,w-28,1);c.fillStyle=css('--sub')}
 bins.forEach((v,i)=>{let l=v*(h-40)/peak;c.fillStyle=id=='clickChart'&&i*max/n<10?'#fc858e':css('--accent');c.fillRect(29+i*dx,h-26-l,Math.max(1,dx-2),l)})
}
function redraw(){if(isMouse()){drawPath();if($('#range'))distribution('distribution',gaps,num('range'));drawClicks()}if($('#motion'))motionResize=true}
function showButtons(){buttons.forEach((n,i)=>write('mb'+i,n));write('wu',wheel[0]);write('wd',wheel[1])}
function wheelEvent(e){e.preventDefault();if(paused)return;wheel[e.deltaY<0?0:1]++;showButtons()}
document.addEventListener('mousedown',e=>{if(isMouse()&&e.button>=3)e.preventDefault()})
function pressPlay(e){
 e.preventDefault();if(paused||endAt||e.button>2)return
 let now=performance.now(),target=e.target.id=='target'
 if(!began){if(sub=='aim'&&!target)return;began=now}
 if(now-began>=limitSec*1000)return
 clicks++;pressTimes.push([now-began,e.button])
 if(previous[e.button])intervals.push(now-previous[e.button]);previous[e.button]=now
 if(target){hit++;aimPoint=[.1+.8*Math.random(),.14+.72*Math.random()];$('#target').style.left=aimPoint[0]*100+'%';$('#target').style.top=aimPoint[1]*100+'%'}
 peakCps=Math.max(peakCps,pressTimes.filter(x=>now-began-x[0]<1000).length);drawClicks()
}
function drawClicks(){
 let [c,w,h]=ctx('timeline');if(!c)return
 let aim=sub=='aim',elapsed=began?Math.min(limitSec,((endAt||performance.now())-began)/1000):0
 let odd=intervals.filter(t=>t<10),ordered=[...intervals].sort((a,b)=>a-b)
 write('clicks',clicks);write('cps',aim?clicks:(clicks/Math.max(1,elapsed)).toFixed(1));write('peak',aim?hit:peakCps);write('miss',aim?Math.round(hit*100/(clicks||1))+'%':odd.length)
 write('leftTime',(limitSec-elapsed).toFixed(1)+' s');$('#elapsed').style.width=elapsed/limitSec*100+'%'
 write('minimum',ordered[0]?.toFixed(2)||'—');write('median',ordered[Math.floor(ordered.length/2)]?.toFixed(2)||'—');write('odd',odd.slice(-10).map(t=>t.toFixed(2)+' ms').join(' · ')||'未发现小于 10 ms 的间隔')
 distribution('clickChart',intervals,256)
 for(let i=0;i<3;i++){c.fillStyle=css('--sub');c.fillText(languageIndex()?['L','M','R'][i]:['左键','中键','右键'][i],0,17+i*22);c.fillStyle=css('--line');c.fillRect(34,14+i*22,w-34,1)}
 c.fillStyle=css('--accent');for(let [t,k] of pressTimes)c.fillRect(34+(w-35)*t/(limitSec*1000),7+k*22,2,14)
}
function completePlay(ok){
 let t=ok?limitSec:Math.max(.01,(endAt-began)/1000);drawClicks()
 record(sub=='aim'?'aim':'cps',t.toFixed(1)+' 秒 · '+clicks+' 次 · '+(sub=='aim'?hit+' 命中 · '+Math.round(hit*100/(clicks||1))+'%':(clicks/t).toFixed(2)+' CPS · 峰值 '+peakCps+' · 疑似连击 '+intervals.filter(t=>t<10).length),ok);toast(ok?'挑战结束，已保存成绩':'挑战已中断')
}
setInterval(()=>{if(isMouse()&&began&&!endAt){if(performance.now()-began>=limitSec*1000){endAt=began+limitSec*1000;completePlay(true)}else drawClicks()}},90)

let pressed=new Set(),seen=new Set(),maxKeys=0,keyCount=0
function keyboardView(){
 let pairs=Object.entries(prefs.keys||{})
 return stack(panel('键盘检测',row(stat('当前按下','downKeys',pressed.size)+stat('同时按下峰值','roll',maxKeys)+stat('已测键位','seen',seen.size)+stat('累计按下','number',keyCount),'statrow')+'<div class="space" id="lastKey">在当前页面按下按键，观察高亮和组合键冲突。</div>'+keys()+'<p>只在此页接收按键，不保存输入内容。系统、输入法或快捷键占用可能使个别按键无法显示。</p>',row(list('kbPick',keyLayouts,appTheme.keyLayout||'100',"this.blur();setting('keyLayout',this.value)")+btn('保存统计','saveKeys()')+btn('清空','resetKeys()'),'wrap'))+
 panel('系统键位映射','<p>'+esc(prefs.mapping||'')+'</p>'+row(list('fromKey',pairs,58)+' → '+list('toKey',pairs,1)+btn('应用映射','mapKeys(false)','solid')+btn('移除映射','mapKeys(true)'),'wrap')+'<p>修改 Windows 扫描码映射，需要管理员确认并在重启后生效。仅支持一组映射，不覆盖复杂配置。</p>'))
}
function mapKeys(remove){let a=num('fromKey'),b=num('toKey');if(!remove&&a==b)return toast('请选择不同的按键');send('map',null,remove?{a:0,b:0}:{a,b})}
function resetKeys(){pressed.clear();seen.clear();maxKeys=keyCount=0;render()}
function saveKeys(){record('keyboard',seen.size+' 个键位 · 累计 '+keyCount+' 次 · 同时按下峰值 '+maxKeys);toast('已保存统计')}
function keyEvent(e){
 let down=e.type=='keydown'
 if($('dialog').open)return
 if(!$('#full').hidden){if(down&&e.code=='Escape')closeFull();else if(down&&e.code.startsWith('Arrow'))stepColor(e.code=='ArrowLeft'?-1:1);return}
 if(isMouse()&&e.code=='Escape'&&mouseFull&&down){expandMouse();return}
 if(e.target.closest?.('input,textarea')&&!isKeys())return
 if(isMouse()&&['Space','KeyC','KeyD'].includes(e.code)){
  e.preventDefault();if(!down||e.repeat)return
  if(e.code=='Space')pauseMouse();else if(e.code=='KeyC')resetMouse();else if(sub=='dpi')dpiToggle()
 }
 if(!isKeys()||e.target.closest?.('select,input'))return
 e.preventDefault()
 let code=e.key==='Shift'&&e.location===2?'ShiftRight':e.key==='Shift'&&e.location===1?'ShiftLeft':e.code
 if(!e.repeat)showKey(code,down)
}
function showKey(code,down){
 if(down){if(pressed.has(code))return;pressed.add(code);seen.add(code);keyCount++;maxKeys=Math.max(maxKeys,pressed.size)}else if(!pressed.delete(code))return
 let el=$$('.key').find(k=>k.dataset.code==code)
 el?.classList.toggle('pressed',down);el?.classList.add('seen')
 write('lastKey',(down?'按下　':'松开　')+code+'　　'+[...pressed].join(' + '))
 write('downKeys',pressed.size);write('seen',seen.size);write('number',keyCount);write('roll',maxKeys)
}
document.addEventListener('keydown',keyEvent);document.addEventListener('keyup',keyEvent)
window.addEventListener('blur',()=>{pressed.clear();$$('.pressed,.held').forEach(x=>x.classList.remove('pressed','held'));write('downKeys',0)})
const refs=[[[.64,.33],[.30,.60],[.15,.06]],[[.68,.32],[.265,.69],[.15,.06]],[[.64,.33],[.21,.71],[.15,.06]]]
function gamut(d){
 let rgb=[d.xy.slice(0,2),d.xy.slice(2,4),d.xy.slice(4,6)]
 if(area(rgb)<.01)return ''
 const poly=p=>p.map(([x,y])=>(x*300+12)+','+(255-y*300)).join(' ')
 let svg='<svg class="gamut" viewBox="0 0 265 265"><defs><linearGradient id="rg"><stop stop-color="#757aff"/><stop offset=".44" stop-color="#35efa5"/><stop offset="1" stop-color="#fc666b"/></linearGradient></defs>'+refs.map((r,i)=>'<polygon points="'+poly(r)+'" stroke="'+shades[i]+'" stroke-dasharray="4 4" fill="none"/>').join('')+'<polygon points="'+poly(rgb)+'" fill="url(#rg)" fill-opacity=".33" stroke="currentColor" stroke-width="2"/></svg>'
 return panel('显示器 · '+esc(d.name),'<div class="gamutBox">'+svg+'<div class="grow">'+['sRGB','Display P3','Adobe RGB'].map((s,i)=>'<div class="between space"><b style="color:'+shades[i]+'">'+s+'</b><b>'+fmt(coverage(rgb,refs[i]),'%')+'</b></div>').join('')+'</div></div>'+detail({'面板尺寸':d.width&&d.height?d.width+' × '+d.height+' cm':null,'原色色度':rgb.map((p,i)=>'RGB'[i]+' '+p.map(n=>n.toFixed(3)).join(', ')).join('　')})+'<p>实线为 EDID 声明的三原色。按 CIE 1931 xy 面积估算覆盖率，不能替代校色仪实测。</p>')
}
function screenView(){
 return stack(panel('屏幕测试',row([['wcg','广色域对照'],['solid','纯色坏点'],['gradient','色阶渐变'],['gray','灰阶与黑位'],['grid','锐度网格'],['uniform','均匀性'],['local','局部调光']].map(([v,t])=>btn(t,"startScreen('"+v+"')",v=='wcg'?'solid':'')).join(''),'wrap')+'<p>在需要测试的显示器上打开。纯色模式用方向键切换颜色，单击或 Esc 退出。色彩管理、HDR 和驱动会影响目视结果。</p>')+
 panel('UFO 动态清晰度',row(list('speed',[240,480,960,1440,1920,2880].map(n=>[n,n+' px/s']),960)+list('tracks',choices(5).map(i=>[i,i+' 条轨道']),3)+list('sky',[['stars','星空'],['black','纯黑'],['gray','中灰'],['white','白色'],['ghost','拖影色块']],'stars')+list('zoom',[[1,'原始像素'],[2,'2 倍'],[3,'3 倍']],1)+list('textColor',[['auto','自动文字色'],['#fff','白字'],['#000','黑字'],['#ffe656','黄字']],'auto')+btn('全屏运行',"startScreen('ufo')",'solid'),'wrap')+'<p>每行以不同帧率匀速移动，跟随飞碟比较拖影、运动清晰度和跳帧。运行至少 3 秒后退出会保存实际绘制帧率。</p>')+
 grid((spec.edid||[]).map(gamut).join('')))
}
let motionResize=false,motionId=0,screenType='',colorIndex=0,frames=0,sumTime=0
function closeFull(){
 if(screenType=='ufo'&&sumTime>=3000){record('refresh',fmt(frames*1000/sumTime,'fps')+' · '+num('speed')+' px/s · '+num('tracks')+' 条轨道')}
 screenType='';cancelAnimationFrame(motionId);$('#full').replaceChildren();$('#full').hidden=true;send('full','off')
}
function stepColor(n){if(screenType=='solid'){colorIndex=(colorIndex+n+8)%8;motionResize=true}}
function startScreen(k){
 if(active)return toast('请先结束当前测试')
 let box=$('#full');box.hidden=false;box.innerHTML='<canvas style="width:100%;height:100%;display:block" id="motion"></canvas>';box.onclick=closeFull;send('full','on')
 screenType=k;colorIndex=frames=sumTime=0;motionResize=true
 let el=$('#motion'),c=el.getContext('2d',{colorSpace:k=='wcg'?'display-p3':'srgb'}),start=0,last=0,rate=60,windowStart=0,batch=0,w,h,d,sky=$('#sky').value,speed=num('speed'),tracks=num('tracks'),scale=num('zoom'),tc=$('#textColor').value,stars=[]
 function rect(x,y,u,v,color){c.fillStyle=color;c.fillRect(x,y,u,v)}
 function disk(x,y,a,b,color){c.beginPath();c.ellipse(x,y,a,b,0,0,Math.PI*2);c.fillStyle=color;c.fill()}
 function text(x,y,t,color='#fff'){c.fillStyle=color;c.fillText(T(t),x,y)}
 function paint(t){
  if(!screenType)return
  const dirty=motionResize;motionResize=false
  if(dirty){d=devicePixelRatio;w=el.width=Math.round(el.clientWidth*d);h=el.height=Math.round(el.clientHeight*d);stars=Array.from({length:Math.floor(w*h/1650)},()=>[Math.random()*w,Math.random()*h,Math.random()*2+.3]);c.font='600 '+Math.max(14,16*d)+'px Segoe UI, Microsoft YaHei'}
  if(!start){start=last=windowStart=t}
  if(k=='ufo'||k=='local'){
   if(t>last){frames++;batch++}last=t;sumTime=t-start
   if(t-windowStart>=750){rate=batch*1000/(t-windowStart);batch=0;windowStart=t}
   rect(0,0,w,h,({gray:'#888',white:'#fff'})[sky]&&k=='ufo'?({gray:'#888',white:'#fff'})[sky]:'#000')
   if(k=='local'){rect((t*.49)%(w+90)-90,h*.5+Math.sin(t*.002)*h*.32,90,90,'white')}
   else{
    if(sky=='stars')for(let [x,y,r] of stars)rect(x,y,r,r,'#d6e2ff')
    let ink=tc=='auto'?(sky=='white'?'#111':'#fff'):tc
    for(let i=0;i<tracks;i++){
     let fps=rate/(1<<i),tm=i==0?sumTime:sumTime-(sumTime%(1000/fps)),s=Math.min(scale,h/tracks/90),x=(tm*speed/1000+120*s)%(w+112*s)-56*s,y=h*(i+.5)/tracks
     if(sky=='ghost')rect(0,h*i/tracks,w,h/tracks,['#275762','#52a089','#93bda7','#222','#666'][i])
     rect(0,i*h/tracks,w,2,'#445865')
     c.save();c.translate(Math.round(x),Math.round(y));c.scale(s,s)
     disk(0,0,42,14,'#141126');disk(0,-8,23,20,'#f7faff');disk(0,-8,19,17,'#53cfe6');disk(-4,-14,7,4,'#c7ffff')
     disk(0,2,48,13,'#ff7337');disk(0,2,43,8,'#2c213e')
     for(let n=-3;n<=3;n++)disk(n*11,2,3.4,3.4,n%2?'#fff6a6':'#f4bb43')
     c.restore();text(24*d,y-30*d,sumTime>=750?fmt(fps,'fps'):'同步中',ink)
    }
    if(sumTime>=750)text(24*d,h-21*d,fmt(rate,'fps')+'    /    '+speed+' px/s    /    '+fmt(speed/rate,'px/帧',2)+'    /    Esc 退出',ink)
   }
  }else if(dirty){
   if(k=='solid')rect(0,0,w,h,['#fff','#000','#f00','#0f0','#00f','#0ff','#f0f','#ff0'][colorIndex])
   if(k=='uniform')rect(0,0,w,h,'#808080')
   if(k=='grid'){rect(0,0,w,h,'#fff');for(let x=0;x<w/2;x+=2)rect(x,0,1,h,'#000');for(let y=0;y<h;y+=2)rect(w/2,y,w/2,1,'#000')}
   if(k=='gradient')for(let [i,v] of ['white','red','lime','blue'].entries()){let g=c.createLinearGradient(0,0,w,0);g.addColorStop(0,'black');g.addColorStop(1,v);rect(0,i*h/4,w,h/4,g)}
   if(k=='gray')for(let n=0;n<32;n++)for(let j=0;j<3;j++){let a=[n,Math.round(255*n/31),224+n][j];rect(w*n/32,j*h/3,w/32+1,h/3+1,'rgb('+[a,a,a].join(',')+')')}
   if(k=='wcg'){
    rect(0,0,w,h,'#18191d');text(.06*w,h*.1,'上排 sRGB　 /　 下排 Display P3　 ·　 对比同列色块的饱和度')
    for(let [i,val] of [[1,0,0],[1,.35,0],[.7,1,0],[0,1,0],[0,1,.65],[0,.45,1],[.85,0,1]].entries())for(let j=0;j<2;j++)rect(w*(.06+i*.127),h*(.18+.32*j),.122*w,h*.32,'color('+(j?'display-p3':'srgb')+' '+val.join(' ')+')')
    text(.06*w,h*.91,(c.getContextAttributes?.().colorSpace=='display-p3'?'P3 画布':'系统回退到 sRGB')+'　·　色块相同也可能是系统色彩转换所致　·　Esc 退出')
   }
  }
  motionId=requestAnimationFrame(paint)
 }
 motionId=requestAnimationFrame(paint)
}
async function runVRAM(){
 if(active)return
 const mb=num('vsz'),arr=new Uint32Array(1024*1024),out=new Uint32Array(arr.length)
 let gl=document.createElement('canvas').getContext('webgl2',{powerPreference:'high-performance',failIfMajorPerformanceCaveat:true})
 if(!gl)return toast('无法建立硬件图形上下文')
 let fb=gl.createFramebuffer(),textures=[],ok=false,result='',bad=0
 gl.bindFramebuffer(gl.FRAMEBUFFER,fb);vrStop=false;setRunning('vram')
 try{
  for(let step=0;step<mb/2;step++){
   await new Promise(f=>setTimeout(f,8))
   if(vrStop||gl.isContextLost())throw Error(vrStop?'已停止':'图形设备不可用')
   const i=step%(mb/4),seed=Math.imul(i+1,4279741)
   for(let k=0;k<arr.length;k++)arr[k]=Math.imul(k+seed,2654435761)^(k>>>10)
   if(step<mb/4){
    let tex=gl.createTexture();textures.push(tex);gl.bindTexture(gl.TEXTURE_2D,tex);gl.texStorage2D(gl.TEXTURE_2D,1,gl.RGBA8,1024,1024);gl.texSubImage2D(gl.TEXTURE_2D,0,0,0,1024,1024,gl.RGBA,gl.UNSIGNED_BYTE,new Uint8Array(arr.buffer))
   }else{
    gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,textures[i],0)
    gl.readPixels(0,0,1024,1024,gl.RGBA,gl.UNSIGNED_BYTE,new Uint8Array(out.buffer))
    for(let k=0;k<arr.length;k++)if(out[k]!=arr[k])bad++
   }
   if(gl.getError()!=gl.NO_ERROR)throw Error('图形内存分配或读回失败，尝试减小容量')
   progress((step+1)*2/mb,(step<mb/4?'写入 ':'校验 ')+(i+1)*4+' / '+mb+' MB · 错误 '+bad)
  }
  result=mb+' MB · 读回不一致 '+bad+' 个 32 位字';ok=bad==0
 }catch(e){result=e.message}finally{gl.deleteFramebuffer(fb);textures.forEach(t=>gl.deleteTexture(t));gl.getExtension('WEBGL_lose_context')?.loseContext();finish({mode:'vram',value:result,ok})}
}

function demo(k){
 let map={theme:['settings','theme'],palette:['media','palette'],miniUI:['tools','mini'],media:['media','edit'],join:['media','join'],split:['media','split'],docs:['media','docs'],gpu:['gpu','tests'],cpu:['cpu','tests'],ram:['ram','tests'],diag:['tools','diag'],sensor:['home','live'],home:['home','overview'],keys:['input','keys'],mouse:['input','mouse'],click:['input','mouse'],aim:['input','mouse'],dpi:['input','mouse'],screen:['input','screen'],power:['tools','power'],history:['settings','history'],cpuInfo:['cpu','info'],gpuInfo:['gpu','info'],ramInfo:['ram','info'],diskTest:['disk','tests'],tools:['tools','shot'],files:['files','space'],data:['settings','data'],settings:['settings','theme']}
 sub=['click','aim','dpi'].includes(k)?k:'path'
 go(...(map[k]||[k]));send('ping');return page
}
function smoke(){
 let out={faults:window.faults}
 try{
 for(let k of ['cpuInfo','gpuInfo','ramInfo','diskTest','files','data']){demo(k);out[k]=[$('main').innerText.length,$$('main [onclick]').filter(x=>!x.onclick).length]}
 demo('mouse');mouseRate({count:250,ms:250,hz:1000,native:true,gaps:[1,1.05,.95]});out.raw=$('#hz').innerText;demo('keys');document.body.dispatchEvent(new KeyboardEvent('keydown',{code:'KeyQ',bubbles:true}));out.key=$('#seen').innerText
 demo('screen');out.color=coverage(refs[0],refs[0]);demo('gpu');out.renderer=startGraphics({mode:'graphics',sec:12},true)
 }catch(e){out.error=e.message+' '+e.stack}return out
}
let inspection='tasks',inspectionData={},loading='',order=-1,descending=true
const diag={
 tasks:['任务管理器','名称|PID|内存 MB|CPU %|线程|句柄','按工作集大小列出进程，CPU 为短时间采样。选择列名可排序。'],
 drivers:['驱动管理','设备|分类|版本|提供商|日期|签名|INF','列出 Windows 已登记的即插即用驱动，便于核对厂商、版本与签名状态。'],
 events:['硬件错误','时间|来源|ID|事件说明','最近 100 条相关系统事件，包含 WHEA、蓝屏、存储、显示驱动、电源和 Windows 内存诊断结果。没有记录不能排除故障。'],
 programs:['应用','名称|版本|发布者|安装日期|大小 MB|范围','卸载前请核对应用和发布者。可检查相关目录。'],
 startup:['启动项','项目|范围|状态|启动命令','禁用或恢复已登记的登录启动项。']
}
function inspectStart(k){
 if(loading)return toast('请等待上一次查询结束')
 inspection=k;order=-1;loading=k;render();send('inspect',k)
}
function inspectView(){
 let [name,headers,info]=diag[inspection]
 return stack(tabs(Object.entries(diag).map(([k,r])=>[k,r[0]]),inspection,'inspectStart')+panel(name+' '+(inspection==='startup'?hint('启动项'):inspection==='programs'?hint('应用清单'):''),'<p>'+info+'</p>'+row('<input id="find" placeholder="按关键字筛选" oninput="inspectTable()">'+diagTools()+diagFilter()+btn('导出筛选结果','exportInspect()')+'<small id="rowCount"></small>','wrap')+'<div class="space" id="inspection"></div>',btn('重新读取','inspectStart(inspection)')))
}
function filtered(){
 let r=inspectionData[inspection]?.rows||[],q=$('#find').value.toLowerCase()
 return r.filter(x=>(inspection!=='drivers'||!driverMode||(driverMode==='oem'?/^oem/i.test(x[6]):x[5]==='否'))&&(x.join(' ').toLowerCase().includes(q)||T(x.join(' ')).toLowerCase().includes(q))&&(!$('#groupBy')?.value||String(x[categoryCol()])===$('#groupBy').value)).sort((a,b)=>order<0?0:(descending?-1:1)*String(a[order]??'').localeCompare(String(b[order]??''),localeCodes[languageIndex()],{numeric:true}))
}
function inspectTable(){
 let el=$('#inspection');if(!el)return
 if(loading){el.innerHTML=tip('正在从系统读取…');return}
 let a=filtered(),msg=inspectionData[inspection]?.fail
 write('rowCount',a.length+' 项');fillCategories()
 if(['tasks','drivers'].includes(inspection)&&a.length)return specialList(el,a)
 if(['programs','startup'].includes(inspection)&&a.length){el.innerHTML=managementTable(a);return}
 el.innerHTML=a.length?table(diag[inspection][1].split('|').map((k,i)=>btn(k+(order==i?descending?' ↓':' ↑':''),'sortDiag('+i+')','flat')).join('|'),a):tip(esc(msg||'没有匹配的项目'))
}
function sortDiag(i){descending=order==i?!descending:true;order=i;inspectTable()}
function exportInspect(){if(!loading)send('save',[T(diag[inspection][1]).replaceAll('|','\t'),...filtered().map(x=>x.slice(0,diag[inspection][1].split('|').length).join('\t'))].join('\r\n'))}

init()
