const cutIDs=['leftCut','topCut','rightCut','bottomCut']
function photoDialog(crop=false){
 if(!photos.length)return $('#filesIn').click()
 let photo=photos[pick],src=photo.img,zoom=1
 const dlg=document.createElement('dialog')
 dlg.className='photoDialog'
 let orig=cutIDs.map(id=>$('#'+id)?.value)
 let sel=orig.map((x,i)=>i<2?+x:100-x)
 if(sel[2]<=sel[0]||sel[3]<=sel[1])sel=[0,0,100,100]
 dlg.innerHTML=`<div class="between"><b>${crop?'拖动框选 · 框内移动 · 边缘缩放':'图片预览'}</b><div class="row"><button id="less">−</button><button id="zLabel">适应</button><button id="more">＋</button>${crop?'<button id="resetCuts">全图</button><button id="backEdit">取消</button>':''}<button class="solid" id="finish">${crop?'应用裁剪':'完成'}</button></div></div><div class="viewport"><div id="zoomPhoto"><canvas></canvas>${crop?'<div id="selection"></div>':''}</div></div><div class="between"><span id="zoomNote"></span><small>滚轮缩放　 ·　 Esc 关闭</small></div>`
 document.body.append(dlg)
 let area=dlg.querySelector('.viewport'),wrap=$('#zoomPhoto'),box=$('#selection'),cv=wrap.querySelector('canvas')
 let committed=false
 dlg.onclose=()=>{dlg.remove();if(crop&&!committed&&$('#leftCut')){cutIDs.forEach((id,i)=>$('#'+id).value=orig[i]);previewArt()}}
 dlg.showModal()
 try{let img=crop?src:makeArt(pick)
 cv.width=img.width;cv.height=img.height;cv.getContext('2d').drawImage(img,0,0)
 if(!crop)img.width=1
 }catch(e){dlg.close();return toast(e.message)}
 function fit(z){
 let f=Math.min(1,(area.clientWidth-24)/cv.width,(area.clientHeight-24)/cv.height)
 zoom=Math.max(.03,Math.min(8,z||f));wrap.style.width=cv.width*zoom+'px';wrap.style.height=cv.height*zoom+'px'
 write('zLabel',Math.round(zoom*100)+'%')
 }
 fit()
 $('#less').onclick=()=>fit(zoom/1.25);$('#more').onclick=()=>fit(zoom*1.25);$('#zLabel').onclick=()=>fit()
 area.onwheel=e=>{e.preventDefault();let r=wrap.getBoundingClientRect(),x=(e.clientX-r.left)/zoom,y=(e.clientY-r.top)/zoom;fit(zoom*(e.deltaY<0?.8**-1:.8));let b=wrap.getBoundingClientRect();area.scrollBy(b.left+x*zoom-e.clientX,b.top+y*zoom-e.clientY)}
 $('#finish').onclick=()=>{committed=true;dlg.close()}
 write('zoomNote',cv.width+' × '+cv.height+' px')
 if(!crop)return
 $('#backEdit').onclick=()=>dlg.close()
 let pending=0
 function refresh(){
 let [x,y,r,b]=sel
 Object.assign(box.style,{left:x+'%',top:y+'%',width:(r-x)+'%',height:(b-y)+'%'})
 cutIDs.forEach((id,i)=>$('#'+id).value=+(i<2?sel[i]:100-sel[i]).toFixed(5))
 write('zoomNote',Math.round((r-x)*src.width/100)+' × '+Math.round((b-y)*src.height/100)+' px　 ·　 同步应用于本批图片')
 cancelAnimationFrame(pending);pending=requestAnimationFrame(previewArt)
 }
 $('#resetCuts').onclick=()=>{sel=[0,0,100,100];refresh()}
 refresh()
 let drag
 const clamp=(x,a,b)=>Math.max(a,Math.min(b,x))
 function point(e){let b=wrap.getBoundingClientRect();return [clamp((e.clientX-b.left)*100/b.width,0,100),clamp((e.clientY-b.top)*100/b.height,0,100)]}
 function hit(e){let b=box.getBoundingClientRect(),x=e.clientX,y=e.clientY;if(x<b.left-6||x>b.right+6||y<b.top-6||y>b.bottom+6)return 'new'
 return ((Math.abs(y-b.top)<10?'n':Math.abs(y-b.bottom)<10?'s':'')+(Math.abs(x-b.left)<10?'w':Math.abs(x-b.right)<10?'e':''))||'move'}
 wrap.onpointerdown=e=>{wrap.setPointerCapture(e.pointerId);drag=[hit(e),...point(e),...sel]}
 wrap.onlostpointercapture=()=>drag=null
 wrap.onpointermove=e=>{
 if(!drag){let k=hit(e);wrap.style.cursor=k==='new'?'crosshair':k==='move'?'move':k+'-resize';return}
 let [k,a,b,l,t,r,d]=drag,[x,y]=point(e),dx=clamp(x-a,-l,100-r),dy=clamp(y-b,-t,100-d)
 if(k==='move'&&l===0&&t===0&&r===100&&d===100)k='new'
 let next=k==='new'?[Math.min(a,x),Math.min(b,y),Math.max(a,x),Math.max(b,y)]:k==='move'?[l+dx,t+dy,r+dx,d+dy]:[k.includes('w')?x:l,k.includes('n')?y:t,k.includes('e')?x:r,k.includes('s')?y:d]
 if(next[2]-next[0]>=Math.max(.01,100/src.width)&&next[3]-next[1]>=Math.max(.01,100/src.height)){sel=next;refresh()}}
}
async function openShot(data){
 let file=new File([Uint8Array.from(atob(data),c=>c.charCodeAt())],'HL.png',{type:'image/png'})
 if(runMedia||['gpu','both','graphics','vram'].includes(active)){window.pendingShot=file;toast('截图已保留，请在测试或导出结束后进入图片编辑');return}
 go('media','edit')
 let n=photos.length;await importImages([file]);if(photos.length>n)chooseImg(n)
}

function copyArt(){
 if(runMedia||!photos.length)return toast('请先添加图片')
 try{
 let canvas=makeArt(pick),b=canvas.toDataURL('image/png').split(',')[1];canvas.width=1
 if(!b||b.length>100000000)throw Error('图片过大，请先调整尺寸')
 send('artBegin','png')
 for(let k=0;k<b.length;k+=262144)send('artData',b.slice(k,k+262144))
 send('artNext','copy');send('artCopy','')
 }catch(e){toast(e.message)}
}
