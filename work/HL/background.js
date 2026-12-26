const wallModes=[['fill','填充'],['fit','适应'],['center','居中'],['stretch','拉伸'],['free','自由']]
function alignmentControls(){
 const mode=appTheme.wallMode||'fill'
 return '<small id="veilHint" '+(wallData&&appTheme.veil===100?'':'hidden')+'>背景遮罩已完全覆盖图片</small>'+row('<label for="wallAlign">对齐方式</label>'+list('wallAlign',wallModes,mode,'appTheme.wallMode=this.value;placeWall();saveLayout()'),'wallChoice')+
 `<div id="freeAlign" ${mode==='free'?'':'hidden'}>
  <div id="wallPan" role="slider" tabindex="0" aria-label="拖动图片调整位置" onpointerdown="moveWall(event)" onkeydown="wallArrow(event)"></div>
  <div class="stack">
   <small>拖动图片调整位置</small>
   <label class="wallZoom">缩放<input type="range" id="zoomBG" min="10" max="300" value="${Number(appTheme.wallZoom)||100}" oninput="appTheme.wallZoom=+this.value;placeWall()" onchange="saveLayout()"><output></output></label>
   <div>${btn('重置','resetWall()','flat')}</div>
  </div>
 </div>`
}
function placeWall(){
 const a=appTheme,free=a.wallMode==='free',scale=Math.max(10,Math.min(300,+a.wallZoom||100))
 const limit=n=>Math.max(-100,Math.min(100,+n||0))
 const x=free?limit(a.wallX):0,y=free?limit(a.wallY):0
 let size=({fit:'contain',center:'auto',stretch:'100% 100%',free:scale+'% auto'})[a.wallMode]||'cover'
 let css=document.body.style
 css.setProperty('--wall-size',size)
 css.setProperty('--wall-position','calc(50% + '+x+'vw) calc(50% + '+y+'vh)')
 if(!$('#freeAlign'))return
 $('#freeAlign').hidden=!free
 if(!free)return
 const pan=$('#wallPan')
 pan.style.aspectRatio=innerWidth+'/'+innerHeight
 pan.style.backgroundPosition='calc(50% + '+x*pan.clientWidth/100+'px) calc(50% + '+y*pan.clientHeight/100+'px)'
 pan.setAttribute('aria-valuetext',Math.round(x)+'%, '+Math.round(y)+'%')
 $('#zoomBG').value=scale
 $('#freeAlign output').value=scale+'%'
}
function resetWall(){
 Object.assign(appTheme,{wallX:0,wallY:0,wallZoom:100})
 placeWall();saveLayout()
}
function panWall(x,y){
 appTheme.wallX=Math.max(-100,Math.min(100,x))
 appTheme.wallY=Math.max(-100,Math.min(100,y))
 placeWall()
}
function moveWall(e){
 if(e.button!==0)return
 const pan=e.currentTarget,x=+appTheme.wallX||0,y=+appTheme.wallY||0
 pan.setPointerCapture(e.pointerId)
 pan.onpointermove=p=>{if(p.pointerId===e.pointerId)panWall(x+100*(p.clientX-e.clientX)/pan.clientWidth,y+100*(p.clientY-e.clientY)/pan.clientHeight)}
 pan.onlostpointercapture=()=>{pan.onpointermove=null;saveLayout()}
}
function wallArrow(e){
 if(!e.key.startsWith('Arrow'))return
 e.preventDefault()
 panWall((+appTheme.wallX||0)+(e.key==='ArrowLeft'?-1:e.key==='ArrowRight'?1:0),(+appTheme.wallY||0)+(e.key==='ArrowUp'?-1:e.key==='ArrowDown'?1:0))
 saveLayout()
}
window.addEventListener('resize',()=>{if($('#wallPan'))placeWall()})

