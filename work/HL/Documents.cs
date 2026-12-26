using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

static partial class Docs {
 internal static readonly string[] Formats="docx xlsx pptx pdf odt ods odp md txt html rtf csv tsv json png jpg bmp gif tiff".Split(' ');
 internal static readonly string[] Inputs=Formats.Concat(new[]{"htm","jpeg","tif"}).ToArray();
 internal static readonly string[] TextFormats="txt md html rtf csv tsv json".Split(' ');
 internal static async System.Threading.Tasks.Task<Tuple<byte[],string>> ConvertBatch(string[] files,string format,bool recognize,bool separate,Action<string> progress){
  if(!Formats.Contains(format)||files==null||files.Length==0||files.Length>80||
     files.Any(f=>!File.Exists(f)||!Inputs.Contains(Path.GetExtension(f).TrimStart('.').ToLowerInvariant())))
   throw new InvalidDataException("请选择 1 至 80 个支持的本地文档或图片");
  separate=separate&&files.Length>1;
  var pages=new List<Page>();
  var outputs=new List<Tuple<string,byte[]>>();
  long bytes=0;
  for(int i=0;i<files.Length;i++){
   var file=files[i];
   progress((i+1)+" / "+files.Length+"   "+Path.GetFileName(file));
   try{
    await Read(file,pages,recognize||TextFormats.Contains(format));
    if(pages.Count>150||pages.Sum(p=>(long)p.text.Length)>3000000)throw new InvalidDataException("内容过多，请分批处理");
    if(separate){
     string target=format;
     byte[] result=Export(pages,ref target);
     bytes+=result.Length;
     if(bytes>180000000)throw new InvalidDataException("导出过大，请分批操作");
     string name=(i+1).ToString("D2")+" - "+Path.GetFileNameWithoutExtension(file)+"."+target;
     outputs.Add(Tuple.Create(name,result));
     pages.Clear();
    }
   }catch(Exception ex){throw new InvalidDataException(Path.GetFileName(file)+" · "+ex.GetBaseException().Message);}
  }
  if(separate)return Tuple.Create(Zip(z=>{foreach(var entry in outputs)Add(z,entry.Item1,entry.Item2);}),"zip");
  var output=Export(pages,ref format);
  return Tuple.Create(output,format);
 }

 // A JSON array of objects becomes a table using the union of their keys.
 // For nested fields preserve the value as JSON inside a single cell.
 static string JsonRows(string content){
  var js=new JavaScriptSerializer{MaxJsonLength=4000000,RecursionLimit=40};
  var data=js.DeserializeObject(content);
  var items=data as object[]??new object[]{data};
  Func<object,string> cell=v=>(v==null?"":v is string?(string)v:js.Serialize(v)).Replace('\t',' ').Replace('\n',' ').Replace("\r","");
  if(items.Length>0&&items.All(v=>v is IDictionary<string,object>)){
   var rows=items.Cast<IDictionary<string,object>>().ToArray();
   var columns=rows.SelectMany(r=>r.Keys).Distinct().ToArray();
   if(columns.Length>512||(long)columns.Length*rows.Length>400000)throw new InvalidDataException("表格过大，请分批处理");
   return string.Join("\t",columns.Select(k=>cell(k)))+"\n"+string.Join("\n",rows.Select(row=>string.Join("\t",columns.Select(k=>row.ContainsKey(k)?cell(row[k]):""))));
  }
  return string.Join("\n",items.Select(i=>string.Join("\t",(i as object[]??new object[]{i}).Select(cell))));
 }
}
