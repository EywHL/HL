using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Reflection;


enum Mode { Region, Scroll, Text }

static class Output {
    public static Action<string> OnSaved;
    public static bool Save(Form owner,Bitmap image){
        using(var dlg=new SaveFileDialog{Filter=global::Labels.Text("PNG 图片|*.png"),FileName="HL-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png"}){
            if(dlg.ShowDialog(owner)!=DialogResult.OK)return false;
            image.Save(dlg.FileName,ImageFormat.Png);if(OnSaved!=null)OnSaved(dlg.FileName);
            return true;
        }
    }
    public static void Copy(Bitmap image){
        using(var png=new System.IO.MemoryStream()){
            image.Save(png,ImageFormat.Png);
            png.Position=0;
            var data=new DataObject();
            data.SetImage(image);
            data.SetData("PNG",false,png);
            Clipboard.SetDataObject(data,true,8,55);
        }
    }

    public static async Task Read(Form owner,Bitmap image){
        var result=await OCR.Analyze(image);var text=result.Smart;
        if(owner.IsDisposed)return;
        if(text.Length==0){ MessageBox.Show(owner,global::Labels.Text("没有识别到文字，请尝试更清晰的区域。"),global::Labels.Text("HL · 取字"));return; }
        using(var dialog=new Form()){
            if(global::Labels.RTL){dialog.RightToLeft=RightToLeft.Yes;dialog.RightToLeftLayout=true;}dialog.Text=global::Labels.Text("HL · 识别文字");
            dialog.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            dialog.BackColor=Color.FromArgb(245,247,248);
            dialog.Font=new Font("Microsoft YaHei UI",11);
            float scale;using(var g=dialog.CreateGraphics())scale=Math.Max(1,g.DpiX/96f);
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            dialog.AutoScaleMode=AutoScaleMode.None;
            dialog.StartPosition=FormStartPosition.Manual;
            dialog.ClientSize=new Size(Math.Min(area.Width-42,(int)(700*scale)),Math.Min(area.Height-88,(int)(415*scale)));
            dialog.Location=new Point(area.Left+(area.Width-dialog.Width)/2,area.Top+(area.Height-dialog.Height)/2);
            dialog.Padding=new Padding(18);
            dialog.MinimumSize=new Size(365,240);
            dialog.TopMost=true;
            dialog.ShowInTaskbar=false;
            var words=new TextBox{Multiline=true,Text=text,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,AcceptsReturn=true};
            var copy=new Button{Text=global::Labels.Text("复制文字"),BackColor=Color.FromArgb(27,98,78),ForeColor=Color.White,FlatStyle=FlatStyle.Flat,AutoSize=true,Padding=new Padding(14,4,14,4)};
            var back=new Button{Text=global::Labels.Text("返回图片"),AutoSize=true,FlatStyle=FlatStyle.Flat,Padding=new Padding(14,4,14,4)};
            var actions=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(0,10,0,0)};
            var mode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=(int)(160*scale),Margin=new Padding(5,10,12,0)};
            mode.Items.AddRange(new[]{global::Labels.Text("智能空格"),global::Labels.Text("保留长间距"),global::Labels.Text("系统原文")});mode.SelectedIndex=0;
            string[] choices={result.Smart,result.Layout,result.Original};int previous=0;
            mode.SelectedIndexChanged+=(s,e)=>{choices[previous]=words.Text;previous=mode.SelectedIndex;words.Text=choices[previous];};
            actions.Controls.AddRange(new Control[]{copy,back,mode});
            dialog.Controls.Add(words);
            dialog.Controls.Add(actions);
            copy.Click+=(s,e)=>{ if(words.TextLength>0){Clipboard.SetText(words.Text);copy.Text=global::Labels.Text("已复制");} };
            words.TextChanged+=(s,e)=>copy.Text=global::Labels.Text("复制文字");
            back.DialogResult=DialogResult.Cancel;
            dialog.CancelButton=back;
            dialog.Shown+=(s,e)=>words.Select(0,0);
            dialog.ShowDialog(owner);
        }
    }
}

