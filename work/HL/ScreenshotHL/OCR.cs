using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

static class OCR {
 public class Result{
  public string Smart,Original,Layout;
 }
 public class Word {
  public double X,Y,W,H;
  public string Text;
  public Word(string text,double x,double y,double width,double height){Text=text;X=x;Y=y;W=width;H=height;}
 }
 static async Task<T> Complete<T>(Windows.Foundation.IAsyncOperation<T> op){
  try{while(op.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(10);return op.GetResults();}finally{op.Close();}
 }
 static bool East(char c){return c>=0x2e80&&c<=0x9fff||c>=0xf900&&c<=0xfaff||c>=0xff00&&c<=0xffef||c>=0xac00&&c<=0xd7af;}
 static bool Ideograph(Word w){return w.Text.Length==1&&East(w.Text[0])&&char.IsLetter(w.Text[0]);}
 static Word[] Boxes(OcrLine line){
  return line.Words.Select(w=>new Word(w.Text,w.BoundingRect.X,w.BoundingRect.Y,w.BoundingRect.Width,w.BoundingRect.Height)).ToArray();
 }
 // A pair of adjacent, narrow components occupying one full glyph cell can
 // be a single character. Only accept a second reading at the same location.
 static bool SplitPair(Word a,Word b){
  if(!Ideograph(a)||!Ideograph(b))return false;
  double h=Math.Max(a.H,b.H),span=b.X+b.W-a.X;
  return h>=32&&a.W<.73*h&&b.W<.73*h&&b.X>a.X&&span>.70*h&&span<1.15*h&&Math.Abs(a.Y-b.Y)<.25*h;
 }
 static Word[] Reconcile(Word[] words,List<Word> second){
  var clean=new List<Word>();
  for(int i=0;i<words.Length;i++){
   Word a=words[i];
   if(i+1<words.Length&&SplitPair(a,words[i+1])){
    Word b=words[i+1];
    var match=second.FirstOrDefault(w=>Math.Abs(w.X-a.X)<a.H*.16&&Math.Abs(w.Y-a.Y)<a.H*.19&&
     Math.Abs(w.X+w.W-b.X-b.W)<a.H*.16&&Math.Abs(w.H-a.H)<a.H*.3);
    if(match!=null){clean.Add(match);i++;continue;}
   }
   clean.Add(a);
  }
  return clean.ToArray();
 }
 static bool Punct(char c){return char.IsPunctuation(c)||char.IsSymbol(c);}
 internal static string JoinLine(Word[] words,bool layout){
  if(words.Length==0)return "";
  var heights=words.Where(w=>w.Text.Any(char.IsLetterOrDigit)).Select(w=>w.H).OrderBy(h=>h).ToArray();
  double em=heights.Length>0?Math.Max(1,heights[(heights.Length-1)/2]):Math.Max(1,words[0].H);
  var b=new StringBuilder();Word prev=null;
  foreach(var w in words){
   string s=w.Text.Trim();if(s.Length==0)continue;
   if(prev!=null){
    double gap=(w.X-prev.X-prev.W)/em;
    char a=b[b.Length-1],c=s[0];
    bool asian=East(a)||East(c),punct=Punct(a)||Punct(c);
    // A narrow digit has extra side bearings in proportional fonts.
    bool digit=char.IsDigit(a)&&char.IsDigit(c);
    if(!asian&&!punct){
     if(a=='1'||a=='I')gap-=.15;
     if(c=='1'||c=='I')gap-=.13;
    }
    double threshold=asian?.25:digit?.25:char.IsUpper(a)&&char.IsUpper(c)?.275:.19;
    if(Ideograph(prev)&&Ideograph(w))gap-=.45*(Math.Max(0,.90-prev.W/em)+Math.Max(0,.90-w.W/em));
    if(punct){
     threshold=asian?.56:.29;
     if(prev.Text.Length==1&&"。，；：？！、".IndexOf(a)>=0&&East(c)){
      gap-=Math.Max(0,.965-prev.W/em);threshold=.25;
     }
     if(!East(c)&&",;:!?".IndexOf(a)>=0&&char.IsLetter(c))threshold=.18;
     if(!East(a)&&".,;:!?)]}%".IndexOf(c)>=0)threshold=.48;
     if("（【“《(".IndexOf(a)>=0||"，。；：？！、）》】”".IndexOf(c)>=0)threshold=.75;
    }
    if(gap>=threshold){
     int n=Math.Max(1,Math.Min(layout?48:8,(int)Math.Round((gap-(asian?.05:.105))/(asian?.305:.37))));
     b.Append(' ',n);
    }
   }
   b.Append(s);prev=w;
  }
  return b.ToString();
 }
 static Bitmap Prepare(Bitmap source,int top,int height,double scale,int pad,bool dark){
  int width=Math.Max(1,(int)Math.Round(source.Width*scale)),h=Math.Max(1,(int)Math.Round(height*scale));
  var tile=new Bitmap(width+2*pad,h+2*pad,PixelFormat.Format32bppArgb);
  using(var g=Graphics.FromImage(tile))using(var attr=new ImageAttributes()){
   g.Clear(Color.White);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
   attr.SetWrapMode(WrapMode.TileFlipXY);
   if(dark)attr.SetColorMatrix(new ColorMatrix(new[]{new float[]{-1,0,0,0,0},new float[]{0,-1,0,0,0},new float[]{0,0,-1,0,0},new float[]{0,0,0,1,0},new float[]{1,1,1,0,1}}));
   g.DrawImage(source,new Rectangle(pad,pad,width,h),0,top,source.Width,height,GraphicsUnit.Pixel,attr);
  }
  return tile;
 }
 static async Task<OcrResult> Read(OcrEngine engine,Bitmap tile){
  using(var memory=new MemoryStream())using(var stream=new InMemoryRandomAccessStream()){
   tile.Save(memory,ImageFormat.Png);
   using(var writer=new DataWriter(stream)){writer.WriteBytes(memory.ToArray());await Complete<uint>(writer.StoreAsync());writer.DetachStream();}
   stream.Seek(0);
   var decoder=await Complete(BitmapDecoder.CreateAsync(stream));
   using(var pixels=await Complete(decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore)))return await Complete(engine.RecognizeAsync(pixels));
  }
 }
 public static async Task<string> Recognize(Bitmap bmp){return (await Analyze(bmp)).Smart;}
 public static async Task<Result> Analyze(Bitmap bmp){
  var langs=OcrEngine.AvailableRecognizerLanguages;
  var lang=langs.FirstOrDefault(x=>x.LanguageTag.StartsWith("zh"))??langs.FirstOrDefault();
  if(lang==null)throw new Exception("请在 Windows 语言设置中安装中文或英文 OCR 语言组件。");
  var engine=OcrEngine.TryCreateFromLanguage(lang);
  if(engine==null)throw new Exception("当前识别语言不可用");
  const int pad=16;
  int limit=(int)OcrEngine.MaxImageDimension-2*pad-1;
  double scale=Math.Min(bmp.Width<1200?1.75:1.35,(double)limit/bmp.Width);
  int span=(int)(limit/scale),overlap=Math.Max(12,(int)(84/scale)),step=span-2*overlap;
  int dark=0;
  for(int i=0;i<11;i++)for(int j=0;j<9;j++)if(bmp.GetPixel((2*i+1)*bmp.Width/22,(2*j+1)*bmp.Height/18).GetBrightness()<.42)dark++;
  var raw=new List<string>();var smart=new List<string>();var layout=new List<string>();
  for(int start=0;start<bmp.Height;start+=step){
   int top=Math.Max(0,start-overlap),h=Math.Min(bmp.Height,start+step+overlap)-top;
   using(var tile=Prepare(bmp,top,h,scale,pad,dark>60)){
    var result=await Read(engine,tile);
    List<Word> second=null;
    foreach(var line in result.Lines){
     var words=Boxes(line);
     if(words.Length==0)continue;
     double mid=top+(words.Average(w=>w.Y+w.H/2)-pad)/scale;
     if(start>0&&mid<start||start+step<bmp.Height&&mid>=start+step)continue;
     raw.Add(line.Text);
     bool vertical=words.Length>1&&words.Last().X<words.First().X+2;
     if(!vertical&&scale>1&&words.Zip(words.Skip(1),SplitPair).Any(split=>split)){
      if(second==null){
       second=new List<Word>();
       try{
        using(var native=Prepare(bmp,top,h,1,pad,dark>60)){
         var other=await Read(engine,native);
         foreach(var w in other.Lines.SelectMany(Boxes).Where(Ideograph))
          second.Add(new Word(w.Text,pad+(w.X-pad)*scale,pad+(w.Y-pad)*scale,w.W*scale,w.H*scale));
        }
       }catch(System.Runtime.InteropServices.COMException){}
      }
      words=Reconcile(words,second);
     }
     smart.Add(vertical?line.Text:JoinLine(words,false));
     layout.Add(vertical?line.Text:JoinLine(words,true));
    }
   }
  }
  return new Result{Smart=string.Join(Environment.NewLine,smart).Trim(),Layout=string.Join(Environment.NewLine,layout).Trim(),Original=string.Join(Environment.NewLine,raw).Trim()};
 }
}
