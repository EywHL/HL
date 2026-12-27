using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
namespace HL {
sealed class Ryzen : IDisposable {
    const string Lib=@"C:\Program Files\PawnIO\PawnIOLib.dll";
    [DllImport(Lib)] static extern int pawnio_open(out IntPtr handle);
    [DllImport(Lib)] static extern int pawnio_load(IntPtr handle,byte[] blob,UIntPtr size);
    [DllImport(Lib,CharSet=CharSet.Ansi,ExactSpelling=true)] static extern int pawnio_execute(IntPtr handle,string function,ulong[] input,UIntPtr count,[Out] ulong[] output,UIntPtr capacity,out UIntPtr written);
    [DllImport(Lib)] static extern int pawnio_close(IntPtr handle);
    readonly ulong[] input={0x59800},output=new ulong[1];
    IntPtr handle;
    Mutex pci;
    public int Error {get;private set;}
    public bool Denied {get{return Error==unchecked((int)0x80070005);}}
    public static bool Supported {
        get{
            string id=Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","Identifier","") as string;
            return id!=null && (id.StartsWith("AMD64 Family 25 ")||id.StartsWith("AMD64 Family 23 ")||id.StartsWith("AMD64 Family 26 ")) && System.IO.File.Exists(Lib);
        }
    }
    public Ryzen(){
        if(!Supported){Error=-1;return;}
        try{
            Error=pawnio_open(out handle);
            if(Error!=0)return;
            using(var stream=typeof(Ryzen).Assembly.GetManifestResourceStream("AMDFamily17.bin"))
            using(var reader=new System.IO.BinaryReader(stream)){
                var bytes=reader.ReadBytes((int)stream.Length);
                Error=pawnio_load(handle,bytes,(UIntPtr)bytes.Length);
                if(Error!=0)return;
            }
            try{pci=Mutex.OpenExisting(@"Global\Access_PCI",System.Security.AccessControl.MutexRights.Synchronize|System.Security.AccessControl.MutexRights.Modify);}
            catch(WaitHandleCannotBeOpenedException){pci=new Mutex(false,@"Global\Access_PCI");}
        }catch(Exception e){Error=e.HResult;}
    }
    internal static double Decode(uint raw){
        if(raw==0 || raw==uint.MaxValue)return -1;
        double t=(raw>>21)*.125;
        if((raw&0x80000)!=0 || (raw&0x30000)==0x30000)t-=49;
        return t>0 && t<=125?t:-1;
    }
    public double Read(){
        if(pci==null)return -1;
        try{
            try{if(!pci.WaitOne(30))return -1;}catch(AbandonedMutexException){}
            try{
                UIntPtr count;
                Error=pawnio_execute(handle,"ioctl_read_smn",input,(UIntPtr)1,output,(UIntPtr)1,out count);
                return Error==0 && count.ToUInt64()==1?Decode((uint)output[0]):-1;
            }finally{pci.ReleaseMutex();}
        }catch(Exception e){Error=e.HResult;return -1;}
    }
    public void Dispose(){
        if(handle!=IntPtr.Zero){pawnio_close(handle);handle=IntPtr.Zero;}
        if(pci!=null){pci.Dispose();pci=null;}
    }
#if SENSOR_TEST
    static void Main(){
        using(var sensor=new Ryzen()){
            for(int i=0;i<3;i++){Console.WriteLine("supported={0} CPU={1} result={2:X8}",Supported,sensor.Read(),sensor.Error);Thread.Sleep(500);}
        }
    }
#endif
}
}
