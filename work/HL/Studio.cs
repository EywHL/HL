using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using System.Threading.Tasks;
using Windows.Data.Pdf;
using Windows.Storage.Streams;
partial class Desk{
 string artType;
 StringBuilder chunks=new StringBuilder();
 readonly List<byte[]> items=new List<byte[]>();
 bool converting;
 long artSize;
 void Art(string cmd,string value){
  if(cmd=="artBegin"||cmd=="artCancel"){items.Clear();chunks.Clear();artSize=0;artType=cmd=="artBegin"?value:null;return;}
  if(!new[]{"jpg","png","webp"}.Contains(artType))return;
  if(cmd=="artData"){artSize+=value.Length;if(artSize>240000000){Art("artCancel","");throw new Exception("导出过大，请分批操作");}chunks.Append(value);return;}
  if(cmd=="artNext"){items.Add(Convert.FromBase64String(chunks.ToString()));chunks.Clear();return;}
  if(cmd=="artCopy"&&items.Count==1){using(var s=new MemoryStream(items[0]))using(var b=new Bitmap(s))Output.Copy(b);Art("artCancel","");Send("mediaStatus","已复制当前图片");return;}
  if(items.Count>0){string ext=items.Count>1?"zip":artType;var bytes=ext=="zip"?Docs.Pack(items,artType):items[0];Art("artCancel","");SaveBytes(bytes,ext);}
 }
 void SaveBytes(byte[] bytes,string ext){
  using(var d=new SaveFileDialog{Filter=ext.ToUpper()+"|*."+ext,FileName="HL-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"."+ext}){
   if(d.ShowDialog(this)!=DialogResult.OK){Send("mediaStatus","已取消保存");return;}
   File.WriteAllBytes(d.FileName,bytes);RememberResult(d.FileName,false);Send("mediaStatus","已保存 "+Path.GetFileName(d.FileName)+" · "+(bytes.Length/1024d).ToString("N1")+" KB");
  }
 }
 async void ConvertFiles(string ext,bool ocr,bool separate,string[] dropped=null){
  if(converting){Send("mediaStatus","正在转换，请稍候");return;}
  converting=true;
  try{
   if(!Docs.Formats.Contains(ext))throw new Exception("不支持的输出格式");
   string[] files=dropped;
   if(files==null){
    using(var d=new OpenFileDialog{Multiselect=true,Filter=global::Labels.Text("文档和图片")+"|"+string.Join(";",Docs.Inputs.Select(x=>"*."+x))}){
     if(d.ShowDialog(this)!=DialogResult.OK){Send("mediaStatus","已取消");return;}
     files=d.FileNames;
    }
   }
   var output=await Task.Run(()=>Docs.ConvertBatch(files,ext,ocr,separate,s=>Send("mediaStatus",s)));
   SaveBytes(output.Item1,output.Item2);
  }catch(Exception e){Send("mediaStatus","无法完成转换 · "+e.GetBaseException().Message);}
  finally{converting=false;Send("docComplete",true);}
 }
}
static partial class Docs{
 public class Page{public string text="";public byte[] png;public int w,h;}
 static byte[] Zip(Action<ZipArchive> build){
  using(var ms=new MemoryStream()){using(var z=new ZipArchive(ms,ZipArchiveMode.Create,true))build(z);return ms.ToArray();}
 }
 static void Add(ZipArchive z,string n,byte[] data){using(var o=z.CreateEntry(n,CompressionLevel.Fastest).Open())o.Write(data,0,data.Length);}
 public static byte[] Pack(List<byte[]> items,string ext){return Zip(z=>{for(int i=0;i<items.Count;i++)Add(z,"HL-"+(i+1).ToString("000")+"."+ext,items[i]);});}
 static XDocument Xml(ZipArchiveEntry e){
  if(e==null)throw new Exception("文件缺少必要内容");
  using(var s=e.Open())using(var r=XmlReader.Create(s,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16000000}))return XDocument.Load(r);
 }
 static string Runs(XElement el){return string.Concat(el.Descendants().Where(x=>x.Name.LocalName=="t"||x.Name.LocalName=="tab"||x.Name.LocalName=="br").Select(x=>x.Name.LocalName=="t"?x.Value:x.Name.LocalName=="tab"?"\t":"\n"));}
static string Delimited(string input){
  var data=new StringBuilder();bool quotes=false;
  for(int i=0;i<input.Length;i++){
   char c=input[i];
   if(c=='"'){if(quotes&&i+1<input.Length&&input[i+1]=='"'){data.Append('"');i++;}else quotes=!quotes;}
   else if(quotes&&(c=='\r'||c=='\n'||c=='\t'))data.Append(' ');
   else data.Append(!quotes&&c==','?'\t':c);
  }
  if(quotes)throw new Exception("CSV 引号未闭合");
  return data.ToString();
 }
 static string Cell(string value){
  if(Regex.IsMatch(value,@"^\s*[=+@\-]")&&!Regex.IsMatch(value,@"^[-+]?\d+(\.\d+)?$"))return "'"+value;
  return value;
 }
 static byte[] TextExport(string text,string type){
  string data;
  var rows=text.Replace("\r","").Split('\n').Select(x=>x.Split('\t')).ToArray();
  if(type=="json")data=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=16000000}.Serialize(rows);
  else if(type=="html")data="<!doctype html><html><meta charset=\"utf-8\"><title>HL</title><style>pre{white-space:pre-wrap;font:16px/1.7 sans-serif;max-width:60em;margin:3em auto}</style><pre>"+System.Net.WebUtility.HtmlEncode(text)+"</pre></html>";
  else if(type=="rtf"){
   var b=new StringBuilder(@"{\rtf1\ansi\uc1\deff0{\fonttbl{\f0 Microsoft YaHei;}}\f0\fs22 ");
   foreach(char c in text)if(c=='\n')b.Append(@"\par ");else if(c=='\t')b.Append(@"\tab ");else if(c!='\r')b.Append(@"\u"+((short)c).ToString()+"?");
   data=b.Append('}').ToString();
  }else{
   bool csv=type=="csv";
   data="\ufeff"+string.Join("\r\n",rows.Select(r=>string.Join(csv?",":"\t",r.Select(x=>csv?"\""+Cell(x).Replace("\"","\"\"")+"\"":Cell(x)))));
  }
  return Encoding.UTF8.GetBytes(data);
 }
 static byte[] ImageBytes(byte[] png,string ext){
  if(ext=="png")return png;
  using(var ms=new MemoryStream(png))using(var b=new Bitmap(ms))using(var dest=new MemoryStream()){
   b.Save(dest,ext=="jpg"?ImageFormat.Jpeg:ext=="tiff"?ImageFormat.Tiff:ext=="gif"?ImageFormat.Gif:ImageFormat.Bmp);return dest.ToArray();
  }
 }

 static void Lines(string text,List<Page> pages){
  if(string.IsNullOrWhiteSpace(text))return;
  if(text.Length>400000)throw new Exception("文本过长，请分段转换");
  var a=text.Replace("\r","").Split('\n');
  for(int i=0;i<a.Length;i+=45)pages.Add(new Page{text=string.Join("\n",a.Skip(i).Take(45))});
 }
 static int No(ZipArchiveEntry e){int n;int.TryParse(Regex.Match(e.Name,@"\d+").Value,out n);return n;}
 static void OfficeInput(string file,List<Page> pages,string ext){
  using(var z=ZipFile.OpenRead(file)){
   if(z.Entries.Count>6000||z.Entries.Sum(e=>e.Length)>180000000)throw new Exception("文档过大，请分批处理");
   if(ext==".xlsx"){
    var e=z.GetEntry("xl/sharedStrings.xml");var strings=e==null?new string[0]:Xml(e).Descendants().Where(x=>x.Name.LocalName=="si").Select(Runs).ToArray();
    foreach(var s in z.Entries.Where(x=>Regex.IsMatch(x.FullName,@"^xl/worksheets/sheet\d+\.xml$")).OrderBy(No)){
     var rows=new List<string>();
     foreach(var row in Xml(s).Descendants().Where(x=>x.Name.LocalName=="row")){
      var cells=new List<string>();
      foreach(var cell in row.Elements().Where(x=>x.Name.LocalName=="c")){
       int col=0;foreach(char ch in ((string)cell.Attribute("r")??"").TakeWhile(char.IsLetter))col=col*26+ch-'A'+1;
       if(col>512)throw new Exception("支持最多 512 列");
       while(cells.Count<col-1)cells.Add("");
       var val=cell.Elements().FirstOrDefault(x=>x.Name.LocalName=="v");string v=val==null?Runs(cell):val.Value;
       int index;if((string)cell.Attribute("t")=="s"&&int.TryParse(v,out index)&&index>=0&&index<strings.Length)v=strings[index];
       cells.Add(v.Replace("\n"," "));
      }rows.Add(string.Join("\t",cells));
     }Lines(string.Join("\n",rows),pages);
    }
   }else{
    foreach(var part in z.Entries.Where(x=>ext==".pptx"?Regex.IsMatch(x.FullName,@"^ppt/slides/slide\d+\.xml$"):x.FullName=="word/document.xml").OrderBy(No)){
     var rows=new List<string>();
     foreach(var el in Xml(part).Descendants().Where(x=>(x.Name.LocalName=="p"||x.Name.LocalName=="tr")&&!x.Ancestors().Any(y=>y.Name.LocalName=="tr"))){
      rows.Add(el.Name.LocalName=="tr"?string.Join("\t",el.Elements().Where(y=>y.Name.LocalName=="tc").Select(Runs)):Runs(el));
     }Lines(string.Join("\n",rows),pages);
    }
   }
   foreach(var p in z.Entries.Where(x=>Regex.IsMatch(x.FullName,@"/media/[^/]+\.(png|jpg|jpeg|bmp)$",RegexOptions.IgnoreCase))){
    using(var stream=p.Open())using(var bmp=new Bitmap(stream))ImagePage(bmp,pages);
   }
  }
 }
 static void ImagePage(Bitmap bmp,List<Page> pages){
  if(bmp.Width*(long)bmp.Height>60000000||pages.Count>=150)throw new Exception("单张上限 6000 万像素，单次最多 150 页");
  using(var m=new MemoryStream()){bmp.Save(m,ImageFormat.Png);pages.Add(new Page{png=m.ToArray(),w=bmp.Width,h=bmp.Height});}
  if(pages.Sum(p=>p.png==null?0L:p.png.Length)>160000000)throw new Exception("图像内容过多，请分批操作");
 }
 static async Task<T> Wait<T>(Windows.Foundation.IAsyncOperation<T> op){
  try{while(op.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(10);return op.GetResults();}finally{op.Close();}
 }
 static async Task Raster(string file,List<Page> pages){
  var input=await Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(file));var pdf=await Wait(PdfDocument.LoadFromFileAsync(input));
  if(pdf.PageCount>150)throw new Exception("单次支持 150 页以内 PDF");
  for(uint i=0;i<pdf.PageCount;i++)using(var p=pdf.GetPage(i))using(var ms=new InMemoryRandomAccessStream()){
   var task=p.RenderToStreamAsync(ms,new PdfPageRenderOptions{DestinationWidth=(uint)Math.Max(1,Math.Min(1640,2500*p.Size.Width/p.Size.Height))});
   try{while(task.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(10);task.GetResults();}finally{task.Close();}
   ms.Seek(0);using(var reader=new DataReader(ms)){var bytes=new byte[(int)ms.Size];await Wait(reader.LoadAsync((uint)bytes.Length));reader.ReadBytes(bytes);
    using(var buffer=new MemoryStream(bytes))using(var b=new Bitmap(buffer))ImagePage(b,pages);}
  }
 }
 public static async Task Read(string file,List<Page> pages,bool ocr){
  if(new FileInfo(file).Length>100000000)throw new Exception("单个文件上限 100 MB");
  int start=pages.Count;
  var ext=Path.GetExtension(file).ToLowerInvariant();
  if(ext==".pdf"){
   List<string> native=ocr?PdfBook.Extract(File.ReadAllBytes(file)):null;
   if(native!=null&&native.All(s=>!string.IsNullOrWhiteSpace(s))){foreach(string s in native)Lines(s,pages);}
   else{await Raster(file,pages);
    if(native!=null)for(int i=0;i<native.Count;i++)if(!string.IsNullOrWhiteSpace(native[i]))pages[start+i]=new Page{text=native[i]};
   }
  }else if(ext==".odt"||ext==".ods"||ext==".odp")OpenDocument(file,pages);
  else if(ext==".json")Lines(JsonRows(File.ReadAllText(file)),pages);
  else if(ext==".docx"||ext==".xlsx"||ext==".pptx")OfficeInput(file,pages,ext);
  else if(new[]{".md",".txt",".csv",".tsv",".html",".htm",".rtf"}.Contains(ext)){
   string s=File.ReadAllText(file);
   if(ext==".csv")s=Delimited(s);
   if(ext==".html"||ext==".htm"){
    s=Regex.Replace(s,@"(?is)<(script|style|head|title)\b[^>]*>.*?</\1>","",RegexOptions.None,TimeSpan.FromSeconds(2));
    s=Regex.Replace(s,@"(?i)<(?:br|/p|/div|/tr|/h[1-6])\b[^>]*>","\n");
    s=Regex.Replace(s,@"(?i)</t[dh]>\s*(?=<t[dh]\b)","\t");
    s=System.Net.WebUtility.HtmlDecode(Regex.Replace(s,@"<[^>]*>","",RegexOptions.None,TimeSpan.FromSeconds(2)));
   }
   if(ext==".rtf"){
    if(Regex.IsMatch(s,@"(?i)\\(object|objdata|field|pict|filetbl|datastore)"))throw new Exception("仅支持无嵌入对象的文本 RTF");
    using(var box=new RichTextBox()){box.DetectUrls=false;box.Rtf=s;s=box.Text;}
   }
   if(ext==".md")s=string.Join("\n",s.Split('\n').Where(x=>!Regex.IsMatch(x,@"^\s*\|?[\s:\-|]+\|[\s:\-|]*$")).Select(x=>x.Trim().StartsWith("|")?string.Join("\t",x.Trim().Trim('|').Split('|').Select(v=>v.Trim())):Regex.Replace(x,@"^#{1,6}\s+","")));
   Lines(s,pages);
  }else using(var b=new Bitmap(file)){
   int count=ext==".tif"||ext==".tiff"?b.GetFrameCount(FrameDimension.Page):1;
   if(pages.Count+count>150)throw new Exception("请控制在 1 至 150 页");
   for(int i=0;i<count;i++){if(count>1)b.SelectActiveFrame(FrameDimension.Page,i);ImagePage(b,pages);}
  }
  if(ocr)foreach(var p in pages.Skip(start).Where(p=>p.png!=null).ToList()){
   using(var m=new MemoryStream(p.png))using(var b=new Bitmap(m))p.text=await OCR.Recognize(b);
   if(string.IsNullOrWhiteSpace(p.text)){
    if(pages.Skip(start).Any(x=>!string.IsNullOrWhiteSpace(x.text))||pages.Count>start+1){pages.Remove(p);continue;}
    throw new Exception("没有识别到文字");
   }
   p.png=null;
  }
  if(pages.Count==start)throw new Exception("没有可转换的内容 · "+Path.GetFileName(file));
 }
 static void RenderText(Page p,List<Page> target){
  string text=p.text.Replace("\t","     ");
  using(var font=new Font("Microsoft YaHei UI",23,FontStyle.Regular,GraphicsUnit.Pixel))
  while(text.Length>0){
   using(var b=new Bitmap(1240,1754))using(var g=Graphics.FromImage(b)){
    g.Clear(Color.White);int n,lines;var area=new RectangleF(76,75,1088,1604);
    using(var format=new StringFormat{FormatFlags=StringFormatFlags.LineLimit}){
     g.MeasureString(text,font,area.Size,format,out n,out lines);if(n<1)throw new Exception("无法排版文本");
     g.DrawString(text.Substring(0,n),font,Brushes.Black,area,format);text=text.Substring(n);
    }ImagePage(b,target);
   }
  }
 }
 public static byte[] Export(List<Page> pages,ref string ext){
  if(pages.Count<1||pages.Count>150)throw new Exception("请控制在 1 至 150 页");
  if(ext=="pdf"&&pages.All(p=>p.png==null))return PdfBook.Compose(pages.Select(p=>p.text));
  if(new[]{"pdf","png","jpg","gif","bmp","tiff"}.Contains(ext)){
   var a=new List<Page>();foreach(var p in pages)if(p.png!=null)a.Add(p);else RenderText(p,a);
   if(ext=="pdf")return Pdf(a);
   string kind=ext;if(a.Count==1)return ImageBytes(a[0].png,kind);ext="zip";return Pack(a.Select(p=>ImageBytes(p.png,kind)).ToList(),kind);
  }
  if(ext=="txt"||ext=="md"){
   var output=new StringBuilder();foreach(var p in pages){
    if(ext=="md"&&p.text.Contains("\t")){
     var rows=p.text.Split('\n');int cols=rows.Max(r=>r.Split('\t').Length);
     for(int i=0;i<rows.Length;i++){output.AppendLine("| "+rows[i].Replace("|","\\|").Replace("\t"," | ")+" |");if(i==0)output.AppendLine("|"+string.Concat(Enumerable.Repeat(" --- |",cols)));}
    }else output.AppendLine(p.text);output.AppendLine();
   }return Encoding.UTF8.GetBytes(output.ToString());
  }
  if(new[]{"csv","tsv","html","rtf","json"}.Contains(ext))return TextExport(string.Join("\n",pages.Select(p=>p.text)),ext);
  if(ext=="odt"||ext=="ods"||ext=="odp")return WriteOpenDocument(pages,ext);
  if(ext=="docx"||ext=="pptx"||ext=="xlsx")return Office(pages,ext);
  throw new Exception("不支持的输出格式");
 }
 public static byte[] Pdf(List<Page> pages){
  using(var s=new MemoryStream()){
   Action<string> put=t=>{var b=Encoding.ASCII.GetBytes(t);s.Write(b,0,b.Length);};
   var offsets=new List<long>();Action begin=()=>{offsets.Add(s.Position);put(offsets.Count+" 0 obj\n");};
   put("%PDF-1.4\n");begin();put("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");begin();
   put("<< /Type /Pages /Count "+pages.Count+" /Kids ["+string.Join(" ",Enumerable.Range(0,pages.Count).Select(i=>(3+i*3)+" 0 R"))+"] >>\nendobj\n");
   foreach(var p in pages){
    int w=p.w,h=p.h;double scale=Math.Min(595d/w,842d/h);int W=Math.Max(1,(int)(w*scale)),H=Math.Max(1,(int)(h*scale));
    begin();int k=offsets.Count;put("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 "+W+" "+H+"] /Resources << /XObject << /Im "+(k+2)+" 0 R >> >> /Contents "+(k+1)+" 0 R >>\nendobj\n");
    string ops="q "+W+" 0 0 "+H+" 0 0 cm /Im Do Q\n";begin();put("<< /Length "+ops.Length+" >>\nstream\n"+ops+"endstream\nendobj\n");
    using(var buf=new MemoryStream(p.png))using(var img=new Bitmap(buf))using(var flat=new Bitmap(w,h))using(var jpeg=new MemoryStream()){
     using(var g=Graphics.FromImage(flat)){g.Clear(Color.White);g.DrawImageUnscaled(img,0,0);}
     flat.Save(jpeg,ImageFormat.Jpeg);begin();put("<< /Type /XObject /Subtype /Image /Width "+w+" /Height "+h+" /BitsPerComponent 8 /ColorSpace /DeviceRGB /Filter /DCTDecode /Length "+jpeg.Length+" >>\nstream\n");jpeg.WriteTo(s);put("\nendstream\nendobj\n");
    }
   }
   long x=s.Position;put("xref\n0 "+(offsets.Count+1)+"\n0000000000 65535 f \n");foreach(long o in offsets)put(o.ToString("D10")+" 00000 n \n");
   put("trailer\n<< /Size "+(offsets.Count+1)+" /Root 1 0 R >>\nstartxref\n"+x+"\n%%EOF\n");return s.ToArray();
  }
 }
}
