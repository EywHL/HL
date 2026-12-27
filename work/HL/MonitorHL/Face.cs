using System;
using System.Windows;
using System.Windows.Media;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Input;

namespace HL {
class Face:FrameworkElement {
    internal static readonly ImageSource Mark=LoadMark();
    static ImageSource LoadMark(){
        using(var stream=typeof(Face).Assembly.GetManifestResourceStream("HL.Taiji.png")){
            var mark=System.Windows.Media.Imaging.BitmapFrame.Create(stream,
                System.Windows.Media.Imaging.BitmapCreateOptions.None,
                System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            mark.Freeze();
            return mark;
        }
    }
    public int Page,Tab,Transparency=32,ScaleIndex=0;
    public bool Gaming,Pin=true,Locked,NeedsPermission;
    public string Cpu="CPU",Gpu="GPU",FrameStatus="",Notice="",ThermalHint="正在采集…";
    public int Threads;
    public Point MouseAt=new Point(-10,-10);
    public static readonly int[] Ranges={1,10,30};
    public int Minutes=1;
    readonly List<Reading> history=new List<Reading>();
    readonly List<Reading> fpsHistory=new List<Reading>();
    public void ClearFrames(){fpsHistory.Clear();}
    public bool Replay {get{return R.Fps<0 && fpsHistory.Count>0;}}
    public Reading LatestFps {get{return Replay?fpsHistory[fpsHistory.Count-1]:R;}}
    DateTime RightEdge {get{return FramePlot?LatestFps.Time:R.Time;}}
    string RangeName {get{return Minutes+" 分钟";}}
    static void Append(List<Reading> samples,Reading next){
        var start=next.Time.AddMinutes(-30);
        if(samples.Count>0 && samples[samples.Count-1].Time>next.Time)samples.Clear();
        int n=0;
        while(n<samples.Count && samples[n].Time<start)n++;
        if(n>0)samples.RemoveRange(0,n);
        samples.Add(next);
    }
    public void Record(Reading next){
        R=next;
        Append(history,next);
        // Freeze the frame timeline at the most recent valid sample while idle.
        if(next.Fps>=0){if(fpsHistory.Count>0 && fpsHistory.Last().Game!=next.Game)fpsHistory.Clear();Append(fpsHistory,next);}
        InvalidateVisual();
    }
    public List<Reading> VisibleSamples(){
        DateTime start=RightEdge.AddMinutes(-Minutes);
        return (FramePlot?fpsHistory:history).Where(t=>t.Time>=start).ToList();
    }
    public static int RangeAt(Point p){
        for(int i=0;i<Ranges.Length;i++){
            if(new Rect(210+i*57,135,57,30).Contains(p))return Ranges[i];
        }
        return 0;
    }
    public Reading R=new Reading();
    public const double MiniWidth=298;
    public double W { get{return Page==0?MiniWidth:402;} }
    public double H { get{return Page==0?48:506;} }
    public static double[] Sizes={2d/3,.8,1,1.15};
    public static string[] Labels={"GPU","CPU","RAM","FPS"};
    public int Theme;
    public static readonly string[] ThemeNames={"极光","冰川","青竹","暮紫","玫瑰","琥珀"};
    static readonly string[][] Palettes={
        new[]{"#68E5C1","#90B6FF","#C0A3FA","#F2C081","#111621"},
        new[]{"#79B9FF","#97DDFF","#9AABFF","#D3EDFF","#0D192B"},
        new[]{"#60E7BA","#A4E6CC","#90DADB","#D2F5AF","#0D1E1C"},
        new[]{"#C3A6FF","#A3A4FA","#DEB2F0","#F2D7FF","#1A1528"},
        new[]{"#FFA2B8","#FFBBA7","#E6A8CE","#FFDDCF","#26161F"},
        new[]{"#FFBE72","#FFE0A2","#FB9984","#FFF0C8","#211A15"}
    };
    string[] accents {get{return Palettes[Theme];}}
    string Base {get{return accents[4];}}
    const string White="#F3F7FC",Muted="#AAB4C6",Dim="#919BAE",Line="#343E49";
    static readonly CultureInfo culture=CultureInfo.GetCultureInfo("zh-CN");
    static readonly Typeface normal=new Typeface("Segoe UI"),medium=new Typeface("Segoe UI Semibold"),han=new Typeface("Microsoft YaHei UI");
    static readonly Dictionary<string,Color> colors=new Dictionary<string,Color>();
    DrawingContext dc;
    public static Color ColorOf(string c){
        Color color;
        if(!colors.TryGetValue(c,out color)){color=(Color)ColorConverter.ConvertFromString(c);colors.Add(c,color);}
        return color;
    }
    static SolidColorBrush B(string color,double a=1){
        var c=ColorOf(color);c.A=(byte)Math.Round(255*Math.Min(1,Math.Max(0,a)));return new SolidColorBrush(c);
    }
    static Pen P(string color,double size=1,double alpha=1){
        return new Pen(B(color,alpha),size){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
    }
    static LinearGradientBrush Fade(string c,double top,double bottom){
        return new LinearGradientBrush(B(c,top).Color,B(c,bottom).Color,new Point(0,0),new Point(0,1));
    }
    void Box(double x,double y,double w,double h,double radius,Brush fill,Pen stroke=null){
        dc.DrawRoundedRectangle(fill,stroke,new Rect(x,y,w,h),radius,radius);
    }
    void Dot(double x,double y,double radius,string c,double alpha=1){
        dc.DrawEllipse(B(c,alpha),null,new Point(x,y),radius,radius);
    }
    void L(double x,double y,double X,double Y,string c,double width=1,double a=1){
        dc.DrawLine(P(c,width,a),new Point(x,y),new Point(X,Y));
    }
    void Text(string s,double x,double y,double size,string c,bool bold=false,int align=0,double max=0){
        if(string.IsNullOrEmpty(s))return;
        s=global::Labels.Text(s);
        var font=Page==0?MiniFont:s.Any(ch=>ch>0x2e00)?han:(bold?medium:normal);
        var t=new FormattedText(s,culture,global::Labels.RTL&&s.Any(ch=>ch>=0x600&&ch<=0x6ff)?FlowDirection.RightToLeft:FlowDirection.LeftToRight,font,size,B(c),VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if(max>0 && t.Width>max){t.MaxTextWidth=max;t.MaxLineCount=1;t.Trimming=TextTrimming.CharacterEllipsis;}
        Point start=new Point(x-t.Width*align*.5+(t.FlowDirection==FlowDirection.RightToLeft?t.Width:0),y-t.Height*.5);
        if(Page==0 && Transparency>40){
            t.SetForegroundBrush(B("#040912",.98));dc.DrawText(t,new Point(start.X,start.Y+1));
            if(Transparency>65)dc.DrawGeometry(null,P("#050B12",2.1,.62),t.BuildGeometry(start));
            t.SetForegroundBrush(B(c));
        }
        dc.DrawText(t,start);
    }
    public static string N(double v,int digits=0){return v<0||double.IsNaN(v)?"—":v.ToString("F"+digits,CultureInfo.InvariantCulture);}
    static string Speed(double b){
        if(b<0)return "—";
        double v=b;int i=0;
        while(v>=1024 && i<3){v/=1024;i++;}
        return N(v,v<100 && i>0?1:0)+" "+new[]{"B/s","KB/s","MB/s","GB/s"}[i];
    }
    bool Over(double x,double y,double w,double h){return new Rect(x,y,w,h).Contains(MouseAt);}
    public static readonly Rect Camera=new Rect(260,0,38,48),KeyArea=new Rect(21,341,360,40);
    public string Binding="Ctrl + Alt + S",KeyNote="";
    public bool Listening,Conflict;
    void CameraIcon(double x,double y,string color){
        Box(x-10,y-6,20,14,3,null,P(color,1.7));
        L(x-5,y-6,x-3,y-9,color,1.7);L(x-3,y-9,x+3,y-9,color,1.7);L(x+3,y-9,x+5,y-6,color,1.7);
        dc.DrawEllipse(null,P(color,1.6),new Point(x,y+1),3.5,3.5);
    }
    public string[] Fields={"FPS","CPU","GPU","RAM"},Inks={"#ffca79","#90b6ff","#68e5c1","#c0a3fa"};
    public Typeface MiniFont=medium;
    public string Key(int k){return Gaming && Fields[k]=="RAM"&&R.Watts>0?"W":Fields[k];}
    void Mini(){
        double opacity=Math.Max(.004,1-Transparency/100d);
        bool hover=Over(0,0,W,H);
        Box(.6,.6,W-1.2,H-1.2,14,B(Base,opacity),P(White,1,hover?.35:.14*opacity));
        if(hover)Box(1,1,W-2,H-2,14,B(accents[0],.07));
for(int k=0;k<4;k++){
 string id=Key(k),label=id,val="";
 switch(id){
 case "FPS":if(Replay)label="上次 FPS";val=N(LatestFps.Fps);break;
 case "CPU":val=N(R.Cpu)+"%";break;
 case "GPU":val=N(R.Gpu)+"%";break;
 case "RAM":val=N(R.Memory)+"%";break;
 case "GHz":val=N(R.Frequency,2);break;
 case "W":label="GPU W";val=N(R.Watts,1);break;
 case "TEMP":label="GPU °C";val=N(R.Temp);break;
 case "LOW":label="1% Low";val=N(R.Low);break;
 case "BAT":val=R.Battery<0?"—":R.Battery+"%";break;
 case "DOWN":case "UP":val=Speed(id=="DOWN"?R.Down:R.Up);break;
 case "GB":label="RAM GB";val=N(R.Used,1);break;
 default:dc.DrawImage(Mark,new Rect(25+61*k,11,26,26));continue;
 }
 double x=k==0?37:44+61*k;
 Text(label,x,12.5,label.Length>5?11:13,Inks[k],true,1,60);
 Text(val.StartsWith("—")?"—":val,x,32,val.Length>5?12:18,Inks[k],true,1,59);
}
L(74,10,74,38,White,1,.2);

        bool active=hover && Camera.Contains(MouseAt);
        L(258,11,258,37,White,1,.20);
        if(active)Box(262,7,32,34,10,B(accents[0],.18));
        if(Transparency>40)CameraIcon(278,25,"#050B12");
        CameraIcon(278,24,active?White:accents[0]);
    }
    void Header(){
        dc.DrawImage(Mark,new Rect(22,17,26,26));
        Text("HL",56,28,21,White,true);
        Dot(99,30,6,accents[0],.09);Dot(99,30,2.6,accents[0]);
        Text(Page==1?"实时监测":Page==2?"偏好设置":"主题颜色",111,30,12,Muted);
        Box(222,15,75,30,10,B(accents[0],Page==3 || Over(222,12,77,36)?.17:.065),P(accents[0],1,.15));
        for(int i=0;i<3;i++)dc.DrawEllipse(B(accents[i]),P(Base,1),new Point(236+6*i,30),4.8,4.8);
        Text("主题",272,29,12,Page==3?accents[0]:White,false,1);
        if(Over(303,10,40,38))Box(306,13,34,34,10,B(White,.08));
        if(Over(350,10,40,38))Box(352,13,34,34,10,B(White,.08));
        for(int i=0;i<2;i++){
            double y=26+8*i;
            L(315,y,331,y,Page==2?accents[0]:Muted,1.5);
            dc.DrawEllipse(B(Base),P(Page==2?accents[0]:Muted,1.5),new Point(320+i*6,y),2.5,2.5);
        }
        L(363,28,369,34,White,1.6);L(369,34,375,28,White,1.6);
    }
    void Tabs(){
        Box(20,59,362,64,14,B("#05070C",.5),P(White,1,.05));
        for(int i=0;i<4;i++){
            double x=24+88.5*(i<2?1-i:i);bool active=Tab==i;
            if(active || Over(x,63,88.5,56))Box(x,63,88.5,56,11,B(active?accents[i]:White,active?.115:.046),active?P(accents[i],1,.20):null);
            Text(i==3&&Replay?"上次 FPS":Labels[i],x+44,77,11,active?accents[i]:Muted,true,1);
            double v=i==3?LatestFps.Fps:R.Metric(i);
            Text(N(v)+(v>=0 && i!=3?"%":""),x+44,100,20,active?accents[i]:White,true,1);
        }
    }
    void DrawRange(string color){
        Box(210,136,171,28,8,B("#030711",.44),P(White,1,.06));
        for(int i=0;i<Ranges.Length;i++){
            int minutes=Ranges[i];
            double x=210+i*57;
            bool selected=Minutes==minutes;
            if(selected || RangeAt(MouseAt)==minutes)
                Box(x+2,138,53,24,6,B(selected?color:White,selected?.16:.07));
            Text(minutes+" 分",x+28.5,150,11.5,selected?color:Muted,false,1);
        }
    }
    static bool IsBreak(Reading a,Reading b,int tab){
        return (b.Time-a.Time).TotalSeconds>2.75 || (tab==3 && a.Game!=b.Game);
    }
    void Series(List<Point> points,int start,int end,double baseline,string color){
        if(start==end){
            Dot(points[start].X,points[start].Y,1.8,color);return;
        }
        foreach(bool fill in new[]{true,false}){
            var geometry=new StreamGeometry();
            using(var path=geometry.Open()){
                path.BeginFigure(points[start],fill,fill);
                for(int i=start+1;i<=end;i++){
                    var a=points[i-1];var b=points[i];
                    if(Minutes==1 && Tab!=3){
                        double mid=(a.X+b.X)/2;
                        path.BezierTo(new Point(mid,a.Y),new Point(mid,b.Y),b,true,true);
                    }else path.LineTo(b,true,true);
                }
                if(fill){
                    path.LineTo(new Point(points[end].X,baseline),false,false);
                    path.LineTo(new Point(points[start].X,baseline),false,false);
                }
            }
            geometry.Freeze();
            dc.DrawGeometry(fill?Fade(color,.24,0):null,fill?null:P(color,Minutes==1?1.8:1.2),geometry);
        }
    }
    public int Selected=-1;
    bool FramePlot{get{return Tab==3 && Selected<4;}}
    static readonly string[,] Names={
        {"核心温度","核心频率","显卡功耗","专用显存"},
        {"CPU 温度","估算频率","磁盘读取","磁盘写入"},
        {"已用内存","可用内存","可用总量","峰值用量"},
        {"帧率","1% Low","平均帧间隔","平均帧率"}};
    static readonly string[,] Units={{"°C","MHz","W","GB"},{"°C","GHz","速率","速率"},{"GB","GB","GB","GB"},{"FPS","FPS","ms","FPS"}};
    public static Rect Hit(int i){
        if(i>=4)return new Rect(18+(i-4)*111,467,110,31);
        return new Rect(i%2==0?16:202,310+i/2*61,i%2==0?172:180,56);
    }
    public bool Choose(Point p){
        for(int i=0;i<6;i++)if(Hit(i).Contains(p)){
            Selected=Selected==i?-1:i;InvalidateVisual();return true;
        }
        return false;
    }
    double Value(Reading r){
        if(Selected<0)return r.Metric(Tab);
        if(Selected>=4)return Selected==4?r.Down:r.Up;
        switch(Tab){
            case 0:return Selected==0?r.Temp:Selected==1?r.Clock:Selected==2?r.Watts:r.Vram;
            case 1:return Selected==0?(r.CpuTemp>0?r.CpuTemp:r.Cpu):Selected==1?r.Frequency:Selected==2?r.Read:r.Write;
            case 2:return r.Total<=0?-1:Selected==0 || Selected==3?r.Used:Selected==1?r.Total-r.Used:r.Total;
            default:return Selected==1?r.Low:Selected==2?r.FrameTime:r.Fps;
        }
    }
    public List<double> Trace(List<Reading> samples){
        var result=new List<double>(samples.Count);
        double peak=-1,sum=0;int count=0;
        foreach(var r in samples){
            double value=Value(r);
            if(value>=0 && Selected==3){
                if(Tab==2)value=peak=Math.Max(peak,value);
                if(Tab==3){sum+=value;value=sum/++count;}
            }
            result.Add(value);
        }
        return result;
    }
    void Plot(List<Reading> samples){
        var values=new List<Reading>();var nums=new List<double>();
        var line=Trace(samples);
        for(int j=0;j<samples.Count;j++)if(line[j]>=0 && !double.IsInfinity(line[j])){values.Add(samples[j]);nums.Add(line[j]);}
        string unit=Tab==1&&Selected==0&&R.CpuTemp<0?"%":Selected<0?(Tab==3?"FPS":"%"):Selected>=4?"速率":Units[Tab,Selected];
        double peak=nums.Count==0?0:nums.Max();
        double scale=1;
        if(unit=="速率"){
            int level=0;
            while(peak/scale>=1024 && level<3){level++;scale*=1024;}
            unit=new[]{"B/s","KB/s","MB/s","GB/s"}[level];
        }
        peak/=scale;
        string label=Selected<0?"":Selected==4?"网络下载":Selected==5?"网络上传":Tab==1&&Selected==0&&R.CpuTemp<0?"CPU 占用":Names[Tab,Selected];

        const double x=23,y=180,w=317,h=98;
        string c=accents[Tab];
        string game=LatestFps.Game;
        if(Tab==3 && values.Any(t=>t.Game!=game))game="帧率历史";
        string[] title={Gpu,Cpu,"物理内存",string.IsNullOrEmpty(game)?"游戏帧率":game};
        Text(Selected<0?title[Tab]:label+"  ·  "+unit,22,150,14.5,White,true,0,181);
        if(Selected<0 && Tab<2)Text("使用率",22,166,10.5,Muted);
        if(Selected<0 && Tab==2)Text("内存占用率",22,166,10.5,Muted);
        if(Selected==3 && (Tab==2 || Tab==3))Text("从区间起点累计",22,166,10,Muted);
        DrawRange(c);
        if(FramePlot && samples.Count==0){
            Text(FrameStatus,201,224,13,Muted,false,1,350);
            return;
        }
        double ceiling=100;
        if(unit!="%"){
            double step=peak<=1?.2:peak<=10?1:peak<=30?2:peak<=100?10:peak<=240?20:peak<=1000?100:500;
            ceiling=Math.Max(step,Math.Ceiling(peak/step)*step);
        }
        for(int i=0;i<3;i++){
            double yy=y+i*h/2;
            var p=P(White,1,.105);p.DashStyle=new DashStyle(new double[]{2,4},0);
            dc.DrawLine(p,new Point(x,yy),new Point(x+w,yy));
            Text((ceiling*(2-i)*.5).ToString("0.##",CultureInfo.InvariantCulture)+(unit=="%"?"%":""),381,yy,10.5,Dim,false,2);
        }
        var end=RightEdge;
        var points=new List<Point>(values.Count);
        foreach(var r in values){
            double elapsed=(end-r.Time).TotalSeconds;
            points.Add(new Point(x+w-elapsed*w/(60*Minutes),y+h-h*nums[points.Count]/scale/ceiling));
        }
        if(points.Count>0){
            int start=0;
            for(int i=1;i<=values.Count;i++){
                if(i==values.Count || IsBreak(values[i-1],values[i],FramePlot?3:0)){
                    Series(points,start,i-1,y+h,c);start=i;
                }
            }
            int index=points.Count-1;
            if(Over(x,y,w,h)){
                for(int i=0;i<points.Count;i++)
                    if(Math.Abs(points[i].X-MouseAt.X)<Math.Abs(points[index].X-MouseAt.X))index=i;
                double xx=points[index].X;
                L(xx,y,xx,y+h,c,1,.45);
                bool fps=FramePlot;
                double width=fps?225:158;
                double left=Math.Max(22,Math.Min(345-width,xx-width/2));
                double top=points[index].Y<219?247:174;
                Box(left,top,width,24,6,B("#263041"),P(c,1,.44));
                Reading value=values[index];
                Text(value.Time.ToString("HH:mm:ss"),left+8,top+12,11,White,true);
                if(fps)Text(value.Game,left+61,top+12,10.5,Muted,false,0,73);
                Text((nums[index]/scale).ToString("0.##",CultureInfo.InvariantCulture)+(unit=="%"?"%":" "+unit),left+width-8,top+12,11,c,true,2);
            }
            var pt=points[index];Dot(pt.X,pt.Y,7,c,.16);Dot(pt.X,pt.Y,3.4,c);
        }else Text("正在收集有效样本",185,227,12,Muted,false,1,303);
        string format=Minutes==1?"HH:mm:ss":"HH:mm";
        Text(end.AddMinutes(-Minutes).ToString(format),22,295,10.5,Dim);
        Text(end.AddMinutes(-Minutes*.5).ToString(format),181,295,10.5,Dim,false,1);
        Text(FramePlot && Replay?end.ToString(format):"现在",340,295,10.5,Dim,false,2);
    }
    void Highlight(int n){
        var r=Hit(n);bool active=Selected==n;
        if(active || r.Contains(MouseAt)){
            string c=accents[Tab];
            Box(r.X,r.Y,r.Width,r.Height,9,B(c,active?.115:.06),active?P(c,1,.26):null);
        }
    }
    void Item(int n,string key,string value,string unit="",string color=White){
        double x=23+(n%2)*187,y=326+(n/2)*61;
        if(value=="—")return;Highlight(n);Text(key,x,y,11.5,Selected==n?accents[Tab]:Muted);
        Text(value+(value=="—" || unit==""?"":"  "+unit),x,y+23,18,Selected==n?accents[Tab]:color,true,0,166);
    }
    void Stats(List<Reading> visible){
        L(22,368,380,368,White,1,.065);L(193,319,193,425,White,1,.065);
        if(Selected>=4)visible=(Tab==3?fpsHistory:history).Where(r=>r.Time>=(Tab==3?LatestFps:R).Time.AddMinutes(-Minutes)).ToList();
        string status="";
        if(Tab==0){
            Item(0,"核心温度",N(R.Temp),"°C");Item(1,"核心频率",N(R.Clock),"MHz");
            Item(2,R.Limit>0?"功耗 / 当前上限":"显卡功耗",N(R.Watts,1)+(R.Limit>0?" / "+N(R.Limit):""),"W");
            Item(3,"专用显存",R.Vram<0?"—":N(R.Vram,1)+" / "+N(R.Vtotal,1),"GB");
            status=R.LimitReason;
            if(R.Limit>0 && R.Watts>=0)status+="   ·   功耗占比 "+N(100*R.Watts/R.Limit)+"%";
        }else if(Tab==1){
            if(R.CpuTemp<0)Item(0,"CPU 占用",N(R.Cpu),"%");else Item(0,"CPU 温度",N(R.CpuTemp),"°C");
            Item(1,"估算频率  ·  "+Threads+" 线程",N(R.Frequency,2),"GHz");
            Item(2,"磁盘读取",Speed(R.Read));Item(3,"磁盘写入",Speed(R.Write));
            status="CPU 峰值   "+N(visible.Select(t=>t.Cpu).DefaultIfEmpty(-1).Max())+"%   ·   最近 "+RangeName;
            double peak=visible.Select(t=>t.CpuTemp).DefaultIfEmpty(-1).Max();
            if(peak>=0)status+="   ·   最高温度 "+N(peak)+" °C";
        }else if(Tab==2){
            Item(0,"已用内存",N(R.Used,1),"GB");Item(1,"可用内存",N(R.Total-R.Used,1),"GB");
            Item(2,"可用总量",N(R.Total,1),"GB");Item(3,"峰值用量",N(visible.Select(t=>t.Used).DefaultIfEmpty(0).Max(),1),"GB");
            status=R.Memory>90?"内存占用较高":"最近 "+RangeName+"   ·   物理内存";
        }else{
            Reading last=LatestFps;
            Item(0,Replay?"最后帧率":"实时帧率",N(last.Fps),"FPS");
            Item(1,"1% Low  ·  10 秒",N(last.Low),"FPS");
            Item(2,"平均帧间隔",N(last.FrameTime,2),"ms");
            Item(3,"平均帧率  ·  "+RangeName,N(visible.Select(t=>t.Fps).DefaultIfEmpty(-1).Average()),"FPS");
            status=FrameStatus;
            if(visible.Count>0){
                var low=visible.Min(t=>t.Fps);var high=visible.Max(t=>t.Fps);
                status=(Replay?"记录截至 "+last.Time.ToString("HH:mm:ss"):"最近 "+RangeName)
                    +"   ·   最低 "+N(low)+"   最高 "+N(high)+" FPS";
            }
        }
        bool alert=Tab==0 && (R.LimitReason.Contains("限制") && R.LimitReason!="未触发限制" || R.LimitReason.Contains("降频")) || Tab==2&&R.Memory>90;
        string tone=alert?"#FFC488":accents[Tab];
        Box(21,434,360,28,8,B(tone,.074));Dot(35,448,2.6,tone);
        Text(status,46,448,11.5,tone,false,0,332);
    }
    void Footer(){
        Highlight(4);Highlight(5);
        Text("↓",22,482,15,accents[0],true);Text(Speed(R.Down),39,482,12.5,Muted,true);
        Text("↑",133,482,15,accents[1],true);Text(Speed(R.Up),150,482,12.5,Muted,true);
        Text((R.Plug?"已接电源":"电池供电")+(R.Battery>=0?"   "+R.Battery+"%":""),379,482,11.5,Muted,false,2);
    }
    void Switch(double y,string title,bool on){
        Text(title,23,y,13.5,White);Box(341,y-10,39,20,10,B(on?accents[0]:"#384152"));
        Dot(on?370:351,y,7.25,on?"#12201E":White);
    }
    public uint Modifiers;
    public static readonly string KeyGrid="1234567890QWERTYUIOPASDFGHJKL ZXCVBNM";
    public static Rect ModifierArea(int index){return new Rect(22+index*122,130,114,32);}
    public static Rect GridArea(int index){
        if(index<36){
            int row=index<10?0:index<20?1:index<29?2:3;
            int col=index-(row==0?0:row==1?10:row==2?20:29);
            return new Rect(22+col*36+(row==2?18:row==3?54:0),181+row*39,33,33);
        }
        return new Rect(22+(index-36)%6*60,350+(index-36)/6*38,57,32);
    }
    public static uint GridKey(int i){return i<36?KeyGrid[i>=29?i+1:i]:i<47?(uint)(112+i-36):44u;}
    void KeyButton(Rect r,string title,bool selected){
        bool over=r.Contains(MouseAt);
        Box(r.X,r.Y,r.Width,r.Height,8,B(selected?accents[0]:White,selected?.19:over?.14:.06),
            selected||over?P(accents[0],1,.5):null);
        Text(title,r.X+r.Width/2,r.Y+r.Height/2,13,selected?accents[0]:White,true,1);
    }
    void KeyPicker(){
        Text("截图快捷键",22,77,15,White);
        Text(Binding,380,77,14,accents[0],true,2);
        Text("直接按下新快捷键，或先选修饰键再点字母或数字",22,104,12,Muted);
        for(int j=0;j<3;j++)KeyButton(ModifierArea(j),new[]{"Ctrl","Alt","Shift"}[j],(Modifiers & new[]{2,1,4}[j])!=0);
        for(int i=0;i<48;i++)KeyButton(GridArea(i),i<36?((char)GridKey(i)).ToString():i==47?"PrtSc":"F"+(i-35),false);
        Text(KeyNote,201,441,12,Conflict?"#FFC488":Muted,false,1,355);
        KeyButton(new Rect(22,464,358,29),"取消   ·   Esc",false);
    }
    void Settings(){
        if(Listening){KeyPicker();return;}
        Text("小窗背景透明度",23,84,14,White);
        Text(Transparency+"%",379,84,16,accents[0],true,2);
        double stop=27+346*Transparency/100d;
        L(27,118,373,118,Line,5);L(27,118,stop,118,accents[0],5);
        Dot(stop,118,13,accents[0],.16);Dot(stop,118,7,White);
        Text("不透明",23,142,11,Dim);Text("仅保留数字与图标",379,142,11,Dim,false,2);
        Text("小窗大小",23,180,13,White);
        for(int i=0;i<4;i++){
            double x=134+i*62;
            Box(x,164,57,31,8,B(i==ScaleIndex?accents[0]:White,i==ScaleIndex?.15:.06));
            Text(Math.Round(Sizes[i]*100)+"%",x+28.5,179,12,i==ScaleIndex?accents[0]:Muted,true,1);
        }
        L(22,212,380,212,White,1,.085);
        Switch(235,"游戏小窗",Gaming);Switch(273,"始终置顶",Pin);Switch(311,"锁定位置",Locked);
        L(22,333,380,333,White,1,.085);
        Text("截图快捷键",23,360,13.5,White);
        bool over=KeyArea.Contains(MouseAt);
        var tone=Conflict?"#FFC488":accents[0];
        Box(163,344,217,32,9,B(tone,Listening || over?.18:.085),P(tone,1,Listening?.8:.24));
        Text(Listening?"请按下组合键":Binding,271,360,13,tone,true,1,204);
        Text(KeyNote!=""?KeyNote:Listening?"按 Esc 取消":"点击组合键即可修改",23,385,11.5,Conflict?"#FFC488":Muted,false,0,354);
        Box(22,399,358,52,12,new LinearGradientBrush(ColorOf("#49657B"),ColorOf("#92889F"),15));
        dc.PushClip(new RectangleGeometry(new Rect(22,399,358,52),12,12));
        dc.DrawEllipse(B("#B3D7D2",.26),null,new Point(281,468),119,59);
        dc.Pop();
        int original=Page;Page=0;
        double scale=Math.Min(Sizes[ScaleIndex],286/W);
        dc.PushTransform(new TranslateTransform((402-W*scale)/2,425-24*scale));
        dc.PushTransform(new ScaleTransform(scale,scale));
        Mini();dc.Pop();dc.Pop();Page=original;

        Box(22,464,358,29,9,B(accents[0],.11));
        Text("返回监测面板",201,478,12,accents[0],false,1);
    }
    public static Rect Swatch(int i){
        return new Rect(22+i%2*184,100+i/2*86,174,76);
    }
    void Themes(){
        Text("选择配色",23,76,14,White);
        Text("应用到小窗和面板",379,76,11.5,Muted,false,2);
        for(int i=0;i<Palettes.Length;i++){
            Rect rect=Swatch(i);
            string[] tones=Palettes[i];
            bool active=Theme==i;
            double x=rect.X,y=rect.Y;
            Box(x,y,rect.Width,rect.Height,13,B(tones[4]),P(active?tones[0]:White,active?1.6:1,active?1:rect.Contains(MouseAt)?.42:.14));
            Text(ThemeNames[i],x+15,y+21,13.5,White);
            if(active){
                Dot(x+152,y+21,8,tones[0]);
                L(x+148,y+21,x+151,y+24,tones[4],1.7);
                L(x+151,y+24,x+156,y+18,tones[4],1.7);
            }
            for(int j=0;j<4;j++)Box(x+15+j*37,y+43,33,17,5,B(tones[j]));
        }
        Text("小窗预览",23,374,12,Muted);
        Text(ThemeNames[Theme],379,374,12,accents[0],false,2);
        Box(22,391,358,58,12,B("#090D14",.56));
        int original=Page;Page=0;
        double scale=Math.Min(Sizes[ScaleIndex],335/W);
        dc.PushTransform(new TranslateTransform((402-W*scale)/2,420-24*scale));
        dc.PushTransform(new ScaleTransform(scale,scale));
        Mini();dc.Pop();dc.Pop();Page=original;
        Box(22,464,358,29,9,B(accents[0],.11));
        Text("返回监测面板",201,478,12,accents[0],false,1);
    }
    protected override void OnRender(DrawingContext context){
        dc=context;
        if(Page==0){Mini();return;}
        Box(.6,.6,W-1.2,H-1.2,21,B(Base,.986),P(White,1,.16));
        Box(1,1,W-2,H-2,21,Fade(accents[1],.065,0));
        Header();
        if(Page==2)Settings();else if(Page==3)Themes();else{var range=VisibleSamples();Tabs();Plot(range);Stats(range);Footer();}
    }
}
}

