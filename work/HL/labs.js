const keyLayouts=[['100','100%'],['98','98%'],['96','96%'],['80','80% · TKL'],['75','75%'],['65','65%'],['mobile','笔记本']]
function keys(){
 const layout=appTheme.keyLayout||'100'
 const main=[
 'Escape:Esc _:_:1 F1 F2 F3 F4 _:_:0.5 F5 F6 F7 F8 _:_:0.5 F9 F10 F11 F12',
 'Backquote:～ Digit1:1 Digit2:2 Digit3:3 Digit4:4 Digit5:5 Digit6:6 Digit7:7 Digit8:8 Digit9:9 Digit0:0 Minus:- Equal:= Backspace:←:2',
 'Tab:Tab:1.5 KeyQ KeyW KeyE KeyR KeyT KeyY KeyU KeyI KeyO KeyP BracketLeft:[ BracketRight:] Backslash:＼:1.5',
 'CapsLock:Caps:1.8 KeyA KeyS KeyD KeyF KeyG KeyH KeyJ KeyK KeyL Semicolon:； Quote:＇ Enter:Enter:2.2',
 'ShiftLeft:左Shift:2.3 KeyZ KeyX KeyC KeyV KeyB KeyN KeyM Comma:, Period:. Slash:/ ShiftRight:右Shift:2.7',
 'ControlLeft:Ctrl:1.25 MetaLeft:Win:1.25 AltLeft:Alt:1.25 Space:Space:6.25 AltRight:Alt:1.25 MetaRight:Win:1.25 ContextMenu:☰:1.25 ControlRight:Ctrl:1.25']
 const mid=['PrintScreen:Prt ScrollLock:Scr Pause:Brk','Insert:Ins Home PageUp:Pg↑','Delete:Del End PageDown:Pg↓','_', '_ ArrowUp:↑ _','ArrowLeft:← ArrowDown:↓ ArrowRight:→']
 const pad=['_','NumLock:Num NumpadDivide:/ NumpadMultiply:× NumpadSubtract:−','Numpad7 Numpad8 Numpad9 NumpadAdd:+','Numpad4 Numpad5 Numpad6 _','Numpad1 Numpad2 Numpad3 NumpadEnter:↵','Numpad0:0:2 NumpadDecimal:. _']
 let groups=[main,mid,pad],cols='15fr 3fr 4fr'
 if(layout==='80'){groups.pop();cols='15fr 3fr'}
 else if(['98','96','75','65','mobile'].includes(layout)){
  const num=layout==='98'||layout==='96',laptop=layout==='mobile'
  main[0]=main[0].replace(/ _:_:[.0-9]+/g,'')
  main[4]=main[4].replace('2.7','1.7')+' ArrowUp:↑'
  main[5]='ControlLeft:Ctrl:1.25 '+(laptop?'Fn:Fn ':'')+'MetaLeft:Win:1.25 AltLeft:Alt:1.25 Space:Space:'+(laptop?'5.25':'6.25')+' AltRight:Alt ControlRight:Ctrl '+(num?'':'_:_:1 ')+'ArrowLeft:← ArrowDown:↓ ArrowRight:→'
  if(num){
   main[0]+=layout==='96'?' PrintScreen:Prt Insert:Ins End':' _:_:1 End'
   pad[0]='Home PageUp:Pg↑ PageDown:Pg↓ Delete:Del'
   groups=[main,pad];cols='15fr 4fr'
  }else{
   main[0]+=' PrintScreen:Prt Delete:Del'
   main[1]+=layout==='65'?' Delete:Del':' Home'
   main[2]+=' PageUp:Pg↑'
   main[3]+=' PageDown:Pg↓'
   main[4]+=' End'
   if(layout==='65')main.shift()
   groups=[main];cols='1fr'
  }
 }
 return '<div class="kbd"><div class="keyboard kb'+layout+'" style="grid-template-columns:'+cols+'">'+groups.map(group=>'<div>'+group.map(line=>'<div class="keyrow">'+line.split(' ').map(str=>{let [code,lab,w]=str.split(':');return '<div style="flex:'+ (w||1)+'" class="key '+(code=='_'?'gap':'')+(seen.has(code)?' seen':'')+(pressed.has(code)?' pressed':'')+'" data-code="'+code+'">'+esc(lab||code.replace(/Key|Numpad/g,''))+'</div>'}).join('')+'</div>').join('')+'</div>').join('')+'</div></div>'
}

