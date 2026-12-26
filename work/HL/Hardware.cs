using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using LibreHardwareMonitor.Hardware;
using D=System.Collections.Generic.Dictionary<string,object>;
class Hardware {
 [DllImport("kernel32.dll")]static extern ulong GetTickCount64();
 public static List<D> Query(string table,string cols,string ns=@"root\cimv2"){
  var r=new List<D>();
  try{using(var s=new ManagementObjectSearcher(ns,"SELECT * FROM "+table)){
   s.Options.Timeout=TimeSpan.FromSeconds(6);
   using(var res=s.Get())foreach(ManagementObject o in res)using(o){
    var d=new D();foreach(string key in cols.Split(' '))try{
      object v=o[key];if(v!=null)d[key]=v is string? ((string)v).Trim():v;
    }catch{}r.Add(d);
   }
  }}catch{}return r;
 }
 public static D Specs(){
  return new D{
   {"uptime",GetTickCount64()/1000},{"cpu",Query("Win32_Processor","Name Manufacturer NumberOfCores NumberOfLogicalProcessors L2CacheSize L3CacheSize MaxClockSpeed SocketDesignation Architecture VirtualizationFirmwareEnabled")},
   {"board",Query("Win32_BaseBoard","Manufacturer Product Version")},
   {"bios",Query("Win32_BIOS","Manufacturer SMBIOSBIOSVersion ReleaseDate")},
   {"os",Query("Win32_OperatingSystem","Caption Version OSArchitecture LastBootUpTime")},
   {"pc",Query("Win32_ComputerSystem","Model Manufacturer TotalPhysicalMemory")},
   {"ram",Query("Win32_PhysicalMemory","Manufacturer PartNumber Capacity DeviceLocator BankLabel ConfiguredClockSpeed Speed ConfiguredVoltage SMBIOSMemoryType DataWidth TotalWidth FormFactor Attributes")},
   {"gpu",Query("Win32_VideoController","Name VideoProcessor DriverVersion DriverDate PNPDeviceID CurrentHorizontalResolution CurrentVerticalResolution CurrentRefreshRate VideoModeDescription")},
   {"sound",Query("Win32_SoundDevice","Name")},{"links",Query("Win32_NetworkAdapter","Name PhysicalAdapter NetConnectionID").Where(x=>x.ContainsKey("PhysicalAdapter")&&Convert.ToBoolean(x["PhysicalAdapter"])).ToArray()},
   {"edid",Edid()},{"bat",Battery()},
   {"pawn",File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"PawnIO","PawnIOLib.dll"))},
   {"threads",Environment.ProcessorCount}
  };
 }
 public static D Battery(){
  return new D{{"basic",Query("Win32_Battery","Name EstimatedChargeRemaining EstimatedRunTime BatteryStatus DesignVoltage")},
    {"design",Query("BatteryStaticData","DesignedCapacity DeviceName ManufactureName InstanceName",@"root\wmi")},
    {"full",Query("BatteryFullChargedCapacity","FullChargedCapacity InstanceName",@"root\wmi")},
    {"cycles",Query("BatteryCycleCount","CycleCount InstanceName",@"root\wmi")},
    {"now",Query("BatteryStatus","RemainingCapacity Voltage ChargeRate DischargeRate PowerOnline InstanceName",@"root\wmi")}};
 }
 static List<D> Edid(){
  var l=new List<D>();try{using(var s=new ManagementObjectSearcher(@"root\wmi","select * from WmiMonitorDescriptorMethods where Active=true"))
   using(var z=s.Get())foreach(ManagementObject m in z)using(m){var arg=m.GetMethodParameters("WmiGetMonitorRawEEdidV1Block");arg["BlockId"]=(byte)0;
    var b=(byte[])m.InvokeMethod("WmiGetMonitorRawEEdidV1Block",arg,null)["BlockContent"];if(b==null||b.Length<128||b.Take(128).Sum(x=>(int)x)%256!=0)continue;
    var xy=new double[8];for(int i=0;i<8;i++)xy[i]=((b[27+i]<<2)+((b[25+i/4]>>(6-2*(i%4)))&3))/1024.0;
    l.Add(new D{{"name",m["InstanceName"].ToString().Split('\\')[1]},{"xy",xy},{"width",b[21]},{"height",b[22]}});
   }}catch{}return l;
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFile(string n,uint a,uint share,IntPtr sec,uint disp,uint f,IntPtr template);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool DeviceIoControl(SafeFileHandle f,uint c,byte[] input,int i,[Out] byte[] b,int o,out int ret,IntPtr ov);
 public static D Smart(int num){
  try{using(var f=CreateFile(@"\\.\PhysicalDrive"+num,0,3,IntPtr.Zero,3,0,IntPtr.Zero)){
    if(f.IsInvalid)return null;
    foreach(int id in new[]{50,49}){
     byte[] req=new byte[560],res=new byte[560];int i=0,n;
     foreach(int field in new[]{id,0,3,2,2,0,40,512}){BitConverter.GetBytes(field).CopyTo(req,i);i+=4;}
     if(!DeviceIoControl(f,0x2D1400,req,req.Length,res,res.Length,out n,IntPtr.Zero)||n<560)continue;
     int p=8+BitConverter.ToInt32(res,24);if(p<48||p+512>n||p>48||BitConverter.ToInt32(res,28)<512)continue;
     int k=BitConverter.ToUInt16(res,p+1);if(k==0&&res[p+3]==0)continue;
     Func<int,ulong> u=x=>BitConverter.ToUInt64(res,p+x);
     return new D{{"warning",res[p]},{"temp",k>220&&k<450?(int?)(k-273):null},{"spare",res[p+3]},{"threshold",res[p+4]},{"used",res[p+5]},
      {"readTB",Math.Round(u(32)*0.000000512,3)},{"writeTB",Math.Round(u(48)*0.000000512,3)},{"cycles",u(112)},{"hours",u(128)},{"unsafe",u(144)},{"errors",u(160)},{"logs",u(176)}};
    }
  }}catch{}return null;
 }
 public static D Drives(){
  var disk=Query("Win32_DiskDrive","Index Model InterfaceType FirmwareRevision Size MediaType BytesPerSector");
  var phy=Query("MSFT_PhysicalDisk","FriendlyName DeviceId MediaType BusType HealthStatus PhysicalSectorSize LogicalSectorSize SpindleSpeed",@"root\Microsoft\Windows\Storage");
  foreach(var d in disk)if(d.ContainsKey("Index")){
    int num=Convert.ToInt32(d["Index"]);d["smart"]=Smart(num);
    d["info"]=phy.FirstOrDefault(x=>x.ContainsKey("DeviceId")&&x["DeviceId"].ToString()==num.ToString());
  }
  var parts=Query("MSFT_Partition","DiskNumber PartitionNumber Offset Size DriveLetter GptType Type",@"root\Microsoft\Windows\Storage");
  if(parts.Count==0)parts=Query("Win32_DiskPartition","DiskIndex Index StartingOffset Size Type");
  var volumes=new List<D>();
  foreach(var v in DriveInfo.GetDrives())try{if((v.DriveType==DriveType.Fixed||v.DriveType==DriveType.Removable)&&v.IsReady)
    volumes.Add(new D{{"root",v.Name},{"system",String.Equals(v.Name,Path.GetPathRoot(Environment.SystemDirectory),StringComparison.OrdinalIgnoreCase)},{"totalFree",v.TotalFreeSpace},{"label",v.VolumeLabel},{"size",v.TotalSize},{"free",v.AvailableFreeSpace},{"format",v.DriveFormat},{"removable",v.DriveType==DriveType.Removable}});}catch{}
  var ata=new List<D>();foreach(var x in Query("MSStorageDriver_FailurePredictData","InstanceName VendorSpecific",@"root\wmi"))try{
   byte[] b=(byte[])x["VendorSpecific"];var attrs=new List<object>();
   for(int i=2;i+12<=b.Length&&i<362;i+=12)if(b[i]!=0)attrs.Add(new {id=b[i],value=b[i+3],worst=b[i+4],raw=BitConverter.ToUInt64(b,i+5)&0xFFFFFFFFFFFFUL});
   ata.Add(new D{{"name",x["InstanceName"].ToString().Split('\\')[0]},{"attrs",attrs}});
  }catch{}
  return new D{{"disks",disk},{"parts",parts},{"volumes",volumes},{"ata",ata}};
 }
 [StructLayout(LayoutKind.Sequential)]public struct Mem {public uint length,load;public ulong total,free,page,availpage,virt,availvirt,extended;}
 [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref Mem m);
 public static Mem Memory(){var m=new Mem();m.length=64;GlobalMemoryStatusEx(ref m);return m;}
 [DllImport("kernel32.dll")]static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 long lastIdle,lastTime;
 public class Sensor {public string id,group,device,type,name;public double value;}
 Computer computer,graphics;
 public void Graphics(bool on){if(on==(graphics!=null))return;try{if(on){graphics=new Computer{IsGpuEnabled=true};graphics.Open();}else{graphics.Close();graphics=null;}}catch{graphics=null;}}
 public string problem="",spd="";
 public void Open(bool elevated=false){
  try{computer=new Computer{IsCpuEnabled=true,IsGpuEnabled=false,IsMotherboardEnabled=true,IsMemoryEnabled=true,IsBatteryEnabled=!elevated,IsStorageEnabled=!elevated};computer.Open();}
  catch(Exception e){problem=e.GetBaseException().Message;}
 }
 public void Close(){Graphics(false);try{if(computer!=null)computer.Close();}catch{}}
 void Add(IHardware dev,List<Sensor> list){
  try{
    dev.Update();
    foreach(var s in dev.Sensors)if(s.Value.HasValue&&!float.IsNaN(s.Value.Value)&&!float.IsInfinity(s.Value.Value))
     list.Add(new Sensor{id=s.Identifier.ToString(),group=dev.HardwareType.ToString(),device=dev.Name,type=s.SensorType.ToString(),name=s.Name,value=Math.Round((double)s.Value,4)});
    foreach(var sub in dev.SubHardware)Add(sub,list);
  }catch(Exception e){problem=e.GetBaseException().Message;}
 }
 [DllImport("powrprof.dll")]static extern uint CallNtPowerInformation(int level,IntPtr data,int length,[Out]int[] result,int size);
 public List<Sensor> Read(bool fallback=true){
  var list=new List<Sensor>();long idle,k,u;
  if(GetSystemTimes(out idle,out k,out u)){
   if(lastTime>0&&k+u>lastTime)list.Add(new Sensor{id="cpu",group="System",device="Windows",type="Load",name="CPU 总占用",value=Math.Round(100.0*(1.0-(double)(idle-lastIdle)/(k+u-lastTime)),1)});
   lastIdle=idle;lastTime=k+u;
  }
  Mem m=Memory();
  list.Add(new Sensor{id="used",group="System",device="Windows",type="Data",name="已用内存",value=Math.Round((m.total-m.free)/1073741824.0,2)});
  list.Add(new Sensor{id="ram",group="System",device="Windows",type="Load",name="物理内存",value=m.load});
  list.Add(new Sensor{id="free",group="System",device="Windows",type="Data",name="可用内存",value=Math.Round(m.free/1073741824.0,2)});
  try{if(graphics!=null)foreach(var g in graphics.Hardware)Add(g,list);if(computer!=null)foreach(var dev in computer.Hardware)Add(dev,list);}catch(Exception e){problem=e.GetBaseException().Message;}
  if(!list.Any(s=>s.group=="Cpu"&&s.type=="Temperature"&&s.value>0))list.RemoveAll(s=>s.group=="Cpu"&&(s.type=="Voltage"||s.type=="Power"||s.type=="Current"||s.type=="Factor"));
  list.RemoveAll(s=>(s.type=="Temperature"&&(s.value<=0||s.value>150))||(s.group=="Cpu"&&s.value==0&&(s.type=="Power"||s.type=="Clock"||s.type=="Voltage")));
  if(fallback&&!list.Any(s=>s.group=="Cpu"&&s.type=="Clock"&&s.name.Contains("Core"))){
   var output=new int[6*Environment.ProcessorCount];
   if(CallNtPowerInformation(11,IntPtr.Zero,0,output,output.Length*4)==0){
    int mhz=0;for(int i=2;i<output.Length;i+=6)mhz=Math.Max(mhz,output[i]);
    if(mhz>0)list.Add(new Sensor{id="osclock",group="Cpu",device="Windows",type="Clock",name="Core · 系统报告频率",value=mhz});
   }
  }
  return list;
 }
}
