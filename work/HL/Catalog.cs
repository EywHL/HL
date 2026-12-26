using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Collections.Concurrent;

sealed class Catalog:IDisposable{
 public sealed class Item{
  public string path,name;public long size,stamp;public int kind,rank;
  public string folder{get{return Path.GetDirectoryName(path);}}
  public string date{get{return stamp>0?DateTime.FromFileTime(stamp).ToString("yyyy-MM-dd HH:mm"):"";}}
 }
 public sealed class Request{
  public string q="",sort="",scope="",ext="",min="",after="";
  public bool sensitive=false,whole=false,matchPath=false,regex=false,desc=false,quick=false,star=false;
  public int kind=-1,page;
 }
 public class Batch{
  public Item[] rows;public int total,page,ms,count;public bool busy;public string error="";
 }
 struct Entry{public string name;public uint bits;public int kind;public long size,stamp;}
 sealed class Block{public string path;public Entry[] files;}
 static readonly string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
 static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
 static readonly Dictionary<string,int> types=MakeTypes();
 static Dictionary<string,int> MakeTypes(){
  var d=new Dictionary<string,int>(CI);int k=0;
  foreach(string set in new[]{"exe lnk appref-ms","", "doc docx pdf md txt ppt pptx xls xlsx rtf odt html csv epub log tsv ods odp","png jpg jpeg gif bmp webp heic avif tif tiff ico svg psd raw","mp4 mov mkv flv avi ts webm m4v mpg wmv","mp3 flac wav aac m4a ogg opus wma","zip 7z rar iso tar gz bz2 cab xz tgz"}){
   foreach(string ext in set.Split(' '))if(ext!="")d["."+ext]=k;k++;
  }return d;
 }
 static int Kind(string s){int n;return types.TryGetValue(Path.GetExtension(s),out n)?n:7;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Info{
  public uint attr,cl,ch,al,ah,wl,wh,hi,lo,r0,r1;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string name;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=14)]public string alt;
 }
 [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern IntPtr FindFirstFileExW(string path,int level,out Info data,int op,IntPtr filter,int flags);
 [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern bool FindNextFileW(IntPtr f,out Info data);
 [DllImport("kernel32")]static extern bool FindClose(IntPtr f);
 readonly object gate=new object();
 readonly Dictionary<string,Block> blocks=new Dictionary<string,Block>(CI);
 readonly List<FileSystemWatcher> watches=new List<FileSystemWatcher>();
 readonly ConcurrentDictionary<string,bool> changed=new ConcurrentDictionary<string,bool>(CI);
 readonly string executable=System.Windows.Forms.Application.ExecutablePath;
 readonly string file,history;
 readonly Dictionary<string,int> usage=new Dictionary<string,int>(CI);
 readonly HashSet<string> stars=new HashSet<string>(CI);
 public volatile bool busy,closed;
 public volatile int count,miss;
 volatile bool rebuild;
 readonly string[] roots;
 readonly string ignore;
 public Catalog(string home,string[] locations){
  file=Path.Combine(home,"files8.bin");history=Path.Combine(home,"ranking8.txt");
  roots=locations;ignore=Path.Combine(home,"WebView");
  try{foreach(string l in File.ReadAllLines(history)){
   var p=l.Split('\t');int n;if(p.Length!=3||!int.TryParse(p[1],out n))continue;
   usage[p[2]]=Math.Min(100000,Math.Max(0,n));if(p[0]=="1")stars.Add(p[2]);
  }}catch{}
 }
 public bool Starred(string p){lock(gate)return stars.Contains(p);}
 public void Mark(string path,string mode){
  lock(gate){
   if(mode=="clear")usage.Clear();
   else if(mode=="star"){if(!stars.Remove(path))stars.Add(path);}
   else{int n;usage.TryGetValue(path,out n);usage[path]=n+1;}
   File.WriteAllLines(history,stars.Union(usage.OrderByDescending(x=>x.Value).Take(2000).Select(x=>x.Key),CI).Select(x=>(stars.Contains(x)?"1":"0")+"\t"+(usage.ContainsKey(x)?usage[x]:0)+"\t"+x).ToArray());
  }
 }
 static uint Bits(string s){
  uint result=0;int last=0;
  foreach(char c in s){int k=c|32;result|=1u<<((last*13+k*7+(k>>5))&31);last=k;}
  return result;
 }
 static uint Filter(string s){
  uint b=0;for(int i=1;i<s.Length;i++){int k=s[i]|32;b|=1u<<(((s[i-1]|32)*13+k*7+(k>>5))&31);}return b;
 }
 void Set(Block b){
  lock(gate){Block old;if(blocks.TryGetValue(b.path,out old))count-=old.files.Length;blocks[b.path]=b;count+=b.files.Length;}
 }
 void Walk(string root,HashSet<string> seen,bool tree){
  var todo=new Stack<string>();todo.Push(root);
  while(todo.Count>0&&!closed){
   string dir=todo.Pop();if(CI.Equals(dir,ignore)||!seen.Add(dir)||dir.Length>32000)continue;
   Info f;var h=FindFirstFileExW(@"\\?\"+dir+@"\*",1,out f,0,IntPtr.Zero,2);
   var entries=new List<Entry>();
   if(h!=new IntPtr(-1)){
    try{do{
     string n=f.name;
     if(n=="."||n==".."||CI.Equals(n,"$Recycle.Bin")||CI.Equals(n,"System Volume Information"))continue;
     bool folder=(f.attr&16)!=0;
     if(folder&&tree&&(f.attr&1024)==0)todo.Push(dir+"\\"+n);
     entries.Add(new Entry{name=n,kind=folder?1:Kind(n),bits=Bits(n),size=folder?-1:((long)f.hi<<32)|f.lo,stamp=f.wh>617000000u?0:((long)f.wh<<32)|f.wl});
    }while(!closed&&FindNextFileW(h,out f));}finally{FindClose(h);}
   }else miss++;
   Set(new Block{path=dir,files=entries.ToArray()});
  }
 }
 void Change(string path,bool added){
  if(closed)return;
  string parent=Path.GetDirectoryName(path);
  if(parent!=null)changed.TryAdd(parent.TrimEnd('\\'),false);
  if(added&&Directory.Exists(path))changed[path]=true;
  if(!added)lock(gate)if(blocks.ContainsKey(path))changed[path]=true;
 }
 void Watch(string root){
  try{
   var w=new FileSystemWatcher(root){IncludeSubdirectories=true,InternalBufferSize=32768,NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite};
   w.Created+=(s,e)=>Change(e.FullPath,true);w.Deleted+=(s,e)=>Change(e.FullPath,false);
   w.Changed+=(s,e)=>{if(!closed)changed.TryAdd(Path.GetDirectoryName(e.FullPath).TrimEnd('\\'),false);};
   w.Renamed+=(s,e)=>{Change(e.OldFullPath,false);Change(e.FullPath,true);};
   w.Error+=(s,e)=>rebuild=true;w.EnableRaisingEvents=true;watches.Add(w);
  }catch{miss++;}
 }
 void Load(){
  try{using(var b=new BinaryReader(new BufferedStream(File.OpenRead(file),131072))){
   if(b.ReadInt32()!=802)return;
   while(!closed&&b.BaseStream.Position<b.BaseStream.Length){
    string d=b.ReadString();int n=b.ReadInt32();
    if(n<0||n>2000000||d.Length<2||!roots.Any(r=>(d+"\\").StartsWith(r,StringComparison.OrdinalIgnoreCase)))return;
    var a=new Entry[n];
    for(int i=0;i<n;i++){
     string name=b.ReadString();long len=b.ReadInt64(),time=b.ReadInt64();
     if(name.IndexOf('\\')>=0||name.IndexOf('/')>=0||time<0||time>2650467743999999999L)return;
     a[i]=new Entry{name=name,kind=len<0?1:Kind(name),bits=Bits(name),size=len,stamp=time};
    }
    Set(new Block{path=d,files=a});
   }
  }}catch{}
 }
 Block[] Snapshot(){lock(gate)return blocks.Values.ToArray();}
 void Save(){
  try{using(var b=new BinaryWriter(new BufferedStream(new FileStream(file+".new",FileMode.Create,FileAccess.Write,FileShare.None),262144))){
   b.Write(802);
   foreach(var dir in Snapshot()){
    if(closed)return;b.Write(dir.path);b.Write(dir.files.Length);
    foreach(var f in dir.files){b.Write(f.name);b.Write(f.size);b.Write(f.stamp);}
   }
  }
  if(File.Exists(file))File.Replace(file+".new",file,null);else File.Move(file+".new",file);}catch{}
 }
 public void Start(){
  busy=true;
  new Thread(Worker){IsBackground=true,Priority=ThreadPriority.BelowNormal}.Start();
 }
 public void Refresh(){rebuild=true;}
 void Worker(){
  try{
   Load();foreach(var root in roots)Watch(root);
   rebuild=true;
   while(!closed){
    if(rebuild){
     busy=true;miss=0;rebuild=false;var seen=new HashSet<string>(CI);
     if(roots.Any(x=>x.Length==3))foreach(var f in new[]{Environment.SpecialFolder.StartMenu,Environment.SpecialFolder.CommonStartMenu,Environment.SpecialFolder.DesktopDirectory}){
      string d=Environment.GetFolderPath(f);if(d.Length>3&&roots.Any(r=>d.StartsWith(r,StringComparison.OrdinalIgnoreCase)))Walk(d,seen,true);
     }
     foreach(string root in roots)Walk(root.TrimEnd('\\'),seen,true);
     if(closed)return;
     lock(gate)foreach(string path in blocks.Keys.Where(x=>!seen.Contains(x)).ToArray()){count-=blocks[path].files.Length;blocks.Remove(path);}
     busy=false;Save();
    }
    Thread.Sleep(850);
    foreach(var d in changed.Keys){
     bool tree;if(!changed.TryRemove(d,out tree))continue;
     if(tree&&!Directory.Exists(d)){
      lock(gate)foreach(string key in blocks.Keys.Where(k=>CI.Equals(k,d)||k.StartsWith(d+"\\",StringComparison.OrdinalIgnoreCase)).ToArray()){count-=blocks[key].files.Length;blocks.Remove(key);}
      continue;
     }
     try{if(d.StartsWith(ignore,StringComparison.OrdinalIgnoreCase)||d.Contains(@"\$Recycle.Bin")||d.Contains(@"\System Volume Information")||d.Length>2&&(File.GetAttributes(d)&FileAttributes.ReparsePoint)!=0)continue;
     Walk(d,new HashSet<string>(CI),tree);}catch{miss++;}
    }
   }
  }catch(Exception){miss++;}
  finally{busy=false;foreach(var w in watches)w.Dispose();}
 }
 public void Dispose(){closed=true;}
 static bool Word(string n,string q,StringComparison cmp){
  for(int i=0;(i=n.IndexOf(q,i,cmp))>=0;i++){
   if((i==0||!Char.IsLetterOrDigit(n[i-1]))&&(i+q.Length==n.Length||!Char.IsLetterOrDigit(n[i+q.Length])))return true;
  }return false;
 }
 public Batch Search(Request r,Func<bool> stale){
  var timer=Stopwatch.StartNew();var output=new Batch{count=count,busy=busy};
  try{
   string q=r.q.Trim();if(q.Length>240)throw new Exception("关键词请控制在 240 字以内");
   var cmp=r.sensitive?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase;
   Regex rx=null;bool glob=q.IndexOfAny(new[]{'*','?'})>=0;
   if(r.regex||glob)rx=new Regex(r.regex?q:"^"+Regex.Escape(q).Replace(@"\*",".*").Replace(@"\?",".")+"$",RegexOptions.CultureInvariant|(r.sensitive?RegexOptions.None:RegexOptions.IgnoreCase),TimeSpan.FromMilliseconds(30));
   string[] terms=rx==null?q.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries):new string[0];
   uint bits=0;if(!r.matchPath)foreach(string t in terms)bits|=Filter(t);
   var extensions=r.ext.Split(new[]{',',';',' '},StringSplitOptions.RemoveEmptyEntries).Select(x=>"."+x.TrimStart('.')).ToArray();
   long min=0;double m;if(double.TryParse(r.min,out m)&&m>0)min=(long)(m*1048576);
   DateTime dt;long since=DateTime.TryParse(r.after,out dt)?dt.ToFileTime():0;
   var used=new Dictionary<string,int>(CI);var fav=new HashSet<string>(CI);
   lock(gate){foreach(var p in usage)used[p.Key]=p.Value;fav.UnionWith(stars);}
   var boosted=new HashSet<string>(used.Keys.Concat(fav).Select(s=>Path.GetFileName(s)),CI);
   var hits=new List<Item>();var drives=Snapshot();
   int take=r.quick?9:80,skip=Math.Max(0,r.page)*take;
   int floor=int.MinValue;
   Comparison<Item> compare=(a,b)=>{
    int v=r.sort=="size"?a.size.CompareTo(b.size):r.sort=="date"?a.stamp.CompareTo(b.stamp):r.sort=="kind"?a.kind.CompareTo(b.kind):r.sort=="name"?CI.Compare(a.name,b.name):r.sort=="folder"?CI.Compare(a.path,b.path):b.rank.CompareTo(a.rank);
    if(v!=0)return r.desc?-v:v;
    v=CI.Compare(a.name,b.name);return v==0?CI.Compare(a.path,b.path):v;
   };
   foreach(var dir in drives){
    if(stale())return null;
    if(r.scope!=""&&!(dir.path+"\\").StartsWith(r.scope,StringComparison.OrdinalIgnoreCase))continue;
    int checks=0;
    foreach(var f in dir.files){
     if((++checks&1023)==0&&stale())return null;
     if((r.kind>=0&&r.kind!=f.kind)||(bits&f.bits)!=bits||min>0&&f.size<min||since>f.stamp)continue;
     string name=f.name;
     if(extensions.Length!=0&&!extensions.Contains(Path.GetExtension(name),CI))continue;
     string full=null;string value=r.matchPath?(full=dir.path+"\\"+name):name;
     bool ok=true;
     if(rx!=null){if(timer.ElapsedMilliseconds>4000)throw new Exception("匹配耗时过长，请缩小范围");ok=rx.IsMatch(value);}
     else foreach(var t in terms)if(r.whole?!Word(value,t,cmp):value.IndexOf(t,cmp)<0){ok=false;break;}
     if(!ok)continue;
     if(q==""&&r.sort==""&&!r.star&&r.kind<0&&f.kind!=0&&r.quick&&!boosted.Contains(name))continue;
     int rank=(f.kind==0?20000:f.kind==1?700:0)-Math.Min(500,name.Length);
     if(q!=""){int pos=name.IndexOf(q,cmp);if(pos==0)rank+=name.Length==q.Length||name.Length>q.Length&&name[q.Length]=='.'?9000:5000;else if(pos>0)rank+=2500;}
     if(f.kind==0&&(name.EndsWith(".lnk",cmp)||name.EndsWith(".exe",cmp)&&!dir.path.StartsWith(windows,StringComparison.OrdinalIgnoreCase)))rank+=800;
     if(f.kind==0){
      if(CI.Equals(name,"HL.exe")&&CI.Equals(dir.path+"\\"+name,executable))rank+=8100;
      if(name.StartsWith("unins",StringComparison.OrdinalIgnoreCase)||name.StartsWith("卸载"))rank-=7500;
      if(dir.path.IndexOf(@"\Start Menu\",StringComparison.OrdinalIgnoreCase)>=0)rank+=800;
     }
     if(r.star&&!boosted.Contains(name))continue;
     if(boosted.Count>0&&boosted.Contains(name)){
      if(full==null)full=dir.path+"\\"+name;
      bool marked=fav.Contains(full);if(!marked&&r.star)continue;
      int n;if(used.TryGetValue(full,out n))rank+=Math.Min(7800,1000+n*430);
      if(marked)rank+=50000;
     }
     output.total++;
     if(rank<floor)continue;
     hits.Add(new Item{path=full??dir.path+"\\"+name,name=name,kind=f.kind,size=f.size,stamp=f.stamp,rank=rank});
     if(hits.Count>=2*(skip+take)+512){hits.Sort(compare);hits.RemoveRange(skip+take,hits.Count-skip-take);if(!r.desc&&r.sort=="")floor=hits.Last().rank;}
    }
   }
   hits.Sort(compare);output.page=Math.Min(r.page,Math.Max(0,(output.total-1)/take));output.rows=hits.Skip(output.page*take).Take(take).ToArray();
  }catch(Exception e){output.error=e.Message;output.rows=new Item[0];}
  output.ms=(int)timer.ElapsedMilliseconds;return output;
 }
}
