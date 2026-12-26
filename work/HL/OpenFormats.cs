using System;
using System.IO;
using System.Text;
using System.Xml.Linq;
using System.Linq;
using System.Globalization;
using System.Drawing;
using System.IO.Compression;
using System.Collections.Generic;
using System.Text.RegularExpressions;

static partial class Docs {
 const string OdfNs="urn:oasis:names:tc:opendocument:xmlns:";
 static readonly string decl=" xmlns:office='"+OdfNs+"office:1.0' xmlns:text='"+OdfNs+"text:1.0' xmlns:style='"+OdfNs+"style:1.0' xmlns:table='"+OdfNs+"table:1.0' xmlns:draw='"+OdfNs+"drawing:1.0' xmlns:svg='"+OdfNs+"svg-compatible:1.0' xmlns:fo='"+OdfNs+"xsl-fo-compatible:1.0' xmlns:xlink='http://www.w3.org/1999/xlink' office:version='1.2'";
 static string OdfText(string value){
  return "<text:p>"+Regex.Replace(E(value),@" +|\t",m=>m.Value=="\t"?"<text:tab/>":"<text:s text:c='"+m.Length+"'/>")+"</text:p>";
 }
 static string Cm(double n){return n.ToString("0.###",CultureInfo.InvariantCulture)+"cm";}
 static byte[] WriteOpenDocument(List<Page> pages,string format){
  bool word=format=="odt",sheet=format=="ods";
  string kind=word?"text":sheet?"spreadsheet":"presentation",mime="application/vnd.oasis.opendocument."+kind;
  var archive=Zip(zip=>{
   var bytes=Encoding.ASCII.GetBytes(mime);
   using(var first=zip.CreateEntry("mimetype",CompressionLevel.NoCompression).Open())first.Write(bytes,0,bytes.Length);
   var manifest=new StringBuilder("<manifest:manifest xmlns:manifest='"+OdfNs+"manifest:1.0' manifest:version='1.2'>");
   Action<string,string> register=(file,type)=>manifest.Append("<manifest:file-entry manifest:full-path='"+file+"' manifest:media-type='"+type+"'/>");
   register("/",mime);register("content.xml","text/xml");register("styles.xml","text/xml");
   string style="<office:document-styles"+decl+"><office:styles/><office:automatic-styles><style:page-layout style:name='Layout'><style:page-layout-properties fo:page-width='"+(word?"21cm":"28cm")+"' fo:page-height='"+(word?"29.7cm":"16cm")+"' style:print-orientation='"+(word?"portrait":"landscape")+"' fo:margin='1cm'/></style:page-layout></office:automatic-styles><office:master-styles><style:master-page style:name='Default' style:page-layout-name='Layout'/></office:master-styles></office:document-styles>";
   Add(zip,"styles.xml",Encoding.UTF8.GetBytes(style));
   var b=new StringBuilder("<office:document-content"+decl+"><office:automatic-styles><style:style style:name='Column' style:family='table-column'><style:table-column-properties style:column-width='4.5cm'/></style:style><style:style style:name='Break' style:family='paragraph'><style:paragraph-properties fo:break-before='page'/></style:style></office:automatic-styles><office:body><office:"+kind+">");
   int index=0;
   foreach(var p in pages){
    index++;
    string frame="";
    if(p.png!=null){
     string src="Pictures/page"+index+".png";
     Add(zip,src,p.png);register(src,"image/png");
     double scale=Math.Min((word?17d:26d)/p.w,(word?24d:14d)/p.h);
     frame="<draw:frame draw:name='Image"+index+"' "+(word?"text:anchor-type='as-char'":"svg:x='1cm' svg:y='1cm'")+" svg:width='"+Cm(p.w*scale)+"' svg:height='"+Cm(p.h*scale)+"'><draw:image xlink:href='"+src+"' xlink:type='simple' xlink:show='embed' xlink:actuate='onLoad'/></draw:frame>";
    }
    string[] lines=p.text.Replace("\r","").Split('\n');
    if(sheet){
     int cols=lines.Max(t=>t.Count(c=>c=='\t'))+1;
     if(cols>512)throw new InvalidDataException("支持最多 512 列");
     b.Append("<table:table table:name='Sheet"+index+"'>");
     if(frame!="")b.Append("<table:shapes>"+frame+"</table:shapes>");
     b.Append("<table:table-column table:style-name='Column' table:number-columns-repeated='"+cols+"'/>");
     foreach(var line in lines){
      b.Append("<table:table-row>");
      foreach(string cell in line.Split('\t'))b.Append("<table:table-cell office:value-type='string'>"+OdfText(cell)+"</table:table-cell>");
      b.Append("</table:table-row>");
     }
     b.Append("</table:table>");
    }else if(word){
     if(index>1)b.Append("<text:p text:style-name='Break'/>");
     b.Append(frame==""?string.Concat(lines.Select(OdfText)):"<text:p>"+frame+"</text:p>");
    }else{
     b.Append("<draw:page draw:name='Slide"+index+"' draw:master-page-name='Default'>");
     b.Append(frame==""?"<draw:frame svg:x='1cm' svg:y='1cm' svg:width='26cm' svg:height='14cm'><draw:text-box>"+string.Concat(lines.Select(OdfText))+"</draw:text-box></draw:frame>":frame);
     b.Append("</draw:page>");
    }
   }
   b.Append("</office:"+kind+"></office:body></office:document-content>");
   Add(zip,"content.xml",Encoding.UTF8.GetBytes(b.ToString()));
   Add(zip,"META-INF/manifest.xml",Encoding.UTF8.GetBytes(manifest.Append("</manifest:manifest>").ToString()));
  });
  return StoreMime(archive,Encoding.ASCII.GetBytes(mime));
 }
 // .NET Framework stores CompressionLevel.NoCompression inside a deflate frame.
 // ODF requires an uncompressed first entry. Keep the CRC, adjust offsets by the removed frame.
 static byte[] StoreMime(byte[] archive,byte[] type){
  if(BitConverter.ToUInt16(archive,8)==0)return archive;
  int packed=BitConverter.ToInt32(archive,18),delta=packed-type.Length,start=30+"mimetype".Length;
  int end=archive.Length-22,directory=BitConverter.ToInt32(archive,end+16);
  if(delta<0||BitConverter.ToUInt32(archive,end)!=0x06054b50)throw new InvalidDataException();
  Action<int,int> put=(pos,n)=>Buffer.BlockCopy(BitConverter.GetBytes(n),0,archive,pos,4);
  archive[8]=archive[9]=archive[directory+10]=archive[directory+11]=0;
  put(18,type.Length);put(directory+20,type.Length);
  put(end+16,directory-delta);
  for(int p=directory;p<end;){
   if(BitConverter.ToUInt32(archive,p)!=0x02014b50)throw new InvalidDataException();
   if(p!=directory)put(p+42,BitConverter.ToInt32(archive,p+42)-delta);
   p+=46+BitConverter.ToUInt16(archive,p+28)+BitConverter.ToUInt16(archive,p+30)+BitConverter.ToUInt16(archive,p+32);
  }
  Buffer.BlockCopy(type,0,archive,start,type.Length);
  Buffer.BlockCopy(archive,start+packed,archive,start+type.Length,archive.Length-start-packed);
  Array.Resize(ref archive,archive.Length-delta);
  return archive;
 }
 static int RepeatOdf(XElement node,string name){
  int n;
  return int.TryParse((string)node.Attributes().FirstOrDefault(a=>a.Name.LocalName==name),out n)&&n>0?n:1;
 }
 static string ReadOdfParagraph(XElement p){
  var b=new StringBuilder();
  foreach(var n in p.DescendantNodes()){
   var t=n as XText;var el=n as XElement;
   if(t!=null)b.Append(t.Value);
   if(el==null)continue;
   switch(el.Name.LocalName){
    case "s":b.Append(' ',Math.Min(4000,RepeatOdf(el,"c")));break;
    case "tab":b.Append('\t');break;
    case "line-break":b.Append('\n');break;
   }
   if(b.Length>400000)throw new InvalidDataException("文本过长，请分段转换");
  }
  return b.ToString();
 }
 static void OpenDocument(string path,List<Page> pages){
  using(var z=ZipFile.OpenRead(path)){
   if(z.Entries.Count>6000||z.Entries.Sum(e=>e.Length)>180000000)throw new InvalidDataException("文档过大，请分批处理");
   var doc=Xml(z.GetEntry("content.xml"));
   var buffer=new StringBuilder();
   foreach(var el in doc.Descendants()){
    string name=el.Name.LocalName;
    if(name=="table-row"){
     var cells=new List<string>();
     int blanks=0;
     foreach(var c in el.Elements().Where(c=>c.Name.LocalName.EndsWith("table-cell"))){
      string value=string.Join(" ",c.Descendants().Where(e=>e.Name.LocalName=="p").Select(ReadOdfParagraph));
      if(value=="")value=(string)c.Attributes().FirstOrDefault(a=>a.Name.LocalName=="value")??"";
      int repeat=RepeatOdf(c,"number-columns-repeated");
      if(value==""){blanks=Math.Min(513,blanks+Math.Min(repeat,513));continue;}
      if(repeat>512||cells.Count+blanks+repeat>512||value.Length*(long)repeat>400000)throw new InvalidDataException("表格过大，请分批处理");
      cells.AddRange(Enumerable.Repeat("",blanks));blanks=0;
      cells.AddRange(Enumerable.Repeat(value,repeat));
     }
     if(cells.Count==0)continue;
     string line=string.Join("\t",cells);
     int count=RepeatOdf(el,"number-rows-repeated");
     if((line.Length+1L)*count>400000)throw new InvalidDataException("表格过大，请分批处理");
     for(int i=0;i<count;i++)buffer.Append(line).Append('\n');
    }else if((name=="p"||name=="h")&&!el.Ancestors().Any(e=>e.Name.LocalName=="table-row"))buffer.Append(ReadOdfParagraph(el)).Append('\n');
    if(buffer.Length>400000)throw new InvalidDataException("文本过长，请分段转换");
   }
   Lines(buffer.ToString().TrimEnd('\n'),pages);
   foreach(var img in doc.Descendants().Where(e=>e.Name.LocalName=="image")){
    string src=(string)img.Attribute(XName.Get("href","http://www.w3.org/1999/xlink"));
    if(string.IsNullOrEmpty(src)||!Regex.IsMatch(src,@"(?i)\.(png|jpe?g|bmp|gif|tiff?)$"))continue;
    var file=z.GetEntry(src.StartsWith("./")?src.Substring(2):src);
    if(file!=null)using(var stream=file.Open())using(var bmp=new Bitmap(stream))ImagePage(bmp,pages);
   }
  }
 }
}
