using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Windows.Forms;

enum Cut { Rectangle, Ellipse, Triangle, Diamond, Lasso }

sealed partial class Mark {
    public Cut Shape;
    public PointF[] Contour;
    public bool Solid;

    public static Mark Mask(List<Mark> annotations){
        return annotations.Find(m=>m.Kind==Tool.Shape);
    }
    public GraphicsPath PathFor(Rectangle r){
        float x=r.X,y=r.Y,w=r.Width,h=r.Height;
        var path=new GraphicsPath();
        switch(Shape){
            case Cut.Ellipse: path.AddEllipse(r);break;
            case Cut.Triangle:
                path.AddPolygon(new[]{new PointF(x+w/2,y),new PointF(x+w,y+h),new PointF(x,y+h)});
                break;
            case Cut.Diamond:
                path.AddPolygon(new[]{new PointF(x+w/2,y),new PointF(x+w,y+h/2),new PointF(x+w/2,y+h),new PointF(x,y+h/2)});
                break;
            case Cut.Lasso:
                path.AddPolygon(Array.ConvertAll(Contour,p=>new PointF(x+p.X*w,y+p.Y*h)));
                break;
            default:path.AddRectangle(r);break;
        }
        return path;
    }
    public static void ClipBitmap(Bitmap image,Mark mask){
        if(mask==null)return;
        var bounds=new Rectangle(Point.Empty,image.Size);
        using(var g=Graphics.FromImage(image))
        using(var path=mask.PathFor(bounds))
        using(var inside=new Region(path))
        using(var clear=new SolidBrush(Color.FromArgb(0,0,0,0))){
            g.CompositingMode=CompositingMode.SourceCopy;
            g.ExcludeClip(inside);
            g.FillRectangle(clear,bounds);
        }
    }
    public void Pixelate(Graphics g,Bitmap source,Rectangle crop){
        var area=Rectangle.Intersect(Overlay.Between(Start,End),new Rectangle(Point.Empty,crop.Size));
        if(area.Width<=0 || area.Height<=0)return;
        if(Solid){g.FillRectangle(Brushes.Black,area);return;}
        int block=Math.Max(12,Weight*4);
        using(var cells=new Bitmap(Math.Max(1,area.Width/block),Math.Max(1,area.Height/block))){
            var sample=area;
            sample.Offset(crop.Location);
            using(var small=Graphics.FromImage(cells)){
                small.InterpolationMode=InterpolationMode.HighQualityBilinear;
                small.PixelOffsetMode=PixelOffsetMode.Half;
                small.Clear(Color.Black);
                small.DrawImage(source,new Rectangle(Point.Empty,cells.Size),sample,GraphicsUnit.Pixel);
            }
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(cells,area,0,0,cells.Width,cells.Height,GraphicsUnit.Pixel);
            g.Restore(state);
        }
    }
}

sealed partial class Overlay {
    readonly List<Point> trace=new List<Point>();
    bool tracing,solid;
    static readonly string[] shapeNames={"矩形","椭圆","三角形","菱形","自由套索"};
    void Options(Tool action){
        var menu=new ContextMenuStrip{ShowImageMargin=false,Font=Font};
        if(action==Tool.Shape){
            foreach(Cut value in Enum.GetValues(typeof(Cut))){
                Cut choice=value;
                menu.Items.Add(shapeNames[(int)value],null,(s,e)=>ChooseShape(choice));
            }
        }else{
            menu.Items.Add("马赛克",null,(s,e)=>ChooseRedaction(false));
            menu.Items.Add("纯黑遮挡",null,(s,e)=>ChooseRedaction(true));
        }
        menu.Closed+=(s,e)=>BeginInvoke(new Action(menu.Dispose));
        var button=buttons[action];
        menu.Show(this,new Point(button.Left,button.Bottom));
    }
    void ChooseRedaction(bool black){
        solid=black;
        tool=Tool.Redact;
        selected=null;
        note=black?"拖动框选要完全遮挡的内容":"拖动框选要打马赛克的内容";
        Invalidate();
    }
    void ChooseShape(Cut shape){
        selected=null;
        trace.Clear();
        if(shape==Cut.Lasso){
            tool=Tool.Lasso;
            note="在选区内按住左键描边，松开自动闭合";
        }else SetMask(shape,null);
        Invalidate();
    }
    void SetMask(Cut shape,PointF[] contour){
        Checkpoint();
        marks.RemoveAll(m=>m.Kind==Tool.Shape);
        if(shape!=Cut.Rectangle)marks.Add(new Mark{Kind=Tool.Shape,Shape=shape,Contour=contour});
        tool=Tool.Move;
        note=null;
        Invalidate();
    }
    void TracePoint(Point p){
        p=new Point(Clamp(p.X,region.Left,region.Right),Clamp(p.Y,region.Top,region.Bottom));
        if(trace.Count>0){
            var last=trace[trace.Count-1];
            if(last==p)return;
            Invalidate(Rectangle.Inflate(Between(last,p),Px(4),Px(4)));
        }
        trace.Add(p);
    }
    void FinishTrace(){
        tracing=false;
        Capture=false;
        if(trace.Count>=3){
            var points=trace.ConvertAll(p=>new PointF((float)(p.X-region.X)/region.Width,(float)(p.Y-region.Y)/region.Height));
            using(var path=new GraphicsPath()){
                path.AddPolygon(trace.ToArray());
                using(var area=new Region(path))
                using(var g=CreateGraphics()){
                    if(!area.IsEmpty(g)){SetMask(Cut.Lasso,points.ToArray());return;}
                }
            }
        }
        note="请重新描出一个有面积的闭合形状";
        Invalidate();
    }
    void DrawMask(Graphics g){
        if(tracing){
            if(trace.Count>1)using(var edge=new Pen(Mint,Px(2)))g.DrawLines(edge,trace.ToArray());
            return;
        }
        var mask=Mark.Mask(marks);
        if(mask==null)return;
        using(var path=mask.PathFor(region))
        using(var outside=new Region(region))
        using(var pen=new Pen(Mint,Px(2))){
            outside.Exclude(path);
            var state=g.Save();
            g.SetClip(outside,CombineMode.Intersect);
            var patch=Rectangle.Intersect(region,Rectangle.Ceiling(g.VisibleClipBounds));
            if(patch.Width>0 && patch.Height>0){
                g.DrawImage(frame,patch,patch,GraphicsUnit.Pixel);
                using(var veil=new SolidBrush(Color.FromArgb(112,10,16,26)))g.FillRectangle(veil,patch);
            }
            g.Restore(state);
            g.DrawPath(pen,path);
        }
    }
}
