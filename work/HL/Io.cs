using System;
using System.Diagnostics;
using System.Threading;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
partial class Bench {
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool GetOverlappedResult(SafeFileHandle f,IntPtr ov,out int bytes,bool wait);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool CancelIoEx(SafeFileHandle f,IntPtr ov);
 sealed class Slot:IDisposable{
  public IntPtr ov,buf;
  public EventWaitHandle signal;
  public bool pending;
  public long start;
  public void Init(int n){
   signal=new EventWaitHandle(false,EventResetMode.ManualReset);
   ov=Marshal.AllocHGlobal(32);
   buf=VirtualAlloc(IntPtr.Zero,(UIntPtr)MB,0x3000,4);if(buf==IntPtr.Zero)IOFail();
   var arr=new byte[MB];new Random(n+70).NextBytes(arr);Marshal.Copy(arr,0,buf,MB);
  }
  public void Submit(SafeFileHandle f,bool write,int length,long pos){
   signal.Reset();Marshal.WriteInt64(ov,0,0);Marshal.WriteInt64(ov,8,0);
   Marshal.WriteInt64(ov,16,pos);Marshal.WriteIntPtr(ov,24,signal.SafeWaitHandle.DangerousGetHandle());
   start=Stopwatch.GetTimestamp();
   bool ok=write?WriteFile(f,buf,length,IntPtr.Zero,ov):ReadFile(f,buf,length,IntPtr.Zero,ov);
   if(!ok&&Marshal.GetLastWin32Error()!=997)IOFail();
   pending=true;
  }
  public long Wait(SafeFileHandle f,int length){
   int bytes;bool ok=GetOverlappedResult(f,ov,out bytes,true);pending=false;
   if(!ok)IOFail();if(bytes!=length)throw new IOException("设备未完成一次 I/O");
   return Stopwatch.GetTimestamp()-start;
  }
  public void Dispose(){if(signal!=null)signal.Dispose();if(buf!=IntPtr.Zero)VirtualFree(buf,UIntPtr.Zero,0x8000);if(ov!=IntPtr.Zero)Marshal.FreeHGlobal(ov);}
 }
 string Speed(string dir){
  int queue=threads==4?4:1;string result="";double score=1;
  string path=Path.Combine(dir,"stream0.tmp");
  using(var f=CreateFile(path,0xc0000000,0,IntPtr.Zero,1,0xe0000080u,IntPtr.Zero)){
   if(f.IsInvalid)IOFail();var slots=new Slot[queue];var waits=new WaitHandle[queue];
   try{
    for(int i=0;i<queue;i++){slots[i]=new Slot();slots[i].Init(i);waits[i]=slots[i].signal;}
    for(int step=0;step<4;step++){
     bool write=step%2==0,random=step>=2;int block=random?4096:MB,ops=random?4096:mib;
     string desc=(random?"4K 随机":"1M 顺序")+(write?"写入":"读取");tick(step/4.0,desc+" · QD"+queue);
     var rng=new Random(719+step);int sent=0,done=0;long totalTicks=0;
     var sw=Stopwatch.StartNew();
     while(done<ops){
      Check();
      for(int j=0;j<queue&&sent<ops;j++)if(!slots[j].pending){
       long pos=random?(long)rng.Next(mib*256)*4096:(long)sent*MB;
       slots[j].Submit(f,write,block,pos);sent++;
      }
      int ix=WaitHandle.WaitAny(waits,250);
      if(ix==WaitHandle.WaitTimeout)continue;
      totalTicks+=slots[ix].Wait(f,block);slots[ix].signal.Reset();done++;
      if(done%128==0)tick((step+done/(double)ops)/4,desc+" · QD"+queue+" · "+done+" / "+ops);
     }
     sw.Stop();double rate=block*(double)ops/1e6/sw.Elapsed.TotalSeconds;score*=rate;
     result+=desc+"   "+rate.ToString("F1")+" MB/s   ·   "+(totalTicks*1000.0/Stopwatch.Frequency/ops).ToString("F3")+" ms/次\n";
    }
   }finally{
    CancelIoEx(f,IntPtr.Zero);
    foreach(var s in slots)if(s!=null){if(s.pending){int bytes;GetOverlappedResult(f,s.ov,out bytes,true);}s.Dispose();}
   }
  }
  return result+"HL 存储分 "+Math.Round(Math.Pow(score,.25)*10)+"   ·   "+root+"   ·   "+mib+" MB   ·   QD"+queue;
 }
}
