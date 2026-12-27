using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
class Test{
 static void Main(){
  var b=new Bench{mib=2000,mode="pi",tick=(p,s)=>{}};
  var x=b.Run();Console.WriteLine(x);if(!x.EndsWith("1339047802759009"))throw new Exception("Pi mismatch");
  b.mode="mem";b.mib=64;b.threads=2;for(int i=1;i<=6;i++){b.pattern=i;Console.WriteLine(b.Run());} Bench.ErrorTest();
  b.stop=true;try{b.Run();throw new Exception("cancellation error");}catch(OperationCanceledException){Console.WriteLine("cancellation ok");}
  b.stop=false;b.mode="latency";b.coreA=0;b.coreB=0;try{b.Run();throw new Exception("validation missing");}catch(Exception e){Console.WriteLine(e.Message);}
  try{Bench.Validate(@"C:\folder");throw new Exception("bad path accepted");}catch(Exception e){Console.WriteLine(e.Message);}
 }
}

class Hardware{
 [StructLayout(LayoutKind.Sequential)]public struct Mem {public uint length,load;public ulong total,free,page,availpage,virt,availvirt,extended;}
 [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref Mem m);
 public static Mem Memory(){var m=new Mem();m.length=64;GlobalMemoryStatusEx(ref m);return m;}
}
partial class Bench{ public static void ErrorTest(){var p=Reserve(8);try{for(int i=0;i<6;i++){Block(p,2,13,i,false);Marshal.WriteInt32(p,128,~Marshal.ReadInt32(p,128));if(Block(p,2,13,i,true)!=32)throw new Exception("miscompare failed");}Console.WriteLine("six corruption tests passed");}finally{VirtualFree(p,UIntPtr.Zero,0x8000);}}}
