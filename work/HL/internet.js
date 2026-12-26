let speedState={}
function netView(){
 return stack(panel('网络适配器 '+hint('网卡'),'<div id="cardList">正在读取网卡…</div>',btn('刷新',"send('local','cards')"))+
 '<section>'+ grid(panel('网络测速 '+hint('网络测速'),'<div id="meter"></div>'+row(list('netSize',[[4,'快速　↓ 4 / ↑ 1 MB'],[16,'标准　↓ 16 / ↑ 4 MB'],[64,'大流量　↓ 64 / ↑ 16 MB']],dataCap,'dataCap=+this.value')+btn('开始测速',"netRun('speed')",'solid'),'wrap')+'<p>经系统默认网络收发测试数据</p>')+
 panel('连通性 '+hint('连通性'),row('<input id="netHost" class="grow" value="'+esc(netHost)+'" placeholder="输入域名或 IP" oninput="netHost=this.value">'+btn('填入网关','setGateway()','flat'),'wrap')+row(btn('Ping 诊断',"netRun('ping')")+btn('DNS 解析',"netRun('dns')")+btn('查询公网 IP',"netRun('public')"),'wrap')+'<small>查询公网 IP 会连接 Cloudflare，返回当前出口地址。</small><div id="speedStats"></div>'))+'</section>'+

 '<div>'+panel('测试结果','<div id="netOutput"></div>',btn('停止',"send('network','cancel')",'netCancel'))+'</div>'+

 '<div id="netDetail"></div><div id="netHistory"></div>')
}
function meterValue(d){
 speedState[d.up?'up':'down']=d.value;speedState.now=d;drawMeter()
}
function drawMeter(){
 if(!$('#meter'))return
 let d=speedState.now,v=d?.value??0
 const end=Math.min(1,Math.log10(1+v)/4)
 const ring='M34 144 A94 94 0 1 1 206 144'
 $('#meter').innerHTML=`<svg viewBox="0 0 240 166" dir="ltr"><defs><linearGradient id="arc"><stop stop-color="#589bff"/><stop offset="1" stop-color="var(--green)"/></linearGradient></defs>
 <g fill="none" stroke-width="11" stroke-linecap="round"><path d="${ring}" stroke="var(--line)"/><path d="${ring}" stroke="url(#arc)" pathLength="100" stroke-dasharray="${end*100} 100"/></g>
 <text x="120" y="68">${d?(d.up?'↑':'↓')+' '+Math.floor(d.pct)+'%':'HL'}</text><text x="120" y="109" font-size="32" font-weight="600">${d?fmt(v,'',2):'—'}</text><text x="120" y="133">Mbps</text></svg>`
 $('#speedStats').innerHTML=statRow([['下载 ↓',fmt(speedState.down,'Mbps',2)],['上传 ↑',fmt(speedState.up,'Mbps',2)],['HTTPS',netOutput['HTTPS 往返']?.split('（')[0]||'—']])
}
