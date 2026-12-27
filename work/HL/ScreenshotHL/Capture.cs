using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using F=System.Windows.Forms;

static class Capture {
    [DllImport("user32")]static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32")]static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32")]static extern bool BitBlt(IntPtr dest,int x,int y,int w,int h,IntPtr src,int left,int top,uint op);
    public static Bitmap Grab(Rectangle r){
        var b=new Bitmap(r.Width,r.Height,PixelFormat.Format32bppRgb);
        try{
            using(var g=Graphics.FromImage(b)){
                IntPtr screen=GetDC(IntPtr.Zero),dest=g.GetHdc();bool ok;
                try{ok=BitBlt(dest,0,0,r.Width,r.Height,screen,r.Left,r.Top,0x40CC0020);}
                finally{g.ReleaseHdc(dest);ReleaseDC(IntPtr.Zero,screen);}
                if(!ok)g.CopyFromScreen(r.Location,Point.Empty,r.Size);
            }
            return b;
        }catch{b.Dispose();throw;}
    }
    public static bool Same(byte[] a,byte[] b){
        if(a.Length!=b.Length)return false;
        int budget=a.Length/1000;
        for(int i=0;i<a.Length;i++)if(Math.Abs(a[i]-b[i])>14&&--budget<0)return false;
        return true;
    }
    // Sample luminance across each row. Compare row signatures at every candidate vertical shift.
    public static byte[] Rows(Bitmap b){
        var rows=new byte[b.Height*32];
        var data=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{unsafe{byte* start=(byte*)data.Scan0;for(int y=0;y<b.Height;y++)for(int j=0;j<32;j++){
            byte* p=start+y*data.Stride+4*((2*j+1)*b.Width/64);
            rows[32*y+j]=(byte)((3*p[2]+6*p[1]+p[0])/10);
        }}}finally{b.UnlockBits(data);}return rows;
    }
    public static int Shift(byte[] a,byte[] b){
        if(a.Length!=b.Length||a.Length<32)return -1;
        if(Same(a,b))return 0;
        int h=a.Length/32;double best=double.MaxValue,second=double.MaxValue;int winner=-1;
        for(int d=0;d<=h*3/4;d++){
            int count=0,total=0;
            int span=h-d, samples=Math.Min(span,96);
            for(int i=0;i<samples;i++){
                int first=i*span/samples, last=(i+1)*span/samples;
                int y=first+((i*73+i*i*11)%Math.Max(1,last-first));
                for(int x=0;x<32;x++){total+=Math.Abs(a[(y+d)*32+x]-b[y*32+x]);count++;}
            }
            double score=(double)total/Math.Max(1,count);
            if(score<best){second=best;best=score;winner=d;}
            else if(score<second)second=score;
        }
        // Repeating patterns and empty margins can have multiple equally good offsets.
        if(winner<=0||best>=3.5||second-best<.035)return -1;
        return winner;
    }
    public static Bitmap Scroll(Rectangle area,Action<string> report){
        if(area.Height<180)throw new Exception("长图选区至少需要 180 像素高，请重新框选正文。");
        using(var first=Grab(area))using(var stack=new ScrollStack(first))using(var panel=new ScrollPanel(area,stack)){
            panel.ShowDialog();if(panel.Failure!=null)throw panel.Failure;
            report(panel.Note);return panel.Result;
        }
    }
}
