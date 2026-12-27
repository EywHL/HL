using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
sealed partial class Overlay {
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
 [DllImport("user32.dll")]static extern IntPtr MonitorFromPoint(Point p,int flags);
 [DllImport("shcore.dll")]static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
 IntPtr display;
 void SyncScale(Point p){
  IntPtr monitor=MonitorFromPoint(p,2);if(display==monitor)return;display=monitor;
  uint dpi,dy;try{if(GetDpiForMonitor(monitor,0,out dpi,out dy)==0){scale=Math.Max(1,dpi/96f);weight=Px(3);Font=new Font("Microsoft YaHei UI",Px(13),FontStyle.Regular,GraphicsUnit.Pixel);input.Font=new Font("Microsoft YaHei UI",weight*6+4,FontStyle.Bold,GraphicsUnit.Pixel);}}catch{}
 }
 // Detect aligned color boundaries in a frozen capture for owner-drawn panels.
 static int Delta(Color a,Color b){return Math.Max(Math.Abs(a.R-b.R),Math.Max(Math.Abs(a.G-b.G),Math.Abs(a.B-b.B)));}
 static int Edge(Bitmap image,Point p,Rectangle bounds,bool vertical,int step){
  int origin=vertical?p.X:p.Y,lo=vertical?bounds.Left:bounds.Top,hi=vertical?bounds.Right:bounds.Bottom;
  int mid=vertical?p.Y:p.X,min=vertical?bounds.Top:bounds.Left,max=vertical?bounds.Bottom:bounds.Right;
  for(int pos=origin+step*7;pos>lo&&pos<hi;pos+=step){
   int total=0,score=0;
   for(int n=-3;n<=3;n++){
    int at=mid+n*5;if(at<min||at>=max)continue;
    Color a=vertical?image.GetPixel(pos,at):image.GetPixel(at,pos);
    Color b=vertical?image.GetPixel(pos-1,at):image.GetPixel(at,pos-1);
    total++;if(Delta(a,b)>=9)score++;
    if(total-score>1)break;
   }
   if(score>=4&&score>=total-1){
    int matched=0,probes=0;
    for(int j=-3;j<=3;j++){
     int loc=mid+j*9;if(loc<min||loc>=max)continue;
     var a=vertical?image.GetPixel(pos,loc):image.GetPixel(loc,pos);
     var b=vertical?image.GetPixel(pos-1,loc):image.GetPixel(loc,pos-1);
     if(Delta(a,b)>=9)matched++;probes++;
    }
    if(matched>=3&&matched>=probes*.7)return pos;
   }
  }
  return step<0?lo:hi;
 }
 internal static Rectangle PanelAt(Bitmap img,Point p,Rectangle box){
  box=Rectangle.Intersect(box,new Rectangle(Point.Empty,img.Size));if(!box.Contains(p))return Rectangle.Empty;
  int l=Edge(img,p,box,true,-1),r=Edge(img,p,box,true,1),t=Edge(img,p,box,false,-1),b=Edge(img,p,box,false,1);
  int changed=(l!=box.Left?1:0)+(r!=box.Right?1:0)+(t!=box.Top?1:0)+(b!=box.Bottom?1:0);
  return changed>=3&&r-l>=45&&b-t>=24?Rectangle.FromLTRB(l,t,r,b):Rectangle.Empty;
 }
}
