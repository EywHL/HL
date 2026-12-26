using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
partial class Video {
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 [DllImport("nvml.dll")]static extern int nvmlInit_v2();
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 [DllImport("nvml.dll")]static extern int nvmlShutdown();
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 [DllImport("nvml.dll")]static extern int nvmlDeviceGetHandleByIndex_v2(uint index,out IntPtr dev);
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 [DllImport("nvml.dll")]static extern int nvmlDeviceGetName(IntPtr dev,System.Text.StringBuilder name,uint count);
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 [DllImport("nvml.dll")]static extern int nvmlDeviceGetMemoryBusWidth(IntPtr dev,out uint width);
 public static Dictionary<string,uint> Width(){
  var r=new Dictionary<string,uint>();
  try{if(nvmlInit_v2()!=0)return r;
   try{for(uint i=0;i<16;i++){
    IntPtr dev;uint w;var name=new System.Text.StringBuilder(128);
    if(nvmlDeviceGetHandleByIndex_v2(i,out dev)!=0)break;
    if(nvmlDeviceGetName(dev,name,128)==0&&nvmlDeviceGetMemoryBusWidth(dev,out w)==0&&w>0)r[name.ToString()]=w;
   }}finally{nvmlShutdown();}
  }catch{}return r;
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Desc{[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string name;public uint vendor,device,sub,rev;public ulong vram,sys,shared,luid;public uint flags;}
 [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid guid,out IntPtr f);
 [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter,int type,IntPtr sw,uint flags,IntPtr feature,uint size,uint sdk,out IntPtr dev,out int level,out IntPtr ctx);
 delegate int Next(IntPtr f,uint index,out IntPtr a);
 delegate int Info(IntPtr a,out Desc d);
 delegate uint Count(IntPtr v);
 delegate int Profile(IntPtr v,uint i,out Guid guid);
 static T Fn<T>(IntPtr p,int n)where T:class{return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(p),8*n),typeof(T)) as T;}
 static Dictionary<string,string> formats=new Dictionary<string,string>{
 {"1b81be68","H.264 AVC"},{"1b81be69","H.264 FGT"},{"5b11d51b","HEVC Main"},{"107af0e0","HEVC Main 10"},{"463707f8","VP9"},{"a4c749ef","VP9 10-bit"},{"90b899ea","VP8"},{"b8be4ccb","AV1 Main"},{"6936ff0f","AV1 High"},{"dbe11ec6","MPEG-2"},{"1b81bea3","VC-1"},{"1a72925f","HEVC 12-bit"},{"0b0dc6d7","HEVC 4:4:4"},{"0dabeffa","HEVC 4:4:4 10-bit"}};
 public static Dictionary<string,string> AdapterNames(){
  var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);IntPtr f=IntPtr.Zero;
  try{var fid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
   if(CreateDXGIFactory1(ref fid,out f)<0)return result;
   for(uint i=0;i<16;i++){
    IntPtr a;if(Fn<Next>(f,12)(f,i,out a)<0)break;
    try{Desc d;if(Fn<Info>(a,10)(a,out d)<0||(d.flags&2)!=0)continue;
     string k=String.Format("luid_0x{0:x8}_0x{1:x8}",(uint)(d.luid>>32),(uint)d.luid);
     result[k]=result.ContainsValue(d.name)?d.name+" #"+(i+1):d.name;
    }finally{Marshal.Release(a);}
   }
  }catch{}finally{if(f!=IntPtr.Zero)Marshal.Release(f);}
  return result;
 }
 public static List<object> Scan(){
  var list=new List<object>();IntPtr f=IntPtr.Zero;
  try{var fid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
   if(CreateDXGIFactory1(ref fid,out f)<0)return list;
   for(uint i=0;i<16;i++){
    IntPtr a,dev=IntPtr.Zero,ctx=IntPtr.Zero,v=IntPtr.Zero;
    if(Fn<Next>(f,12)(f,i,out a)<0)break;
    try{Desc d;if(Fn<Info>(a,10)(a,out d)<0||(d.flags&2)!=0)continue;
     var codecs=new List<string>();var raw=new List<string>();int level;
     if(D3D11CreateDevice(a,0,IntPtr.Zero,0,IntPtr.Zero,0,7,out dev,out level,out ctx)>=0){
      var vid=new Guid("10ec4d5b-975a-4689-b9e4-d0aac30fe333");
      if(Marshal.QueryInterface(dev,ref vid,out v)>=0){uint n=Fn<Count>(v,11)(v);for(uint j=0;j<Math.Min(n,256u);j++){
       Guid id;if(Fn<Profile>(v,12)(v,j,out id)<0)continue;string name;raw.Add(id.ToString());
       if(formats.TryGetValue(id.ToString().Substring(0,8),out name)&&!codecs.Contains(name))codecs.Add(name);
      }}
     }
     list.Add(new {name=d.name,vram=d.vram,shared=d.shared,pci=d.vendor.ToString("X4")+":"+d.device.ToString("X4"),codecs=codecs,raw=raw});
    }finally{foreach(var ptr in new[]{v,ctx,dev,a})if(ptr!=IntPtr.Zero)Marshal.Release(ptr);}
   }
  }catch{}finally{if(f!=IntPtr.Zero)Marshal.Release(f);}return list;
 }
}
