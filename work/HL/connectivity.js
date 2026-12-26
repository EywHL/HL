Object.assign(guide,{
 '网卡':'选择网卡查看它的 IP、MAC、网关和 DNS。虚拟网卡也会显示。链路速率是系统报告的接口速率，外网速度还受宽带和目标服务器影响。流量累计值可能在重启或重连后清零。',
 '网络测速':'点击开始才会向默认测速站（A573）收发测试数据，使用系统当前网络路径，可能经由 VPN 或代理。两路传输统计实际字节量与总用时，包含网络往返开销。小流量模式受延迟影响较大。\n\n1 MB/s 约等于 8 Mbps。测速占用带宽，可能产生流量费用。上传内容为临时生成的测试字节。',
 '连通性':'Ping 每轮向一个地址发送 10 次 ICMP 回显。逐次结果中 × 表示未收到正常回复。抖动取相邻成功往返时间之差的绝对值平均值。目标可以拒绝回显，所以丢包 100% 时还需检查 DNS 和网页是否能访问。\n\n系统解析包含本地缓存。先测试网关可帮助排查局域网，再输入域名检查外部连通性。'
})
let netCards=[],cardKey='',lastCard,netBusy=false,netOutput={},netTitle='',netHost='',netSite="tokyo",dataCap=4,netHistory=[]
function mountConnection(){
 if($('#cardList')){
  if(netCards.length)drawCards()
  send('local','cards')

 }
 if($('#netOutput')){drawNetTest()}
}
function setGateway(){
 const gw=netCards.find(x=>x.id===cardKey)?.gateway||netCards.find(x=>x.online&&x.gateway)?.gateway
 if(!gw){send('local','cards');return toast('请先在网卡页查看可用网关')}
 $('#netHost').value=netHost=gw.split(',')[0]
}
function netRun(op){
 if(netBusy)return toast('请先停止当前测试')
 if((op==='ping'||op==='dns')&&!netHost.trim())return toast('请输入域名或 IP')
 netTitle=({ping:'Ping',speed:'测速',public:'公网 IP',dns:'DNS'})[op]
 if(op==='speed')speedState={};netOutput={};netBusy=true;drawNetTest();send('network',op,{host:netHost,amount:dataCap,site:netSite})
}
function drawNetTest(){
 if(!$('#netOutput'))return
 drawMeter();$('.netCancel').hidden=!netBusy
 $('#netOutput').innerHTML=!netTitle?tip('选择上方项目开始，测试记录只保留到退出。'):row(tag(netTitle)+(netBusy?'检测中…':''))+kv(netOutput)
 $('#netHistory').innerHTML=netHistory.length?panel('本次记录',table('时间|项目|结果',netHistory)):''
}
function finishNet(){
 netBusy=false;netHistory.unshift([new Date().toLocaleTimeString(localeCodes[languageIndex()]),netTitle,Object.entries(netOutput).filter(([k])=>k!=='阶段').map(([k,v])=>k+'　'+v).join('　')]);netHistory.length=Math.min(netHistory.length,20);drawNetTest()
}
function drawCards(){
 if(!$('#cardList'))return
 let a=netCards.find(x=>x.id===cardKey)||netCards.find(x=>x.online&&x.primary)||netCards.find(x=>x.online&&x.gateway&&x.ip)||netCards[0]
 if(!a){$('#cardList').innerHTML=tip('未读取到网卡');$('#netDetail').innerHTML='';return}
 cardKey=a.id
 let pick=netCards.map(c=>[c.id,c.name+(c.primary?'　·　默认出口':'')+'　·　'+(c.online?'已连接':'未连接')])
 let listKey=JSON.stringify(pick)
 if($('#cardList').dataset.key!==listKey){
  $('#cardList').dataset.key=listKey
  $('#cardList').innerHTML=row(list('cardPick',pick,cardKey,'cardKey=this.value;drawCards()')+'<span id="nicName" class="sub grow"></span>','wrap')
 }
 $('#nicName').textContent=a.model
 lastCard=a
 let info=detail({'IPv4':a.ip,'子网掩码':a.mask,'IPv6':a.ipv6,'网关':a.gateway,'DNS':a.dns,'IPv4 配置':a.dhcp})
 let link=detail({'接口类型':a.kind,'物理地址':a.mac,'链路速率':a.online&&a.speed>0?fmt(a.speed/1e6,'Mbps'):'','累计接收':a.down>=0?fmt(a.down/1048576,'MB',2):'','累计发送':a.up>=0?fmt(a.up/1048576,'MB',2):'','接收 / 发送错误':a.inErr>=0&&a.outErr>=0?a.inErr+' / '+a.outErr:''})
 const box=$('#netDetail')
 let html=grid(panel('IP 与路由',info||tip('此网卡没有地址'),a.ip?btn('复制 IPv4',"send('copyHex',lastCard.ip.split(',')[0])",'flat'):'')+panel('链路与统计',link))
 if(box.dataset.val!==html){box.dataset.val=html;box.innerHTML=html}
}
