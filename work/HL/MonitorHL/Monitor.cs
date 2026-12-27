using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Net.NetworkInformation;
using Microsoft.Win32;

namespace HL {
class Reading {
    public Dictionary<string,double> PerGpu=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
    public DateTime Time=DateTime.Now;
    public bool AdlCpu;
    public double Cpu=-1,CpuTemp=-1, Gpu=-1, Memory=-1, Frequency=-1, Total, Used;
    public double Temp=-1, Watts=-1, Limit=-1, Clock=-1, Vram=-1, Vtotal=-1;
    
    public double Down=-1,Up=-1,Read=-1,Write=-1,Fps=-1,Low=-1,FrameTime=-1;
    public string LimitReason="暂无数据",Game="";
    public int Battery=-1;
    public bool Plug;
    public double Metric(int tab) {
        switch(tab){
            case 0:return Gpu;
            case 1:return Cpu;
            case 2:return Memory;
            default:return Fps;
        }
    }
}
class Sensors:IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct MemoryData {
        public uint size,load;
        public ulong total,free,page,pfree,virt,vfree,extra;
    }
    [StructLayout(LayoutKind.Sequential)] struct BatteryData {
        public byte ac,flags,percent,saver;
        public uint life,full;
    }
    [DllImport("kernel32")] static extern bool GetSystemPowerStatus(out BatteryData b);
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref MemoryData m);
    [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("powrprof.dll")] static extern uint CallNtPowerInformation(int level,IntPtr input,uint len,[Out] uint[] data,int size);
    long prevIdle,prevTotal;
    public string GpuName="GPU", CpuName="处理器";
    public int Threads=Environment.ProcessorCount;
    PerformanceCounter read,write,frequency;
    NetworkInterface[] links=new NetworkInterface[0];
    Dictionary<string,long[]> bytes=new Dictionary<string,long[]>();
    long tick;
    int cycle;
    public readonly Ryzen Thermal=new Ryzen();
    AmdTemperature amd;
    public Sensors(){
        try{
            CpuName=Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString","处理器")).Trim().Replace(" with Radeon Graphics","");
        }catch(Exception){}
        try{
            frequency=new PerformanceCounter("Processor Information","% Processor Performance","_Total");
            read=new PerformanceCounter("PhysicalDisk","Disk Read Bytes/sec","_Total");
            write=new PerformanceCounter("PhysicalDisk","Disk Write Bytes/sec","_Total");
        }catch(Exception){}
    }
    void Network(Reading r){
        if(cycle++%5==0)links=NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up && (n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211 || n.NetworkInterfaceType==NetworkInterfaceType.Ethernet) && !n.Description.ToLowerInvariant().Contains("virtual")).ToArray();
        long now=Stopwatch.GetTimestamp();
        double delta=(now-tick)/(double)Stopwatch.Frequency;
        long rx=0,tx=0;bool measured=false;
        var sample=new Dictionary<string,long[]>();
        foreach(var n in links){
            IPInterfaceStatistics stat;
            try{stat=n.GetIPStatistics();}catch(NetworkInformationException){cycle=0;continue;}
            long[] previous,current={stat.BytesReceived,stat.BytesSent};
            if(bytes.TryGetValue(n.Id,out previous)){
                measured=true;
                rx+=Math.Max(0,current[0]-previous[0]);
                tx+=Math.Max(0,current[1]-previous[1]);
            }
            sample[n.Id]=current;
        }
        if(measured && tick>0 && delta>0 && delta<10){r.Down=rx/delta;r.Up=tx/delta;}
        tick=now;bytes=sample;
    }
    readonly Passive passive=new Passive();
    public Reading Sample(bool lean=false){
        Reading r=new Reading();
        long idle,kernel,user;
        if(GetSystemTimes(out idle,out kernel,out user)){
            long total=kernel+user;
            if(prevTotal!=0 && total>prevTotal)r.Cpu=Math.Max(0,Math.Min(100,100-100d*(idle-prevIdle)/(total-prevTotal)));
            prevTotal=total;prevIdle=idle;
        }
        var m=new MemoryData{size=(uint)Marshal.SizeOf(typeof(MemoryData))};
        if(GlobalMemoryStatusEx(ref m) && m.total>0){
            r.Total=m.total/1073741824d;r.Used=(m.total-m.free)/1073741824d;r.Memory=r.Used*100/r.Total;
        }
        BatteryData batt;
        if(GetSystemPowerStatus(out batt)){r.Battery=batt.percent>100?-1:batt.percent;r.Plug=batt.ac==1;}
        try{if(!lean)passive.Read(r);}catch(Exception){}
        try{Network(r);}catch(Exception){cycle=0;}
        r.CpuTemp=Thermal.Read();
        if(r.CpuTemp<=0){if(amd==null)amd=new AmdTemperature();r.CpuTemp=amd.Read();r.AdlCpu=r.CpuTemp>0;}
        try{
            uint[] cpu=new uint[Threads*6];
            if(CallNtPowerInformation(11,IntPtr.Zero,0,cpu,cpu.Length*4)==0){
                r.Frequency=cpu[2]/1000d;
                if(frequency!=null){
                    float ratio=frequency.NextValue();
                    if(ratio>0 && ratio<250)r.Frequency=cpu[1]*ratio/100000d;
                }
            }
        }catch(Exception){}
        try{if(read!=null && write!=null){r.Read=read.NextValue();r.Write=write.NextValue();}}catch(Exception){}
        return r;
    }
    public void Dispose(){
        Thermal.Dispose();if(amd!=null)amd.Dispose();
        passive.Dispose();
        foreach(var p in new[]{read,write,frequency})if(p!=null)p.Dispose();
    }
}
}

