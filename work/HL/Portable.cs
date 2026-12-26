using System;
using System.Windows.Forms;
using System.IO;
using System.Threading.Tasks;
partial class Desk{
 static string PortableData(string preview){
  if(preview!=null)return preview;
  string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data");
  if(Directory.Exists(folder))return folder;
  Directory.CreateDirectory(folder);
  string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  foreach(string name in new[]{"theme6.json","history.json","hotkeys8.txt","ranking8.txt","settings-v4.txt"}){
   string from=Path.Combine(local,name=="settings-v4.txt"?"HLMonitor":@"HL\HardwareLab",name);
   try{if(File.Exists(from))File.Copy(from,Path.Combine(folder,name),false);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  return folder;
 }
 string FontFile{get{return Path.Combine(data,"interface.font");}}
 async void ReadFont(){
  if(!File.Exists(FontFile))return;
  try{var content=await Task.Run(()=>{using(var fs=File.OpenRead(FontFile))using(var rd=new BinaryReader(fs)){
   if(fs.Length>32*1024*1024+2048)throw new IOException("字体超过 32 MB");
   return new{name=rd.ReadString(),encoded=Convert.ToBase64String(rd.ReadBytes((int)(fs.Length-fs.Position)))};
  }});Send("interfaceFont",content);}catch(Exception e){Send("error",e.Message);}
 }
 void ChooseFont(string option){
  if(option=="reset"){if(File.Exists(FontFile))File.Delete(FontFile);Send("interfaceFont",null);return;}
  using(var picker=new OpenFileDialog{Filter=global::Labels.Text("字体文件|*.ttf;*.otf;*.woff;*.woff2"),Title=global::Labels.Text("选择界面字体")}){
   if(picker.ShowDialog(this)!=DialogResult.OK)return;
   if(new FileInfo(picker.FileName).Length>32*1024*1024)throw new IOException("请使用 32 MB 以内的字体");
   using(var rd=File.OpenRead(picker.FileName))
   using(var w=new BinaryWriter(File.Create(FontFile+".new"))){w.Write(Path.GetFileName(picker.FileName));rd.CopyTo(w.BaseStream);}
   if(File.Exists(FontFile))File.Replace(FontFile+".new",FontFile,null);else File.Move(FontFile+".new",FontFile);
   ReadFont();
  }
 }
}
