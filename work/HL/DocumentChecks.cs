using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
partial class Desk {
 static void CheckDocuments(string dir){
  if(Directory.EnumerateFileSystemEntries(dir).Any()){Environment.ExitCode=2;return;}
  try{CheckPairs(dir).GetAwaiter().GetResult();}
  catch(Exception ex){File.WriteAllText(Path.Combine(dir,"failure.txt"),ex.ToString());Environment.ExitCode=1;}
 }
 static bool IsPhoto(string format){return new[]{"jpg","png","bmp","tiff","gif"}.Contains(format);}
 static void VerifyOffice(byte[] bytes,string ext){
  if(ext.StartsWith("od"))Require(bytes[8]==0&&bytes[9]==0,"stored mimetype");
  using(var s=new MemoryStream(bytes))using(var z=new ZipArchive(s,ZipArchiveMode.Read)){
   Require(z.GetEntry(ext.StartsWith("od")?"META-INF/manifest.xml":"[Content_Types].xml")!=null,"manifest");
   foreach(var e in z.Entries.Where(e=>e.Name.EndsWith(".xml")||e.Name.EndsWith(".rels")))using(var f=e.Open())XDocument.Load(f);
  }
 }
 static bool HasInk(byte[] png){
  using(var stream=new MemoryStream(png))using(var pic=new Bitmap(stream))using(var small=new Bitmap(pic,350,350)){
   int white=0,dark=0;
   for(int y=0;y<350;y++)for(int x=0;x<350;x++){var c=small.GetPixel(x,y);if(c.GetBrightness()<.88)dark++;else white++;}
   return dark>8&&white>800;
  }
 }
 static async Task CheckPairs(string dir){
  var samples=Directory.CreateDirectory(Path.Combine(dir,"samples")).FullName;
  string log=Path.Combine(dir,"matrix.tsv");
  var text=new List<Docs.Page>{new Docs.Page{text="HL 7246\tTest\n中文数据\t12.50\nA, B\t00342"}};
  var image=new List<Docs.Page>();
  using(var b=new Bitmap(1080,240))using(var g=Graphics.FromImage(b))using(var f=new Font("Arial",95,FontStyle.Bold,GraphicsUnit.Pixel)){
   g.Clear(Color.White);g.DrawString("HL 7246 TEST",f,Brushes.Black,42,52);
   using(var s=new MemoryStream()){b.Save(s,System.Drawing.Imaging.ImageFormat.Png);image.Add(new Docs.Page{png=s.ToArray(),w=b.Width,h=b.Height});}
  }
  foreach(string type in Docs.Formats){
   string ext=type;
   var bytes=Docs.Export(IsPhoto(type)?image:text,ref ext);
   File.WriteAllBytes(Path.Combine(samples,"source."+type),bytes);
   if(new[]{"docx","xlsx","pptx","odt","ods","odp"}.Contains(type)){
    var mixed=Docs.Export(text.Concat(image).ToList(),ref ext);
    VerifyOffice(mixed,ext);
    File.WriteAllBytes(Path.Combine(samples,"mixed."+type),mixed);
   }
  }
  int ok=0,fail=0;
  foreach(string src in Docs.Formats){
   string path=Path.Combine(samples,"source."+src);
   foreach(string dst in Docs.Formats.Where(t=>src!=t)){
    string row=src+"\t"+dst+"\t";
    try{
     var result=await Docs.ConvertBatch(new[]{path},dst,false,false,s=>{});
     var data=result.Item1;
     Require(result.Item2==dst&&data.Length>0,"no content "+result.Item2);
     if(new[]{"docx","xlsx","pptx","odt","ods","odp"}.Contains(dst))VerifyOffice(data,dst);
     string target=Path.Combine(dir,"converted."+dst);
     File.WriteAllBytes(target,data);
     var pages=new List<Docs.Page>();
     bool bitmap=IsPhoto(dst)||IsPhoto(src)&&!Docs.TextFormats.Contains(dst)||src=="pdf"&&!Docs.TextFormats.Contains(dst);
     await Docs.Read(target,pages,!bitmap&&dst=="pdf");
     if(bitmap)Require(pages.Any(p=>p.png!=null&&HasInk(p.png)),"missing image");
     else{
      string recovered=string.Join("\n",pages.Select(p=>p.text));
      Require(recovered.Replace(" ","").Contains("7246"),"marker "+recovered.Substring(0,Math.Min(100,recovered.Length)).Replace('\n',' '));
      if(!IsPhoto(src))Require(recovered.Replace(" ","").Contains("中文"),"non-ASCII lost");
     }
     ok++;File.AppendAllText(log,row+"OK\t"+data.Length+Environment.NewLine);
    }catch(Exception e){fail++;File.AppendAllText(log,row+"FAIL\t"+e.GetBaseException().Message+Environment.NewLine);}
   }
  }
  File.AppendAllText(log,"total "+ok+" passed "+fail+" failed\n");
  var multiple=new[]{"source.csv","source.json"}.Select(n=>Path.Combine(samples,n)).ToArray();
  var batch=await Docs.ConvertBatch(multiple,"docx",false,true,s=>{});
  using(var s=new MemoryStream(batch.Item1))using(var z=new ZipArchive(s,ZipArchiveMode.Read))Require(batch.Item2=="zip"&&z.Entries.Count==2&&z.Entries.All(t=>t.Length>0&&t.Name.EndsWith("docx")),"separate");
  var merge=await Docs.ConvertBatch(multiple,"png",false,false,s=>{});
  using(var s=new MemoryStream(merge.Item1))using(var z=new ZipArchive(s,ZipArchiveMode.Read))Require(merge.Item2=="zip"&&z.Entries.Count==2&&z.Entries.All(t=>t.Length>0&&t.Name.EndsWith("png")),"pages");
  foreach(string ext in new[]{"xlsx","pptx","docx","odt","odp","ods"}){
   var read=new List<Docs.Page>();await Docs.Read(Path.Combine(samples,"mixed."+ext),read,false);
   Require(read.Any(p=>p.text.Contains("7246"))&&read.Any(p=>p.png!=null&&HasInk(p.png)),ext+" mixed");
   var scanned=await Docs.ConvertBatch(new[]{Path.Combine(samples,"source.png")},ext,true,false,s=>{});
   var output=Path.Combine(dir,"ocr."+ext);
   File.WriteAllBytes(output,scanned.Item1);read.Clear();await Docs.Read(output,read,false);
   Require(read.Any(p=>p.text.Replace(" ","").Contains("7246")),ext+" OCR");
  }
  var json=Path.Combine(dir,"records.json");
  File.WriteAllText(json,"[{\"id\":\"0003\",\"value\":\"A,B\"},{\"id\":4,\"value\":\"=1+2\"}]");
  var csv=await Docs.ConvertBatch(new[]{json},"csv",false,false,s=>{});
  var value=System.Text.Encoding.UTF8.GetString(csv.Item1);
  Require(value.Contains("0003")&&value.Contains("\"A,B\"")&&value.Contains("'=1+2"),"JSON records and CSV");
  File.AppendAllText(log,"batch, mixed, OCR and JSON OK\n");
  Require(fail==0&&ok==Docs.Formats.Length*(Docs.Formats.Length-1),"matrix");
 }
}
