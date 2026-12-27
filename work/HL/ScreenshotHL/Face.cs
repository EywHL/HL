using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed partial class Overlay {
    static readonly Color Mint=Color.FromArgb(255,186,88);
    static readonly Color Base=Color.FromArgb(30,30,35);
    static readonly Color Muted=Color.FromArgb(183,196,209);
    static readonly string[] Labels={"移动","形状","方框","箭头","文字","颜色","打码","撤销","重做","长图","取字","贴图","保存","复制","取消","套索","标注","编辑"};
    static readonly string[] KeysHint={"拖动选区","矩形、椭圆、三角形、菱形、自由套索","绘制方框","绘制箭头","输入文字 · Enter 确认","切换标注颜色","马赛克或纯黑遮挡","Ctrl + Z","Ctrl + Y","自动滚动 · 预览拼接 · Esc 取消","OCR · Shift + C","固定到屏幕 · Ctrl + T","保存 PNG · Ctrl + S","复制图片 · Enter","关闭 · Esc","套索","展开或收起标注工具","送到创作 · 图片编辑"};
    readonly Dictionary<Tool,Rectangle> buttons=new Dictionary<Tool,Rectangle>();
    bool expanded;
    Rectangle bar;
    Rectangle MonitorBox(Point p){return Local(Screen.FromPoint(PointToScreen(p)).Bounds);}
    void LayoutBar(){
        var monitor=MonitorBox(new Point(region.Left+region.Width/2,region.Top+region.Height/2));
        LayoutBar(monitor,Point.Empty);
    }
    void LayoutBar(Rectangle monitor,Point center){
        buttons.Clear();
        var actions=new List<Tool>();
        if(expanded)actions.AddRange(new[]{Tool.Move,Tool.Shape,Tool.Box,Tool.Arrow,Tool.Text,Tool.Color,Tool.Redact,Tool.Undo,Tool.Redo});
        actions.Add(Tool.More);
        if(!expanded){if(stitched==null)actions.Add(Tool.Long);actions.Add(Tool.OCR);if(!editingPin)actions.Add(Tool.Studio);actions.Add(Tool.Save);}
        actions.AddRange(new[]{Tool.Pin,Tool.Cancel,Tool.Copy});
        int n=actions.Count;
        int preferred=Px(54);
        if(global::Labels.Tag!="zh"){
            foreach(var t in actions)preferred=Math.Max(preferred,Math.Min(Px(100),TextRenderer.MeasureText(global::Labels.Text(Labels[(int)t]),Font).Width+Px(8)));
            if(global::Labels.RTL)actions.Reverse();
        }
        int w=Math.Min(preferred,(monitor.Width-Px(28))/n);
        int width=w*n+Px(12),height=Px(62);
        int x=Clamp(region.Right-width,monitor.Left+Px(5),monitor.Right-width-Px(5));
        int y=region.Bottom+Px(12);
        if(y+height>monitor.Bottom-Px(5))y=region.Top-height-Px(12);
        if(y<monitor.Top+Px(5))y=monitor.Bottom-height-Px(10);
        if(!center.IsEmpty){x=center.X-width/2;y=center.Y-height/2;}
        bar=new Rectangle(x,y,width,height);
        int i=0;
        foreach(Tool t in actions){
            if(t==Tool.Lasso || (stitched!=null && t==Tool.Long))continue;
            buttons.Add(t,new Rectangle(x+Px(6)+i*w,y+Px(5),w,height-Px(10)));
            i++;
        }
    }
    Tool? Hit(Point p){
        foreach(var item in buttons)if(item.Value.Contains(p))return item.Key;
        return null;
    }
    Point[] Handles(){
        int l=region.Left,r=region.Right,t=region.Top,b=region.Bottom,x=(l+r)/2,y=(t+b)/2;
        return new[]{new Point(l,t),new Point(x,t),new Point(r,t),new Point(l,y),new Point(r,y),new Point(l,b),new Point(x,b),new Point(r,b)};
    }
    int Grip(Point p){
        if(stitched!=null)return -1;
        var handles=Handles();
        for(int i=0;i<handles.Length;i++)
            if(Math.Abs(handles[i].X-p.X)<=Px(6) && Math.Abs(handles[i].Y-p.Y)<=Px(6))return i;
        return -1;
    }
    void PanelFill(Graphics g,Rectangle bounds,Color color,int radius){
        int d=Math.Min(Math.Min(bounds.Width,bounds.Height),Px(2*radius));
        using(var path=new GraphicsPath())
        using(var brush=new SolidBrush(color)){
            path.AddArc(bounds.Left,bounds.Top,d,d,180,90);
            path.AddArc(bounds.Right-d,bounds.Top,d,d,270,90);
            path.AddArc(bounds.Right-d,bounds.Bottom-d,d,d,0,90);
            path.AddArc(bounds.Left,bounds.Bottom-d,d,d,90,90);
            path.CloseFigure();
            g.FillPath(brush,path);
        }
    }
    void Label(Graphics g,string text,Rectangle r,Color color){
        text=global::Labels.Text(text);
        float factor=Math.Min(1f,r.Width/(float)Math.Max(1,TextRenderer.MeasureText(text,Font).Width));
        using(var scaled=new Font(Font.FontFamily,Font.Size*Math.Max(.73f,factor),Font.Style,Font.Unit))
        TextRenderer.DrawText(g,text,scaled,r,color,(global::Labels.RTL?TextFormatFlags.RightToLeft:0)|TextFormatFlags.PreserveGraphicsTranslateTransform|TextFormatFlags.NoPrefix|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis);
    }
    void DrawTag(Graphics g,string text,int x,int y,Rectangle monitor){
        var size=TextRenderer.MeasureText(global::Labels.Text(text),Font);
        int w=size.Width+Px(18),h=Px(29);
        var box=new Rectangle(Clamp(x,monitor.Left,monitor.Right-w),Clamp(y,monitor.Top,monitor.Bottom-h),w,h);
        PanelFill(g,box,Base,7);
        Label(g,text,box,Color.White);
    }
    void Glyph(Graphics g,Tool t,Rectangle rect,Color fg){
        var state=g.Save();
        g.TranslateTransform(rect.Left+rect.Width/2f,rect.Top+Px(15));
        g.ScaleTransform(scale,scale);
        using(var p=new Pen(fg,1.7f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
            switch(t){
                case Tool.Move:
                    g.DrawLine(p,-8,0,8,0);g.DrawLine(p,0,-8,0,8);
                    for(int i=0;i<4;i++){g.DrawLines(p,new[]{new Point(-3,-5),new Point(0,-8),new Point(3,-5)});g.RotateTransform(90);}
                    break;
                case Tool.Box:g.DrawRectangle(p,-8,-6,16,12);break;
                case Tool.Shape:
                    g.DrawEllipse(p,-8,-8,11,11);
                    g.DrawPolygon(p,new[]{new Point(2,-4),new Point(9,8),new Point(-5,8)});
                    break;
                case Tool.Redact:
                    using(var brush=new SolidBrush(fg)){
                        for(int i=0;i<9;i+=2)g.FillRectangle(brush,(i%3)*6-8,(i/3)*6-8,5,5);
                    }
                    break;
                case Tool.Arrow:g.DrawLine(p,-7,7,7,-7);g.DrawLine(p,0,-7,7,-7);g.DrawLine(p,7,-7,7,0);break;
                case Tool.Text:g.DrawLine(p,-7,-7,7,-7);g.DrawLine(p,0,-7,0,7);g.DrawLine(p,-3,7,3,7);break;
                case Tool.Color:
                    using(var b=new SolidBrush(palette[color]))g.FillEllipse(b,-7,-7,14,14);
                    g.DrawEllipse(p,-8,-8,16,16);break;
                case Tool.Undo:case Tool.Redo:
                    if(t==Tool.Redo)g.ScaleTransform(-1,1);
                    g.DrawBezier(p,-7,-3,3,-5,8,-2,7,6);
                    g.DrawLines(p,new[]{new Point(-3,-7),new Point(-7,-3),new Point(-3,1)});
                    break;
                case Tool.Long:
                    g.DrawLine(p,-7,-7,-7,7);g.DrawLine(p,7,-7,7,7);g.DrawLine(p,0,-7,0,7);
                    g.DrawLines(p,new[]{new Point(-3,4),new Point(0,7),new Point(3,4)});break;
                case Tool.OCR:
                    for(int i=0;i<4;i++){g.DrawLines(p,new[]{new Point(-8,-4),new Point(-8,-8),new Point(-4,-8)});g.RotateTransform(90);}
                    g.DrawLine(p,-4,-3,4,-3);g.DrawLine(p,0,-3,0,4);break;
                case Tool.Pin:
                    if(editingPin){
                        g.DrawLines(p,new[]{new Point(-8,0),new Point(-2,6),new Point(8,-6)});
                        break;
                    }
                    g.RotateTransform(36);g.DrawLine(p,-5,-7,5,-7);g.DrawLine(p,0,2,0,9);
                    g.DrawLines(p,new[]{new Point(-4,-7),new Point(-4,-2),new Point(-6,2),new Point(6,2),new Point(4,-2),new Point(4,-7)});break;
                case Tool.Save:
                    g.DrawLine(p,0,-8,0,3);g.DrawLines(p,new[]{new Point(-4,-1),new Point(0,3),new Point(4,-1)});
                    g.DrawLines(p,new[]{new Point(-7,4),new Point(-7,7),new Point(7,7),new Point(7,4)});break;
                case Tool.Copy:g.DrawRectangle(p,-3,-3,10,11);g.DrawLines(p,new[]{new Point(-6,3),new Point(-7,3),new Point(-7,-7),new Point(3,-7),new Point(3,-6)});break;
                case Tool.More:g.DrawLines(p,new[]{new Point(-7,7),new Point(-6,2),new Point(4,-8),new Point(8,-4),new Point(-2,6),new Point(-7,7)});break;
                case Tool.Studio:g.DrawRectangle(p,-8,-7,16,14);g.DrawLines(p,new[]{new Point(-7,4),new Point(-2,-2),new Point(5,6)});break;
                case Tool.Cancel:g.DrawLine(p,-6,-6,6,6);g.DrawLine(p,-6,6,6,-6);break;
            }
        }
        g.Restore(state);
    }
    void DrawBar(Graphics g){
        PanelFill(g,bar,Base,13);
        var hot=Hit(pointer);
        foreach(var item in buttons){
            Tool t=item.Key;
            var box=item.Value;
            bool off=(t==Tool.Undo && undo.Count==0)||(t==Tool.Redo && redo.Count==0);
            Color fg=off?Color.FromArgb(101,113,127):Color.White;
            bool primary=editingPin?t==Tool.Pin:t==Tool.Copy;
            if(primary || t==tool || hot==t){
                var fill=primary?Mint:t==tool?Color.FromArgb(78,58,40):Color.FromArgb(54,62,74);
                PanelFill(g,Rectangle.Inflate(box,-Px(2),0),fill,9);
                if(primary)fg=Base;
                if(t==tool)fg=Mint;
            }
            Glyph(g,t,box,fg);
            Label(g,expanded&&t==Tool.More?"收起":editingPin && t==Tool.Pin?"完成":Labels[(int)t],new Rectangle(box.X,box.Bottom-Px(26),box.Width,Px(23)),fg);
        }
        string tip=hot.HasValue && !reading?KeysHint[(int)hot.Value]:note;
        if(hot==Tool.Move)tip=stitched==null?"拖动选区或标注":"拖动已有标注";
        if(hot==Tool.Text)tip="Enter 确认 · 拖动移位 · 双击改字";
        if(!editingPin && hot==Tool.Pin)tip="固定到屏幕 · 双击贴图继续编辑";
        if(editingPin && hot==Tool.Pin)tip="更新贴图 · Ctrl + Enter";
        if(!string.IsNullOrEmpty(tip)){
            var monitor=MonitorBox(bar.Location);
            int y=bar.Bottom+Px(38)<monitor.Bottom?bar.Bottom+Px(6):bar.Top-Px(35);
            DrawTag(g,tip,bar.X,y,monitor);
        }
    }
    Color Sample(){return frame.GetPixel(Clamp(pointer.X,0,frame.Width-1),Clamp(pointer.Y,0,frame.Height-1));}
    string Value(){
        var c=Sample();
        return rgb?string.Format("rgb({0}, {1}, {2})",c.R,c.G,c.B):string.Format("#{0:X2}{1:X2}{2:X2}",c.R,c.G,c.B);
    }
    Rectangle LoupeBox(Point p){
        var monitor=MonitorBox(p);
        int width=Px(12)*15+2*Px(8),height=Px(12)*9+Px(92);
        int x=p.X+Px(24),y=p.Y+Px(24);
        if(x+width>monitor.Right)x=p.X-width-Px(24);
        if(y+height>monitor.Bottom)y=p.Y-height-Px(24);
        return new Rectangle(x,y,width,height);
    }
    void RefreshLoupe(Rectangle old){
        var next=LoupeBox(pointer);
        var monitor=MonitorBox(pointer);
        if(!monitor.Contains(old) || (old.Bottom>monitor.Bottom-Px(56))!=(next.Bottom>monitor.Bottom-Px(56))){
            Invalidate();
            return;
        }
        Invalidate(Rectangle.Inflate(Rectangle.Union(old,next),2,2));
    }
    void RefreshSelection(Rectangle before,Point previous){
        if(!locked)RefreshLoupe(LoupeBox(previous));
        var dirty=Rectangle.Inflate(Rectangle.Union(before,region),Px(10),Px(10));
        dirty.Y-=Px(40);
        dirty.Height+=Px(40);
        dirty.Width=Math.Max(Px(210),dirty.Width);
        Invalidate(dirty);
    }
    void Loupe(Graphics g){
        var monitor=MonitorBox(pointer);
        int cell=Px(12),w=cell*15,h=cell*9,pad=Px(8);
        var bounds=LoupeBox(pointer);
        int x=bounds.X,y=bounds.Y;
        PanelFill(g,bounds,Base,11);
        x+=pad;y+=pad;
        var save=g.Save();
        g.InterpolationMode=InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.DrawImage(frame,new Rectangle(x,y,w,h),pointer.X-7,pointer.Y-4,15,9,GraphicsUnit.Pixel);
        g.Restore(save);
        using(var grid=new Pen(Color.FromArgb(50,125,128,136))){
            for(int n=1;n<15;n++)g.DrawLine(grid,x+n*cell,y,x+n*cell,y+h);
            for(int n=1;n<9;n++)g.DrawLine(grid,x,y+n*cell,x+w,y+n*cell);
        }
        var center=new Rectangle(x+7*cell,y+4*cell,cell,cell);
        g.DrawRectangle(Pens.Black,Rectangle.Inflate(center,1,1));
        g.DrawRectangle(Pens.White,center);
        y+=h+Px(4);
        Label(g,string.Format("X  {0}     Y  {1}",pointer.X+Left,pointer.Y+Top),new Rectangle(x,y,w,Px(21)),Muted);
        using(var swatch=new SolidBrush(Sample()))g.FillEllipse(swatch,x+Px(7),y+Px(26),Px(14),Px(14));
        Label(g,Value(),new Rectangle(x+Px(16),y+Px(21),w-Px(16),Px(24)),Color.White);
        Label(g,"Shift 切换   ·   C 复制",new Rectangle(x,y+Px(48),w,Px(21)),Mint);
        if(!dragging){
            string hint=mode==Mode.Scroll?"框选正文，避开固定栏   ·   Esc 停止滚动":mode==Mode.Text?"框选文字或单击控件   ·   Esc 取消":
                "WASD 微调   ·   滚轮选层 "+(layer+1)+"/"+path.Count+"   ·   Tab "+(windowOnly?"检测控件":"检测窗口")+"   ·   拖动框选";
            int top=monitor.Bottom-Px(56);
            if(bounds.Bottom>top)top=monitor.Top+Px(22);
            DrawTag(g,hint,monitor.Left+Px(24),top,monitor);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        var dirty=e.ClipRectangle;
        g.CompositingMode=CompositingMode.SourceCopy;
        if(!region.Contains(dirty)){
            g.DrawImage(frame,dirty,dirty,GraphicsUnit.Pixel);
            g.CompositingMode=CompositingMode.SourceOver;
            using(var veil=new SolidBrush(Color.FromArgb(112,10,16,26)))g.FillRectangle(veil,dirty);
            g.CompositingMode=CompositingMode.SourceCopy;
        }
        if(region.Width>0 && region.Height>0){
            var patch=Rectangle.Intersect(region,dirty);
            if(patch.Width>0 && patch.Height>0){
                var source=patch;
                if(stitched!=null)source.Offset(-region.X,-region.Y);
                g.DrawImage(preview??stitched??frame,patch,source,GraphicsUnit.Pixel);
            }
            g.CompositingMode=CompositingMode.SourceOver;
            var s=g.Save();
            g.SetClip(region,CombineMode.Intersect);
            g.TranslateTransform(region.Left,region.Top);
            g.ScaleTransform((float)ratio,(float)ratio);
            PaintMarks(g);
            g.Restore(s);
            if(locked)DrawMask(g);
            DrawSelection(g);
            using(var pen=new Pen(Mint,Px(2)))g.DrawRectangle(pen,region);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            if(locked && stitched==null && !dragging){
                int d=Px(5);
                foreach(var p in Handles()){
                    g.FillEllipse(Brushes.White,p.X-d,p.Y-d,d*2,d*2);
                    g.DrawEllipse(Pens.Teal,p.X-d,p.Y-d,d*2,d*2);
                }
            }
            var size=stitched==null?region.Size:stitched.Size;
            DrawTag(g,size.Width+" × "+size.Height+" px"+(locked?"":windowOnly?"  ·  窗口  Tab":path.Count>1?"  ·  滚轮 "+(layer+1)+"/"+path.Count:"  ·  Tab 切换窗口"),region.Left,region.Top-Px(36),MonitorBox(region.Location));
        }
        g.CompositingMode=CompositingMode.SourceOver;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        if(!locked)Loupe(g);
        else if(!dragging && dirty.IntersectsWith(Rectangle.Inflate(bar,Px(260),Px(46))))DrawBar(g);
    }
}

