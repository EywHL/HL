using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using Microsoft.Win32;
using RAMSPDToolkit.I2CSMBus;
using RAMSPDToolkit.SPD;
static class Native {
 [DllImport("powrprof.dll")]static extern uint PowerGetActiveScheme(IntPtr root,out IntPtr guid);
 [DllImport("powrprof.dll")]static extern uint PowerSetActiveScheme(IntPtr root,ref Guid guid);
 [DllImport("powrprof.dll")]static extern uint PowerEnumerate(IntPtr root,IntPtr s,IntPtr g,int access,uint i,ref Guid buf,ref uint n);
 [DllImport("powrprof.dll")]static extern uint PowerReadFriendlyName(IntPtr root,ref Guid scheme,IntPtr g,IntPtr s,byte[] buf,ref uint n);
 [DllImport("kernel32.dll")]static extern IntPtr LocalFree(IntPtr p);
 public static Dictionary<string,string> Schemes(out string current){
  var m=new Dictionary<string,string>();current="";IntPtr p;
  if(PowerGetActiveScheme(IntPtr.Zero,out p)==0){current=Marshal.PtrToStructure<Guid>(p).ToString();LocalFree(p);}
  for(uint i=0;i<60;i++){uint size=16;Guid g=Guid.Empty;
   if(PowerEnumerate(IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,16,i,ref g,ref size)!=0)break;
   byte[] b=new byte[1024];size=1024;if(PowerReadFriendlyName(IntPtr.Zero,ref g,IntPtr.Zero,IntPtr.Zero,b,ref size)==0)m[g.ToString()]=System.Text.Encoding.Unicode.GetString(b).TrimEnd('\0');}
  return m;
 }
 public static void Change(string id){string c;var m=Schemes(out c);if(!m.ContainsKey(id))throw new Exception("电源计划已变化，请刷新");
  var g=new Guid(id);if(PowerSetActiveScheme(IntPtr.Zero,ref g)!=0)throw new Exception("系统拒绝切换计划");}
 public static List<object> Spd(){
  var result=new List<object>();
  if(!SMBusManager.RegisteredSMBuses.Any())SMBusManager.DetectSMBuses();
  foreach(var bus in SMBusManager.RegisteredSMBuses){
   if(!bus.GetType().Name.Contains("PawnIO"))continue;
   for(byte i=0x50;i<=0x57;i++)try{var d=new SPDDetector(bus,i);if(!d.IsValid||d.Accessor==null)continue;
    var s=d.Accessor;result.Add(new {slot="0x"+i.ToString("X2"),type=d.SPDMemoryType.ToString(),module=s.GetModuleManufacturerString(),chip=s.GetDRAMManufacturerString(),part=s.ModulePartNumber()});
   }catch{}
  }return result;
 }
 const string key=@"SYSTEM\CurrentControlSet\Control\Keyboard Layout",val="Scancode Map";
 public static Dictionary<int,string> KeysMap(){
   string[] letters="Q W E R T Y U I O P A S D F G H J K L Z X C V B N M".Split(' ');
   var d=new Dictionary<int,string>{{58,"Caps Lock"},{1,"Esc"},{14,"Backspace"},{15,"Tab"},{57,"Space"},{29,"左 Ctrl"},{56,"左 Alt"},{42,"左 Shift"},{54,"右 Shift"},{28,"Enter"}};
   for(int i=0;i<26;i++)d[i<10?16+i:i<19?30+i-10:44+i-19]=letters[i];
   for(int i=0;i<10;i++){d[2+i]=((i+1)%10).ToString();d[59+i]="F"+(i+1);}d[87]="F11";d[88]="F12";
   return d;
 }
 static byte[] Map(int a,int b){
  byte[] z=new byte[20];z[8]=2;z[12]=(byte)b;z[14]=(byte)a;return z;
 }
 public static string Mapping(){
  using(var k=Registry.LocalMachine.OpenSubKey(key)){
   var data=k.GetValue(val);if(data==null)return "当前没有系统扫描码映射";
   var bytes=data as byte[];var m=KeysMap();
   if(bytes!=null&&bytes.Length==20&&bytes.SequenceEqual(Map(bytes[14],bytes[12]))&&m.ContainsKey(bytes[14])&&m.ContainsKey(bytes[12]))
    return m[bytes[14]]+" → "+m[bytes[12]]+"（注册表配置，重启生效）";
   return "已存在其他映射配置，HL 不会覆盖";
  }
 }
 public static void MapAdmin(int a,int b){
  var m=KeysMap();bool reset=a==0&&b==0;
  if(!reset&&(!m.ContainsKey(a)||!m.ContainsKey(b)||a==b))return;
  using(var k=Registry.LocalMachine.OpenSubKey(key,true)){
   object old=k.GetValue(val);var saved=k.GetValue("HL.CreatedMap")as byte[];
   if(old!=null&&(!(old is byte[])||saved==null||!saved.SequenceEqual((byte[])old)))throw new Exception("系统已有其他键位配置，已保留原设置。");
   if(reset&&old==null)return;
   if(MessageBox.Show((reset?global::Labels.Text("移除 HL 创建的映射？"):global::Labels.Text("将 ")+m[a]+global::Labels.Text(" 改为 ")+m[b]+"？")+global::Labels.Text("\n影响本机所有用户的物理键盘。需重启后生效，可能影响密码输入。"),global::Labels.Text("HL · 确认键位映射"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   if(reset){k.DeleteValue(val,false);k.DeleteValue("HL.CreatedMap",false);}
   else{var z=Map(a,b);k.SetValue("HL.CreatedMap",z,RegistryValueKind.Binary);k.SetValue(val,z,RegistryValueKind.Binary);}
   MessageBox.Show(global::Labels.Text("已保存。请自行重启后检查键位。"),"HL");
  }
 }
 [StructLayout(LayoutKind.Sequential)]struct Device{public ushort page,usage;public uint flags;public IntPtr target;}
 [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterRawInputDevices(Device[] d,uint count,uint size);
 [DllImport("user32.dll")]static extern uint GetRawInputData(IntPtr h,uint command,IntPtr data,ref uint n,uint header);
 public static bool Raw(IntPtr wnd){var d=new Device{page=1,usage=2,flags=wnd==IntPtr.Zero?1u:0x100u,target=wnd};return RegisterRawInputDevices(new[]{d},1,(uint)Marshal.SizeOf(d));}
 public unsafe static bool Motion(IntPtr handle,out int x,out int y){byte* data=stackalloc byte[128];uint size=128;x=y=0;
  uint got=GetRawInputData(handle,0x10000003,(IntPtr)data,ref size,24);return DecodeMotion(data,got,out x,out y);}
 public unsafe static bool DecodeMotion(byte* data,uint got,out int x,out int y){x=y=0;if(got<48||got>128||*(uint*)data!=0||(*(ushort*)(data+24)&1)!=0)return false;
  x=*(int*)(data+36);y=*(int*)(data+40);return x!=0||y!=0;}
}
