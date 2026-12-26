let pal={h:32,s:.8,l:.54,rule:0,locked:[],colors:[],undo:[]}
const harmonies=[[0,-26,26,48,-48],[0,0,0,0,0],[0,180,0,180,180],[0,150,210,150,210],[0,120,240,120,240],[0,90,180,270,0]]
function hueHex(h,s,l){
 let a=s*Math.min(l,1-l)
 return '#'+[0,8,4].map(n=>{let k=(n+(h+720)/30)%12;return Math.round(255*(l-a*Math.max(-1,Math.min(k-3,9-k,1)))).toString(16).padStart(2,'0')}).join('')
}
function asHSL(hex){
 let [r,g,b]=hex.slice(1).match(/../g).map(x=>parseInt(x,16)/255),m=Math.max(r,g,b),n=Math.min(r,g,b),d=m-n,l=(m+n)/2
 return {h:d?((m===r?(g-b)/d:m===g?2+(b-r)/d:4+(r-g)/d)*60+360)%360:0,s:d?d/(1-Math.abs(2*l-1)):0,l}
}
function paletteView(){
 return grid(panel('色轮','<canvas id="colorWheel" width=360 height=360></canvas>'+row('<input type=color id="basis" onchange="rememberPal();Object.assign(pal,asHSL(this.value));composePal()">'+list('harmony',['类似色','单色','互补色','分裂互补','三角色','方形'].map((x,i)=>[i,x]),pal.rule,'rememberPal();pal.rule=num("harmony");composePal()')+btn('图片取色',"$('#pfile').click()")+'<input type=file id=pfile accept="image/*" hidden onchange="pickColors(this.files[0])">','wrap')+'<p>拖动色轮调整色相和饱和度，点击色块复制色值。锁定后可保留喜欢的颜色。</p>')+panel('配色方案','<div id="swatches"></div><p>选择色块下方的圆点微调颜色，或直接应用到 HL。</p>'+row(btn('复制色板','copyColor(pal.colors.join("  "))')+btn('用作主题','usePal()','solid')),row(btn('撤销','undoPal()')+btn('随机生成','rememberPal();Object.assign(pal,{h:360*Math.random(),s:.45+.5*Math.random(),l:.38+.26*Math.random()});composePal()'))),'palGrid')
}
function rememberPal(){pal.undo.push({...pal,colors:pal.colors.slice(),locked:pal.locked.slice(),undo:null});if(pal.undo.length>40)pal.undo.shift()}
function undoPal(){let t=pal.undo.pop();if(t){Object.assign(pal,t,{undo:pal.undo});$('#harmony').value=pal.rule;composePal(true)}}
function usePal(){
 let colors=[...pal.colors].sort((a,b)=>luminance(a)-luminance(b)),back=colors[0],front=colors.at(-1)
 if(ratio(back,front)<4.5){front=luminance(back)>.18?'#131313':'#ffffff'}
 Object.assign(appTheme,{front,back})
 tint('tone',colors[3]);toast('已应用，可在设置中恢复默认')
}
async function copyColor(s){try{await navigator.clipboard.writeText(s);toast('已复制 '+s)}catch{send('copyHex',s)}}
function composePal(keep=false){
 if(!keep)pal.colors=harmonies[pal.rule].map((offset,i)=>pal.locked[i]?pal.colors[i]:hueHex(pal.h+offset,pal.s*[1,.85,.64,1,.8][i],i?[0,.32,.82,.52,.66][i]:pal.l))
 if(!$('#swatches'))return
 $('#basis').value=hueHex(pal.h,pal.s,pal.l)
 $('#swatches').innerHTML=pal.colors.map((c,i)=>`<div style="--paint:${c};--pen:${luminance(c)>.19?'#161616':'white'}"><button onclick="rememberPal();pal.locked[${i}]=!pal.locked[${i}];composePal(true)">${pal.locked[i]?'◆ 已锁':'◇ 锁定'}</button><button title="复制 HEX" onclick="copyColor('${c}')">${c.toUpperCase()}</button><input aria-label="微调" type=color value="${c}" onchange="rememberPal();pal.colors[${i}]=this.value;pal.locked[${i}]=true;composePal(true)"></div>`).join('')
 let ctx=$('#colorWheel').getContext('2d')
 ctx.putImageData(wheelImage,0,0)
 for(let c of pal.colors){let {h,s}=asHSL(c);ctx.beginPath();ctx.arc(180+165*s*Math.cos(h*Math.PI/180),180+165*s*Math.sin(h*Math.PI/180),10,0,7);ctx.fillStyle=c;ctx.fill();ctx.strokeStyle='#0006';ctx.lineWidth=5;ctx.stroke();ctx.strokeStyle='white';ctx.lineWidth=3;ctx.stroke()}
}
let wheelImage
function drawPalette(){
 let cv=$('#colorWheel')
 if(!wheelImage){
 wheelImage=new ImageData(360,360)
 for(let y=-166;y<=166;y++)for(let x=-166;x<=166;x++){
 let r=Math.hypot(x,y)/165;if(r>1)continue
 let c=parseInt(hueHex(Math.atan2(y,x)*180/Math.PI,r,.54).slice(1),16)
 wheelImage.data.set([c>>16,(c>>8)&255,c&255,255],((y+180)*360+x+180)*4)
 }}
 function pointer(e){let b=cv.getBoundingClientRect(),x=(e.clientX-b.left)/b.width-.5,y=(e.clientY-b.top)/b.height-.5;pal.h=(Math.atan2(y,x)*180/Math.PI+360)%360;pal.s=Math.min(1,Math.hypot(x,y)*360/165);composePal()}
 cv.onpointerdown=e=>{rememberPal();cv.setPointerCapture(e.pointerId);pointer(e)}
 cv.onpointermove=e=>{if(cv.hasPointerCapture(e.pointerId))pointer(e)}
 composePal(!!pal.colors.length)
}
async function pickColors(f){
 if(!f)return
 try{let img=await createImageBitmap(f,{resizeWidth:100,resizeHeight:100}),ctx=new OffscreenCanvas(100,100).getContext('2d');ctx.drawImage(img,0,0);img.close()
 let data=ctx.getImageData(0,0,100,100).data,map={}
 for(let i=0;i<data.length;i+=4){if(data[i+3]<128)continue
 let key=(data[i]>>5)*64+(data[i+1]>>5)*8+(data[i+2]>>5),b=map[key]??=[0,0,0,0];for(let j=0;j<3;j++)b[j]+=data[i+j];b[3]++}
 let colors=Object.values(map).sort((a,b)=>b[3]-a[3]).map(b=>'#'+b.slice(0,3).map(v=>Math.round(v/b[3]).toString(16).padStart(2,'0')).join(''))
 if(!colors.length)return toast('图像透明度过高')
 rememberPal();Object.assign(pal,asHSL(colors[0]));composePal();for(let i=0;i<5&&colors.length;i++)if(!pal.locked[i])pal.colors[i]=colors.shift()
 composePal(true)
 }catch(e){toast('无法读取图片')}
}
