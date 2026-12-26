const darkOS=matchMedia('(prefers-color-scheme:dark)')
darkOS.onchange=()=>{if(appTheme.mode==='system'){appearance();if(page==='settings')render()}}
// Preset and color mode are independent. Both modes have a matching accent.
const presets=[
 ['琥珀',['#ffb449','#1b1b20','#f6f5f3'],['#975300','#fff9ee','#362918']],
 ['深海',['#79bdff','#101821','#eef6ff'],['#1465ac','#edf6ff','#102945']],
 ['苍松',['#94dec3','#101618','#e8f2ef'],['#13684e','#eff8f4','#13352c']],
 ['晨雾',['#9dbaff','#161c2b','#edf3ff'],['#2969c6','#f3f6fb','#162236']],
 ['纸墨',['#efb893','#221d1a','#f8efe3'],['#954827','#f9f6ed','#332b25']],
 ['鸢尾',['#bda6ff','#1c1928','#f3edff'],['#6741b8','#f7f4ff','#2b2142']],
 ['樱花',['#ffa7c2','#261c23','#ffeff4'],['#ac355e','#fff4f7','#422130']],
 ['青瓷',['#67d7e3','#101e21','#e4f9fb'],['#006875','#eef9f9','#0a3539']],
 ['石墨',['#d2d4da','#17181b','#f2f3f5'],['#494f5a','#f5f6f7','#181a1e']],
 ['赤陶',['#ff9776','#261c19','#fff2eb'],['#ae4221','#fff5ef','#44251a']]
]
function themeColors(a){
 const valid=colors=>Array.isArray(colors)&&colors.length===3&&colors.every(validHex)
 const previous=[a.tone,a.back,a.front]
 if(!Number.isInteger(a.presetId)||a.presetId< -1||a.presetId>=presets.length){
  a.presetId=valid(previous)?presets.findIndex(p=>p.slice(1).some(c=>c.every((v,i)=>v===previous[i].toLowerCase()))):0
  if(a.presetId===-1&&valid(previous)){
   a.custom85={[luminance(a.back)>.4?'light':'dark']:previous}
  }
 }
 if(!['system','light','dark'].includes(a.mode))a.mode=(valid(previous)?luminance(a.back)>.4:a.light)?'light':'dark'
 a.light=a.mode==='system'?!darkOS.matches:a.mode==='light'
 const side=a.light?'light':'dark',id=a.presetId
 const base=presets[id]||presets[a.lastPreset]||presets[0]
 const saved=a.custom85?.[side]
 const colors=id===-1&&valid(saved)?saved:base[a.light?2:1]
 ;[a.tone,a.back,a.front]=colors
}
function syncRail(){
 document.body.classList.toggle('fold',!!appTheme.fold)
 const expanded=!appTheme.noRail&&!appTheme.fold
 const button=$('#fold')
 button.title=T(expanded?'收起导航':'展开导航')
 button.setAttribute('aria-label',button.title)
 button.setAttribute('aria-expanded',String(expanded))
 const setting=$('#railAction')
 if(setting){
  setting.textContent=T(expanded?'收起':'展开')
  setting.setAttribute('aria-expanded',String(expanded))
 }
}
const validHex=v=>/^#[0-9a-f]{6}$/i.test(v)
const luminance=h=>h.slice(1).match(/../g).map(x=>parseInt(x,16)/255).reduce((n,x,i)=>n+[.2126,.7152,.0722][i]*(x<=.04045?x/12.92:((x+.055)/1.055)**2.4),0)
const ratio=(a,b)=>(Math.max(luminance(a),luminance(b))+.05)/(Math.min(luminance(a),luminance(b))+.05)
function paintTheme(){
 let a=appTheme
 themeColors(a)
 let root=document.body.style,blend=(p,c='var(--ink)')=>'color-mix(in srgb,var(--bg),'+c+' '+p+'%)'
 for(let [k,v] of Object.entries({bg:a.back,ink:a.front,chrome:blend(6,a.light?'white':'black'),panel:blend(a.light?70:3,a.light?'white':'var(--ink)'),line:blend(a.contrast?38:12),control:blend(7),sub:blend(a.contrast?89:66),green:ratio(a.back,a.tone)<3?blend(82):a.tone,tint:blend(13,a.tone),onAccent:luminance(a.tone)>.19?'#121212':'#fff'}))root.setProperty('--'+k,v)
 document.body.classList.toggle('light',a.light)
 document.documentElement.style.setProperty('--accent',a.tone)
 shades=[ratio(a.back,a.tone)<3?a.front:a.tone,a.light?'#1653ae':'#83b6ff',a.light?'#8844ab':'#be9cff',a.light?'#ab4915':'#efb372']
 showWall();syncRail()
}
function chooseStyle(n,mode){
 if(n!==-1&&!presets[n])return
 if(n>=0)appTheme.lastPreset=n
 if(n===-1&&!appTheme.custom85)appTheme.custom85={[appTheme.light?'light':'dark']:[appTheme.tone,appTheme.back,appTheme.front]}
 appTheme.presetId=n
 setting('mode',mode||appTheme.mode)
}
function tint(k,c){
 if(!validHex(c)||k!=='tone'&&ratio(c,k==='back'?appTheme.front:appTheme.back)<2){
  toast(validHex(c)?'文字和背景过于接近，请换一个颜色':'请输入六位 HEX 颜色')
  render();return
 }
 const a=appTheme
 if(a.presetId>=0)a.lastPreset=a.presetId
 a[k]=c
 a.custom85??={}
 const side=luminance(a.back)>.4?'light':'dark'
 a.custom85[side]=[a.tone,a.back,a.front]
 a.presetId=-1
 if(a.mode!=='system'||a.light!==(side==='light'))a.mode=side
 setting(k,c)
}
function themeView(){
 let a=appTheme
 let item=(k,desc,control)=>`<div class="prefLine"><div><b>${k}</b><small>${desc}</small></div>${control}</div>`
 let sw=(k)=>`<div class="hexbox"><input type=color value="${a[k]}" onchange="tint('${k}',this.value)"><input maxlength="7" value="${a[k].toUpperCase()}" onchange="tint('${k}',this.value)" onkeydown="if(event.key=='Enter')this.blur()"></div>`
 let modes=['system','light','dark'].map((k,i)=>btn('<i></i>'+['跟随系统','浅色','深色'][i],"setting('mode','"+k+"')",'scheme '+k+((a.mode==='system'?k==='system':a.light?k==='light':k==='dark')?' chosen':''))).join('')
 return '<div class="looks">'+panel('应用背景',photoControls())+layoutPanel()+panel('视觉风格',item('颜色模式','选择深浅模式，或随 Windows 自动切换',row(modes))+item('提高对比度','加强辅助文字和分隔线',btn(a.contrast?'已开启':'已关闭',"setting('contrast',!appTheme.contrast)",a.contrast?'solid':''))+item('主题预设','从一组配色开始，随后单独调整',list('themes',[[-1,'自定义'],...presets.map((x,i)=>[i,x[0]])],a.presetId,'chooseStyle(+this.value)'))+item('强调色','用于选中项、按钮和图表',sw('tone'))+item('背景','主窗口和卡片的基础颜色',sw('back'))+item('前景','主要文字和图标　·　当前对比度 '+ratio(a.back,a.front).toFixed(1)+' ∶ 1',sw('front')),btn('恢复默认',"chooseStyle(0,'dark')",'flat'))+'</div>'
}
function dashboard(){
 const v=extended(),mem=spec.ram||[],g=spec.gpu||[]
 let cards=[['cpu','CPU',spec.cpu?.[0]?.Name,v.cpu],['gpu','GPU',selectedGpu()||g[0]?.Name,v.gl],['ram','内存',mem.length?ramType(mem[0])+'  ·  '+size(mem.reduce((n,x)=>n+Number(x.Capacity),0))+'  ·  '+mem.length+' 条':'物理内存',v.ram]]
 let ribbon=$('#ribbon')
 if(ribbon)ribbon.innerHTML=cards.map(([k,n,_,s])=>s?`<div>${n}<b>${fmt(s.value,'%',0)}</b><i style="width:${Math.min(100,s.value)}%"></i></div>`:'').join('')+fpsCell(by('HLfps')?.value)
 if(!$('#deck'))return
 fillWidgets(v,cards)
}
