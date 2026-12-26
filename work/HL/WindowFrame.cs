using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

partial class Desk {
 // Keep Windows' move, snap, minimize and restore semantics. Only the caption is drawn by HL.
 const int DesktopStyles=0x00CF0000; // WS_OVERLAPPEDWINDOW
 [StructLayout(LayoutKind.Sequential)]
 struct AppBar {
  public int size;
  public IntPtr window;
  public uint callback,edge;
  public FrameRect screen;
  public IntPtr param;
 }
 [DllImport("shell32.dll")]static extern UIntPtr SHAppBarMessage(uint message,ref AppBar bar);
 static Rectangle MaxClient(Screen display){
  Rectangle full=display.Bounds,client=display.WorkingArea;
  var bar=new AppBar{size=Marshal.SizeOf(typeof(AppBar)),screen=new FrameRect{left=full.Left,top=full.Top,right=full.Right,bottom=full.Bottom}};
  // ABM_GETAUTOHIDEBAREX checks the actual edge per display.
  for(uint edge=0;edge<4;edge++){
   bar.edge=edge;
   if(SHAppBarMessage(11,ref bar)==UIntPtr.Zero)continue;
   if(edge==0&&client.Left==full.Left){client.X+=2;client.Width-=2;}
   if(edge==1&&client.Top==full.Top){client.Y+=2;client.Height-=2;}
   if(edge==2&&client.Right==full.Right)client.Width-=2;
   if(edge==3&&client.Bottom==full.Bottom)client.Height-=2;
  }
  return client;
 }
 // Windows has already restored the correct outer rectangle. WinForms tries to
 // add a second caption and border to the cached client size during the same message.
 bool restoringFrame,wasNonNormal;
 protected override void SetBoundsCore(int x,int y,int width,int height,BoundsSpecified spec){
  if(restoringFrame&&spec==BoundsSpecified.All&&WindowState==FormWindowState.Normal)return;
  base.SetBoundsCore(x,y,width,height,spec);
 }
 bool FrameMessage(ref Message m){
  // A minimize may not be reflected in WindowState until the nested WM_SIZE.
  if(m.Msg==5&&(m.WParam==(IntPtr)1||m.WParam==(IntPtr)2))wasNonNormal=true;
  if(m.Msg==0x47){ // WM_WINDOWPOSCHANGED follows WinForms' state change, before Resize
   bool restore=wasNonNormal&&WindowState==FormWindowState.Normal;
   wasNonNormal=WindowState!=FormWindowState.Normal;
   if(restore){
    restoringFrame=true;
    try{base.WndProc(ref m);}finally{restoringFrame=false;}
    return true;
   }
  }
  if(m.Msg==0x86&&!IsDisposed){m.Result=(IntPtr)1;return true;}
  if(m.Msg==0x1c&&m.WParam==IntPtr.Zero)CloseFileMenu();
  if(m.Msg!=0x83||m.LParam==IntPtr.Zero)return false; // WM_NCCALCSIZE, RECT first in both variants
  if(!fullscreen&&LargeOther(m.HWnd)){
   var r=(FrameRect)Marshal.PtrToStructure(m.LParam,typeof(FrameRect));
   var area=MaxClient(Screen.FromRectangle(Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom)));
   r.left=Math.Max(r.left,area.Left);r.top=Math.Max(r.top,area.Top);
   r.right=Math.Min(r.right,area.Right);r.bottom=Math.Min(r.bottom,area.Bottom);
   if(r.right>r.left&&r.bottom>r.top)Marshal.StructureToPtr(r,m.LParam,false);
  }
  m.Result=IntPtr.Zero;return true;
 }
 void SyncFrame(){
  if(fullscreen||WindowState==FormWindowState.Minimized)return;
  bool now=WindowState==FormWindowState.Maximized;
  if(now==maxed)return;
  maxed=now;Send("max",now);
 }
 void MaximizeDetail(){
  if(!fullscreen)WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;
 }
 void RevealDesktop(){
  Show();
  if(WindowState==FormWindowState.Minimized)WindowState=maxed?FormWindowState.Maximized:FormWindowState.Normal;
  Activate();
 }

 ContextMenuStrip fileMenu;
 public void CloseFileMenu(){
  var menu=fileMenu;
  if(menu!=null&&!menu.IsDisposed)menu.Close(ToolStripDropDownCloseReason.AppClicked);
 }
 public void ShowFileMenu(Form host,ContextMenuStrip menu){
  CloseFileMenu();fileMenu=menu;menu.AutoClose=true;
  var timer=new Timer{Interval=30};
  // WebView child windows do not always route mouse messages through the WinForms filter.
  bool pressed=Held(1)||Held(2)||Held(4);
  timer.Tick+=delegate{
   bool down=Held(1)||Held(2)||Held(4);
   if(host.IsDisposed||!host.Visible||host.WindowState==FormWindowState.Minimized||
      Held(27)||down&&!pressed&&!menu.Bounds.Contains(Cursor.Position))CloseFileMenu();
   pressed=down;
  };
  menu.Closed+=delegate{
   timer.Dispose();
   if(fileMenu==menu){fileMenu=null;if(host==this)Send("fileMenu",false);}
  };
  if(host==this)Send("fileMenu",true);
  menu.Show(host,host.PointToClient(Cursor.Position));
  if(menu.Visible)timer.Start();else{timer.Dispose();fileMenu=null;menu.Dispose();}
 }
}
