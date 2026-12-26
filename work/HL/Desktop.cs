using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Runtime.InteropServices;
partial class Desk{
 [DllImport("user32")] static extern bool ReleaseCapture();
 [DllImport("user32")] static extern IntPtr SendMessageW(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
 [DllImport("user32")] static extern short GetAsyncKeyState(int key);
 readonly Timer keyWatch=new Timer{Interval=16};
 string watch="";
 int lastMask=-1;
 static bool Held(int key){return (GetAsyncKeyState(key)&0x8000)!=0;}
 void SetupDesktop(){
  Output.OnSaved=f=>UI(()=>RememberResult(f,true));
  keyWatch.Tick+=(s,e)=>CheckInput();
  Deactivate+=(s,e)=>{keyWatch.Stop();lastMask=-1;if(watch!="")Send("physical",new{kind=watch,mask=0});};
  Activated+=(s,e)=>{if(watch!="")keyWatch.Start();};
  FormClosed+=(s,e)=>{Output.OnSaved=null;if(lastPopup!=null)lastPopup.Close();keyWatch.Dispose();};
 }
 void WatchInput(string mode){
  watch=mode=="keys"||mode=="button"?mode:"";
  lastMask=-1;
  keyWatch.Enabled=watch!=""&&GetForegroundWindow()==Handle;
 }
 void CheckInput(){
  if(!Visible||watch==""||GetForegroundWindow()!=Handle)return;
  int m=watch=="keys"?(Held(160)?1:0)|(Held(161)?2:0):
    (Held(SystemInformation.MouseButtonsSwapped?2:1)?1:0)|(Held(SystemInformation.MouseButtonsSwapped?1:2)?2:0)|(Held(4)?4:0)|(Held(5)?8:0)|(Held(6)?16:0);
  if(m==lastMask)return;lastMask=m;
  Send("physical",new{kind=watch,mask=m});
 }
 void DragHeader(){
  if(fullscreen||!Held(SystemInformation.MouseButtonsSwapped?2:1))return;
  var pt=Cursor.Position;
  ReleaseCapture();SendMessageW(Handle,0xA1,(IntPtr)2,(IntPtr)((pt.X&65535)|(pt.Y<<16)));
 }
 readonly Dictionary<int,string> savedResults=new Dictionary<int,string>();
 int nextResult;
 void RememberResult(string file,bool screenshot){
  int id=++nextResult;savedResults[id]=file;savedResults.Remove(id-12);
  Send("saved",new{id,name=Path.GetFileName(file)});
  if(screenshot)ResultPopup(id,file);
 }
 void RevealResult(int id){
  string file;if(!savedResults.TryGetValue(id,out file))return;
  if(!File.Exists(file))throw new Exception("此文件已被移动或删除");
  using(Process.Start("explorer.exe","/select,\""+file+"\"")){}
 }
 Form lastPopup;
 void ResultPopup(int id,string file){
  if(lastPopup!=null&&!lastPopup.IsDisposed)lastPopup.Close();
  var win=new SavedNotice();lastPopup=win;
  var location=Screen.FromPoint(Cursor.Position).WorkingArea;
  win.Location=location.Location;
  float scale;using(var g=win.CreateGraphics())scale=Math.Min(g.DpiX/96f,(location.Width-30)/380f);
  Func<int,int,int,int,Rectangle> box=(x,y,a,b)=>new Rectangle((int)(x*scale),(int)(y*scale),(int)(a*scale),(int)(b*scale));
  int w=(int)(380*scale),h=(int)(76*scale);
  win.Font=new Font("Microsoft YaHei UI",13*scale,GraphicsUnit.Pixel);
  win.Bounds=new Rectangle(location.Right-w-14,location.Bottom-h-14,w,h);
  var name=new Label{Text=Path.GetFileName(file),AutoEllipsis=true,UseMnemonic=false,Bounds=box(16,10,245,26)};
  var folder=new Button{Text="所在文件夹",Bounds=box(257,17,90,40),BackColor=Color.FromArgb(68,60,43),FlatStyle=FlatStyle.Flat,ForeColor=Color.FromArgb(255,193,92)};
  var open=new LinkLabel{Text="打开图片",Bounds=box(16,39,220,25),LinkColor=Color.LightSkyBlue};
  var close=new Button{Text="×",Bounds=box(349,4,28,28),FlatStyle=FlatStyle.Flat};
  folder.FlatAppearance.BorderSize=close.FlatAppearance.BorderSize=0;
  EventHandler launch=(s,e)=>{try{RevealResult(id);win.Close();}catch(Exception ex){name.Text=ex.Message;}};
  folder.Click+=launch;open.Click+=(s,e)=>{try{if(File.Exists(file)&&Path.GetExtension(file).Equals(".png",StringComparison.OrdinalIgnoreCase))Process.Start(new ProcessStartInfo(file){UseShellExecute=true});win.Close();}catch(Exception ex){name.Text=ex.Message;}};close.Click+=(s,e)=>win.Close();
  win.Controls.AddRange(new Control[]{name,open,folder,close});
  var timer=new Timer{Interval=7500};
  timer.Tick+=(s,e)=>{if(!win.Bounds.Contains(Cursor.Position))win.Close();};
  win.FormClosed+=(s,e)=>timer.Dispose();win.Show();timer.Start();
 }
 class SavedNotice:Form {
  protected override bool ShowWithoutActivation{get{return true;}}
  public SavedNotice(){AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;TopMost=true;BackColor=Color.FromArgb(34,34,40);ForeColor=Color.White;}
 }
}
