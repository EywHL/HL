using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
namespace HL {
// Read DXGI / D3D9 Present events through Windows' real-time ETW consumer.
// Only the selected process timestamps are retained. This application targets x64.
sealed class Frames:IDisposable {
    static readonly Guid Dxgi=new Guid("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9"), D3d9=new Guid("783aca0a-790e-4d7f-8451-aa850511c6b9");
    const string Api="advapi32.dll";
    [DllImport(Api,CharSet=CharSet.Unicode)] static extern uint StartTraceW(out ulong h,string name,IntPtr props);
    [DllImport(Api,CharSet=CharSet.Unicode)] static extern uint ControlTraceW(ulong h,string name,IntPtr props,uint code);
    [DllImport(Api)] static extern uint EnableTraceEx2(ulong h,ref Guid guid,uint enable,byte level,ulong any,ulong all,uint timeout,IntPtr options);
    [DllImport(Api)] static extern ulong OpenTraceW(IntPtr info);
    [DllImport(Api)] static extern uint ProcessTrace(ulong[] handle,uint n,IntPtr start,IntPtr end);
    [DllImport(Api)] static extern uint CloseTrace(ulong h);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    delegate void Receiver(IntPtr data);
    Receiver callback;
    ulong session,reader;
    IntPtr info,props,name;
    Thread thread;
    volatile uint target;
    uint self=(uint)Process.GetCurrentProcess().Id;
    public void IgnoreMonitor(uint pid){self=pid;}
    public uint ForegroundPid {get{return target;}}
    string app="";
    volatile HashSet<uint> renderers=new HashSet<uint>();
    long refreshAt;
    [DllImport("kernel32")]static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
    [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern bool Process32FirstW(IntPtr h,ref ProcessInfo entry);
    [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern bool Process32NextW(IntPtr h,ref ProcessInfo entry);
    [DllImport("kernel32")]static extern bool CloseHandle(IntPtr h);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct ProcessInfo{
        public uint size,usage,pid;public UIntPtr heap;public uint module,threads,parent;public int priority;public uint flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string exe;
    }
    void FindRenderers(){
        var h=CreateToolhelp32Snapshot(2,0);if(h==new IntPtr(-1))return;
        try{
            var rows=new List<ProcessInfo>();
            var item=new ProcessInfo{size=(uint)Marshal.SizeOf(typeof(ProcessInfo))};
            if(Process32FirstW(h,ref item))do{rows.Add(item);}while(Process32NextW(h,ref item));
            var ids=new HashSet<uint>{target};
            for(int pass=0;pass<4;pass++){
                int n=ids.Count;
                foreach(var x in rows)if(ids.Contains(x.parent)&&x.pid!=self&&
                 (String.Equals(x.exe,app+".exe",StringComparison.OrdinalIgnoreCase)||String.Equals(x.exe,"msedgewebview2.exe",StringComparison.OrdinalIgnoreCase)))ids.Add(x.pid);
                if(n==ids.Count)break;
            }
            ids.Remove(target);renderers=ids;
        }finally{CloseHandle(h);}
    }
    class Series{
        public long last;
        public readonly Queue<long> times=new Queue<long>();
    }
    Dictionary<long,Series> streams=new Dictionary<long,Series>();
    public uint Error;
    public bool Running {get{return thread!=null && thread.IsAlive;}}
    static IntPtr Allocate(int size){
        var ptr=Marshal.AllocHGlobal(size);
        Marshal.Copy(new byte[size],0,ptr,size);return ptr;
    }
    public void Start(){
        if(Running)return;
        string label="HL.Present."+self+"."+Process.GetCurrentProcess().Id;
        props=Allocate(1024);
        // EVENT_TRACE_PROPERTIES and trailing logger name
        Marshal.WriteInt32(props,0,1024);
        Marshal.WriteInt32(props,40,1);
        Marshal.WriteInt32(props,44,0x20000);
        Marshal.WriteInt32(props,48,64);
        Marshal.WriteInt32(props,52,4);
        Marshal.WriteInt32(props,56,64);
        Marshal.WriteInt32(props,64,0x100);
        Marshal.WriteInt32(props,68,1);
        Marshal.WriteInt32(props,116,120);
        Error=StartTraceW(out session,label,props);
        if(Error!=0){session=0;Dispose();return;}
        Guid dx=Dxgi,d9=D3d9;
        Error=EnableTraceEx2(session,ref dx,1,5,0,0,0,IntPtr.Zero);
        if(Error!=0){Dispose();return;}
        EnableTraceEx2(session,ref d9,1,5,0,0,0,IntPtr.Zero);
        name=Marshal.StringToHGlobalUni(label);
        info=Allocate(448);
        callback=OnEvent;
        Marshal.WriteIntPtr(info,8,name);
        // EVENT_TRACE_LOGFILEW: real-time mode, raw QPC timestamps, EVENT_RECORD callback
        Marshal.WriteInt32(info,28,0x10001100);
        Marshal.WriteIntPtr(info,424,Marshal.GetFunctionPointerForDelegate(callback));
        reader=OpenTraceW(info);
        if(reader==ulong.MaxValue){reader=0;Error=6;Dispose();return;}
        thread=new Thread(delegate(){ProcessTrace(new[]{reader},1,IntPtr.Zero,IntPtr.Zero);});
        thread.IsBackground=true;thread.Start();
    }
    void OnEvent(IntPtr ev){
        uint pid=(uint)Marshal.ReadInt32(ev,12);
        if(pid==0||target==0||pid!=target&&!renderers.Contains(pid))return;
        int id=Marshal.ReadInt16(ev,40);
        if(id!=42 && id!=55 && id!=1)return;
        int provider=Marshal.ReadInt32(ev,24);
        if(id==1?provider!=0x783aca0a:provider!=unchecked((int)0xca11c036))return;
        int size=(Marshal.ReadInt16(ev,4)&32)!=0?4:8;
        if((ushort)Marshal.ReadInt16(ev,86)<size+4)return;
        IntPtr data=Marshal.ReadIntPtr(ev,96);
        if(data==IntPtr.Zero || (id!=1 && (Marshal.ReadInt32(data,size)&1)!=0))return;
        long key=size==4?Marshal.ReadInt32(data):Marshal.ReadInt64(data);
        key^=((long)pid<<32);long now=Marshal.ReadInt64(ev,16);
        lock(streams){
            if(pid!=target&&!renderers.Contains(pid))return;
            Series s;
            if(!streams.TryGetValue(key,out s)){
                if(streams.Count>=64)streams.Remove(streams.OrderBy(pair=>pair.Value.last).First().Key);
                streams[key]=s=new Series();
            }
            if(now<=s.last)return;
            s.last=now;
            s.times.Enqueue(now);
            while(s.times.Count>20000 || s.times.Peek()<now-Stopwatch.Frequency*12)s.times.Dequeue();
        }
    }
    int selected;
    public int FixedPid {
        get{return selected;}
        set{if(value!=selected){selected=value;SetTarget(0);app="";}}
    }
    bool Recent(){
        long before=Stopwatch.GetTimestamp()-Stopwatch.Frequency*2;
        lock(streams)return streams.Values.Any(x=>x.last>=before && x.times.Count>=3);
    }
    public void Update(Reading r){
        r.Fps=r.Low=r.FrameTime=-1;if(!Running)return;
        uint pid;
        var foreground=GetForegroundWindow();GetWindowThreadProcessId(foreground,out pid);
        if(FixedPid>0)pid=(uint)FixedPid;
        else if(pid==self||pid==0)pid=Recent()?target:0;
        if(pid==self)pid=0;
        if(pid==0){if(target!=0)SetTarget(0);app="";return;}
        if(pid!=target){
            string candidate="";
            try{using(var p=Process.GetProcessById((int)pid))candidate=p.ProcessName;}catch{}
            if(new[]{"","dwm","explorer","StartMenuExperienceHost","ShellExperienceHost","HL"}.Contains(candidate,StringComparer.OrdinalIgnoreCase)){
                if(FixedPid==0&&Recent())pid=target;else pid=0;
            }
            if(pid!=target){SetTarget(pid);app=pid==0?"":candidate;}
        }
        if(target==0)return;
        long t=Stopwatch.GetTimestamp();
        if(t>=refreshAt){FindRenderers();refreshAt=t+Stopwatch.Frequency*4;}
        r.Game=app;
        Measure(r);
    }
// Synthetic x64 EVENT_RECORDs used only by --preview, without starting ETW.
    public static string TestSamples(){
        using(var source=new Frames()){
            IntPtr ev=Allocate(120),data=Allocate(24);
            try{
                source.target=17;
                Marshal.WriteInt16(ev,40,42);Marshal.WriteInt32(ev,24,unchecked((int)0xca11c036));
                Marshal.WriteInt16(ev,86,16);Marshal.WriteIntPtr(ev,96,data);
                long end=Stopwatch.GetTimestamp();
                for(int i=0;i<=240;i++){
                    Marshal.WriteInt64(ev,16,end+(i-240)*Stopwatch.Frequency/240);
                    Marshal.WriteInt32(ev,12,99);Marshal.WriteInt64(data,12);source.OnEvent(ev);
                    Marshal.WriteInt32(ev,12,17);Marshal.WriteInt64(data,7);
                    Marshal.WriteInt32(data,8,i%2);source.OnEvent(ev);
                    if(i%4==0){Marshal.WriteInt64(data,4);source.OnEvent(ev);}
                }
                Reading r=new Reading();source.Measure(r);
                if(!source.Recent())throw new Exception("Lost active stream");
                if(Math.Abs(r.Fps-120)>.1 || Math.Abs(r.Low-120)>.1)throw new Exception("Present timing error");
                source.SetTarget(17);source.renderers=new HashSet<uint>{23};
                Marshal.WriteInt32(ev,12,23);Marshal.WriteInt32(data,8,0);
                for(int i=0;i<=60;i++){Marshal.WriteInt64(ev,16,end+(i-60)*Stopwatch.Frequency/60);source.OnEvent(ev);}
                var browser=new Reading();source.Measure(browser);
                if(Math.Abs(browser.Fps-60)>.1)throw new Exception("Child renderer");
                source.FixedPid=20;if(source.Recent())throw new Exception("Stale target");var reset=new Reading();source.Measure(reset);
                if(reset.Fps>=0)throw new Exception("Stale Present sample");
                return "synthetic fps "+r.Fps.ToString("F2")+" low "+r.Low.ToString("F2")+" renderer "+browser.Fps+" switched "+reset.Fps;
            }finally{Marshal.FreeHGlobal(ev);Marshal.FreeHGlobal(data);}
        }
    }

    void SetTarget(uint pid){lock(streams){streams.Clear();renderers=new HashSet<uint>();refreshAt=0;target=pid;}}
    void Measure(Reading r){
        long[] frames;
        lock(streams){
            long now=Stopwatch.GetTimestamp();
            var s=streams.Values.Where(x=>now-x.last<Stopwatch.Frequency*1.8).OrderByDescending(x=>x.times.Count(t=>now-t<Stopwatch.Frequency*2)).FirstOrDefault();
            if(s==null || s.times.Count<3)return;
            frames=s.times.ToArray();
        }
        var intervals=new List<double>();
        long end=frames.Last();double sum=0;int n=0;
        for(int i=frames.Length-1;i>0;i--){
            if(end-frames[i]>Stopwatch.Frequency*10)break;
            double dt=(frames[i]-frames[i-1])*1000d/Stopwatch.Frequency;
            if(dt>1500)break;
            intervals.Add(dt);
            if(end-frames[i]<Stopwatch.Frequency){n++;sum+=dt;}
        }
        if(n>=2 && sum>0){r.FrameTime=sum/n;r.Fps=1000/r.FrameTime;}
        if(intervals.Count>=100)r.Low=1000/intervals.OrderByDescending(x=>x).Take((int)Math.Ceiling(intervals.Count*.01)).Average();
    }
    public void Dispose(){
        if(session!=0){ControlTraceW(session,null,props,1);session=0;}
        if(reader!=0){CloseTrace(reader);reader=0;}
        if(thread!=null){thread.Join();thread=null;}
        foreach(var ptr in new[]{info,props,name})if(ptr!=IntPtr.Zero)Marshal.FreeHGlobal(ptr);
        info=props=name=IntPtr.Zero;
        lock(streams){streams.Clear();target=0;}
    }
}
}

