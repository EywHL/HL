using System;
using System.IO;
using Microsoft.Win32;
using System.Runtime.InteropServices;
namespace HL {
 sealed class AmdTemperature:IDisposable{
  const string lib="atiadlxx.dll";
  delegate IntPtr Alloc(int size);
  static readonly Alloc Allocate=Marshal.AllocHGlobal;
  [DllImport(lib),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_Main_Control_Create(Alloc a,int connected,out IntPtr ctx);
  [DllImport(lib),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_Main_Control_Destroy(IntPtr ctx);
  [DllImport(lib),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_Adapter_NumberOfAdapters_Get(IntPtr ctx,out int count);
  [DllImport(lib),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int ADL2_New_QueryPMLogData_Get(IntPtr ctx,int index,[In,Out]int[] values);
  IntPtr context;
  int adapter=-1;
  readonly int[] block=new int[513];
  public double Read(){
   if(context==IntPtr.Zero||adapter<0)return -1;
   try{return Sample(adapter);}catch{return -1;}
  }
  double Sample(int id){
   Array.Clear(block,0,block.Length);block[0]=block.Length*4;
   // ADL_PMLOG_TEMPERATURE_CPU is the CPU sensor (32), distinct from GPU edge and SoC.
   int rc=ADL2_New_QueryPMLogData_Get(context,id,block);
#if ADL_TEST
   Console.WriteLine("{0} rc={1} flag={2} cpu={3} gfx={4}",id,rc,block[65],block[66],block[58]);
#endif
   return rc==0&&block[65]!=0&&block[66]>0&&block[66]<=125?block[66]:-1;
  }
  public AmdTemperature(){
   try{
    if(!File.Exists(Path.Combine(Environment.SystemDirectory,lib))||!Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString","")).Contains("Ryzen"))return;
    int count;if(ADL2_Main_Control_Create(Allocate,1,out context)!=0||context==IntPtr.Zero)return;
    if(ADL2_Adapter_NumberOfAdapters_Get(context,out count)==0)
     for(int i=0;i<Math.Min(count,16);i++)if(Sample(i)>0){adapter=i;return;}
   }catch{}
   Dispose();
  }
  public void Dispose(){if(context!=IntPtr.Zero){try{ADL2_Main_Control_Destroy(context);}catch{}context=IntPtr.Zero;}}
#if ADL_TEST
  static void Main(){using(var t=new AmdTemperature())for(int j=0;j<4;j++){Console.WriteLine(t.Read());System.Threading.Thread.Sleep(500);}}
#endif
 }
}
