using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using System.Windows.Forms;

enum Tool { Move, Shape, Box, Arrow, Text, Color, Redact, Undo, Redo, Long, OCR, Pin, Save, Copy, Cancel, Lasso, More, Studio }

sealed partial class Mark {
    public Tool Kind;
    public Point Start,End;
    public Color Ink;
    public string Text;
    public int Weight;
    public Mark Duplicate(){return (Mark)MemberwiseClone();}
    public Font TextFont(){return new Font("Microsoft YaHei UI",Weight*6+4,FontStyle.Bold,GraphicsUnit.Pixel);}
    public void Paint(Graphics g){
        using(var pen=new Pen(Ink,Weight)){
            if(Kind==Tool.Box)g.DrawRectangle(pen,Overlay.Between(Start,End));
            if(Kind==Tool.Arrow){
                using(var cap=new AdjustableArrowCap(4,5,true)){
                    pen.CustomEndCap=cap;
                    pen.StartCap=LineCap.Round;
                    g.DrawLine(pen,Start,End);
                }
            }
            if(Kind==Tool.Text && !string.IsNullOrEmpty(Text)){
                using(var font=TextFont())
                using(var brush=new SolidBrush(Ink)) g.DrawString(Text,font,brush,Start);
            }
        }
    }
}

sealed partial class Overlay : Form {
    readonly Bitmap frame, stitched;
    Bitmap preview;
    List<KeyValuePair<IntPtr,Rectangle>> windows;
    IntPtr target;
    Rectangle root;
    readonly Mode mode;
    readonly Timer hover=new Timer { Interval=80 };
    readonly List<Mark> marks=new List<Mark>();
    readonly Stack<Mark[]> undo=new Stack<Mark[]>(), redo=new Stack<Mark[]>();
    readonly TextBox input=new TextBox { Visible=false, Multiline=true, WordWrap=false, BorderStyle=BorderStyle.None, ShortcutsEnabled=true };
    readonly List<Rectangle> path=new List<Rectangle>();
    readonly Color[] palette={Color.FromArgb(242,61,75),Color.FromArgb(0,150,255),Color.FromArgb(23,184,121),Color.Gold,Color.White,Color.Black};
    int color, layer, grip=-1;
    bool userLevel;
    bool searching, locked, dragging, rgb, windowOnly, reading;
    int revision;
    Point pointer, origin;
    Rectangle region, initial;
    Tool tool=Tool.Move;
    Mark draft;
    string note;
    public bool RequestScroll {get;private set;}
    public Pin CreatedPin {get;private set;}
    public Rectangle ScrollArea {get;private set;}
    int weight;
    float scale;
    double ratio=1;

