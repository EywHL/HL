function artChecks(){
 let test=[]
 function check(label,pass){if(!pass)throw Error(label);test.push(label)}
 demo('media')
 for(let i=0;i<3;i++){
  let img=document.createElement('canvas');img.width=600;img.height=320
  let c=img.getContext('2d'),t=c.createLinearGradient(0,0,600,320)
  t.addColorStop(0,['#17304a','#202c44','#3c2548'][i]);t.addColorStop(1,['#408994','#4571a6','#a2638c'][i])
  c.fillStyle=t;c.fillRect(0,0,600,320);c.fillStyle='#fff';c.font='bold 76px Segoe UI';c.fillText('HL',40,160);c.font='24px Microsoft YaHei';c.fillText('图像测试    /    0'+(i+1),42,286)
  photos.push({img,url:img.toDataURL(),name:'HL-'+i+'.png'})
 }
 $('#angle').value=90;$('#leftCut').value=10;$('#mark').value='HL';let cv=makeArt(0)
 check('rotate crop',cv.width==320&&cv.height==540)
 for(let k of ['webp','jpeg','png'])check(k,cv.toDataURL('image/'+k).startsWith('data:image/'+k))
 demo('split');check('split',makeArt(0,false,1).width==300&&makeArt(0,false,1).height==160)
 demo('join')
 for(let [k,w,h] of [['vertical',600,960],['subtitle',600,462],['horizon',1800,320],['grid',1200,640]]){
  $('#layout').value=k;let c=makeArt(0);check(k,c.width==w&&c.height==h)
 }
 $('#layout').value='subtitle';previewArt()
 return test
}

function testDesktop(){
 let result=[]
 const ok=(x,k)=>{if(!x)throw Error(k);result.push(k)}
 try{
 demo('mouse');mouseTab('button')
 let z=$('#zone'),event=(name,button,buttons)=>z.dispatchEvent(new MouseEvent(name,{button,buttons,bubbles:true,cancelable:true}))
 for(let i=0;i<20;i++){
 let a=i%2?0:2,b=2-a
 event('mousedown',a,btnBits[a]);event('mousedown',b,3)
 if($$('#zone .held').length!==2)throw Error('chord down')
 event('mouseup',a,btnBits[b]);if($$('#zone .held').length!==1)throw Error('chord up')
 event('mouseup',b,0)
 }
 ok(buttons[0]===20&&buttons[2]===20&&!$$('#zone .held').length,'20 chords')
 event('mousedown',0,1);physicalInput({kind:'button',mask:0});ok(!$('#zone .held'),'outside release')
 demo('keys')
 let key=(type,code,location)=>document.body.dispatchEvent(new KeyboardEvent(type,{code,key:'Shift',bubbles:true,location}))
 key('keydown','ShiftLeft',1);key('keydown','ShiftLeft',2)
 ok(pressed.size===2&&$('.key[data-code="ShiftRight"]').classList.contains('pressed'),'L+R Shift')
 key('keyup','ShiftLeft',1);physicalInput({kind:'keys',mask:0})
 ok(pressed.size===0&&seen.has('ShiftRight'),'Shift release')
 physicalInput({kind:'keys',mask:2});ok(pressed.has('ShiftRight'),'physical Shift');physicalInput({kind:'keys',mask:0})
 ok(partitionLine({GptType:'{E3C9E316-0B5C-4DB8-817D-F92DF00215AE}',Offset:17408}).includes('未对齐')&&partitionLine({Offset:1}).includes('未对齐')&&partitionLine({Offset:16777216}).includes('已对齐'),'alignments')
 demo('docs');let transfer=new DataTransfer();for(let name of ['使用说明.docx','记录.xlsx','readme.md'])transfer.items.add(new File(['HL'],name))
 $('#dropHere').dispatchEvent(new DragEvent('drop',{dataTransfer:transfer,bubbles:true,cancelable:true}))
 ok(docQueue.length===3&&$$('.queued').length===3,'drag queue')
 ok(!tabset('media').some(t=>t[0]==='pdf'),'no pdf editor')
 ok(!!$('#fpsLive'),'fps slot')
 ok(fpsCell(137).includes('137')&&fpsCell().includes('上次 FPS'),'fps replay')
 lastGameFps=null
 }catch(e){result.push('FAIL '+e.message)}
 return result
}

function testRoutes(){
 let checked=0,issues=[]
 for(const p of ['home','cpu','gpu','ram','disk','input','files','media','tools','settings']){
  for(const [tab] of tabset(p)){
   try{
    go(p,tab)
    if(page!==p||areas[p]!==tab||!$('main').innerText.trim()||!$('#fpsLive')||$('main').scrollWidth>$('main').clientWidth+1||$$('[onclick]').some(el=>typeof el.onclick!=='function'))issues.push(p+'/'+tab)
    checked++
   }catch(e){issues.push([p,tab,e.message])}
  }
 }
 return {checked,issues}
}
