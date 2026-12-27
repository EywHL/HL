using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Keep only the newly revealed strip from each matching viewport.
sealed class ScrollStack:IDisposable {
 readonly List<Bitmap> strips=new List<Bitmap>();
 readonly List<byte[]> signatures=new List<byte[]>();
 public int Height {get; private set;}
 public int Count {get{return strips.Count;}}
 public int Width {get{return strips[0].Width;}}
 public ScrollStack(Bitmap first){
  if((long)first.Width*first.Height>32000000)throw new Exception("选区太大，请缩小后重试");
  signatures.Add(Capture.Rows(first));strips.Add((Bitmap)first.Clone());Height=first.Height;
 }
 public int Append(Bitmap next,byte[] rows){
  if(next.Size!=strips[0].Size)return -1;
  int step=Capture.Shift(signatures[Count-1],rows);
  if(step<=0)return step;
  if(Count>1&&Capture.Same(signatures[Count-2],rows))return -1;
  if((long)(Height+step)*Width>32000000||Height+step>30000||Count>=200)return -2;
  strips.Add(next.Clone(new Rectangle(0,next.Height-step,Width,step),PixelFormat.Format32bppArgb));
  signatures.Add(rows);Height+=step;return step;
 }
 public void Undo(){
  if(Count<2)return;
  int i=Count-1;Height-=strips[i].Height;strips[i].Dispose();strips.RemoveAt(i);signatures.RemoveAt(i);
 }
 public void Preview(Graphics g,Rectangle box){
  double ratio=Math.Min((double)box.Width/Width,(double)box.Height/Height);
  int x=box.Left+(box.Width-(int)(Width*ratio))/2,y=0;
  foreach(var part in strips){
   int a=(int)Math.Round(y*ratio);y+=part.Height;int b=(int)Math.Round(y*ratio);
   if(b>a)g.DrawImage(part,new Rectangle(x,box.Top+a,Math.Max(1,(int)(Width*ratio)),b-a));
  }
 }
 public Bitmap Output(){
  var result=new Bitmap(Width,Height);
  using(var g=Graphics.FromImage(result)){int y=0;foreach(var part in strips){g.DrawImageUnscaled(part,0,y);y+=part.Height;}}
  return result;
 }
 public void Dispose(){foreach(var part in strips)part.Dispose();}
}