    readonly bool editingPin;
    public Mark[] Changes {get;private set;}
Overlay(Bitmap sample){
        frame=sample;scale=1.5f;Font=new Font("Microsoft YaHei UI",Px(13),FontStyle.Regular,GraphicsUnit.Pixel);
        region=new Rectangle(12,12,540,260);
    }
    public static string CheckStudio(string path){
        string data=null;
        using(var panel=new Overlay(new Bitmap(580,300))){
            using(var g=Graphics.FromImage(panel.frame))g.Clear(Color.SteelBlue);
            using(var b=new Bitmap(1150,244))using(var g=Graphics.FromImage(b)){
                g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Color.FromArgb(56,58,65));
                panel.LayoutBar(new Rectangle(0,0,1150,120),new Point(575,60));
                panel.DrawBar(g);
                if(!panel.buttons.ContainsKey(Tool.Copy)||!panel.buttons.ContainsKey(Tool.Studio))throw new Exception("Capture controls");
                panel.expanded=true;panel.LayoutBar(new Rectangle(0,120,1150,120),new Point(575,180));panel.DrawBar(g);
                if(!panel.buttons.ContainsKey(Tool.Shape)||!panel.buttons.ContainsKey(Tool.Redact))throw new Exception("Annotation controls");
                b.Save(path,ImageFormat.Png);
            }
            panel.ToStudio=s=>data=s;panel.Act(Tool.Studio);
        }
        return data;
    }

    public Overlay(Mode start,Bitmap scroll,string message,Mark[] existing=null){
        mode=start;
        stitched=scroll;
        editingPin=existing!=null;
        if(editingPin)marks.AddRange(existing);
        note=message;
        ShowInTaskbar=false;
        FormBorderStyle=FormBorderStyle.None;
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;
        TopMost=true;
        Text="HL · 截图";
        Bounds=SystemInformation.VirtualScreen;
        DoubleBuffered=true;
        Cursor=Cursors.Cross;
        // Take the window order before showing the selector changes focus and closes pop-ups.
        if(stitched==null)windows=Layers.Snapshot(IntPtr.Zero);
        frame=global::Capture.Grab(SystemInformation.VirtualScreen);
        using(var g=CreateGraphics())scale=Math.Max(1,g.DpiX/96f);
        weight=Px(3);
        Font=new Font("Microsoft YaHei UI",Px(13),FontStyle.Regular,GraphicsUnit.Pixel);
        input.Font=new Font("Microsoft YaHei UI",weight*6+4,FontStyle.Bold,GraphicsUnit.Pixel);
        Controls.Add(input);
        // Keep native keyboard, IME and selection support. The canvas draws transparent text.
        input.Region=new Region(Rectangle.Empty);
        input.TextChanged+=(s,e)=>UpdateTyping();
        input.KeyUp+=(s,e)=>UpdateTyping();
        input.KeyDown+=(s,e)=>{
            if(e.KeyCode==Keys.Escape || (e.KeyCode==Keys.Enter && !e.Shift)){
                e.SuppressKeyPress=true;
                FinishText(e.KeyCode==Keys.Enter);
                Invalidate();
            }
        };
        hover.Tick+=(s,e)=>Probe();
        Shown+=(s,e)=>{
            var vs=SystemInformation.VirtualScreen;SetWindowPos(Handle,new IntPtr(-1),vs.X,vs.Y,vs.Width,vs.Height,0x40);
            Activate();
            pointer=PointToClient(Cursor.Position);
            if(stitched==null){
                Follow(pointer);
            }
            else{
                var screen=Local(Screen.FromPoint(Cursor.Position).WorkingArea);
                ratio=Math.Min(1,Math.Min((double)(screen.Width-Px(80))/stitched.Width,(double)(screen.Height-Px(150))/stitched.Height));
                int w=Math.Max(1,(int)(stitched.Width*ratio)), h=Math.Max(1,(int)(stitched.Height*ratio));
                region=new Rectangle(screen.Left+(screen.Width-w)/2,screen.Top+(screen.Height-h)/2-Px(12),w,h);
                if(ratio<1)preview=new Bitmap(stitched,region.Size);
                Lock();
            }
        };
    }
    int Px(double n){return (int)Math.Round(n*scale);}
    Rectangle Local(Rectangle r){r.Offset(-Left,-Top);return Rectangle.Intersect(ClientRectangle,r);}
    Rectangle Absolute(Rectangle r){r.Offset(Left,Top);return r;}
    static int Clamp(int n,int lo,int hi){return Math.Max(lo,Math.Min(hi,n));}
    public static Rectangle Between(Point a,Point b){
        return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));
    }
    void Follow(Point p){
        var previous=region;
        var previousLoupe=LoupeBox(pointer);
        pointer=p;
        revision++;
        var screenPoint=PointToScreen(p);
        SyncScale(screenPoint);
        var window=windows.Find(pair=>pair.Value.Contains(screenPoint)&&Layers.Contains(pair.Key,screenPoint));
        if(target!=window.Key || !region.Contains(p) || path.Count==0){
            userLevel=false;target=window.Key;
            root=target==IntPtr.Zero?Screen.FromPoint(screenPoint).Bounds:window.Value;
            region=Local(root);
            layer=0;
            path.Clear();
            path.Add(region);
        }
        if(!windowOnly&&!userLevel){hover.Stop();hover.Start();}
        if(previous!=region)Invalidate();
        else RefreshLoupe(previousLoupe);
    }
    async void Probe(){
        if(searching)return;
        hover.Stop();
        if(locked || dragging || windowOnly)return;
        int rev=revision;
        var pt=PointToScreen(pointer);
        var hwnd=target;
        var bounds=root;
        if(hwnd==IntPtr.Zero)return;
        searching=true;
        try{
            var hits=await Task.Run(()=>Layers.At(hwnd,pt,bounds));
            if(IsDisposed || rev!=revision || dragging || locked || windowOnly)return;
            path.Clear();
            foreach(var item in hits){
                var local=Local(item);
                if(!path.Contains(local) && local.Contains(pointer))path.Add(local);
            }
            if(path.Count==0)path.Add(Local(bounds));
            var parent=path[0];
            if(parent.Width>=160&&parent.Height>=72){
                var box=PanelAt(frame,pointer,parent);
                if(!box.IsEmpty&&!path.Contains(box)&&box.Contains(pointer))path.Insert(0,box);
            }
            if(path.Count>0){
                layer=0;
                region=path[0];Invalidate();
            }
        }catch(Exception){
            if(!IsDisposed&&!locked&&!dragging&&rev==revision){region=Local(bounds);Invalidate();}
        }finally{searching=false;}
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        if(locked || dragging || path.Count<2)return;revision++;hover.Stop();
        userLevel=true;layer=Clamp(layer+Math.Sign(e.Delta),0,path.Count-1);
        region=path[layer];
        Invalidate();
    }
    void Lock(){
        locked=true;
        dragging=false;
        revision++;
        hover.Stop();
        Cursor=Cursors.Default;
        LayoutBar();
        Invalidate();
    }
    void ResetSelection(){
        if(stitched!=null){Close();return;}
        FinishText(false);
        marks.Clear();
        undo.Clear();
        redo.Clear();
        selected=null;
        path.Clear();
        tool=Tool.Move;
        expanded=false;locked=dragging=false;
        draft=null;
        note=null;
        Cursor=Cursors.Cross;
        Follow(pointer);
    }
    Point InImage(Point p){
        return new Point((int)((p.X-region.X)/ratio),(int)((p.Y-region.Y)/ratio));
    }
    Mark BeginMark(Point p){
        return new Mark { Start=InImage(p),End=InImage(p),Kind=tool,Ink=palette[color],Weight=weight,Solid=solid };
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(reading || moving!=null)return;
        pointer=e.Location;
        if(e.Button==MouseButtons.Right){
            if(tracing || tool==Tool.Lasso){tracing=false;Capture=false;tool=Tool.Move;note=null;Invalidate();return;}
            if(locked)ResetSelection();else Close();
            return;
        }
        if(e.Button!=MouseButtons.Left)return;
        origin=pointer;
        initial=region;
        if(locked){
            var button=Hit(pointer);
            if(!button.HasValue && input.Visible && TextFrame(draft).Contains(pointer)){
                StartMove(draft);
                return;
            }
            FinishText(true);
            if(button.HasValue){Act(button.Value);return;}
            if(tool==Tool.Lasso){
                if(region.Contains(pointer)){
                    trace.Clear();
                    tracing=true;
                    Capture=true;
                    TracePoint(pointer);
                    Invalidate();
                }
                return;
            }
            var hit=Pick(pointer);
            if(hit!=null){
                if(e.Clicks>1 && hit.Kind==Tool.Text)StartText(hit);
                else StartMove(hit);
                return;
            }
            selected=null;
            grip=tool==Tool.Redact?-1:Grip(pointer);
            if(grip<0 && !region.Contains(pointer)){Invalidate();return;}
            if(grip<0 && tool==Tool.Move && stitched!=null)return;
            if(grip<0 && tool!=Tool.Move){
                draft=BeginMark(pointer);
                if(tool==Tool.Text){
                    StartText(null);
                    return;
                }
            }
        }
        dragging=true;
        Capture=true;
        hover.Stop();
        Invalidate();
    }
    void Drag(Point p){
        if(!locked){
            region=Between(origin,p);
        }else if(draft!=null){
            draft.End=InImage(p);
        }else if(grip<0){
            region.Location=new Point(Clamp(initial.X+p.X-origin.X,0,Width-initial.Width),Clamp(initial.Y+p.Y-origin.Y,0,Height-initial.Height));
        }else{
            int x=initial.Left,y=initial.Top,r=initial.Right,b=initial.Bottom;
            if(grip==0 || grip==3 || grip==5)x=Clamp(p.X,0,r-1);
            if(grip==2 || grip==4 || grip==7)r=Clamp(p.X,x+1,Width);
            if(grip<=2)y=Clamp(p.Y,0,b-1);
            if(grip>=5)b=Clamp(p.Y,y+1,Height);
            region=Rectangle.FromLTRB(x,y,r,b);
        }
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(reading || pointer==e.Location)return;
        if(!dragging && !locked){Follow(e.Location);return;}
        var old=pointer;
        pointer=e.Location;
        if(tracing){TracePoint(pointer);return;}
        if(moving!=null){MoveTo(pointer);return;}
        if(dragging){
            var before=region;
            var dirty=draft==null?Rectangle.Empty:MarkArea(draft);
            Drag(pointer);
            if(draft!=null)Invalidate(Rectangle.Union(dirty,MarkArea(draft)));
            else RefreshSelection(before,old);
            return;
        }
        bool overMark=Pick(pointer)!=null || (input.Visible && TextFrame(draft).Contains(pointer));
        Cursor=Hit(pointer).HasValue?Cursors.Hand:Grip(pointer)>=0 || overMark?Cursors.SizeAll:
            !region.Contains(pointer)?Cursors.Default:tool==Tool.Text?Cursors.IBeam:tool==Tool.Move?Cursors.SizeAll:Cursors.Cross;
        if(Hit(old)!=Hit(pointer))Invalidate(Rectangle.Inflate(bar,Px(220),Px(44)));
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(tracing && e.Button==MouseButtons.Left){TracePoint(e.Location);FinishTrace();return;}
        if(moving!=null && e.Button==MouseButtons.Left){EndMove(e.Location);return;}
        if(!dragging || e.Button!=MouseButtons.Left)return;
        pointer=e.Location;
        Capture=false;
        dragging=false;
        if(!locked){
            region=Between(origin,pointer);
            if(region.Width<3 && region.Height<3)region=initial;
            if(region.Width<1 || region.Height<1){Follow(pointer);return;}
            Lock();
            if(mode==Mode.Scroll)Act(Tool.Long);
            if(mode==Mode.Text)Act(Tool.OCR);
        }else{
            Drag(pointer);
            if(draft!=null){
                if(draft.Kind==Tool.Redact){
                    var size=stitched==null?region.Size:stitched.Size;
                    var area=Rectangle.Intersect(Between(draft.Start,draft.End),new Rectangle(Point.Empty,size));
                    if(area.Width>0 && area.Height>0){
                        draft.Start=area.Location;
                        draft.End=new Point(area.Right,area.Bottom);
                        Commit();
                    }
                }else if(draft.Start!=draft.End)Commit();
                draft=null;
            }
            grip=-1;
            LayoutBar();
            Invalidate();
        }
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keys){
        if(reading)return true;
        if(moving!=null)return true;
        if(input.Visible)return base.ProcessCmdKey(ref msg,keys);
        if(keys==Keys.Escape){Close();return true;}
        if(tracing)return true;
        if(!locked){
            if(keys==Keys.Tab && !dragging){windowOnly=!windowOnly;path.Clear();Follow(pointer);Invalidate();return true;}
            int dx=keys==Keys.Left || keys==Keys.A?-1:keys==Keys.Right || keys==Keys.D?1:0;
            int dy=keys==Keys.Up || keys==Keys.W?-1:keys==Keys.Down || keys==Keys.S?1:0;
            if(dx!=0 || dy!=0){Cursor.Position=Point.Add(Cursor.Position,new Size(dx,dy));return true;}
            if(keys==Keys.C || keys==(Keys.Control|Keys.C)){
                Clipboard.SetDataObject(Value(),true,8,55);
                Close();
                return true;
            }
            if(!dragging && (keys==Keys.Enter || keys==Keys.L || keys==(Keys.Shift|Keys.C))){
                Lock();
                if(keys==Keys.L)Act(Tool.Long);
                if(keys==(Keys.Shift|Keys.C))Act(Tool.OCR);
                return true;
            }
        }else if(!dragging){
            switch(keys){
                case Keys.F2:
                    if(selected!=null && selected.Kind==Tool.Text)StartText(selected);
                    return true;
                case Keys.Delete:
                    if(selected!=null){Checkpoint();marks.Remove(selected);selected=null;Invalidate();}
                    return true;
                case Keys.Control|Keys.Enter: if(editingPin)Act(Tool.Pin);return true;
                case Keys.Control|Keys.Z: Act(Tool.Undo);return true;
                case Keys.Control|Keys.Y: Act(Tool.Redo);return true;
                case Keys.Control|Keys.T: Act(Tool.Pin);return true;
                case Keys.Control|Keys.S: Act(Tool.Save);return true;
                case Keys.Control|Keys.C: case Keys.Enter: Act(Tool.Copy);return true;
                case Keys.L: Act(Tool.Long);return true;
                case Keys.Shift|Keys.C: Act(Tool.OCR);return true;
            }
        }
        return base.ProcessCmdKey(ref msg,keys);
    }
    protected override void OnKeyUp(KeyEventArgs e){
        if(!locked && e.KeyCode==Keys.ShiftKey){rgb=!rgb;Invalidate();}
        base.OnKeyUp(e);
    }
    void PaintMarks(Graphics g){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var crop=stitched==null?region:new Rectangle(Point.Empty,stitched.Size);
        foreach(var m in marks)if(m!=editing && m.Kind!=Tool.Redact)m.Paint(g);
        if(draft!=null && draft.Kind!=Tool.Redact)draft.Paint(g);
        foreach(var m in marks)if(m.Kind==Tool.Redact)m.Pixelate(g,stitched??frame,crop);
        if(draft!=null && draft.Kind==Tool.Redact)draft.Pixelate(g,stitched??frame,crop);
    }
    Bitmap Render(){
        var result=BaseImage();
        using(var g=Graphics.FromImage(result))PaintMarks(g);
        Mark.ClipBitmap(result,Mark.Mask(marks));
        return result;
    }
    public Action<string> ToStudio;
    async void Act(Tool action){
        if(reading)return;
        try{
            switch(action){
                case Tool.More:expanded=!expanded;LayoutBar();note=null;break;
                case Tool.Studio:using(var img=Render())using(var s=new System.IO.MemoryStream()){img.Save(s,ImageFormat.Png);if(s.Length>64000000)throw new Exception("图片过大，请先另存");if(ToStudio!=null)ToStudio(Convert.ToBase64String(s.ToArray()));Close();return;}
                case Tool.Shape: case Tool.Redact: Options(action);return;
                case Tool.Move: case Tool.Box: case Tool.Arrow: case Tool.Text:
                    note=null;
                    tool=tool==action?Tool.Move:action;
                    break;
                case Tool.Color: color=(color+1)%palette.Length;break;
                case Tool.Undo: Restore(undo,redo);break;
                case Tool.Redo: Restore(redo,undo);break;
                case Tool.Pin:
                    if(editingPin)Changes=marks.ToArray();
                    else {CreatedPin=new Pin(BaseImage(),Absolute(region),marks.ToArray());CreatedPin.Show();}
                    Close();
                    return;
                case Tool.Cancel: Close();return;
                case Tool.Long:
                    if(stitched!=null)return;
                    if(region.Height<180){note="长图选区至少需要 180 像素高";break;}
                    if(marks.Count>0 && MessageBox.Show(this,global::Labels.Text("滚动将重新截取正文，当前标注会清除。继续吗？"),global::Labels.Text("HL · 长图"),MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                    ScrollArea=Absolute(region);
                    RequestScroll=true;
                    Close();
                    return;
                default:
                    using(var output=Render()){
                        if(action==Tool.OCR){
                            reading=true;
                            note="正在本地识别文字…";
                            Invalidate();
                            try{await Output.Read(this,output);}
                            finally{reading=false;note=null;}
                        }else if(action==Tool.Copy){
                            Output.Copy(output);
                            if(!editingPin){Close();return;}
                            note="已复制 · 点完成更新贴图";
                        }else if(action==Tool.Save && Output.Save(this,output)){
                            if(!editingPin){Close();return;}
                            note="已保存 · 点完成更新贴图";
                        }
                    }
                    break;
            }
        }catch(Exception ex){if(!IsDisposed)MessageBox.Show(this,ex.Message,global::Labels.Text("HL · 截图"));}
        if(!IsDisposed)Invalidate();
    }
    Bitmap BaseImage(){
        return stitched==null?frame.Clone(region,PixelFormat.Format32bppArgb):(Bitmap)stitched.Clone();
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            hover.Dispose();
            if(preview!=null)preview.Dispose();
            if(frame!=null)frame.Dispose();
        }
        base.Dispose(disposing);
    }
}


