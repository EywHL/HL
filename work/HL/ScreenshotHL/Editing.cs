using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed partial class Overlay {
    Mark selected, editing, moving;
    Point moveStart, moveEnd;
    bool moved;
    readonly Dictionary<Mark,Size> textSizes=new Dictionary<Mark,Size>();

    // Committed marks are immutable. Each undo state references the same untouched marks.
    void Checkpoint(){
        undo.Push(marks.ToArray());
        redo.Clear();
    }
    void Restore(Stack<Mark[]> source,Stack<Mark[]> destination){
        if(source.Count==0)return;
        destination.Push(marks.ToArray());
        marks.Clear();
        marks.AddRange(source.Pop());
        selected=null;
    }
    void Commit(){
        Checkpoint();
        if(editing!=null)marks[marks.IndexOf(editing)]=draft;
        else marks.Add(draft);
        selected=draft;
        draft=null;
    }
    void StartText(Mark existing){
        editing=existing;
        if(existing!=null)draft=existing.Duplicate();
        selected=null;
        input.Text=draft.Text??"";
        input.Visible=true;
        input.Focus();
        input.Select(input.TextLength,0);
        UpdateTyping();
        Invalidate();
    }
    void UpdateTyping(){
        if(!input.Visible || draft==null || draft.Kind!=Tool.Text)return;
        var old=TextFrame(draft);
        if(draft.Text!=input.Text){
            draft.Text=input.Text;
            textSizes.Remove(draft);
        }
        var caret=CaretPoint();
        input.Bounds=new Rectangle(Clamp(caret.X,0,Width-2),Clamp(caret.Y,0,Height-2),2,Math.Max(2,input.Font.Height));
        Invalidate(Rectangle.Inflate(Rectangle.Union(old,TextFrame(draft)),Px(3),Px(3)));
    }
    void FinishText(bool keep){
        if(!input.Visible)return;
        input.Visible=false;
        if(keep && !string.IsNullOrWhiteSpace(input.Text)){
            draft.Text=input.Text;
            if(editing==null || editing.Text!=draft.Text || editing.Start!=draft.Start)Commit();
            else selected=editing;
        }
        if(draft!=null)textSizes.Remove(draft);
        editing=null;
        draft=null;
        input.Clear();
        Focus();
        Invalidate();
    }
    Point View(Point p){
        return new Point(region.Left+(int)Math.Round(p.X*ratio),region.Top+(int)Math.Round(p.Y*ratio));
    }
    Size TextSize(Mark mark){
        Size size;
        if(textSizes.TryGetValue(mark,out size))return size;
        using(var g=CreateGraphics())
        using(var f=mark.TextFont()){
            var text=string.IsNullOrEmpty(mark.Text)?" ":mark.Text;
            size=Size.Ceiling(g.MeasureString(text,f));
            if(text.EndsWith("\n"))size.Height+=f.Height;
        }
        textSizes[mark]=size;
        return size;
    }
    Rectangle TextFrame(Mark mark){
        var size=TextSize(mark);
        var box=new Rectangle(View(mark.Start),new Size(Math.Max(Px(14),(int)Math.Ceiling(size.Width*ratio)),Math.Max(Px(8),(int)Math.Ceiling(size.Height*ratio))));
        if(mark==draft)box.Width=Math.Max(Px(55),box.Width);
        return Rectangle.Inflate(box,Px(5),Px(5));
    }
    Point CaretPoint(){
        return TextPoint(input.SelectionStart);
    }
    Point TextPoint(int index){
        var prefix=input.Text.Substring(0,index);
        var lines=prefix.Split('\n');
        string last=lines[lines.Length-1];
        using(var font=draft.TextFont())
        using(var g=CreateGraphics())
        using(var format=(StringFormat)StringFormat.GenericTypographic.Clone()){
            format.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces;
            float width=g.MeasureString(last,font,PointF.Empty,format).Width;
            var p=View(draft.Start);
            p.Offset((int)((width+font.Size/6)*ratio),(int)((lines.Length-1)*font.GetHeight(g)*ratio));
            return p;
        }
    }
    Rectangle MarkArea(Mark m){
        if(m.Kind==Tool.Text)return Rectangle.Inflate(TextFrame(m),Px(4),Px(4));
        int pad=(int)Math.Ceiling(m.Weight*6*ratio)+Px(4);
        return Rectangle.Inflate(Between(View(m.Start),View(m.End)),pad,pad);
    }
    Mark Pick(Point p){
        if(!region.Contains(p) || tool==Tool.Redact || tool==Tool.Lasso)return null;
        for(int i=marks.Count-1;i>=0;i--){
            var m=marks[i];
            if(m==editing || m.Kind==Tool.Shape)continue;
            if(m.Kind==Tool.Text){
                if(TextFrame(m).Contains(p))return m;
                continue;
            }
            if(tool!=Tool.Move)continue;
            var a=View(m.Start);
            var b=View(m.End);
            using(var path=new GraphicsPath())
            using(var pen=new Pen(Color.Black,Px(12))){
                if(m.Kind==Tool.Box || m.Kind==Tool.Redact)path.AddRectangle(Between(a,b));
                else path.AddLine(a,b);
                if(path.IsOutlineVisible(p,pen))return m;
            }
        }
        return null;
    }
    void StartMove(Mark mark){
        moving=mark;
        moved=false;
        moveStart=mark.Start;
        moveEnd=mark.End;
        if(mark!=draft)selected=mark;
        Capture=true;
        Cursor=Cursors.SizeAll;
        Invalidate();
    }
    void MoveTo(Point p){
        var delta=new Size((int)Math.Round((p.X-origin.X)/ratio),(int)Math.Round((p.Y-origin.Y)/ratio));
        if(!moved && delta.IsEmpty)return;
        if(!moved && moving!=draft){
            Checkpoint();
            int i=marks.IndexOf(moving);
            moving=moving.Duplicate();
            marks[i]=moving;
            selected=moving;
        }
        moved=true;
        var old=MarkArea(moving);
        Size canvas=stitched==null?region.Size:stitched.Size;
        if(moving.Kind==Tool.Text){
            Size size=TextSize(moving);
            delta.Width=Clamp(delta.Width,-moveStart.X,canvas.Width-size.Width-moveStart.X);
            delta.Height=Clamp(delta.Height,-moveStart.Y,canvas.Height-size.Height-moveStart.Y);
        }else{
            var bounds=Between(moveStart,moveEnd);
            delta.Width=Clamp(delta.Width,-bounds.Left,canvas.Width-bounds.Right);
            delta.Height=Clamp(delta.Height,-bounds.Top,canvas.Height-bounds.Bottom);
        }
        moving.Start=Point.Add(moveStart,delta);
        moving.End=Point.Add(moveEnd,delta);
        Invalidate(Rectangle.Union(old,MarkArea(moving)));
    }
    void EndMove(Point p){
        MoveTo(p);
        moving=null;
        Capture=false;
        if(input.Visible){input.Focus();UpdateTyping();}
        Invalidate();
    }
    void DrawSelection(Graphics g){
        var mark=input.Visible?draft:selected;
        if(mark==null || dragging)return;
        var rect=mark.Kind==Tool.Text?TextFrame(mark):Rectangle.Inflate(Between(View(mark.Start),View(mark.End)),Px(5),Px(5));
        using(var shadow=new Pen(Color.FromArgb(135,15,25,34),Px(2)))
        using(var outline=new Pen(Mint,Math.Max(1,scale)){DashStyle=DashStyle.Dash}){
            g.DrawRectangle(shadow,rect);
            g.DrawRectangle(outline,rect);
        }
        if(!input.Visible || moving!=null)return;
        var caret=CaretPoint();
        using(var font=mark.TextFont()){
            int height=Math.Max(Px(6),(int)(font.Height*ratio));
            if(input.SelectionLength==0){
                using(var pen=new Pen(mark.Ink,Px(1)))g.DrawLine(pen,caret.X,caret.Y,caret.X,caret.Y+height);
                return;
            }
            var end=TextPoint(input.SelectionStart+input.SelectionLength);
            using(var tint=new SolidBrush(Color.FromArgb(85,75,176,255))){
                if(end.Y==caret.Y)g.FillRectangle(tint,caret.X,caret.Y,end.X-caret.X,height);
                else{
                    g.FillRectangle(tint,caret.X,caret.Y,rect.Right-caret.X,height);
                    if(end.Y>caret.Y+height)g.FillRectangle(tint,rect.Left,caret.Y+height,rect.Width,end.Y-caret.Y-height);
                    g.FillRectangle(tint,rect.Left,end.Y,end.X-rect.Left,height);
                }
            }
        }
    }
}
