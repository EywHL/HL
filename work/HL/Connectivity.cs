using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using D=System.Collections.Generic.Dictionary<string,object>;

partial class Desk {
 static string Field(D d,string key){
  object x;if(d==null||!d.TryGetValue(key,out x))return "";
  return x is string[]?String.Join("  ",(string[])x):Convert.ToString(x);
 }
 bool cardsBusy;
 async void LocalView(string type){
  if(type!="cards"||cardsBusy)return;
  cardsBusy=true;
  try{Send("adapters",await Task.Run(()=>Adapters()));}
  catch(Exception e){Send("adapters",new object[0]);Send("error",e.Message);}
  finally{cardsBusy=false;}
 }
 [System.Runtime.InteropServices.DllImport("iphlpapi.dll")]
 static extern uint GetBestInterface(uint address,out uint index);
 static List<object> Adapters(){
  uint route;if(GetBestInterface(0x01010101,out route)!=0)route=0;
  var list=new List<object>();
  foreach(var card in NetworkInterface.GetAllNetworkInterfaces()){
   if(card.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
   try{
    var addr=card.GetIPProperties();
    var v4=addr.UnicastAddresses.Where(a=>a.Address.AddressFamily==AddressFamily.InterNetwork);
    bool primary=false;string dhcp="";try{var ipv4=addr.GetIPv4Properties();primary=route>0&&ipv4.Index==route;dhcp=ipv4.IsDhcpEnabled?"自动":"手动";}catch{}
    long down=-1,up=-1,inErr=-1,outErr=-1,speed=-1;
    try{var stat=card.GetIPStatistics();down=stat.BytesReceived;up=stat.BytesSent;inErr=stat.IncomingPacketsWithErrors;outErr=stat.OutgoingPacketsWithErrors;}catch{}
    try{speed=card.Speed;}catch{}
    list.Add(new{id=card.Id,name=card.Name,model=card.Description,kind=card.NetworkInterfaceType.ToString(),online=card.OperationalStatus==OperationalStatus.Up,status=card.OperationalStatus.ToString(),
     mac=String.Join(":",card.GetPhysicalAddress().GetAddressBytes().Select(x=>x.ToString("X2"))),
     ip=String.Join(", ",v4.Select(a=>a.Address.ToString())),mask=String.Join(", ",v4.Select(a=>a.IPv4Mask.ToString())),
     ipv6=String.Join(", ",addr.UnicastAddresses.Where(a=>a.Address.AddressFamily==AddressFamily.InterNetworkV6).Select(a=>a.Address.ToString())),
     gateway=String.Join(", ",addr.GatewayAddresses.Select(x=>x.Address.ToString())),dns=String.Join(", ",addr.DnsAddresses.Select(x=>x.ToString())),
     primary,speed,dhcp,down,up,inErr,outErr,t=Stopwatch.GetTimestamp()*1000.0/Stopwatch.Frequency});
   }catch(NetworkInformationException){}catch(NotSupportedException){}
  }
  return list;
 }

 CancellationTokenSource netJob;
 const string speedOrigin="https://speed.cloudflare.com";
 static HttpWebRequest Https(string url){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12; // The Framework compiler otherwise defaults to legacy TLS.
  var r=(HttpWebRequest)WebRequest.Create(url);
  r.Timeout=15000;r.ReadWriteTimeout=15000;r.AllowAutoRedirect=false;r.UseDefaultCredentials=false;
  r.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
  r.UserAgent="HL/8";return r;
 }
 static string ExitIP(CancellationToken ct){
  var req=Https("https://www.cloudflare.com/cdn-cgi/trace");
  using(ct.Register(req.Abort))
  using(var resp=(HttpWebResponse)req.GetResponse())
  using(var reader=new System.IO.StreamReader(resp.GetResponseStream())){
   for(int i=0;i<64;i++){
    var s=reader.ReadLine();if(s==null)break;
    IPAddress ip;if(s.StartsWith("ip=")&&IPAddress.TryParse(s.Substring(3),out ip))return ip.ToString();
   }
  }
  throw new Exception("服务没有返回公网地址");
 }
 static double Transfer(bool upload,int amount,CancellationToken ct,string site,Action<int> tick=null){
  string url=site=="cf"?speedOrigin+(upload?"/__up?":"/__down?bytes="+amount+"&"):
   (site=="ams"?"https://ams.speedtest.clouvider.net/backend/":"https://librespeed.a573.net/backend/")+(upload?"empty.php?":"garbage.php?ckSize="+(amount/1048576)+"&");
  var req=Https(url+"hl="+Guid.NewGuid().ToString("N"));
  var buf=new byte[65536];
  if(upload){req.Method="POST";req.ContentType="application/octet-stream";req.ContentLength=amount;req.AllowWriteStreamBuffering=false;new Random().NextBytes(buf);}
  using(ct.Register(req.Abort)){
   var sw=Stopwatch.StartNew();
   if(upload)using(var stream=req.GetRequestStream()){
    for(int pos=0;pos<amount;pos+=buf.Length){ct.ThrowIfCancellationRequested();int chunk=Math.Min(buf.Length,amount-pos);stream.Write(buf,0,chunk);if(tick!=null)tick(chunk);}
   }
   using(var resp=(HttpWebResponse)req.GetResponse())
   using(var stream=resp.GetResponseStream()){
    if((int)resp.StatusCode/100!=2||(!upload&&resp.ContentType.StartsWith("text/html")))throw new Exception("测速站返回异常，请检查联网认证");
    int count=0,n;
    while((n=stream.Read(buf,0,buf.Length))>0){
     ct.ThrowIfCancellationRequested();count+=n;if(!upload&&tick!=null)tick(n);
     if(count>(upload?65536:amount))throw new Exception("响应长度异常");
    }
    if(!upload&&count!=amount)throw new Exception("下载不完整");
   }
   return Math.Max(.001,sw.Elapsed.TotalMilliseconds);
  }
 }
 async void NetworkTest(string op,string host,int amount,string site="tokyo"){
  if(op=="cancel"){if(netJob!=null)netJob.Cancel();return;}
  if(netJob!=null)return;
  var c=netJob=new CancellationTokenSource();c.CancelAfter(75000);var ct=c.Token;
  Action<string,string> report=(k,v)=>Send("netStep",new{k,v});
  try{
   await Task.Run(()=>{
    if(op=="public"){report("公网 IP",ExitIP(ct));return;}
    if(op=="speed"){
     if(amount!=4&&amount!=16&&amount!=64)throw new Exception("请选择测试量");
     report("阶段","预热连接");
     double latency=Transfer(true,0,ct,site);
     report("HTTPS 往返",Math.Round(latency)+" ms（含连接）");
     foreach(bool up in new[]{false,true}){
      var title=up?"上传":"下载";int bytes=amount*1048576/(up?4:1);
      report("阶段",title+"中…");
      var sw=Stopwatch.StartNew();
      int done=0,last=-200;
      Action<int> tick=n=>{
       var received=Interlocked.Add(ref done,n);int now=(int)sw.ElapsedMilliseconds,old=last;
       if(now>0&&now-old>=120&&Interlocked.CompareExchange(ref last,now,old)==old)Send("speedSample",new{up,value=received*.008/now,pct=100d*received/bytes});
      };
      var jobs=Enumerable.Range(0,2).Select(i=>Task.Run(()=>Transfer(up,bytes/2,ct,site,tick),ct)).ToArray();
      Task.WaitAll(jobs,ct);var ms=sw.Elapsed.TotalMilliseconds;
      Send("speedSample",new{up,value=bytes*.008/ms,pct=100});
      report(title,String.Format("{0:0.00} Mbps　·　{1:0.00} MB/s",bytes*.008/ms,bytes*.001/ms));
     }
     report("阶段","已完成");return;
    }
    if(op!="ping"&&op!="dns")throw new Exception("未知项目");
    host=host.Trim();
    if(host.Length>253||Uri.CheckHostName(host)==UriHostNameType.Unknown)throw new Exception("请输入单个域名或 IP，不含协议、路径和端口");
    IPAddress ip;
    if(!IPAddress.TryParse(host,out ip)){
     var sw=Stopwatch.StartNew();
     var lookup=Dns.GetHostAddressesAsync(host);if(!lookup.Wait(8000,ct))throw new Exception("解析超时");
     var ips=lookup.Result;if(ips.Length==0)throw new Exception("没有找到地址");
     ip=ips.FirstOrDefault(x=>x.AddressFamily==AddressFamily.InterNetwork)??ips[0];
     report("系统解析",sw.ElapsedMilliseconds+" ms　·　"+String.Join(", ",ips.Select(x=>x.ToString())));
    }else if(op=="dns"){report("IP 地址",ip.ToString());return;}
    if(op=="dns")return;
    report("目标",ip.ToString());var times=new List<long>();var samples=new List<string>();
    using(var p=new Ping())for(int i=1;i<=10;i++){
     ct.ThrowIfCancellationRequested();
     var reply=p.Send(ip,1200);bool ok=reply.Status==IPStatus.Success;
     if(ok)times.Add(reply.RoundtripTime);
     samples.Add(ok?reply.RoundtripTime.ToString():"×");report("往返时间 · ms",String.Join("　",samples));
     report("丢包",String.Format("{0} / {1}　·　{2:0.#}%",i-times.Count,i,100d*(i-times.Count)/i));
     if(times.Count>0)report("最小 / 平均 / 最大",String.Format("{0} / {1:0.0} / {2} ms",times.Min(),times.Average(),times.Max()));
     if(times.Count>1)report("平均抖动",times.Zip(times.Skip(1),(x,y)=>Math.Abs(x-y)).Average().ToString("0.0")+" ms");
     if(i<10)ct.WaitHandle.WaitOne(400);
    }
   });
  }catch(Exception e){report("阶段","未完成");report("提示",ct.IsCancellationRequested?"已停止或超时":e.GetBaseException().Message);}
  finally{netJob=null;c.Dispose();Send("netEnd",true);}
 }
}
