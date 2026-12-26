using System;
using System.Text;
using System.Linq;
using System.IO.Compression;
using System.Collections.Generic;
using System.Security;
static partial class Docs {
 const string ns="http://schemas.openxmlformats.org/", rel=ns+"officeDocument/2006/relationships", drawing=ns+"drawingml/2006/main",pres=ns+"presentationml/2006/main",sheet=ns+"spreadsheetml/2006/main",mime="application/vnd.openxmlformats-officedocument.";
 static string R(int i,string kind,string path){return "<Relationship Id='rId"+i+"' Type='"+rel+"/"+kind+"' Target='"+path+"'/>";}
 static string Rel(string content){return "<Relationships xmlns='"+ns+"package/2006/relationships'>"+content+"</Relationships>";}
 static string E(string s){return SecurityElement.Escape(System.Text.RegularExpressions.Regex.Replace(s,@"[\x00-\x08\x0B\x0C\x0E-\x1F]",""));}
 static string Column(int index){string s="";for(int i=index+1;i>0;i=(i-1)/26)s=(char)('A'+(i-1)%26)+s;return s;}
 static string Pic(string key,int id,int rid,string prefix,string suffix){
  return "<"+key+":pic><"+key+":nvPicPr><"+key+":cNvPr id='"+id+"' name='Image "+id+"'/><"+key+":cNvPicPr/>"+(key=="p"?"<p:nvPr/>":"")+"</"+key+":nvPicPr><"+key+":blipFill><a:blip r:embed='rId"+rid+"'/><a:stretch><a:fillRect/></a:stretch></"+key+":blipFill><"+key+":spPr><a:xfrm><a:off x='"+prefix+"' y='0'/><a:ext "+suffix+"/></a:xfrm><a:prstGeom prst='rect'><a:avLst/></a:prstGeom></"+key+":spPr></"+key+":pic>";
 }
 const string tree="<p:spTree><p:nvGrpSpPr><p:cNvPr id='1' name=''/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr><p:grpSpPr/>";
 const string pn=" xmlns:p='"+pres+"' xmlns:a='"+drawing+"' xmlns:r='"+rel+"'";
 static byte[] Office(List<Page> pages,string ext){
  bool word=ext=="docx",ppt=ext=="pptx";
  string dir=word?"word":ppt?"ppt":"xl",main=word?"document":ppt?"presentation":"workbook",root=dir+"/"+main+".xml";
  return Zip(z=>{
   var types=new StringBuilder("<Types xmlns='"+ns+"package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Default Extension='xml' ContentType='application/xml'/><Default Extension='png' ContentType='image/png'/>");
   Action<string,string> xml=(path,contentXml)=>Add(z,path,Encoding.UTF8.GetBytes("<?xml version='1.0' encoding='utf-8'?>"+contentXml));
   Action<string,string> type=(path,t)=>types.Append("<Override PartName='/"+path+"' ContentType='"+mime+t+"+xml'/>");
   type(root,word?"wordprocessingml.document.main":ppt?"presentationml.presentation.main":"spreadsheetml.sheet.main");
   xml("_rels/.rels",Rel(R(1,"officeDocument",root)));
   string links="",body="";
   if(ppt){
    links=R(1,"slideMaster","slideMasters/slideMaster1.xml");
    type("ppt/slideMasters/slideMaster1.xml","presentationml.slideMaster");type("ppt/slideLayouts/slideLayout1.xml","presentationml.slideLayout");type("ppt/theme/theme1.xml","theme");
    xml("ppt/slideMasters/slideMaster1.xml","<p:sldMaster"+pn+"><p:cSld>"+tree+"</p:spTree></p:cSld><p:clrMap bg1='lt1' tx1='dk1' bg2='lt2' tx2='dk2' accent1='accent1' accent2='accent2' accent3='accent3' accent4='accent4' accent5='accent5' accent6='accent6' hlink='hlink' folHlink='folHlink'/><p:sldLayoutIdLst><p:sldLayoutId id='2147483649' r:id='rId1'/></p:sldLayoutIdLst></p:sldMaster>");
    xml("ppt/slideMasters/_rels/slideMaster1.xml.rels",Rel(R(1,"slideLayout","../slideLayouts/slideLayout1.xml")+R(2,"theme","../theme/theme1.xml")));
    xml("ppt/slideLayouts/slideLayout1.xml","<p:sldLayout"+pn+" type='blank'><p:cSld>"+tree+"</p:spTree></p:cSld></p:sldLayout>");
    xml("ppt/slideLayouts/_rels/slideLayout1.xml.rels",Rel(R(1,"slideMaster","../slideMasters/slideMaster1.xml")));
    string colors="",font="<a:latin typeface='Calibri'/><a:ea typeface='Microsoft YaHei'/><a:cs typeface='Arial'/>";
    foreach(var k in "dk1 lt1 dk2 lt2 accent1 accent2 accent3 accent4 accent5 accent6 hlink folHlink".Split(' '))colors+="<a:"+k+"><a:srgbClr val='"+(k.StartsWith("dk")?"16232A":k.StartsWith("lt")?"FFFFFF":"147C73")+"'/></a:"+k+">";
    string fill="<a:solidFill><a:schemeClr val='phClr'/></a:solidFill>";
    Func<string,string> tri=t=>t+t+t;
    xml("ppt/theme/theme1.xml","<a:theme xmlns:a='"+drawing+"' name='HL'><a:themeElements><a:clrScheme name='HL'>"+colors+"</a:clrScheme><a:fontScheme name='HL'><a:majorFont>"+font+"</a:majorFont><a:minorFont>"+font+"</a:minorFont></a:fontScheme><a:fmtScheme name='HL'><a:fillStyleLst>"+tri(fill)+"</a:fillStyleLst><a:lnStyleLst>"+tri("<a:ln>"+fill+"</a:ln>")+"</a:lnStyleLst><a:effectStyleLst>"+tri("<a:effectStyle><a:effectLst/></a:effectStyle>")+"</a:effectStyleLst><a:bgFillStyleLst>"+tri(fill)+"</a:bgFillStyleLst></a:fmtScheme></a:themeElements></a:theme>");
   }
   int i=0;
   foreach(var p in pages){
    i++;bool image=p.png!=null;string media="media/page"+i+".png",dim="";int w=0,h=0;
    if(image){Add(z,dir+"/"+media,p.png);double scale=Math.Min((word?5720000d:11800000d)/p.w,(word?8300000d:6800000d)/p.h);w=(int)(p.w*scale);h=(int)(p.h*scale);dim="cx='"+w+"' cy='"+h+"'";}
    var lines=p.text.Replace("\r","").Split('\n');
    if(word){
     if(i>1)body+="<w:p><w:r><w:br w:type='page'/></w:r></w:p>";
     if(image){
      links+=R(i,"image",media);
      body+="<w:p><w:r><w:drawing><wp:inline><wp:extent "+dim+"/><wp:docPr id='"+i+"' name='Image "+i+"'/><a:graphic><a:graphicData uri='"+ns+"drawingml/2006/picture'>"+Pic("pic",i,i,"0",dim)+"</a:graphicData></a:graphic></wp:inline></w:drawing></w:r></w:p>";
     }else foreach(string line in lines)body+="<w:p><w:r><w:t xml:space='preserve'>"+E(line).Replace("\t","</w:t><w:tab/><w:t>")+"</w:t></w:r></w:p>";
    }else if(ppt){
     string id="slide"+i+".xml",slide="ppt/slides/"+id;
     links+=R(i+1,"slide","slides/"+id);type(slide,"presentationml.slide");
     body+="<p:sldId id='"+(255+i)+"' r:id='rId"+(i+1)+"'/>";
     string content=image?Pic("p",2,2,((12192000-w)/2).ToString(),dim):"<p:sp><p:nvSpPr><p:cNvPr id='2' name='Text'/><p:cNvSpPr txBox='1'/><p:nvPr/></p:nvSpPr><p:spPr><a:xfrm><a:off x='430000' y='290000'/><a:ext cx='11320000' cy='6200000'/></a:xfrm><a:prstGeom prst='rect'><a:avLst/></a:prstGeom></p:spPr><p:txBody><a:bodyPr><a:normAutofit/></a:bodyPr>"+string.Concat(lines.Select(t=>"<a:p><a:r><a:rPr sz='"+Math.Max(800,Math.Min(2700,40000/lines.Length))+"'/><a:t>"+E(t)+"</a:t></a:r></a:p>"))+"</p:txBody></p:sp>";
     xml(slide,"<p:sld"+pn+"><p:cSld>"+tree+content+"</p:spTree></p:cSld></p:sld>");
     xml("ppt/slides/_rels/"+id+".rels",Rel(R(1,"slideLayout","../slideLayouts/slideLayout1.xml")+(image?R(2,"image","../"+media):"")));
    }else{
     string id="sheet"+i+".xml",path="xl/worksheets/"+id;
     links+=R(i,"worksheet","worksheets/"+id);type(path,"spreadsheetml.worksheet");body+="<sheet name='Sheet"+i+"' sheetId='"+i+"' r:id='rId"+i+"'/>";
     var rows=new StringBuilder();int row=0;
     if(!image)foreach(var line in lines){
      int col=0;rows.Append("<row r='"+(++row)+"'>");foreach(string value in line.Split('\t'))rows.Append("<c r='"+Column(col++)+row+"' t='inlineStr'><is><t xml:space='preserve'>"+E(value)+"</t></is></c>");rows.Append("</row>");
     }
     xml(path,"<worksheet xmlns='"+sheet+"' xmlns:r='"+rel+"'><cols><col min='1' max='100' width='26' customWidth='1'/></cols><sheetData>"+rows+"</sheetData>"+(image?"<drawing r:id='rId1'/>":"")+"</worksheet>");
     if(image){
      string d="drawing"+i+".xml";type("xl/drawings/"+d,"drawing");
      xml("xl/worksheets/_rels/"+id+".rels",Rel(R(1,"drawing","../drawings/"+d)));
      xml("xl/drawings/_rels/"+d+".rels",Rel(R(1,"image","../"+media)));
      xml("xl/drawings/"+d,"<xdr:wsDr xmlns:xdr='"+ns+"drawingml/2006/spreadsheetDrawing' xmlns:a='"+drawing+"' xmlns:r='"+rel+"'><xdr:oneCellAnchor><xdr:from><xdr:col>0</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>0</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:from><xdr:ext "+dim+"/>"+Pic("xdr",2,1,"0",dim)+"<xdr:clientData/></xdr:oneCellAnchor></xdr:wsDr>");
     }
    }
   }
   xml(dir+"/_rels/"+main+".xml.rels",Rel(links));
   if(word)xml(root,"<w:document xmlns:w='"+ns+"wordprocessingml/2006/main' xmlns:r='"+rel+"' xmlns:wp='"+ns+"drawingml/2006/wordprocessingDrawing' xmlns:a='"+drawing+"' xmlns:pic='"+ns+"drawingml/2006/picture'><w:body>"+body+"<w:sectPr><w:pgSz w:w='11906' w:h='16838'/><w:pgMar w:top='900' w:left='900' w:right='900' w:bottom='900' w:header='400' w:footer='400' w:gutter='0'/></w:sectPr></w:body></w:document>");
   else if(ppt)xml(root,"<p:presentation"+pn+"><p:sldMasterIdLst><p:sldMasterId id='2147483648' r:id='rId1'/></p:sldMasterIdLst><p:sldIdLst>"+body+"</p:sldIdLst><p:sldSz cx='12192000' cy='6858000'/><p:notesSz cx='6858000' cy='9144000'/></p:presentation>");
   else xml(root,"<workbook xmlns='"+sheet+"' xmlns:r='"+rel+"'><sheets>"+body+"</sheets></workbook>");
   xml("[Content_Types].xml",types+"</Types>");
  });
 }
}
