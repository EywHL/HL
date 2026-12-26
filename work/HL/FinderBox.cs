using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.IO;
using System.Collections.Generic;
using System.Linq;
sealed class FinderBox:Form{
 [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
 [DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr SendMessageW(IntPtr h,int msg,IntPtr wp,string s);
 readonly Desk owner;
 readonly TextBox input=new TextBox();
 readonly Timer delay=new Timer{Interval=18};
 readonly Dictionary<string,Bitmap> images=new Dictionary<string,Bitmap>();
 Catalog.Item[] rows=new Catalog.Item[0];
 int selected,offset,totalPages,iconBatch;bool context;
 [DllImport("user32")]static extern IntPtr SetFocus(IntPtr h);
 [DllImport("user32")]static extern uint GetWindowThreadProcessId(IntPtr h,IntPtr p);
 [DllImport("user32")]static extern IntPtr GetForegroundWindow();
 [DllImport("kernel32")]static extern uint GetCurrentThreadId();
 [DllImport("user32")]static extern bool AttachThreadInput(uint from,uint to,bool attach);
 void FocusInput(){
  uint a=GetCurrentThreadId(),b=GetWindowThreadProcessId(GetForegroundWindow(),IntPtr.Zero);
  bool linked=b!=0&&a!=b&&AttachThreadInput(a,b,true);
  try{SetForegroundWindow(Handle);Activate();ActiveControl=input;input.Focus();SetFocus(input.Handle);}
  finally{if(linked)AttachThreadInput(a,b,false);}
 }
 async void FetchIcons(int version){
  foreach(var f in rows){
   if(images.ContainsKey(f.path))continue;
   var png=await System.Threading.Tasks.Task.Run(()=>ShellImages.Get(f));
   if(IsDisposed||version!=iconBatch)return;
   if(png==null||images.ContainsKey(f.path))continue;
   if(images.Count>160){foreach(var b in images.Values)b.Dispose();images.Clear();}
   using(var ms=new MemoryStream(png))using(var bmp=new Bitmap(ms))images[f.path]=new Bitmap(bmp);
   Invalidate();
  }
 }
 void Flip(int step){
  if(offset+step<0||offset+step>=totalPages)return;
  offset+=step;delay.Stop();owner.QueryFiles(new Catalog.Request{q=input.Text,quick=true,page=offset},0);
 }
 float z=1;
 string footer="正在搜索…";
 static readonly string[] labels={"应用","目录","文档","图片","视频","音频","压缩","文件"};
 Color accent{get{return Labels.Accent;}} Color text{get{return Labels.Foreground;}} Color secondary{get{return Labels.Muted;}}
 int X(int x,int width){return Labels.RTL?650-x-width:x;}
 internal void SyncTheme(){
  BackColor=input.BackColor=Labels.Background;input.ForeColor=text;
  input.RightToLeft=Labels.RTL?RightToLeft.Yes:RightToLeft.No;
  input.Left=U(X(62,424));
  SendMessageW(input.Handle,0x1501,new IntPtr(1),Labels.Text("搜索应用、文件或目录"));
  Invalidate();
 }
 public FinderBox(Desk desk){
  owner=desk;DoubleBuffered=true;ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
  AutoScaleMode=AutoScaleMode.None;KeyPreview=true;TopMost=true;BackColor=Labels.Background;
  input.BorderStyle=BorderStyle.None;input.BackColor=BackColor;input.ForeColor=text;
  input.TextChanged+=delegate{owner.CancelQuickQuery();offset=0;totalPages=0;delay.Stop();rows=new Catalog.Item[0];selected=0;footer="正在搜索…";Invalidate();delay.Interval=18;delay.Start();};
  Controls.Add(input);input.HandleCreated+=delegate{SendMessageW(input.Handle,0x1501,new IntPtr(1),Labels.Text("搜索应用、文件或目录"));};
  delay.Tick+=delegate{delay.Stop();if(Visible)owner.QueryFiles(new Catalog.Request{q=input.Text,quick=true,page=offset},0);};
  Deactivate+=delegate{if(!context)Hide();};
  VisibleChanged+=delegate{if(!Visible){delay.Stop();owner.CancelQuickQuery();}};
  Cursor=Cursors.Hand;
  MouseMove+=(s,e)=>{int y=e.Y-U(77);if(y>=0&&y/U(58)<rows.Length&&selected!=y/U(58))SelectIndex(y/U(58));};
 }
 int U(double x){return (int)Math.Round(x*z);}
 void ResizeList(){Height=U(118+Math.Max(1,rows.Length)*58);Invalidate();}
 internal async System.Threading.Tasks.Task TestDraw(string dir,Catalog.Batch batch){
  z=1.5f;Width=U(650);Left=-10000;Opacity=0;TopMost=false;
  input.Font=new Font("Segoe UI",U(23),GraphicsUnit.Pixel);
  input.Bounds=new Rectangle(U(62),U(19),U(424),U(40));SyncTheme();input.Text="HL";delay.Stop();
  Results(batch);Show();for(int i=0;i<45&&images.Count<rows.Length;i++)await System.Threading.Tasks.Task.Delay(20);
  using(var b=new Bitmap(Width,Height)){DrawToBitmap(b,ClientRectangle);b.Save(Path.Combine(dir,"quick.png"),System.Drawing.Imaging.ImageFormat.Png);}
  Hide();
 }
 public void Pop(){
  var b=Screen.FromPoint(Cursor.Position).WorkingArea;Location=b.Location;
  using(var g=CreateGraphics())z=Math.Min(g.DpiX/96f,Math.Min(b.Width/714f,b.Height/735f));
  Width=U(650);Left=b.Left+(b.Width-Width)/2;Top=b.Top+Math.Max(0,Math.Min(b.Height/5,b.Height-U(650)));
  input.Font=new Font("Microsoft YaHei UI",U(23),GraphicsUnit.Pixel);
  input.Bounds=new Rectangle(U(62),U(19),U(424),U(40));SyncTheme();input.MaxLength=200;SendMessageW(input.Handle,0x1501,new IntPtr(1),Labels.Text("搜索应用、文件或目录"));
  offset=totalPages=0;rows=new Catalog.Item[0];input.Clear();footer="正在搜索…";ResizeList();Show();
  int mode=2;DwmSetWindowAttribute(Handle,33,ref mode,4);
  FocusInput();BeginInvoke(new Action(()=>{if(Visible&&!input.Focused)FocusInput();}));delay.Stop();owner.QueryFiles(new Catalog.Request{q=input.Text,quick=true},0);
 }
 public void Results(Catalog.Batch batch){
  rows=batch.rows;selected=0;offset=batch.page;totalPages=(batch.total+8)/9;FetchIcons(++iconBatch);
  footer=batch.error!=""?batch.error:(batch.busy?"索引中  ·  ":"")+batch.total.ToString("N0")+ "   /   "+batch.ms+" ms";
  if(batch.busy&&!context){delay.Interval=650;delay.Start();}ResizeList();
 }
 void SelectIndex(int i){if(rows.Length>0){selected=(i+rows.Length)%rows.Length;Invalidate();}}
 void Run(string action){
  if(action=="all"){Hide();owner.ShowFiles(input.Text);return;}
  if(rows.Length<=selected)return;
  var f=rows[selected];
  if(action=="preview"||action=="open"||action=="locate"||action=="properties")Hide();
  owner.RunItem(f,action);
  if(Visible){footer=action=="star"?"收藏已更新":action=="cut"?"已剪切":"已复制";Invalidate();input.Focus();}
 }
 protected override bool ProcessCmdKey(ref Message m,Keys key){
  switch(key){
   case Keys.PageDown:Flip(1);return true;
   case Keys.PageUp:Flip(-1);return true;
   case Keys.Escape:Hide();return true;
   case Keys.Up:SelectIndex(selected-1);return true;
   case Keys.Down:SelectIndex(selected+1);return true;
   case Keys.Enter:Run("open");return true;
   case Keys.Control|Keys.Enter:Run("locate");return true;
   case Keys.Shift|Keys.Enter:Run("all");return true;
   case Keys.Alt|Keys.P:Run("preview");return true;
   case Keys.Alt|Keys.Enter:Run("properties");return true;
   case Keys.Control|Keys.C:if(input.SelectionLength==0){Run("copy");return true;}break;
   case Keys.Control|Keys.Shift|Keys.C:Run("path");return true;
  }
  int digit=(int)key-(int)(Keys.Control|Keys.D1);
  if(digit>=0&&digit<rows.Length){selected=digit;Run("open");return true;}
  return base.ProcessCmdKey(ref m,key);
 }
 protected override void OnMouseUp(MouseEventArgs e){
  int mx=Labels.RTL?Width-e.X:e.X;
  if(e.Y>=Height-U(40)){if(totalPages>1&&mx>=U(391))Flip(mx<U(518)?-1:1);else Run("all");return;}
  if(e.Y<U(70)&&mx>U(490)){Run("all");return;}
  if(e.Y<U(77)){input.Focus();return;}
  int i=(e.Y-U(77))/U(58);if(i<0||i>=rows.Length)return;
  SelectIndex(i);
  if(e.Button==MouseButtons.Right){
   owner.CloseFileMenu();context=true;delay.Stop();owner.CancelQuickQuery();
   var item=rows[i];var menu=owner.FileMenu(item,verb=>{
    if(verb=="open"||verb=="locate"||verb=="properties"||verb=="preview")Hide();
    owner.RunItem(item,verb);
   });
   menu.Closed+=delegate{context=false;if(Visible&&ContainsFocus)input.Focus();};owner.ShowFileMenu(this,menu);
  }else if(e.Button==MouseButtons.Left)Run("open");
 }
 void LabelAt(Graphics g,string label,int x,int y,int w,int h,int size,Color c){
  using(var f=new Font("Segoe UI",U(size),GraphicsUnit.Pixel))
   TextRenderer.DrawText(g,label,f,new Rectangle(U(X(x,w)),U(y),U(w),U(h)),c,(Labels.RTL?TextFormatFlags.Right|(char.IsDigit(label.FirstOrDefault())||label.StartsWith("Ctrl")||label.Contains(@"\")?0:TextFormatFlags.RightToLeft):0)|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var pen=new Pen(Labels.Line)){g.DrawRectangle(pen,0,0,Width-1,Height-1);g.DrawLine(pen,U(18),U(70),Width-U(18),U(70));}
  using(var pen=new Pen(accent,U(2))){g.DrawEllipse(pen,U(X(23,18)),U(24),U(18),U(18));g.DrawLine(pen,U(X(39,0)),U(40),U(X(45,0)),U(46));}
  LabelAt(g,Labels.Text("全部结果")+(Labels.RTL?" ↖":" ↗"),496,18,146,36,13,accent);
  if(rows.Length==0)LabelAt(g,Labels.Text("搜索应用、文件名或文件夹"),28,86,530,35,15,secondary);
  for(int i=0;i<rows.Length;i++){
   var item=rows[i];int y=77+i*58;
   if(i==selected){
    using(var brush=new SolidBrush(Labels.Selected))g.FillRectangle(brush,U(9),U(y),Width-U(18),U(56));
    using(var brush=new SolidBrush(accent))g.FillRectangle(brush,U(X(9,3)),U(y+10),U(3),U(36));
   }
   Bitmap icon;
   images.TryGetValue(item.path,out icon);
   if(icon!=null)g.DrawImage(icon,U(X(23,30)),U(y+13),U(30),U(30));
   else LabelAt(g,Labels.Text(labels[item.kind]),15,y+10,50,35,11,item.kind<2?accent:secondary);
   LabelAt(g,item.name,68,y+3,475,25,16,i==selected?accent:text);
   LabelAt(g,item.folder,68,y+27,480,23,12,secondary);LabelAt(g,"Ctrl + "+(i+1),562,y+12,72,33,13,secondary);
  }
  int foot=Height*650/Width-37;
  LabelAt(g,Labels.Text(footer),23,foot,262,30,12,secondary);if(totalPages>1){LabelAt(g,(offset+1)+" / "+totalPages,288,foot,100,30,12,secondary);LabelAt(g,"‹ "+Labels.Text("上一页"),409,foot,100,30,13,offset>0?accent:secondary);LabelAt(g,Labels.Text("下一页")+" ›",545,foot,90,30,13,offset+1<totalPages?accent:secondary);}else LabelAt(g,Labels.Text("左键打开 · 右键更多")+"    Esc",361,foot,273,30,12,secondary);
 }
 protected override void Dispose(bool disposing){if(disposing){delay.Dispose();foreach(var b in images.Values)if(b!=null)b.Dispose();}base.Dispose(disposing);}
}
