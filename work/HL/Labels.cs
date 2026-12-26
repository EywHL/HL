using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using System.Drawing;
using System.Windows.Forms;
static class Labels {
 static Dictionary<string,string[]> terms=new Dictionary<string,string[]>();
 static readonly string[] tags={"zh","zh-TW","en","fr","de","it","ja","es","ko","es-419","pt","ar","ru"};
 static volatile int language;
 public static string Tag{get{return tags[language];}}
 public static bool RTL{get{return Tag=="ar";}}
 public static Color Background=Color.FromArgb(27,27,32),Foreground=Color.FromArgb(246,245,243),Accent=Color.FromArgb(255,180,73),Muted,Line,Selected;
 public static Color Mix(Color color,int pct){
  var b=Background;return Color.FromArgb((b.R*(100-pct)+color.R*pct+50)/100,(b.G*(100-pct)+color.G*pct+50)/100,(b.B*(100-pct)+color.B*pct+50)/100);
 }
 public static void Load(string html){
  int start=html.IndexOf("const phrases=`",StringComparison.Ordinal);
  if(start<0)throw new FormatException("Missing language table");
  start=html.IndexOf('`',start)+1;int end=html.IndexOf('`',start);
  var data=new Dictionary<string,string[]>();
  foreach(string line in html.Substring(start,end-start).Split('\n')){
   var a=line.TrimEnd('\r').Split('|');if(a.Length==tags.Length)data[a[0]]=a;
  }
  terms=data;
 }
 public static void Select(string json){
  try{
   object lang;var config=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
   if(config==null)return;
   language=config.TryGetValue("lang",out lang)?Math.Max(0,Array.IndexOf(tags,lang as string)):0;
   Func<string,string,Color> color=(key,fallback)=>{
    object v;string s=config.TryGetValue(key,out v)?v as string:null;
    return ColorTranslator.FromHtml(Regex.IsMatch(s??"","^#[a-fA-F0-9]{6}$")?s:fallback);
   };
   object contrast;bool high=config.TryGetValue("contrast",out contrast)&&true.Equals(contrast);
   Background=color("back","#1b1b20");Foreground=color("front","#f6f5f3");Accent=color("tone","#ffb449");
   Muted=Mix(Foreground,high?89:66);Line=Mix(Foreground,high?38:12);Selected=Mix(Accent,13);
   Func<double,double> channel=x=>x<=.04045?x/12.92:Math.Pow((x+.055)/1.055,2.4);
   Func<Color,double> luma=c=>.2126*channel(c.R/255d)+.7152*channel(c.G/255d)+.0722*channel(c.B/255d);
   double a=luma(Accent),b=luma(Background);
   if((Math.Max(a,b)+.05)/(Math.Min(a,b)+.05)<3)Accent=Mix(Accent,60);
  }catch{language=0;}
 }
 static readonly Regex Parts=new Regex(@"[\u3400-\u9fff]+(?:[，。；、？！：]+[\u3400-\u9fff]+)*[。？！]?",RegexOptions.Compiled);
 public static string Text(string s){
  int i=language;if(i==0||String.IsNullOrEmpty(s))return s;
  string[] a;if(terms.TryGetValue(s,out a))return a[i];
  if(!Parts.IsMatch(s))return s;
  string value=Parts.Replace(s,m=>{
   string[] v;
   if(!terms.TryGetValue(m.Value,out v))return Regex.Replace(m.Value,@"[\u3400-\u9fff]+",p=>{string[] t;return terms.TryGetValue(p.Value,out t)?t[i]:p.Value;});
   return v[i];
  });
  return i==1||i==6?value:value.Replace("，",", ").Replace("。",". ").Replace("？","?").Replace("：",": ").Replace("、",", ");
 }
 public static void Theme(ContextMenuStrip menu){
  menu.RightToLeft=RTL?RightToLeft.Yes:RightToLeft.No;
  menu.BackColor=Background;menu.ForeColor=Foreground;
  menu.Renderer=new MenuRenderer();
  foreach(ToolStripItem item in menu.Items){item.BackColor=Background;item.ForeColor=Foreground;}
 }
 sealed class MenuRenderer:ToolStripProfessionalRenderer{
  public MenuRenderer(){RoundedEdges=false;}
  protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
   using(var b=new SolidBrush(e.Item.Selected?Selected:Labels.Background))e.Graphics.FillRectangle(b,0,0,e.Item.Width,e.Item.Height);
  }
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){e.TextColor=e.Item.Selected?Accent:Foreground;base.OnRenderItemText(e);}
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){using(var p=new Pen(Line))e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);}
  protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){using(var p=new Pen(Line))e.Graphics.DrawLine(p,5,e.Item.Height/2,e.Item.Width-5,e.Item.Height/2);}
 }
}
