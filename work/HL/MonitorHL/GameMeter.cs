using System;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Threading;
namespace HL {
// One optional elevated worker for ETW only.
sealed class GameMeter:IDisposable {
    readonly Frames local=new Frames();
    Process worker;
    MemoryMappedFile map;
    MemoryMappedViewAccessor data;
    public uint Error {get;private set;}
    public bool Pending {get{return worker!=null && !worker.HasExited && data.ReadInt32(12)==0;}}
    public bool Running {get{return local.Running || (worker!=null && !worker.HasExited && data.ReadInt32(12)!=0 && Error==0);}}
    static string Key(Guid id){return @"Local\HLFPS_"+id.ToString("N");}
    public void Start(){
        if(Running)return;
        local.Start();Error=local.Error;
    }
    public void Lock(int id){local.FixedPid=id;if(data!=null)data.Write(56,id);}
    public void Request(){
        if(Pending)return;
        Dispose();
        try{
            Guid token=Guid.NewGuid();
            map=MemoryMappedFile.CreateNew(Key(token),64);
            data=map.CreateViewAccessor();
            data.Write(0,1);data.Write(56,local.FixedPid);
            ProcessStartInfo start=new ProcessStartInfo(System.Windows.Forms.Application.ExecutablePath,
                "--meter "+Process.GetCurrentProcess().Id+" "+token.ToString("N"));
            start.UseShellExecute=true;start.Verb="runas";start.WindowStyle=ProcessWindowStyle.Hidden;
            worker=Process.Start(start);
            Error=0;
        }catch{Dispose();Error=5;}
    }
    public static void Collect(int parent,Guid token){
        try{
            using(var owner=Process.GetProcessById(parent))
            using(var buffer=MemoryMappedFile.OpenExisting(Key(token),MemoryMappedFileRights.ReadWrite))
            using(var view=buffer.CreateViewAccessor())
            using(var source=new Frames()){
                source.IgnoreMonitor((uint)parent);
                source.Start();
                view.Write(4,source.Error);
                if(!source.Running){view.Write(12,1);return;}
                while(view.ReadInt32(0)==1 && !owner.HasExited){
                    source.FixedPid=view.ReadInt32(56);
                    Reading r=new Reading();source.Update(r);
                    view.Write(8,source.ForegroundPid);
                    view.Write(16,r.Fps);view.Write(24,r.Low);view.Write(32,r.FrameTime);
                    view.Write(12,1);
                    Thread.Sleep(500);
                }
            }
        }catch(Exception){return;}
    }
    public void Update(Reading r){
        if(worker==null){local.Update(r);return;}
        if(worker.HasExited){
            Error=data.ReadUInt32(4);
            if(Error==0)Error=5;
            Dispose();return;
        }
        if(data.ReadInt32(12)==0)return;
        Error=data.ReadUInt32(4);
        if(data.ReadInt32(8)==0 || data.ReadInt32(56)>0 && data.ReadInt32(8)!=data.ReadInt32(56))return;
        r.Fps=data.ReadDouble(16);r.Low=data.ReadDouble(24);r.FrameTime=data.ReadDouble(32);
        int pid=data.ReadInt32(8);
        if(pid>0)try{using(var p=Process.GetProcessById(pid))r.Game=p.ProcessName;}catch{}
    }
    public void Dispose(){
        if(data!=null){data.Write(0,0);data.Dispose();data=null;}
        if(map!=null){map.Dispose();map=null;}
        if(worker!=null){worker.Dispose();worker=null;}
        local.Dispose();
    }
}
}

