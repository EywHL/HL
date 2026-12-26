using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Numerics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
partial class Bench {
 public volatile bool stop;
 public volatile string reason="";
 public string mode;
 public Action<double,string> tick;
 public int seconds,threads,mib,coreA,coreB;
 public string root;
 public void Check(){if(stop)throw new OperationCanceledException(reason.Length>0?reason:"用户已停止");}
 public string Run(){
  switch(mode){
   case "pi":return Pi();
   case "latency":return Latency();
   case "sweep":return Sweep();
   case "single":return Cpu(1,false);
   case "multi":return Cpu(threads,false);
   case "cpu":case "both":return Cpu(threads,true);
   case "mem":case "ram":case "fill":return Memory();
   case "band":return Bandwidth();case "chase":return Chase();
   case "speed":case "capacity":return Storage();
   default:throw new InvalidOperationException();
  }
 }
 string Pi(){
  int digits=mib==5000?5000:mib==10000?10000:2000;
  var sw=Stopwatch.StartNew();BigInteger one=BigInteger.Pow(10,digits+16);
  Func<int,BigInteger> atan=x=>{BigInteger a=one/x,sum=0;int i=0;while(a!=0){
   if((i&127)==0){Check();tick(x==5?Math.Min(.69,1.0*i/digits):.84,"高精度计算圆周率");}
   var t=a/(2*i+1);sum+=(i%2==0?t:-t);i++;a/=x*x;
  }return sum;};
  string s=((16*atan(5)-4*atan(239))/BigInteger.Pow(10,16)).ToString(CultureInfo.InvariantCulture);
  sw.Stop();if(!s.StartsWith("314159265358979323846264338327950288419716939937510")||s.Length!=digits+1)throw new Exception("前缀校验失败");
  return "π 小数点后 "+digits+" 位   ·   "+sw.Elapsed.TotalMilliseconds.ToString("F2")+" ms\n3."+s.Substring(1,36)+" … "+s.Substring(s.Length-16);
 }
 static double Kernel(int seed){
  double a=0,b=0,c=0,d=0;for(int i=1;i<=32768;i+=4){
   a+=Math.Sqrt(i+seed);b+=Math.Sqrt(i+seed+1);c+=Math.Sqrt(i+seed+2);d+=Math.Sqrt(i+seed+3);
  }return a+b+c+d;
 }
 string Cpu(int n,bool stress){
  double[] refs=Enumerable.Range(0,32).Select(Kernel).ToArray();
  long[] rounds=new long[n];var start=new ManualResetEventSlim(false);var ready=new CountdownEvent(n);
  Thread[] workers=new Thread[n];var sw=new Stopwatch();int errors=0;
  try{for(int t=0;t<n;t++){
   int ix=t;workers[t]=new Thread(()=>{ready.Signal();start.Wait();long count=0;
    while(!stop&&sw.Elapsed.TotalSeconds<seconds){int k=(int)((count+ix)&31);double v=Kernel(k);
     if(v!=refs[k]){Interlocked.Increment(ref errors);break;}
     count++;if((count&63)==0)Interlocked.Exchange(ref rounds[ix],count);}
    Interlocked.Exchange(ref rounds[ix],count);
   }){IsBackground=true,Priority=ThreadPriority.BelowNormal};workers[t].Start();
  }
  ready.Wait();sw.Start();start.Set();
  while(!stop&&sw.Elapsed.TotalSeconds<seconds&&errors==0){
   tick(sw.Elapsed.TotalSeconds/seconds,n+" 线程   ·   "+rounds.Sum().ToString("N0")+" 轮   ·   "+sw.Elapsed.TotalSeconds.ToString("F0")+" / "+seconds+" s");Thread.Sleep(180);
  }}finally{if(!sw.IsRunning||errors!=0)stop=true;start.Set();foreach(var t in workers)if(t!=null&&t.IsAlive)t.Join();sw.Stop();ready.Dispose();start.Dispose();}
  if(errors!=0)throw new Exception("重复运算校验不一致 · "+errors+" 个线程报错");
  Check();double rate=rounds.Sum()*32768.0/seconds/1e6;
  return rate.ToString("F2")+" Mops/s   ·   "+n+" 线程   ·   "+seconds+" 秒\n"+rounds.Sum().ToString("N0")+" 轮平方根累加，未发现计算不一致";
 }
 [DllImport("kernel32.dll")]static extern IntPtr GetCurrentThread();
 [DllImport("kernel32.dll")]static extern UIntPtr SetThreadAffinityMask(IntPtr t,UIntPtr mask);
 volatile int flag;
 string Sweep(){int n=Math.Min(64,Environment.ProcessorCount);if(n<2)throw new Exception("需要两个逻辑处理器");var lines=new List<string>();for(int i=0;i<n;i++){Check();if(i==coreA)continue;coreB=i;tick(lines.Count/(double)(n-1),"CPU "+coreA+" ⇄ "+coreB);lines.Add(Latency().Split((char)10)[0]);}return String.Join(Environment.NewLine,lines);}
 string Latency(){
  if(coreA<0||coreB<0||coreA==coreB||Math.Max(coreA,coreB)>=Math.Min(64,Environment.ProcessorCount))throw new Exception("请选择两个不同的可用逻辑处理器");
  int ready=0;bool end=false;var timer=Stopwatch.StartNew();
  var other=new Thread(()=>{var ok=SetThreadAffinityMask(GetCurrentThread(),new UIntPtr(1UL<<coreB));
   Interlocked.Exchange(ref ready,ok==UIntPtr.Zero?-1:1);
   while(!Volatile.Read(ref end)&&!stop&&timer.ElapsedMilliseconds<6000){if(flag==1)flag=0;else Thread.SpinWait(1);}
  }){IsBackground=true};var old=SetThreadAffinityMask(GetCurrentThread(),new UIntPtr(1UL<<coreA));
  if(old==UIntPtr.Zero)throw new Exception("逻辑处理器不可用");var samples=new List<double>();
  try{other.Start();while(Volatile.Read(ref ready)==0&&timer.ElapsedMilliseconds<1500)Thread.Sleep(1);
   if(ready!=1)throw new Exception("无法绑定目标线程");
   for(int k=0;k<12;k++){Check();var sw=Stopwatch.StartNew();
    for(int i=0;i<20000;i++){flag=1;int spin=0;while(flag==1){Thread.SpinWait(1);if(++spin%4096==0){Check();if(timer.ElapsedMilliseconds>5000)throw new Exception("调度超时，请换一对逻辑处理器");}}}
    sw.Stop();if(k>0)samples.Add(sw.ElapsedTicks*1e9/Stopwatch.Frequency/40000.0);
   }
  }finally{Volatile.Write(ref end,true);if(other.IsAlive)other.Join();SetThreadAffinityMask(GetCurrentThread(),old);}
  samples.Sort();return samples[5].ToString("F1")+" ns   ·   CPU "+coreA+" ⇄ "+coreB+"\n逻辑处理器间握手半往返中位数，包含同步与调度开销";
 }
 static uint Pattern(uint i,uint key){unchecked{uint x=(i^key)*0x7feb352du;x^=x>>15;x*=0x846ca68bu;return x^(x>>16);}}
 const int MB=1048576;
 [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr sa,uint create,uint flags,IntPtr tmpl);
 
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool WriteFile(SafeFileHandle f,IntPtr buf,int len,IntPtr written,IntPtr ov);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool ReadFile(SafeFileHandle f,IntPtr buf,int len,IntPtr got,IntPtr ov);
 [DllImport("kernel32.dll")]static extern IntPtr VirtualAlloc(IntPtr p,UIntPtr size,uint mode,uint protect);
 [DllImport("kernel32.dll")]static extern bool VirtualFree(IntPtr p,UIntPtr size,uint type);
 static void IOFail(){throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());}
 unsafe string Capacity(string dir,long size){
  int seed=Guid.NewGuid().GetHashCode();byte[] buffer=new byte[MB];long verified=0;
  for(int phase=0;phase<2;phase++){
   for(long start=0;start<size;start+=512){
    Check();string file=Path.Combine(dir,"verify"+start+".tmp");
    using(var f=new FileStream(file,phase==0?FileMode.CreateNew:FileMode.Open,phase==0?FileAccess.Write:FileAccess.Read,FileShare.None,65536,phase==0?FileOptions.WriteThrough:FileOptions.SequentialScan)){
     for(long i=start;i<Math.Min(size,start+512);i++){
      Check();int len=0;
      if(phase==1)while(len<MB){int n=f.Read(buffer,len,MB-len);if(n<=0)throw new IOException("读取不完整");len+=n;}
      uint key=Pattern((uint)i,(uint)seed);fixed(byte* ptr=buffer){var a=(uint*)ptr;for(uint j=0;j<MB/4;j++){
       uint v=Pattern(j,key);if(phase==0)a[j]=v;else if(a[j]!=v)throw new IOException("校验失败，偏移 "+i+" MB。可能为扩容盘、坏块或连接故障。");
      }}
      if(phase==0)f.Write(buffer,0,MB);else verified++;
      if(i%8==0)tick((phase+i/(double)size)/2,(phase==0?"写入":"验证")+"   "+i+" / "+size+" MB");
     }if(phase==0)f.Flush(true);
    }
   }
  }return root+"   ·   "+verified+" MB 写入及读回一致\n仅确认所测范围，不能保证未覆盖区域或长期寿命";
 }
 public static DriveInfo Validate(string root){
  if(root==null||!System.Text.RegularExpressions.Regex.IsMatch(root,@"^[A-Z]:\\$"))throw new Exception("请选择本地盘符");
  var d=new DriveInfo(root);if(!d.IsReady||(d.DriveType!=DriveType.Fixed&&d.DriveType!=DriveType.Removable))throw new Exception("设备不可用");
  return d;
 }
 string Storage(){
  var d=Validate(root);bool cap=mode=="capacity";
  if(cap&&d.Name.Equals(Path.GetPathRoot(Environment.SystemDirectory),StringComparison.OrdinalIgnoreCase))throw new Exception("容量验证不可选择系统盘");
  long free=d.AvailableFreeSpace/MB;long size=cap&&mib==0?free-256:mib;
  if(cap&&size>4194304L)throw new Exception("全测超出 4 TiB，请改用抽查或更小的存储卡");
  if(size<1||size+(cap?256:1024)>free)throw new Exception("剩余空间不足，请更换容量");
  string dir=Path.Combine(d.RootDirectory.FullName,"HL-Test-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);
  try{return cap?Capacity(dir,size):Speed(dir);}
  finally{try{foreach(var p in Directory.GetFiles(dir,"*.tmp"))if(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(p),@"^(stream|verify)\d+\.tmp$"))File.Delete(p);Directory.Delete(dir,false);}
   catch{throw new IOException("临时文件未能全部清理，请检查 "+dir);}}
 }
}
