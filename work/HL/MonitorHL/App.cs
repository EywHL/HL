using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using Forms=System.Windows.Forms;
namespace HL {
partial class MainWindow:Window {
    const int ExStyle=-20, ToolWindow=0x80, NoActivate=0x08000000;
    const int MouseActivate=0x21, DoNotActivate=3;
    const int WindowPosChanging=0x46, PositionNoActivate=0x10;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr handle,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr handle,int id);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr handle,IntPtr after,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int n);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int n,int v);
    readonly Face face=new Face();
    long videoUntil;double videoFps;
    public void VideoTiming(double fps){videoFps=fps;videoUntil=fps>0?Stopwatch.GetTimestamp()+2*Stopwatch.Frequency:0;}
    public volatile string MeterStatus="正在检测帧率接口";
    readonly GameMeter frames=new GameMeter();
    readonly DispatcherTimer timer=new DispatcherTimer();
    readonly string prefs;
    readonly bool testing;
    readonly string testPath;
    readonly string keys="HDGL";
    readonly EventWaitHandle wake;
    RegisteredWaitHandle waiter;
    IntPtr hwnd;
    Forms.NotifyIcon tray;
    System.Drawing.Icon trayImage;
    [DllImport("shell32.dll", CharSet=CharSet.Unicode)]
    static extern int SHDefExtractIcon(string path, int index, uint flags, out IntPtr icon, IntPtr small, uint size);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    static System.Drawing.Icon TrayMark(){
        string path=Forms.Application.ExecutablePath;
        IntPtr handle;
        if(SHDefExtractIcon(path,0,0,out handle,IntPtr.Zero,(uint)Forms.SystemInformation.SmallIconSize.Width)==0 && handle!=IntPtr.Zero){
            try{return (System.Drawing.Icon)System.Drawing.Icon.FromHandle(handle).Clone();}
            finally{DestroyIcon(handle);}
        }
        return System.Drawing.Icon.ExtractAssociatedIcon(path);
    }
    double factor=1,homeX=double.NaN,homeY,zoom;
    bool pressing,dragging,sliding,clickThrough,closing;
    Point pressAt,origin;
    int inFlight;
    Sensors sensors;
    public Action<string> Desktop; public Action<Reading> Updated; public Action Quit;
    public MainWindow(string path,EventWaitHandle signal){
        prefs=Path.Combine(path??Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data"),"settings-v4.txt");testPath=path;testing=path!=null;wake=signal;
        Title="HL";
        Icon=Face.Mark;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        ShowInTaskbar=false;ShowActivated=false;AllowsTransparency=true;
        Focusable=false;face.Focusable=false;
        Background=Brushes.Transparent;WindowStartupLocation=WindowStartupLocation.Manual;
        if(!testing)LoadSettings();
        Content=face;
        Width=face.W;Height=face.H;Left=0;Top=0;
        Topmost=face.Pin;IsVisibleChanged+=delegate{NotifyState();};
        if(testing){Opacity=0;Topmost=false;Left=-12000;}
        SourceInitialized+=Opened;
        face.MouseLeftButtonDown+=Press;face.MouseLeftButtonUp+=Release;face.MouseMove+=MoveMouse;
        face.MouseLeave+=delegate{face.MouseAt=new Point(-10,-10);face.InvalidateVisual();};
        face.MouseRightButtonUp+=delegate{if(tray!=null)tray.ContextMenuStrip.Show(Forms.Cursor.Position);};
        face.LostMouseCapture+=delegate{sliding=pressing=dragging=false;};
        face.MouseWheel+=delegate(object sender,MouseWheelEventArgs e){
            if(face.Page==0){OpacitySetting(face.Transparency+(e.Delta>0?5:-5));Save();}
        };
        KeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.Escape)Page(face.Page>=2?1:0);
            if(face.Page==1 && e.Key>=Key.D1 && e.Key<=Key.D4){int index=(int)e.Key-(int)Key.D1;Tab(index<2?1-index:index);}
        };
        Closed+=delegate{Cleanup();};
    }
    void Opened(object sender,EventArgs e){
        hwnd=new WindowInteropHelper(this).Handle;
        var source=HwndSource.FromHwnd(hwnd);
        factor=source.CompositionTarget.TransformToDevice.M11;
        source.AddHook(Hook);
        SetWindowLong(hwnd,ExStyle,GetWindowLong(hwnd,ExStyle)|ToolWindow|NoActivate);
        if(!testing){
            LayoutAtHome();
            frames.Start();
            Tray();
            InitClipKey();
            Save();
            string unavailable="";
            for(int i=0;i<keys.Length;i++)if(!RegisterHotKey(hwnd,100+i,0x4003,keys[i]))unavailable+=" "+keys[i];
            if(unavailable.Length>0)tray.ShowBalloonTip(3500,global::Labels.Text("HL · 快捷键已占用"),"Ctrl + Alt +"+unavailable+Labels.Text(" 注册失败，可用托盘菜单。"),Forms.ToolTipIcon.Info);
            waiter=ThreadPool.RegisterWaitForSingleObject(wake,delegate(object state,bool timeout){Dispatcher.BeginInvoke(new Action(Reveal));},null,-1,false);
        }

        face.NeedsPermission=frames.Error==5;
        timer.Interval=TimeSpan.FromSeconds(1);
        timer.Tick+=delegate{timer.Interval=TimeSpan.FromSeconds(Busy?3:!IsVisible&&Quiet?8:1);Sample();};timer.Start();Sample();
    }
    void Sample(){
        if(Interlocked.Exchange(ref inFlight,1)!=0)return;
        ThreadPool.QueueUserWorkItem(delegate{
            Reading r;
            try{
                if(sensors==null)sensors=new Sensors();
                r=sensors.Sample(Busy);if(Extra!=null){var e=Extra();if(e!=null){r.Gpu=e.Gpu>=0?e.Gpu:r.Gpu;r.Temp=e.Temp;r.Vram=e.Vram;r.Watts=e.Watts;r.Clock=e.Clock;r.Vtotal=e.Vtotal;}}
            }catch{r=new Reading();}
            Dispatcher.BeginInvoke(new Action(delegate{
                Interlocked.Exchange(ref inFlight,0);
                if(closing){if(sensors!=null)sensors.Dispose();return;}
                frames.Update(r);
                bool video=Stopwatch.GetTimestamp()<videoUntil;
                if(video){r.Game="HL 视频";r.Fps=videoFps;r.FrameTime=1000/videoFps;r.Low=-1;}
                if(!testing)Scene(r);
                if(sensors!=null){face.Gpu=sensors.GpuName;face.Cpu=sensors.CpuName;face.Threads=sensors.Threads;}
                face.NeedsPermission=false;face.FrameStatus=frames.Running?"等待应用提交画面":"设置 → 小窗布局 → 应用帧率";
                MeterStatus=video?"HL 视频 · "+Face.N(videoFps,1)+" FPS":frames.Pending?"正在连接":frames.Running?(r.Fps>=0?r.Game+"   ·   "+Face.N(r.Fps)+" FPS":"正在等待 DirectX 呈现事件"):frames.Error==5?"系统限制 ETW 访问":"当前无可用事件源";
                face.Record(r);if(Updated!=null)Updated(r);
                if(tray!=null){
                    Title="HL";
                    tray.Text="HL · "+(r.Fps>=0?Face.N(r.Fps)+" FPS   ":"")+"CPU "+Face.N(r.Cpu)+"%"+(r.CpuTemp>0?" "+Face.N(r.CpuTemp)+"°C":"")+"   GPU "+Face.N(r.Gpu)+"%   RAM "+Face.N(r.Memory)+"%";
                }

            }));
        });
    }
    void LoadSettings(){
        try{
            bool migrate=false;
            string previous=prefs;
            var s=File.ReadAllLines(!File.Exists(prefs)?previous:prefs);
            if(s.Length<7)return;
            homeX=double.Parse(s[0],CultureInfo.InvariantCulture);homeY=double.Parse(s[1],CultureInfo.InvariantCulture);
            if(double.IsInfinity(homeX) || double.IsNaN(homeY) || double.IsInfinity(homeY))homeX=double.NaN;
            face.Transparency=Math.Max(0,Math.Min(100,int.Parse(s[2])));
            face.ScaleIndex=migrate?0:Math.Max(0,Math.Min(3,int.Parse(s[3])));
            face.Gaming=bool.Parse(s[4]);face.Pin=bool.Parse(s[5]);face.Locked=bool.Parse(s[6]);
            if(s.Length>=12)ReadBinding(s[10],s[11]);
            if(s.Length>7)face.Theme=Math.Max(0,Math.Min(Face.ThemeNames.Length-1,int.Parse(s[7])));
            int minutes;
            if(s.Length>8 && int.TryParse(s[8],out minutes) && Face.Ranges.Contains(minutes))face.Minutes=minutes;
            if((migrate || s.Length<10 || s[9]=="2") && !double.IsNaN(homeX)){
                var area=Area(homeX+12,homeY+12);
                double oldWidth=(face.Gaming?342:298)*new[]{.85,1,1.15,1.3}[Math.Max(0,Math.Min(3,int.Parse(s[3])))];
                if(!migrate)oldWidth=(s.Length>=10?402:face.Gaming?342:298)*Face.Sizes[face.ScaleIndex];
                if(homeX+oldWidth/2>area.Left+area.Width/2)
                    homeX+=oldWidth-face.W*Face.Sizes[face.ScaleIndex];
            }
        }catch{homeX=double.NaN;}
    }
    void Save(){
        if(testing)return;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(prefs));
            var data=new[]{homeX.ToString(CultureInfo.InvariantCulture),homeY.ToString(CultureInfo.InvariantCulture),face.Transparency.ToString(),face.ScaleIndex.ToString(),face.Gaming.ToString(),face.Pin.ToString(),face.Locked.ToString(),face.Theme.ToString(),face.Minutes.ToString(),"4",clipMods.ToString(),clipKey.ToString()};
            File.WriteAllLines(prefs+".new",data);
            if(File.Exists(prefs))File.Replace(prefs+".new",prefs,null);else File.Move(prefs+".new",prefs);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    Rect Area(double x,double y){
        var screen=double.IsNaN(x)?Forms.Screen.PrimaryScreen:Forms.Screen.FromPoint(new System.Drawing.Point((int)(x*factor),(int)(y*factor)));
        var b=screen.WorkingArea;return new Rect(b.X/factor,b.Y/factor,b.Width/factor,b.Height/factor);
    }
    static double Clamp(double x,double lo,double hi){return Math.Max(lo,Math.Min(hi,x));}
    void LayoutAtHome(){
        var area=Area(homeX+18,homeY+18);
        double mini=Face.Sizes[face.ScaleIndex];
        double miniWidth=Face.MiniWidth*mini;
        if(double.IsNaN(homeX)){homeX=area.Right-miniWidth-22;homeY=area.Top+22;}
        homeX=Clamp(homeX,area.Left,area.Right-miniWidth);
        homeY=Clamp(homeY,area.Top,area.Bottom-48*mini);
        zoom=Math.Min(face.Page==0?mini:1,Math.Min((area.Height-8)/face.H,(area.Width-8)/face.W));
        face.LayoutTransform=new ScaleTransform(zoom,zoom);
        Width=face.W*zoom;Height=face.H*zoom;
        Left=Clamp(homeX+miniWidth/2>area.Left+area.Width/2?homeX+miniWidth-Width:homeX,area.Left,area.Right-Width);
        Top=Clamp(homeY+24*mini>area.Top+area.Height/2?homeY+48*mini-Height:homeY,area.Top,area.Bottom-Height);
        face.InvalidateVisual();
    }
    void RememberPosition(){
        var area=Area(Left+Width/2,Top+Height/2);
        Left=Clamp(Left,area.Left,area.Right-Width);Top=Clamp(Top,area.Top,area.Bottom-Height);
        if(Math.Abs(Left-area.Left)<10)Left=area.Left+6;
        if(Math.Abs(Top-area.Top)<10)Top=area.Top+6;
        if(Math.Abs(Left+Width-area.Right)<10)Left=area.Right-Width-6;
        if(Math.Abs(Top+Height-area.Bottom)<10)Top=area.Bottom-Height-6;
        double mini=Face.Sizes[face.ScaleIndex];
        homeX=Left+(Left+Width/2>area.Left+area.Width/2?Width-mini*Face.MiniWidth:0);
        homeY=Top+(Top+Height/2>area.Top+area.Height/2?Height-mini*48:0);
        Save();
    }
    void Page(int n){
        if(n!=0 && clickThrough)Pass(false);
        face.Page=n;
        face.MouseAt=new Point(-1,-1);
        LayoutAtHome();Save();
    }
    void Tab(int i){
        face.Tab=i;face.Selected=-1;
        face.InvalidateVisual();
    }
    void ToggleGame(){
        autoGame=false;bool was=face.Gaming;
        face.Gaming=!was;
        Tab(face.Gaming?3:0);LayoutAtHome();Save();
    }
    void Pass(bool yes){
        clickThrough=yes;
        int style=GetWindowLong(hwnd,-20);
        SetWindowLong(hwnd,-20,yes?style|0x20:style&~0x20);
    }
    void Reveal(){
        if(capturing)return;
        if(clickThrough)Pass(false);
        if(!IsVisible)Show();
        LayoutAtHome();
        if(face.Pin)SetWindowPos(hwnd,new IntPtr(-1),0,0,0,0,0x13);
    }
    void Command(int i){
        if(i==0){if(IsVisible)Hide();else Reveal();}
        if(i==1){bool show=face.Page==0 || !IsVisible;Reveal();Page(show?1:0);}
        if(i==2)ToggleGame();
        if(i==3){face.Locked=!face.Locked;face.InvalidateVisual();Save();}
    }
    IntPtr Hook(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        // Keep mouse input on this window without moving keyboard focus off the game.
        if(KeyInput(msg,wp)){handled=true;return IntPtr.Zero;}
        if(msg==MouseActivate && !listening){
            handled=true;
            return new IntPtr(DoNotActivate);
        }
        if(!listening && msg==WindowPosChanging && lp!=IntPtr.Zero){
            int flagsOffset=2*IntPtr.Size+4*sizeof(int);
            int flags=Marshal.ReadInt32(lp,flagsOffset);
            Marshal.WriteInt32(lp,flagsOffset,flags|PositionNoActivate);
        }
        if(msg==0x312){Hotkey(wp.ToInt32());handled=true;}
        if(msg==0x7e||msg==0x2e0)Dispatcher.BeginInvoke(new Action(()=>{double z=VisualTreeHelper.GetDpi(this).DpiScaleX;if(z>0&&z!=factor){homeX*=factor/z;homeY*=factor/z;factor=z;}if(scene!=""){scene="";Scene(face.R);}else if(!dragging)LayoutAtHome();}));
        return IntPtr.Zero;
    }
    void Tray(){
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("打开 HL 主窗口",null,delegate{Desktop("home");});
        menu.Items.Add("搜索应用和文件",null,delegate{Desktop("search");});
        var pinItem=new Forms.ToolStripMenuItem("小窗置顶");
        menu.Opening+=delegate{pinItem.Checked=face.Pin;};pinItem.Click+=delegate{TogglePin();};
        menu.Items.Add(pinItem);
        var clipItem=menu.Items.Add("截图",null,delegate{Snap(Mode.Region);});
        menu.Items.Add("滚动长图",null,delegate{Snap(Mode.Scroll);});
        menu.Items.Add("框选取字",null,delegate{Snap(Mode.Text);});
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("CPU 信息",null,delegate{Reveal();Tab(1);Page(1);});
        if(frames.Running)menu.Items.Add("应用帧率",null,delegate{Reveal();Tab(3);Page(1);});
        menu.Items.Add("显示 / 隐藏     Ctrl + Alt + H",null,delegate{Command(0);});
        menu.Items.Add("展开 / 收起     Ctrl + Alt + D",null,delegate{Command(1);});
        menu.Items.Add("工作 / 游戏     Ctrl + Alt + G",null,delegate{Command(2);});
        var locked=menu.Items.Add("锁定位置        Ctrl + Alt + L",null,delegate{Command(3);}) as Forms.ToolStripMenuItem;
        var pass=menu.Items.Add("小窗鼠标穿透",null,delegate{Page(0);Pass(!clickThrough);}) as Forms.ToolStripMenuItem;
        menu.Items.Add("主题颜色",null,delegate{Reveal();Page(3);});
        menu.Items.Add("偏好设置",null,delegate{Reveal();Page(2);});
        menu.Items.Add("重置小窗位置",null,delegate{homeX=double.NaN;Reveal();Page(0);});
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("退出 HL",null,delegate{Quit();});
        menu.Opening+=delegate{clipItem.Text="截图     "+(bound?face.Binding:"快捷键已占用");locked.Checked=face.Locked;pass.Checked=clickThrough;};
        var originals=menu.Items.Cast<Forms.ToolStripItem>().Select(it=>it.Text).ToArray();
        menu.Opening+=delegate{
            for(int i=0;i<originals.Length;i++)menu.Items[i].Text=Labels.Text(menu.Items[i]==clipItem?clipItem.Text:originals[i]);
            menu.RightToLeft=Labels.RTL?Forms.RightToLeft.Yes:Forms.RightToLeft.No;
        };
        trayImage=TrayMark();
        tray=new Forms.NotifyIcon{Icon=trayImage,Text="HL",ContextMenuStrip=menu,Visible=true};
        tray.MouseClick+=delegate(object s,Forms.MouseEventArgs e){if(e.Button==Forms.MouseButtons.Left)Desktop("home");};
    }
    void OpacitySetting(int value){face.Transparency=(int)Clamp(value,0,100);face.InvalidateVisual();}
    void Press(object sender,MouseButtonEventArgs e){
        pressAt=e.GetPosition(face);origin=new Point(Left,Top);
        pressing=true;dragging=false;
        sliding=!listening && face.Page==2 && pressAt.Y>=99 && pressAt.Y<137;
        if(sliding)face.CaptureMouse();
        if(sliding)OpacitySetting((int)Math.Round((pressAt.X-27)*100/346));
    }
    void MoveMouse(object sender,MouseEventArgs e){
        var p=e.GetPosition(face);
        face.MouseAt=p;
        if(pressing && e.LeftButton==MouseButtonState.Released)pressing=dragging=sliding=false;
        bool handle=face.Page==0 || pressAt.Y<55 && pressAt.X<218;
        if(pressing && sliding)OpacitySetting((int)Math.Round((p.X-27)*100/346));
        else if(pressing && handle && !face.Locked){
            double x=Left+(p.X-pressAt.X)*zoom,y=Top+(p.Y-pressAt.Y)*zoom;
            if(dragging || Math.Abs(x-origin.X)+Math.Abs(y-origin.Y)>4){
                if(!dragging)face.CaptureMouse();
                dragging=true;Left=x;Top=y;
            }
        }
        face.Cursor=dragging?Cursors.SizeAll:face.Page==0 || (p.Y<53 && p.X>220) || face.Page==3 && p.Y>96 || (face.Page==1 && p.Y>=59 && p.Y<125) || face.Page==2&&p.Y>96&& (p.Y<343 || p.Y>461) || face.Page==1 && face.Tab==3 && face.NeedsPermission && p.Y>209 && p.Y<247?Cursors.Hand:Cursors.Arrow;
        if(face.Page==1 && (Face.RangeAt(p)>0 || Enumerable.Range(0,6).Any(i=>Face.Hit(i).Contains(p))))face.Cursor=Cursors.Hand;
        if(face.Page==2 && (Face.KeyArea.Contains(p) || listening && p.Y>=128))face.Cursor=Cursors.Hand;
        if(face.Page!=0 || !dragging)face.InvalidateVisual();
    }
    void Release(object sender,MouseButtonEventArgs e){
        if(!pressing)return;
        bool drag=dragging,slide=sliding;
        var p=e.GetPosition(face);
        pressing=sliding=dragging=false;
        if(face.IsMouseCaptured)face.ReleaseMouseCapture();
        if(slide){Save();return;}
        if(drag){RememberPosition();return;}
        if((p-pressAt).Length>10)return;
        ClickAt(p);
    }
    void ClickAt(Point p){
        if(listening){PickKey(p);return;}if(face.Page!=0&&p.X<112&&p.Y<52){Desktop("home");return;}
        if(face.Page==2 && Face.KeyArea.Contains(p)){BeginKeys();return;}
        if(face.Page==0){
            if(Face.Camera.Contains(p)){Snap(Mode.Region);return;}
            if(p.X<74){Desktop("home");return;}
            else if(p.X<260){string key=face.Key(p.X<136?1:p.X<197?2:3);Tab(key=="CPU"||key=="GHz"?1:key=="RAM"||key=="GB"?2:key=="FPS"||key=="LOW"?3:0);if(key=="W")face.Selected=2;}
            Page(1);return;
        }
        int minutes=Face.RangeAt(p);
        if(face.Page==1 && minutes!=0){
            face.Minutes=minutes;face.InvalidateVisual();Save();return;
        }
        if(p.Y<54 && p.X>=220 && p.X<=301){Page(face.Page==3?1:3);return;}
        if(face.Page==3 && p.Y>=59){
            for(int i=0;i<Face.ThemeNames.Length;i++){
                if(!Face.Swatch(i).Contains(p))continue;
                face.Theme=i;
                face.InvalidateVisual();Save();return;
            }
            if(p.Y>=461)Page(1);
            return;
        }
        if(p.Y<54 && p.X>348){Page(0);return;}
        if(p.Y<54 && p.X>302){Page(face.Page==1?2:1);return;}
        if(face.Page==1 && face.Choose(p))return;
        if(face.Page==1 && p.Y>=59 && p.Y<=123 && p.X>=20 && p.X<=382){int index=(int)Clamp((p.X-24)/88.5,0,3);Tab(index<2?1-index:index);}
        else if(face.Page==2){
            if(p.Y>=161 && p.Y<=199 && p.X>=134 && p.X<382){
                int next=(int)((p.X-134)/62);
                var area=Area(homeX+10,homeY+10);
                if(homeX+Width/2>area.Left+area.Width/2)homeX+=(Face.Sizes[face.ScaleIndex]-Face.Sizes[next])*Face.MiniWidth;
                face.ScaleIndex=next;
            }
            if(Math.Abs(p.Y-235)<19)ToggleGame();
            if(Math.Abs(p.Y-273)<19)TogglePin();
            if(Math.Abs(p.Y-311)<19)face.Locked=!face.Locked;
            if(p.Y>=461)Page(1);
            face.InvalidateVisual();Save();
        }
    }
    public Action<bool,bool> OnState;
    void NotifyState(){if(OnState!=null)OnState(face.Pin,IsVisible);}
    void TogglePin(){Topmost=face.Pin=!face.Pin;face.InvalidateVisual();NotifyState();Save();}
    public void ControlHL(string action){
        if(action=="state"){NotifyState();return;}
        if(action=="pin"){TogglePin();return;}
        if(action=="toggle"){if(IsVisible)Hide();else{Reveal();Page(0);}return;}
        if(action=="meter"){if(!testing&&!frames.Running)frames.Request();return;} if(action.StartsWith("lock:")){int id;if(int.TryParse(action.Substring(5),out id)&&id>=0){frames.Lock(id);face.ClearFrames();}return;} if(action=="hide"){Hide();return;} if(action=="shot"||action=="scroll"||action=="ocr"){Snap(action=="shot"?Mode.Region:action=="scroll"?Mode.Scroll:Mode.Text);return;} Reveal();Page(action=="prefs"?2:action=="trend"?1:0);if(action=="bind"){Page(2);BeginKeys();} }
    void Cleanup(){
        closing=true;timer.Stop();
        if(waiter!=null)waiter.Unregister(null);
        if(tray!=null){tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();trayImage.Dispose();}
        if(bound)UnregisterHotKey(hwnd,clipId);
        if(!testing)for(int i=0;i<4;i++)UnregisterHotKey(hwnd,100+i);
        frames.Dispose();if(sensors!=null && inFlight==0)sensors.Dispose();
    }
    void SaveImage(string name,int page,int tab){
        face.Page=page;face.Tab=tab;face.LayoutTransform=Transform.Identity;
        var size=new Size(face.W,face.H);face.Measure(size);face.Arrange(new Rect(size));face.InvalidateVisual();face.UpdateLayout();
        double scale=page==0?Face.Sizes[0]:1;
        var b=new RenderTargetBitmap((int)Math.Ceiling(size.Width*2*scale),(int)Math.Ceiling(size.Height*2*scale),192*scale,192*scale,PixelFormats.Pbgra32);
        b.Render(face);Program.Png(b,Path.Combine(testPath,name+".png"));
    }
}
static class Program {
    public static void Png(BitmapSource src,string file){
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(src));using(var stream=File.Create(file))png.Save(stream);
    }
    }
}