sealed class ScrollPanel:Form{
 [DllImport("user32")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint flag);
 [DllImport("user32")] static extern short GetAsyncKeyState(int key);
 [DllImport("user32")] static extern IntPtr WindowFromPoint(Point pt);
 [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr hwnd,uint mode);
 [DllImport("dwmapi")] static extern int DwmFlush();
 [DllImport("user32")]static extern bool PostMessageW(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
 readonly Timer poll=new Timer{Interval=108};
 readonly IntPtr scrollTarget;
 bool auto=true,awaiting;
 int idle,unchanged,unstable;
 void PauseCapture(string message){
  paused=true;pause.Text=Labels.Text("继续");hint.Text=Labels.Text(message);awaiting=false;last=candidate=null;idle=unchanged=unstable=0;
 }
 Func<Bitmap> simulation;
 Action stepPage;
 internal bool CheckScroll(Func<Bitmap> grab,Action move){
  simulation=grab;stepPage=move;
  for(int i=0;i<2;i++)Tick(false);
  PauseCapture("");int n=stack.Count;Tick(false);if(stack.Count!=n)return false;
  paused=false;
  for(int i=0;i<30&&!paused;i++)Tick(false);
  return paused&&stack.Count==3&&stack.Height==1002&&Failure==null;
 }
 void Advance(){
  if(!auto||paused||awaiting)return;
  if(stepPage!=null){stepPage();awaiting=true;idle=unstable=0;return;}
  if(target==IntPtr.Zero||GetAncestor(scrollTarget,2)!=target){PauseCapture("原窗口已切换，已停止滚动。");return;}
  int ticks=area.Height>=800?3:area.Height>=480?2:1;
  if(!PostMessageW(scrollTarget,0x20a,new IntPtr((-ticks*120)<<16),new IntPtr((check.X&65535)|(check.Y<<16)))){
   PauseCapture("窗口不接受滚动，请切换为手动模式。");return;
  }
  awaiting=true;idle=unstable=0;
 }
 readonly Rectangle area;
 readonly ScrollStack stack;
 readonly Label info=new Label(), hint=new Label();
 readonly Button undo,pause;
 readonly Rectangle preview;
 readonly Point check;
 readonly IntPtr target;
 bool overlap,paused;
 byte[] candidate,last;
 public Exception Failure;
 public Bitmap Result;
 public string Note;
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
 public ScrollPanel(Rectangle crop,ScrollStack model){
  area=crop;stack=model;
  check=new Point(crop.Left+crop.Width/2,crop.Top+crop.Height/2);scrollTarget=WindowFromPoint(check);target=GetAncestor(scrollTarget,2);
  var screen=Screen.FromPoint(check).WorkingArea;
  StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;
  AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;TopMost=true;ShowInTaskbar=false;
  BackColor=Color.FromArgb(31,31,36);ForeColor=Color.White;
  float z=1;using(var g=CreateGraphics())z=Math.Min(2,g.DpiX/96f);
  z=Math.Min(z,screen.Height/470f);
  Func<int,int> u=n=>(int)Math.Round(n*z);
  Font=new Font("Microsoft YaHei UI",u(13),FontStyle.Regular,GraphicsUnit.Pixel);
  int w=u(266),h=u(438),gap=u(12);
  int l=crop.Right+w+gap<=screen.Right?crop.Right+gap:crop.Left-w-gap>=screen.Left?crop.Left-w-gap:screen.Right-w-gap;
  int t=Math.Max(screen.Top+gap,Math.Min(screen.Bottom-h-gap,crop.Top));
  Bounds=new Rectangle(l,t,w,h);
  if(Bounds.IntersectsWith(crop)){
   foreach(var other in Screen.AllScreens){
    var b=other.WorkingArea;
    if(!crop.IntersectsWith(b)&&b.Width>w&&b.Height>h){Location=new Point(b.Left+gap,b.Top+gap);break;}
   }
  }
  overlap=Bounds.IntersectsWith(area);
  if(Labels.RTL){RightToLeft=RightToLeft.Yes;RightToLeftLayout=true;}
  hint.AutoEllipsis=true;hint.Font=new Font("Segoe UI",u(11),GraphicsUnit.Pixel);
  var title=new Label{Text=Labels.Text("自动长截图"),Bounds=new Rectangle(u(14),u(12),u(240),u(24)),ForeColor=Color.FromArgb(255,194,98)};
  preview=new Rectangle(u(13),u(43),u(240),u(214));
  info.Bounds=new Rectangle(u(13),u(266),u(240),u(23));
  hint.Bounds=new Rectangle(u(13),u(290),u(240),u(51));hint.ForeColor=Color.LightGray;
  Controls.AddRange(new Control[]{title,info,hint});
  pause=AddButton("暂停",13,344,z,delegate{
   if(!paused){PauseCapture("已暂停。可调整位置后继续，或完成截图。");return;}
   paused=false;pause.Text=Labels.Text("暂停");hint.Text=Labels.Text(auto?"正在自动拼接…":"在原窗口向下滚动。");
  });
  title.Width=u(148);var mode=AddButton("改为手动",165,9,z,null);
  mode.Width=u(86);mode.Height=u(28);
  mode.Click+=delegate{auto=!auto;title.Text=Labels.Text(auto?"自动长截图":"手动滚动");mode.Text=Labels.Text(auto?"改为手动":"改为自动");
   idle=unchanged=unstable=0;awaiting=false;last=candidate=null;
   hint.Text=Labels.Text(paused?"点继续恢复拼接。":auto?"准备自动拼接…":"请在原窗口向下滚动。");};
  undo=AddButton("撤销一段",137,344,z,delegate{stack.Undo();RefreshStack();PauseCapture("");pause.Text=Labels.Text("继续");last=candidate=null;hint.Text=Labels.Text("已暂停。滚回上次预览的位置，再点继续。");});
  AddButton("取消",13,390,z,delegate{Close();});
  var done=AddButton("完成",137,390,z,delegate{Tick(true);if(!IsDisposed&&Failure==null){Result=stack.Output();Note="长图拼接 · "+stack.Height+" px";Close();}});
  done.BackColor=Color.FromArgb(255,183,76);done.ForeColor=Color.Black;
  hint.Text=Labels.Text("准备自动滚动。到达底部将暂停，点完成后可复制或编辑。");
  RefreshStack();
  Shown+=delegate{
   if(overlap&&Environment.OSVersion.Version.Build>=19041&&SetWindowDisplayAffinity(Handle,0x11))overlap=false;
   poll.Start();
  };
  poll.Tick+=delegate{Tick(false);};
 }
 Button AddButton(string name,int x,int y,float z,EventHandler handler){
  var b=new Button{AutoEllipsis=true,Text=Labels.Text(name),Bounds=new Rectangle((int)(x*z),(int)(y*z),(int)(116*z),(int)(35*z)),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(54,54,62),TabStop=false};
  b.FlatAppearance.BorderSize=0;b.Click+=handler;Controls.Add(b);return b;
 }
 void RefreshStack(){info.Text=Labels.Text(stack.Width+" × "+stack.Height+" px    ·    "+stack.Count+" 段");undo.Enabled=stack.Count>1;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;g.FillRectangle(Brushes.Black,preview);
  g.InterpolationMode=InterpolationMode.HighQualityBilinear;stack.Preview(g,preview);
 }
 void Tick(bool finish){
  try{
   if(simulation==null&&!finish&&(GetAsyncKeyState(27)&0x8000)!=0){Close();return;}
   if(paused)return;
   if(simulation==null&&!finish&&overlap&&Bounds.Contains(Cursor.Position))return;
   IntPtr under=GetAncestor(WindowFromPoint(check),2);
   if(simulation==null&&target!=IntPtr.Zero&&under!=target&&under!=Handle){PauseCapture("原窗口被遮挡，请恢复后继续。");return;}
   bool hide=overlap&&Visible;
   if(hide){Opacity=0;DwmFlush();}
   try{
    using(var next=simulation!=null?simulation():global::Capture.Grab(area)){
     var rows=global::Capture.Rows(next);
     if(last!=null&&global::Capture.Same(last,rows)){
      if(!finish&&auto&&awaiting&&++idle>=7){
       if(++unchanged>=2)PauseCapture("已到底或页面未滚动。可点完成，或切换手动继续。");
       else{awaiting=false;Advance();}
      }
      return;
     }
     if(!finish&&(candidate==null||!global::Capture.Same(candidate,rows))){candidate=rows;if(++unstable>28)PauseCapture("画面持续变化，待内容稳定后继续。");return;}
     int step=stack.Append(next,rows);last=rows;candidate=null;
     awaiting=false;unchanged=unstable=0;
     if(step==0){if(!finish)Advance();return;}
     if(step==-2){paused=true;pause.Text=Labels.Text("继续");hint.Text=Labels.Text("达到单张长图上限，请点完成。");return;}
     if(step<0){PauseCapture("未拼入这段。请向上回滚一点，保留更多重叠区域。");return;}
     RefreshStack();hint.Text=Labels.Text("已拼入 "+step+" px"+(auto?"，自动滚动中…":"，请继续向下滚动。"));if(!finish)Advance();
    }
   }finally{if(hide&&!IsDisposed)Opacity=1;}
  }catch(Exception e){Failure=e;Close();}
 }
 protected override void Dispose(bool disposing){if(disposing)poll.Dispose();base.Dispose(disposing);}
}