sealed partial class Pin : Form {
    readonly Bitmap original;
    Mark[] marks;
    Bitmap image;
    Point offset;
    double zoom;
    public Pin(Bitmap source,Rectangle location,Mark[] annotations){
        original=source;
        marks=annotations;
        Text=global::Labels.Text("HL · 贴图");
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        TopMost=true;
        ShowInTaskbar=false;
        DoubleBuffered=true;
        BackgroundImageLayout=ImageLayout.Stretch;
        Bounds=location;
        RefreshImage();
        SizeChanged+=(s,e)=>ApplyOutline();
        zoom=(double)Width/image.Width;
        Cursor=Cursors.SizeAll;
        var menu=new ContextMenuStrip();
        menu.Items.Add(global::Labels.Text("编辑标注    Ctrl + E"),null,(s,e)=>Edit());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(global::Labels.Text("复制图片"),null,(s,e)=>Output.Copy(image));
        menu.Items.Add(global::Labels.Text("保存 PNG"),null,(s,e)=>Output.Save(this,image));
        menu.Items.Add(global::Labels.Text("关闭贴图"),null,(s,e)=>Close());
        ContextMenuStrip=menu;
        MouseDown+=(s,e)=>{offset=e.Location;Focus();};
        MouseMove+=(s,e)=>{if(e.Button==MouseButtons.Left) Location=Point.Subtract(Cursor.Position,new Size(offset));};
        MouseWheel+=(s,e)=>{
            double next=Math.Max(0.01,Math.Min(6,zoom*(e.Delta>0?1.12:1/1.12)));
            if(image.Width*next>16000 || image.Height*next>16000)return;
            Bounds=new Rectangle(Left+(int)(e.X*(1-next/zoom)),Top+(int)(e.Y*(1-next/zoom)),
                Math.Max(1,(int)(image.Width*next)),Math.Max(1,(int)(image.Height*next)));
            zoom=next;
        };
        MouseDoubleClick+=(s,e)=>{if(e.Button==MouseButtons.Left)BeginInvoke(new Action(Edit));};
        KeyDown+=(s,e)=>{
            if(e.KeyCode==Keys.Escape) Close();
            if(e.Control && e.KeyCode==Keys.E)Edit();
            if(e.Control && e.KeyCode==Keys.C)Output.Copy(image);
            if(e.Control && e.KeyCode==Keys.S)Output.Save(this,image);
        };
        FormClosed+=(s,e)=>{menu.Dispose();image.Dispose();original.Dispose();};
    }
    void RefreshImage(){
        var result=(Bitmap)original.Clone();
        using(var g=Graphics.FromImage(result)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            foreach(var mark in marks)if(mark.Kind!=Tool.Redact)mark.Paint(g);
            foreach(var mark in marks)if(mark.Kind==Tool.Redact)mark.Pixelate(g,original,new Rectangle(Point.Empty,original.Size));
        }
        Mark.ClipBitmap(result,Array.Find(marks,m=>m.Kind==Tool.Shape));
        ApplyOutline();
        BackgroundImage=result;
        if(image!=null)image.Dispose();
        image=result;
    }
    void ApplyOutline(){
        var mask=Array.Find(marks,m=>m.Kind==Tool.Shape);
        if(mask==null){Region=null;return;}
        using(var path=mask.PathFor(ClientRectangle))Region=new Region(path);
    }
    void Edit(){
        if(IsDisposed || !Visible)return;
        Hide();
        try{
            using(var editor=new Overlay(Mode.Region,original,"拖动文字调整位置 · 双击改字 · 完成后更新贴图",marks)){
                editor.ShowDialog();
                if(editor.Changes==null)return;
                marks=editor.Changes;
                RefreshImage();
            }
        }finally{
            if(!IsDisposed)Show();
        }
    }
}

