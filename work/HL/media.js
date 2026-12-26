pages.media=['创作','','M3 4h18v16H3z M3 16l5-5 4 4 3-3 6 6 M15 8h1']
areas.media='edit'
let photos=[],pick=0,runMedia=false
const field=(label,x)=>'<label class="field"><small>'+label+'</small>'+x+'</label>',numberBox=(id,v,min=0,max=16000)=>'<input id="'+id+'" type="number" min="'+min+'" max="'+max+'" value="'+v+'">'
function studio(){
 let mode=areas.media
 if(mode==="palette")return paletteView()
 if(mode=='docs')return docView()
 let edit=mode=='edit',join=mode=='join'
 let upload='<input id="filesIn" type="file" accept="image/png,image/jpeg,image/webp,image/bmp,image/gif,image/avif" multiple hidden onchange="importImages(this.files);this.value=\'\'">'
 let act=(edit?btn('拖动裁剪','photoDialog(true)')+btn('放大预览','photoDialog()'):'')+btn('＋ 添加图片',"$('#filesIn').click()",'solid')+btn('清空','emptyPhotos()')
 let header='<div class="between wrap"><div><h2>'+({edit:'转换与编辑',join:'拼接图片',split:'分割图片'})[mode]+'</h2><small>拖入图片或粘贴截图　·　PNG / JPEG / WebP / BMP / GIF / AVIF</small></div>'+row(upload+act)+'</div>'
 let controls=edit?field('旋转',list('angle',[[0,'原方向'],[90,'顺时针 90°'],[180,'180°'],[270,'逆时针 90°']],0))+field('翻转',list('mirror',[[0,'无'],[1,'水平'],[2,'垂直'],[3,'水平与垂直']],0))+field('裁掉左侧 %',numberBox('leftCut',0,0,99.99999))+field('裁掉右侧 %',numberBox('rightCut',0,0,99.99999))+field('裁掉顶部 %',numberBox('topCut',0,0,99.99999))+field('裁掉底部 %',numberBox('bottomCut',0,0,99.99999))+field('宽度 px · 0 自动',numberBox('toW',0))+field('高度 px · 0 自动',numberBox('toH',0))+field('文字水印','<input id="mark" maxlength="60" placeholder="选填">')+field('水印颜色','<input type="color" id="markColor" value="#ffffff">'):join?
 field('拼接方式',list('layout',[['vertical','纵向长图'],['horizon','横向全景'],['subtitle','字幕拼接'],['grid','网格拼图']],'vertical'))+field('间距 px',numberBox('gap',0,0,500))+field('网格列数',numberBox('cols',2,1,30))+field('保留下方字幕 %',numberBox('subHeight',22,1,100))+field('底色','<input type="color" id="bg" value="#ffffff">')+field('长图基准宽 px',numberBox('base',0)):
 field('分割行数',numberBox('rows',2,1,30))+field('分割列数',numberBox('cols',2,1,30))
 let side=panel('参数',grid(controls)+ '<div class="summary"></div>'+grid(field('输出格式',list('imageType',[['png','PNG'],['jpg','JPEG'],['webp','WebP']],'png'))+field('有损质量 %',numberBox('quality',90,1,100)))+'<p>'+(edit?'先裁剪、旋转与翻转，再缩放。只填一个尺寸时锁定比例。动画取首帧。':join?'使用下方缩略图调整顺序。字幕模式保留第一张全图，后续只取底部。':'按像素等分，余数归入相邻分块。多个文件自动打包为 ZIP。')+'</p>'+row(btn(join?'导出拼图':edit?'导出全部':'导出分块','exportArt()','solid')+(edit?btn('复制当前','copyArt()'):'')+btn('重置参数','render()'))+'<p id="artState"></p>')
 return stack(header+'<div class="studio"><div class="stack"><div id="artStage"><canvas id="art"></canvas><div id="empty"><b>＋</b>把图片拖到这里<br><small>也可使用 Ctrl + V</small></div><span id="dims"></span></div><div id="strip"></div></div>'+side+'</div>')
}
function mountStudio(){
 if($('#docType')){displayDrop();return}
 if(!$('#art'))return
 $('.studio').oninput=previewArt
 $('#artStage').onclick=()=>photoDialog();if(window.pendingShot){let f=window.pendingShot;window.pendingShot=null;importImages([f]).then(()=>chooseImg(photos.length-1))}
 paintStrip();previewArt()
}
function emptyPhotos(){if(runMedia)return;photos.forEach(p=>{p.img.close();URL.revokeObjectURL(p.url)});photos=[];pick=0;paintStrip();previewArt()}
async function importImages(files){if(runMedia)return;
 try{for(let file of Array.from(files)){
 if(!/^image\/(png|jpeg|bmp|gif|webp|avif)$/i.test(file.type))continue
 let img=await createImageBitmap(file)
 if(photos.length>=80||photos.reduce((n,p)=>n+p.img.width*p.img.height,0)+img.width*img.height>100e6){img.close();throw Error('本批超过 80 张或 1 亿像素，请分批处理')}
 photos.push({img,url:URL.createObjectURL(file),name:file.name})
 }}catch(e){toast('读取图片失败 · '+e.message)}
 paintStrip();previewArt()
}
document.addEventListener('paste',e=>{if($('#art')&&e.clipboardData.files.length)importImages(e.clipboardData.files)})
document.addEventListener('dragover',e=>e.preventDefault())
document.addEventListener('drop',e=>{e.preventDefault();if(!e.dataTransfer.files.length)return;if($('#art'))importImages(e.dataTransfer.files);else if($('#docType'))queueDocs(e.dataTransfer.files)})
function chooseImg(i,move=0){if(runMedia)return;
 pick=i
 if(move===9){let p=photos.splice(i,1)[0];p.img.close();URL.revokeObjectURL(p.url);pick=Math.max(0,i-1)}
 else if(photos[i+move]){photos.splice(i+move,0,photos.splice(i,1)[0]);pick=i+move}
 paintStrip();previewArt()
}
function paintStrip(){
 if(!$('#strip'))return
 $('#strip').innerHTML=photos.map((p,i)=>'<div class="thumb '+(i==pick?'current':'')+'"><img translate="no" src="'+p.url+'" title="'+esc(p.name)+'" onclick="chooseImg('+i+')">'+row(['‹','×','›'].map((s,k)=>btn(s,'chooseImg('+i+','+[-1,9,1][k]+')','flat')).join(''))+'</div>').join('')
}
function amount(id){let el=$('#'+id);return Math.min(+el.max,Math.max(+el.min,id.endsWith("Cut")?+el.value||0:Math.round(+el.value||0)))}
function makeArt(i,preview=false,part=-1){
 const img=photos[i].img,mode=areas.media
 let w=img.width,h=img.height,draw
 if(mode=='edit'){
 let x=Math.round(w*amount('leftCut')/100),y=Math.round(h*amount('topCut')/100),sw=w-x-Math.round(w*amount('rightCut')/100),sh=h-y-Math.round(h*amount('bottomCut')/100)
 if(sw<=0||sh<=0)throw Error('裁剪范围为空')
 let a=num('angle'),swap=a%180!=0,m=num('mirror'),tw=amount('toW'),th=amount('toH'),ratio=swap?sh/sw:sw/sh
 w=tw||(th?Math.round(th*ratio):swap?sh:sw);h=th||Math.round(w/ratio)
 draw=c=>{c.save();c.translate(w/2,h/2);c.scale(m&1?-1:1,m&2?-1:1);c.rotate(a*Math.PI/180);let u=swap?h:w,v=swap?w:h;c.drawImage(img,x,y,sw,sh,-u/2,-v/2,u,v);c.restore()
 let text=$('#mark').value;if(text){let s=Math.max(12,Math.min(w,h)*.046);c.font=s+'px Microsoft YaHei';c.textAlign='right';c.fillStyle=$('#markColor').value;c.shadowColor='#000';c.shadowBlur=5;c.fillText(text,w-s*.7,h-s*.7,w*.9)}}
 }else if(mode=='join'){
 const k=$('#layout').value,g=amount('gap'),cols=Math.min(photos.length,amount('cols')),base=amount('base')||photos[0].img.width,ref=photos[0].img.height,sub=amount('subHeight')/100
 let X=0,Y=0,tiles=[]
 for(let j=0;j<photos.length;j++){
 let t=photos[j].img,u=base,v=Math.round(base*t.height/t.width),x=X,y=Y,z=0
 if(k=='grid'){let height=Math.round(base*ref/photos[0].img.width),r=Math.min(base/t.width,height/t.height);u=Math.round(t.width*r);v=Math.round(t.height*r);x=j%cols*(base+g)+(base-u)/2;y=Math.floor(j/cols)*(height+g)+(height-v)/2;w=cols*(base+g)-g;h=Math.ceil(photos.length/cols)*(height+g)-g}
 else if(k=='horizon'){u=Math.round(ref*t.width/t.height);v=ref;X+=u+g;w=X-g;h=ref}
 else{if(k=='subtitle'&&j){z=Math.floor(t.height*(1-sub));v=Math.max(1,Math.round(base*(t.height-z)/t.width))}Y+=v+g;h=Y-g;w=base}
 tiles.push([t,0,z,t.width,t.height-z,x,y,u,v])
 }
 draw=c=>{c.fillStyle=$('#bg').value;c.fillRect(0,0,w,h);tiles.forEach(t=>c.drawImage(...t))}
 }else{
 let cols=amount('cols'),rows=amount('rows')
 if(cols>w||rows>h)throw Error('分块数超过图片尺寸')
 if(part<0)draw=c=>{c.drawImage(img,0,0);c.strokeStyle='#00ffd0';c.lineWidth=Math.max(w,h)/480;c.beginPath();for(let x=1;x<cols;x++){c.moveTo(x*w/cols,0);c.lineTo(x*w/cols,h)}for(let y=1;y<rows;y++){c.moveTo(0,y*h/rows);c.lineTo(w,y*h/rows)}c.stroke()}
 else{let x=part%cols,y=Math.floor(part/cols),l=Math.floor(x*w/cols),t=Math.floor(y*h/rows);w=Math.floor((x+1)*w/cols)-l;h=Math.floor((y+1)*h/rows)-t;draw=c=>c.drawImage(img,l,t,w,h,0,0,w,h)}
 }
 if(w<1||h<1||w*h>64e6||Math.max(w,h)>32000)throw Error('输出需在 6400 万像素、单边 32000 px 以内')
 let el=preview?$('#art'):document.createElement('canvas'),scale=preview?Math.min(1,1500/w,1100/h):1
 el.width=Math.max(1,Math.round(w*scale));el.height=Math.max(1,Math.round(h*scale));let c=el.getContext('2d');c.scale(scale,scale);c.imageSmoothingQuality='high'
 if($('#imageType').value=='jpg'){c.fillStyle='#fff';c.fillRect(0,0,w,h)}
 draw(c);if(preview)write('dims',w+' × '+h+' px　·　'+photos.length+' 张')
 return el
}
function previewArt(){
 if(!$('#art'))return
 $('#empty').hidden=!!photos.length;$('#art').hidden=!photos.length;write('dims','')
 try{if(photos.length)makeArt(pick,true)}catch(e){write('dims',e.message)}
}
async function exportArt(){
 if(!photos.length||runMedia)return toast('请先添加图片或等待导出完成')
 let mode=areas.media,parts=mode=='split'?amount('rows')*amount('cols'):1,n=mode=='join'?1:photos.length,ext=$('#imageType').value
 if(parts*n>400)return toast('一次最多导出 400 张')
 runMedia=true;$('.studio').inert=true;send('artBegin',ext)
 try{
 for(let i=0;i<n;i++)for(let j=0;j<parts;j++){
 let el=makeArt(i,false,j),url=el.toDataURL(ext=='jpg'?'image/jpeg':'image/'+ext,amount('quality')/100)
 if(!url.startsWith('data:image/'))throw Error('无法编码图片')
 let b=url.split(',')[1];for(let k=0;k<b.length;k+=262144)send('artData',b.slice(k,k+262144))
 send('artNext',photos[i].name,{part:j+1});el.width=1;write('artState','已处理 '+(i*parts+j+1)+' / '+parts*n)
 await new Promise(r=>setTimeout(r,12))
 }
 send('artEnd')
 }catch(e){send('artCancel');toast(e.message)}finally{runMedia=false;if($('.studio'))$('.studio').inert=false}
}

