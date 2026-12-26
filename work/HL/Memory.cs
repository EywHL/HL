using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
partial class Bench{
 public int pattern;
 static long sink;
 public static int Limit(){
  var m=Hardware.Memory();
  long free=(long)(Math.Min(m.free,m.availpage)/MB);
  long reserve=Math.Max(1536,(long)(m.total/MB/16));
  return (int)Math.Min(1048576,Math.Max(0,(free-reserve)/8*8));
 }
 static void Guard(){
  var m=Hardware.Memory();
  if(Math.Min(m.free,m.availpage)<Math.Max(1024UL*MB,m.total/32))throw new Exception("系统可用内存过低，已停止并释放测试区。");
 }
 static IntPtr Reserve(int size){
  var p=VirtualAlloc(IntPtr.Zero,new UIntPtr((ulong)size*MB),0x3000,4);
  if(p==IntPtr.Zero)throw new Exception("内存提交失败，请降低分配容量");return p;
 }
 static string[] labels={"地址随机","反码","交替位","循环单比特","全零 / 全一","地址异或"};
 static unsafe int Block(IntPtr ptr,int id,int pass,int pat,bool check){
  uint* a=(uint*)ptr;uint seed=Pattern((uint)id,(uint)(pass+131));uint bit=1U<<(pass%32);
  for(int i=0;i<2097152;i++){
   uint v;
   switch(pat){
    case 0:v=Pattern((uint)i,seed);break;
    case 1:v=~Pattern((uint)i,seed^0x94ad11U);break;
    case 2:v=((i+pass)&1)==0?0xaaaaaaaaU:0x55555555U;break;
    case 3:v=(i&1)==0?bit:~bit;break;
    case 4:v=(pass&1)==0?0U:0xffffffffU;break;
    default:v=seed^(uint)i;break;
   }
   if(check){if(a[i]!=v)return i;}else a[i]=v;
  }
  return -1;
 }
 string Memory(){
  bool once=mode=="mem";int chunks=mib/8,degree=Math.Min(threads,chunks);
  if(chunks<1||mib>Limit())throw new Exception("当前可用内存已变化，请调低容量后重试。");
  IntPtr[] blocks=new IntPtr[chunks];var sw=Stopwatch.StartNew();int pass=0,allocated=0;long checkedMB=0;bool finish=false;
  var notify=Stopwatch.StartNew();var opts=new ParallelOptions{MaxDegreeOfParallelism=degree};
  try{
   while(!finish){
    int pat=pattern>0?Math.Min(5,pattern-1):pass%6;
    for(int phase=0;phase<2&&!finish;phase++){
     for(int j=0;j<chunks;){
      Check();Guard();
      int end=Math.Min(chunks,j+Math.Max(4,degree*2));int start=j;
      Parallel.For(start,end,opts,(k)=>{
       if(stop)return;
       if(blocks[k]==IntPtr.Zero){blocks[k]=Reserve(8);Interlocked.Add(ref allocated,8);}
       int bug=Block(blocks[k],k,pass,pat,phase==1);
       if(bug!=-1)throw new Exception("读回不一致 · 第 "+(pass+1)+" 轮 · "+labels[pat]+" · 测试区偏移 "+((long)k*8*MB+4L*bug)+" 字节");
       if(phase==1)Interlocked.Add(ref checkedMB,8);
      });
      j=end;Check();
      if(notify.ElapsedMilliseconds>=140||j==chunks){notify.Restart();
       tick(once?(phase*chunks+j)/(2d*chunks):Math.Min(1,sw.Elapsed.TotalSeconds/seconds),
        (phase==0?"写入":"校验")+" · "+labels[pat]+" · 第 "+(pass+1)+" 轮 · 已分配 "+allocated+" MB · 已校验 "+checkedMB+" MB · "+sw.Elapsed.TotalSeconds.ToString("F1")+" s");}
      if(!once&&sw.Elapsed.TotalSeconds>=seconds){finish=true;break;}
     }
    }
    pass++;if(once)break;
   }
   if(checkedMB==0)throw new Exception("本次仅完成分配和部分写入，未读回。请延长时间或减小容量。");
   return "已分配 "+allocated+" MB · "+degree+" 路并行 · "+sw.Elapsed.TotalSeconds.ToString("F1")+" 秒\n已校验 "+checkedMB+" MB · "+(checkedMB/mib)+" 整轮 · 已验区域 0 个错误\n"+(pattern==0?"轮换模式，完成 "+Math.Min(6,checkedMB/mib)+" 种完整模式":labels[Math.Min(5,pattern-1)]);
  }finally{foreach(var p in blocks)if(p!=IntPtr.Zero)VirtualFree(p,UIntPtr.Zero,0x8000);}
 }
 static unsafe long Stream(IntPtr x,IntPtr y,int j,int op,int round){
  long* a=(long*)x+j*131072;long* b=(long*)y+j*131072;long s=0,t=0,u=0,v=0;
  if(op==0){for(int i=0;i<131072;i+=4){s+=a[i];t+=a[i+1];u+=a[i+2];v+=a[i+3];}}
  else if(op==1){for(int i=0;i<131072;i++)a[i]=i+round+j;}
  else Buffer.MemoryCopy(a,b,MB,MB);
  return s+t+u+v;
 }
 string Bandwidth(){
  int mb=Limit()>=512?256:64;if(Limit()<mb*2)throw new Exception("可用物理内存不足");
  IntPtr x=Reserve(mb),y=IntPtr.Zero;
  try{y=Reserve(mb);var options=new ParallelOptions{MaxDegreeOfParallelism=threads};string result="";
   for(int op=-1;op<3;op++){int count=0;var sw=Stopwatch.StartNew();
    do{Check();Guard();
     Parallel.For(0,mb,options,j=>{if(!stop)Interlocked.Add(ref sink,Stream(x,y,j,op<0?1:op,count));});count++;
     if(op>=0&&count%6==0)tick((op+Math.Min(1,sw.Elapsed.TotalSeconds/1.3))/3,"内存"+new[]{"读取","写入","复制"}[op]+" · "+threads+" 线程");
    }while(op>=0&&sw.Elapsed.TotalSeconds<1.3);
    if(op>=0)result+=new[]{"读取","写入","复制"}[op]+"  "+(mb*(double)MB*count/1e9/sw.Elapsed.TotalSeconds).ToString("F2")+" GB/s\n";
   }Check();return result+threads+" 线程 · 工作区 "+mb+" MB × 2 · 复制仅计有效载荷";
  }finally{if(y!=IntPtr.Zero)VirtualFree(y,UIntPtr.Zero,0x8000);VirtualFree(x,UIntPtr.Zero,0x8000);}
 }
 string Chase(){
  string output="";int index=0;
  foreach(int kb in new[]{32,512,8192,131072}){
   Check();Guard();tick(index++/4.0,kb+" KB 随机依赖访问");
   int n=kb*16;var a=new int[n*16];var order=Enumerable.Range(0,n).ToArray();var random=new Random(17);
   for(int i=n-1;i>0;i--){int j=random.Next(i+1);int tmp=order[i];order[i]=order[j];order[j]=tmp;}
   for(int i=0;i<n;i++)a[order[i]*16]=order[(i+1)%n]*16;
   int pos=0;var times=new List<double>();
   for(int round=0;round<6;round++){Check();var sw=Stopwatch.StartNew();for(int j=0;j<524288;j++)pos=a[pos];sw.Stop();if(round>0)times.Add(sw.ElapsedTicks*1e9/Stopwatch.Frequency/524288);}
   Interlocked.Add(ref sink,pos);times.Sort();output+=(kb>=1024?kb/1024+" MB":kb+" KB")+"   "+times[2].ToString("F2")+" ns\n";
  }return output+"随机指针追逐 · 64 B 步幅 · 五轮中位数";
 }
}