function area(poly){return Math.abs(poly.reduce((s,a,i)=>{let b=poly[(i+1)%poly.length];return s+a[0]*b[1]-a[1]*b[0]},0)/2)}
function coverage(p,ref){
 for(let i=0;i<ref.length;i++){
  let a=ref[i],b=ref[(i+1)%ref.length],cross=v=>(b[0]-a[0])*(v[1]-a[1])-(b[1]-a[1])*(v[0]-a[0]),out=[]
  for(let j=0;j<p.length;j++){let x=p[j],y=p[(j+1)%p.length],u=cross(x),v=cross(y);if(u>=0)out.push(x);if((u>=0)!=(v>=0))out.push(x.map((n,k)=>n+(y[k]-n)*u/(u-v)))}
  p=out
 }return Math.min(100,area(p)/area(ref)*100)
}

let gfxEnd=null
function startGraphics({mode,sec},compileOnly=false){
 let W=mode=='graphics'?960:num('resolution'),H=W*9/16;$('#gfxReady').hidden=true;let canvas=$('#gfx'),gl,pr,fbo,tex,done=false,loop=0,sw=0,count=0,draws=1,shown=0,renderer=''
 gfxEnd=(ok,reason)=>{
  if(done)return;done=true;cancelAnimationFrame(loop)
  let elapsed=(performance.now()-sw)/1000
  if(gl){gl.bindFramebuffer(gl.FRAMEBUFFER,null);gl.deleteFramebuffer(fbo);gl.deleteTexture(tex);gl.deleteProgram(pr)}
  let info=ok?(count/elapsed).toFixed(1)+' 次/秒 · '+count+' 次离屏渲染 · '+W+' × '+H+' · '+elapsed.toFixed(1)+' s\n'+renderer:reason
  $('#gfxReady').hidden=true;send('gfx',info,{ok:ok?'yes':'no'});gfxEnd=null
 }
 try{
  gl=canvas?.getContext('webgl2',{antialias:false,depth:false,powerPreference:'high-performance',failIfMajorPerformanceCaveat:true})
  if(!gl)throw Error('当前环境无法启用 WebGL 2 硬件加速，请检查显卡驱动。')
  let ext=gl.getExtension('WEBGL_debug_renderer_info');renderer=ext?gl.getParameter(ext.UNMASKED_RENDERER_WEBGL):gl.getParameter(gl.RENDERER)
  if(/software|swiftshader|llvmpipe|basic render/i.test(renderer))throw Error('检测到软件渲染器，停止测试。')
  pr=gl.createProgram()
  function shader(type,src){let s=gl.createShader(type);gl.shaderSource(s,'#version 300 es\n'+src);gl.compileShader(s);if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(s));gl.attachShader(pr,s);gl.deleteShader(s)}
  shader(gl.VERTEX_SHADER,'void main(){vec2 p=vec2(float((gl_VertexID<<1)&2),float(gl_VertexID&2));gl_Position=vec4(2.*p-1.,0.,1.);}')
  shader(gl.FRAGMENT_SHADER,`precision highp float;
uniform float t;out vec4 fc;
mat2 r(float a){return mat2(cos(a),sin(a),-sin(a),cos(a));}
float shape(vec3 p){
 p.xz*=r(t*.41);p.xy*=r(t*.25);
 float d=10.;
 for(int j=0;j<3;j++){
  p.yz*=r(1.04+sin(t*.6)*.14);
  float u=atan(p.z,p.x);
  vec2 q=vec2(length(p.xz)-(.73+float(j)*.23),p.y);
  d=min(d,length(q)-.068-.017*cos(22.*u+t*2.));
 }return d;
}
void main(){
 vec2 uv=(gl_FragCoord.xy-vec2(${W/2}.,${H/2}.))/${H/2}.;
 vec3 v=normalize(vec3(uv,-2.45)),o=vec3(0.,0.,3.9);
 float z=.01,glow=0.;vec3 color=vec3(.024,.075,.12)+.04*uv.y;
 for(int i=0;i<82;i++){
  vec3 p=o+z*v;float d=shape(p);glow+=.0013/(.03+abs(d));
  if(d<.001){
   vec2 e=vec2(.001,0.);
   vec3 n=normalize(vec3(shape(p+e.xyy),shape(p+e.yxy),shape(p+e.yyx))-d);
   vec3 l=normalize(vec3(-1.,2.,1.4));float f=pow(1.-abs(dot(n,v)),2.);
   color=mix(vec3(.06,.62,.53),vec3(.43,.29,.92),.45+.45*sin(p.x+p.z+t))*(.29+.8*max(0.,dot(n,l)))+vec3(f*.68+pow(max(0.,dot(reflect(v,n),l)),34.));
   break;
  }z+=d*.83;if(z>6.)break;
 }fc=vec4(pow(max(color+glow*vec3(.02,.19,.16),vec3(0.)),vec3(.76)),1.);
}`)
  gl.linkProgram(pr);if(!gl.getProgramParameter(pr,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(pr));gl.useProgram(pr)
  let u=gl.getUniformLocation(pr,'t');tex=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,tex);gl.texStorage2D(gl.TEXTURE_2D,1,gl.RGBA8,W,H)
  fbo=gl.createFramebuffer();gl.bindFramebuffer(gl.FRAMEBUFFER,fbo);gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,tex,0)
  if(gl.checkFramebufferStatus(gl.FRAMEBUFFER)!=gl.FRAMEBUFFER_COMPLETE)throw Error('无法建立着色目标')
  if(compileOnly){gl.viewport(0,0,W,H);gl.uniform1f(u,1.23);gl.drawArrays(gl.TRIANGLES,0,3);let check=new Uint8Array(4);gl.readPixels(W/2,H/2,1,1,gl.RGBA,gl.UNSIGNED_BYTE,check);if(check[3]!=255||gl.getError()!=gl.NO_ERROR)throw Error('渲染读回失败');gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER,null);gl.blitFramebuffer(0,0,W,H,0,0,960,540,gl.COLOR_BUFFER_BIT,gl.NEAREST);gfxEnd=null;gl.bindFramebuffer(gl.FRAMEBUFFER,null);gl.deleteFramebuffer(fbo);gl.deleteTexture(tex);gl.deleteProgram(pr);return renderer}let pixel=new Uint8Array(4)
  function draw(){
   if(done)return
   try{
    if(gl.isContextLost()||document.hidden)throw Error('画面隐藏或显卡设备不可用')
    let t=performance.now(),time=(t-sw)/1000
    if(time>=sec){gfxEnd(true);return}
    gl.bindFramebuffer(gl.FRAMEBUFFER,fbo);gl.viewport(0,0,W,H)
    for(let i=0;i<draws;i++){gl.uniform1f(u,time+i*.002);gl.drawArrays(gl.TRIANGLES,0,3)}
    gl.readPixels(W/2,H/2,1,1,gl.RGBA,gl.UNSIGNED_BYTE,pixel)
    gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER,null);gl.blitFramebuffer(0,0,W,H,0,0,960,540,gl.COLOR_BUFFER_BIT,gl.NEAREST)
    if(gl.getError()!=gl.NO_ERROR||pixel[3]!=255)throw Error('显卡读回未通过')
    count+=draws;let dt=performance.now()-t;draws=Math.max(1,Math.min(64,Math.floor(draws*23/Math.max(.1,dt)),draws+1))
    if(t-shown>300){shown=t;let s=fmt(count/((performance.now()-sw)/1000),'次/秒');$('#gfxInfo').textContent=s+' · '+renderer;progress(time/sec,s+' · '+Math.round(time)+' / '+sec+' s');if(mode=='both')send('gfx','GPU '+s+' · '+renderer,{ok:'yes'})}
    loop=requestAnimationFrame(draw)
   }catch(e){gfxEnd?.(false,e.message)}
  }
  sw=performance.now();canvas.scrollIntoView({block:'center'});loop=requestAnimationFrame(draw)
 }catch(e){if(compileOnly){gfxEnd=null;return 'failed '+e.message};gfxEnd(false,e.message)}
}
document.addEventListener('visibilitychange',()=>{if(document.hidden)gfxEnd?.(false,'窗口不可见，已停止图形测试')})
