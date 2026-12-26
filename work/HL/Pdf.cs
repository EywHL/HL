using System;
using System.Drawing;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using P=System.IntPtr;

// Confine all native calls to the PDF worker. No form actions or embedded scripts are run.
sealed class PdfBook:IDisposable {
 const string Lib="pdfium.dll";
 [DllImport(Lib)] static extern void FPDF_InitLibrary();
 [DllImport(Lib)] static extern P FPDF_LoadMemDocument(P bytes,int len,P password);
 [DllImport(Lib)] static extern P FPDF_CreateNewDocument();
 [DllImport(Lib)] static extern void FPDF_CloseDocument(P doc);
 [DllImport(Lib)] static extern int FPDF_GetPageCount(P doc);
 [DllImport(Lib)] static extern P FPDF_LoadPage(P doc,int index);
 [DllImport(Lib)] static extern P FPDFPage_New(P doc,int index,double w,double h);
 [DllImport(Lib)] static extern void FPDF_ClosePage(P p);
 [DllImport(Lib)] static extern int FPDFPageObj_SetMatrix(P obj,float[] m);
 [DllImport(Lib)] static extern int FPDFPageObj_SetFillColor(P obj,int r,int g,int b,int a);
 [DllImport(Lib)] static extern P FPDFText_LoadPage(P page);
 [DllImport(Lib)] static extern void FPDFText_ClosePage(P tp);
 [DllImport(Lib)] static extern P FPDFText_LoadFont(P doc,byte[] data,int size,int type,int cid);
 [DllImport(Lib)] static extern void FPDFFont_Close(P font);
 [DllImport(Lib)] static extern P FPDFPageObj_CreateTextObj(P doc,P font,float size);
 [DllImport(Lib)] static extern int FPDFText_SetText(P obj,[MarshalAs(UnmanagedType.LPWStr)]string s);
 [DllImport(Lib)] static extern int FPDFPage_InsertObject(P p,P obj);
 [DllImport(Lib)] static extern void FPDFPageObj_Destroy(P obj);
 [DllImport(Lib)] static extern int FPDFPage_GenerateContent(P p);
 [DllImport(Lib)] static extern int FPDF_SaveAsCopy(P d,ref Writer writer,int flags);
 delegate int Block(P file,P data,int count);
 [StructLayout(LayoutKind.Sequential)]struct Writer{public int version;public P callback;}
 P doc;GCHandle pin;
 Dictionary<string,P> fonts=new Dictionary<string,P>();
 public int Count{get{return FPDF_GetPageCount(doc);}}
 static PdfBook(){FPDF_InitLibrary();}
 static P Need(P p){if(p==P.Zero)throw new Exception("PDF 对象不可用，文件可能加密或已损坏");return p;}
 static void Check(int result){if(result==0)throw new Exception("无法转换这份 PDF");}
 public PdfBook(byte[] bytes=null){
  if(bytes==null)doc=Need(FPDF_CreateNewDocument());
  else{pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);try{doc=Need(FPDF_LoadMemDocument(pin.AddrOfPinnedObject(),bytes.Length,P.Zero));}catch{pin.Free();throw;}}
 }
 public void Dispose(){foreach(var f in fonts.Values)FPDFFont_Close(f);FPDF_CloseDocument(doc);if(pin.IsAllocated)pin.Free();}
 public byte[] Save(){
  using(var stream=new MemoryStream()){
   Block block=delegate(P f,P data,int n){try{if(stream.Length+n>160000000)return 0;byte[] b=new byte[n];Marshal.Copy(data,b,0,n);stream.Write(b,0,n);return 1;}catch{return 0;}};
   Writer writer=new Writer{version=1,callback=Marshal.GetFunctionPointerForDelegate(block)};
   Check(FPDF_SaveAsCopy(doc,ref writer,2));GC.KeepAlive(block);return stream.ToArray();
  }
 }
 P Font(string text){
  string name=text.Any(c=>c>255)?"simhei.ttf":"arial.ttf";
  if(!fonts.ContainsKey(name)){
   string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts),name);
   if(!File.Exists(path))throw new Exception("缺少字体 "+name);
   byte[] data=File.ReadAllBytes(path);fonts[name]=Need(FPDFText_LoadFont(doc,data,data.Length,2,1));
  }
  return fonts[name];
 }
 void AddText(P p,string text,float[] matrix,float size,string color,int alpha){
  if(text.Length>2000||text.IndexOf('\0')>=0||text.Any(char.IsSurrogate))throw new Exception("仅支持 2000 字内的常用中英文单行文字");
  Color c=ColorTranslator.FromHtml(color);
  P obj=Need(FPDFPageObj_CreateTextObj(doc,Font(text),size));
  try{Check(FPDFText_SetText(obj,text));Check(FPDFPageObj_SetMatrix(obj,matrix));Check(FPDFPageObj_SetFillColor(obj,c.R,c.G,c.B,alpha));}
  catch{FPDFPageObj_Destroy(obj);throw;}
  Check(FPDFPage_InsertObject(p,obj));
 }
public static byte[] Compose(IEnumerable<string> pages){
  using(var doc=new PdfBook()){
   foreach(var page in pages){
    var lines=new List<string>();
    foreach(var raw in page.Replace("\r","").Replace("\t","     ").Split('\n')){
     int width=0,start=0;
     for(int i=0;i<raw.Length;i++){
      int advance=raw[i]>255?2:1;
      if(width+advance>78){lines.Add(raw.Substring(start,i-start));start=i;width=0;}
      width+=advance;
     }
     lines.Add(raw.Substring(start));
    }
    for(int i=0;i<lines.Count;i+=45){
     if(doc.Count>=150)throw new Exception("文字分页超过 150 页");
     var p=Need(FPDFPage_New(doc.doc,doc.Count,595,842));
     try{int y=793;foreach(string s in lines.Skip(i).Take(45)){
      if(!string.IsNullOrWhiteSpace(s))doc.AddText(p,s,new float[]{1,0,0,1,40,y},12,"#181d23",255);
      y-=17;
     }Check(FPDFPage_GenerateContent(p));}finally{FPDF_ClosePage(p);}
    }
   }
   return doc.Save();
  }
 }
 [DllImport(Lib)] static extern int FPDFText_CountChars(P tp);
 [DllImport(Lib)] static extern int FPDFText_GetText(P tp,int start,int count,[Out]byte[] chars);
 public static List<string> Extract(byte[] data){
  var result=new List<string>();
  using(var doc=new PdfBook(data)){
   if(doc.Count>150)throw new Exception("单次支持 150 页以内 PDF");
   for(int i=0;i<doc.Count;i++){
    P p=Need(FPDF_LoadPage(doc.doc,i));
    try{P tp=Need(FPDFText_LoadPage(p));
     try{int n=FPDFText_CountChars(tp);if(n<0||n>400000)throw new Exception("页面过长，请分批转换");
      byte[] buf=new byte[(n+1)*2];int k=FPDFText_GetText(tp,0,n,buf);
      result.Add(k<=1?"":System.Text.Encoding.Unicode.GetString(buf,0,2*(k-1)).TrimEnd('\0'));
     }finally{FPDFText_ClosePage(tp);}
    }finally{FPDF_ClosePage(p);}
   }
  }return result;
 }

}
