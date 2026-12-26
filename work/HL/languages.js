// The compiler includes the same UTF-8 catalog for web and native surfaces.
const phrases=`/*TRANSLATIONS*/`
const locales=['zh','zh-TW','en','fr','de','it','ja','es','ko','es-419','pt','ar','ru']
const localeCodes=['zh-CN','zh-TW','en','fr','de','it','ja','es-ES','ko','es-419','pt-BR','ar','ru']
const languageIndex=()=>Math.max(0,locales.indexOf(appTheme.lang))
const dictionary=new Map(phrases.split('\n').map(line=>{let a=line.split('|');return [a[0],a]}))
const han=/[\u3400-\u9fff]/
const segment=/[\u3400-\u9fff]+(?:[，。；、？！：]+[\u3400-\u9fff]+)*[。？！]?/g
function languageChoices(){
 const labels=new Intl.DisplayNames([localeCodes[languageIndex()]],{type:'language',languageDisplay:'standard'})
 return locales.map((v,i)=>[v,labels.of(i===0?'zh-Hans':i===1?'zh-Hant':localeCodes[i])])
}
function T(s){
 const ix=languageIndex()
 if(!ix||typeof s!=='string'||!han.test(s))return s
 let term=dictionary.get(s)
 if(term)return term[ix]
 const cjk=ix===1||ix===6
 return s.replace(segment,(key,n)=>{
  const a=dictionary.get(key)
  const value=a?a[ix]:key.replace(/[\u3400-\u9fff]+/g,k=>{
   if(dictionary.has(k))return dictionary.get(k)[ix]
   // Adjacent localized fragments such as a test stage and a result.
   for(let cut=k.length-1;cut>0;cut--){
    let left=dictionary.get(k.slice(0,cut)),right=dictionary.get(k.slice(cut))
    if(left&&right)return left[ix]+(cjk?'':' ')+right[ix]
   }
   return k
  })
  if(cjk||value===key)return value
  return (/[A-Za-z0-9%)]/.test(s[n-1]||'')?' ':'')+value+(/[A-Za-z0-9(]/.test(s[n+key.length]||'')?' ':'')
 }).replace(/[，、。；？！：]/g,p=>cjk?p:({'，':ix===11?'، ':', ','、':', ','。':'. ','；':'; ','？':ix===11?'؟':'?','！':'!','：':': '})[p])
}
function setLocale(){
 const i=languageIndex()
 document.documentElement.lang=localeCodes[i]
 document.documentElement.dir=i===11?'rtl':'ltr'
}
function changeLanguage(lang){
 if(!locales.includes(lang))return
 appTheme.lang=lang
 setLocale();saveLayout();controls();applyNav();drawTabs83();render();showMiniState(miniState);translateTree(document.body)
}
const originalText=new WeakMap(),sourceAttributes=new WeakMap()
const keepSelector='script,style,textarea,pre,[contenteditable],[translate=no],#title,#navigate,aside,#language,.frow .cut,#fontName,#watchGpu'
function alterText(node){
 const text=node.data,old=originalText.get(node),el=node.parentElement
 if(!el||(!old&&!han.test(text))||el.closest(keepSelector))return
 if(old&&old.after===text&&old.ix===languageIndex())return
 const source=old&&text===old.after?old.source:text
 if(/^[a-z]:[\\/]/i.test(source.trim()))return
 const key=source.trim(),value=T(key)
 const after=key===value?source:source.replace(key,()=>value)
 originalText.set(node,{source,after,ix:languageIndex()})
 if(text!==after)node.data=after
}
function translateAttributes(el){
 if(el.closest(keepSelector+',.frow:not(.fhead)'))return
 let map=sourceAttributes.get(el)
 for(const k of ['title','placeholder','aria-label','alt']){
  let v=el.getAttribute(k)
  if(!v||/^[a-z]:[\\/]/i.test(v))continue
  const old=map?.[k]
  if(!old&&!han.test(v))continue
  if(!map){map={};sourceAttributes.set(el,map)}
  let source=old&&v===old.after?old.source:v,after=T(source)
  map[k]={source,after}
  if(v!==after)el.setAttribute(k,after)
 }
}
function translateTree(root){
 if(root.nodeType===3)return alterText(root)
 if(root.nodeType!==1||root.matches(keepSelector+',svg,path,circle,canvas,img'))return
 const walk=document.createTreeWalker(root,NodeFilter.SHOW_TEXT)
 while(walk.nextNode())alterText(walk.currentNode)
 const selector='[title],[placeholder],[aria-label],img[alt]'
 if(root.matches(selector))translateAttributes(root)
 for(const el of root.querySelectorAll(selector))translateAttributes(el)
}
function watchLanguage(){
 const observer=new MutationObserver(rows=>{
  if(!languageIndex())return
  for(let r of rows){
   if(r.type==='attributes')translateAttributes(r.target)
   else if(r.type==='characterData')alterText(r.target)
   else for(const n of r.addedNodes)if(n.isConnected)translateTree(n)
  }
 })
 observer.observe(document.body,{childList:true,subtree:true,characterData:true,attributes:true,attributeFilter:['title','placeholder','aria-label','alt']})
}
