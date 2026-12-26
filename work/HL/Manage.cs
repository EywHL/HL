using System;
using Microsoft.Win32;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Forms;
using System.Text.RegularExpressions;
partial class Desk{
 const string Approved=@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
 class Registered{
  public string name,key,folder,cmd,sub;public bool machine,disabled;
  public RegistryKey Hive{get{return machine?Registry.LocalMachine:Registry.CurrentUser;}}
 }
 volatile Registered[] installed=new Registered[0],starts=new Registered[0];
 object[] RegistryRows(bool start){
  var dataRows=new List<object[]>();var items=new List<Registered>();
  foreach(bool machine in new[]{false,true}){
   var hive=machine?Registry.LocalMachine:Registry.CurrentUser;
   foreach(bool x86 in new[]{false,true}){
    string key=@"Software\"+(x86?@"WOW6432Node\":"")+@"Microsoft\Windows\CurrentVersion\"+(start?"Run":"Uninstall");
    using(var parent=hive.OpenSubKey(key)){
     if(parent==null)continue;
     foreach(string n in start?parent.GetValueNames():parent.GetSubKeyNames())try{
      string scope=(machine?"所有用户":"当前用户")+(x86?" · 32 位":"");
      if(start){
       var r=new Registered{name=n,key=key,machine=machine,sub=x86?"Run32":"Run",cmd=parent.GetValue(n) as string};
       if(string.IsNullOrEmpty(r.cmd)||string.IsNullOrEmpty(n))continue;
       r.disabled=Disabled(r);
       dataRows.Add(new object[]{n,scope,r.disabled?"已禁用":"已启用",r.cmd,items.Count});items.Add(r);
      }else using(var k=parent.OpenSubKey(n)){
       string name=k.GetValue("DisplayName") as string;
       if(String.IsNullOrWhiteSpace(name)||Convert.ToString(k.GetValue("SystemComponent"))=="1")continue;
       long kb;long.TryParse(Convert.ToString(k.GetValue("EstimatedSize")),out kb);
       var r=new Registered{key=key+"\\"+n,name=name,machine=machine,folder=Convert.ToString(k.GetValue("InstallLocation")).Trim('"',' '),cmd=Convert.ToString(k.GetValue("UninstallString"))};
       dataRows.Add(new object[]{name,k.GetValue("DisplayVersion"),k.GetValue("Publisher"),k.GetValue("InstallDate"),kb>0?Math.Round(kb/1024d,1).ToString():"—",scope,items.Count});items.Add(r);
      }
     }catch{}
    }
   }
   if(start){
    string d=Environment.GetFolderPath(machine?Environment.SpecialFolder.CommonStartup:Environment.SpecialFolder.Startup);
    if(Directory.Exists(d))foreach(var file in Directory.GetFiles(d)){
     if(Path.GetFileName(file).Equals("desktop.ini",StringComparison.OrdinalIgnoreCase))continue;
     var r=new Registered{name=Path.GetFileName(file),machine=machine,cmd=file,sub="StartupFolder"};
     r.disabled=Disabled(r);dataRows.Add(new object[]{r.name,machine?"公共启动目录":"个人启动目录",r.disabled?"已禁用":"已启用",file,items.Count});items.Add(r);
    }
   }
  }
  if(start)starts=items.ToArray();else installed=items.ToArray();
  return dataRows.OrderBy(x=>x[0]).ToArray();
 }
 static bool Disabled(Registered r){
  using(var k=r.Hive.OpenSubKey(Approved+r.sub)){
   byte[] b=k==null?null:k.GetValue(r.name) as byte[];
   return b!=null&&b.Length>0&&(b[0]&1)!=0;
  }
 }
 static void ChangeStart(Registered r,bool enable){
  if(r.key!=null)using(var k=r.Hive.OpenSubKey(r.key)){
   if(k==null||k.GetValue(r.name) as string!=r.cmd)throw new Exception("启动项已经变化，请重新读取");
  }else if(!File.Exists(r.cmd))throw new Exception("快捷方式已移动");
  try{
   using(var k=r.Hive.CreateSubKey(Approved+r.sub)){
    object prev=k.GetValue(r.name);var old=prev as byte[];
    if(prev!=null&&(old==null||old.Length!=12||!new byte[]{2,3,6,7}.Contains(old[0])))throw new Exception("系统使用了未知状态编码，已保留原值");
    byte[] b=new byte[12];b[0]=(byte)((old!=null&&old[0]>=6?6:2)+(enable?0:1));
    if(!enable)BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(b,4);
    k.SetValue(r.name,b,RegistryValueKind.Binary);
   }
  }catch(UnauthorizedAccessException){throw new Exception("此项属于所有用户，当前权限无法修改。请从 Windows 启动应用设置更改。");}
 }
 static ProcessStartInfo Removal(string command){
  string s=Environment.ExpandEnvironmentVariables(command).Trim();
  var m=Regex.Match(s,"^(?:\"([^\"]+\\.exe)\"|(.+?\\.exe)|((?:msiexec)))\\s*(.*)$",RegexOptions.IgnoreCase);
  if(!m.Success)throw new Exception("缺少标准卸载程序，可从 Windows 应用设置中管理");
  string exe=m.Groups[1].Value+m.Groups[2].Value+m.Groups[3].Value,args=m.Groups[4].Value;
  if(Regex.IsMatch(exe,@"^msiexec(\.exe)?$",RegexOptions.IgnoreCase))exe=Path.Combine(Environment.SystemDirectory,"msiexec.exe");
  if(!Regex.IsMatch(exe,@"^[a-z]:\\",RegexOptions.IgnoreCase)||!File.Exists(exe)||Regex.IsMatch(Path.GetFileName(exe),@"^(cmd|powershell|pwsh|mshta|rundll32|wscript|cscript|reg|regsvr32)\.exe$",RegexOptions.IgnoreCase))throw new Exception("不支持这条卸载命令，请使用 Windows 应用设置");
  if(Path.GetFileName(exe).Equals("msiexec.exe",StringComparison.OrdinalIgnoreCase)){
   var id=Regex.Match(args,@"^/[ix]\s*(\{[A-Fa-f\d\-]{36}\})",RegexOptions.IgnoreCase);
   if(!id.Success)throw new Exception("请从 Windows 应用设置卸载此 MSI 程序");
   args="/x "+id.Groups[1].Value;
  }
  return new ProcessStartInfo(exe,args){UseShellExecute=true};
 }
 string[] remnants=new string[0];
 void ManageItem(string op,int i){
  if(op=="startupSettings"||op=="appSettings"){Process.Start(op=="appSettings"?"ms-settings:appsfeatures":"ms-settings:startupapps");return;}
  if(op=="trace"){if(i>=0&&i<remnants.Length&&Directory.Exists(remnants[i]))Process.Start("explorer.exe","\""+remnants[i]+"\"");return;}
  bool start=op=="startup";var items=start?starts:installed;
  if(i<0||i>=items.Length||inspectorBusy)return;
  var r=items[i];
  if(start){
   if(MessageBox.Show(this,(r.disabled?global::Labels.Text("允许登录时启动"):global::Labels.Text("取消登录时启动"))+" "+r.name+"？\n\n"+r.cmd+global::Labels.Text("\n\n保留原始命令，可从此页恢复。"),global::Labels.Text("HL · 启动项"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   ChangeStart(r,r.disabled);Inspect("startup");FinderStatus();return;
  }
  if(op=="uninstall"){
   var psi=Removal(r.cmd);
   if(MessageBox.Show(this,global::Labels.Text("要卸载 ")+r.name+global::Labels.Text(" 吗？请先确认开发者和卸载程序路径。\n\n")+psi.FileName+"\n"+psi.Arguments+global::Labels.Text("\n\n设置或个人数据可能一起移除。"),global::Labels.Text("HL · 卸载应用"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   var p=Process.Start(psi);if(p!=null)System.Threading.Tasks.Task.Run(()=>{try{using(p)p.WaitForExit();UI(()=>{ShowTraces(r);Inspect("programs");});}catch{}});
  }else if(op=="check")ShowTraces(r);
 }
 void ShowTraces(Registered r){
  var candidates=new List<string>();
  if(Regex.IsMatch(r.folder,@"^[a-z]:\\")&&r.folder.Length>4)candidates.Add(r.folder);
  var label=Regex.Replace(r.name,@"\s+(v?\d+(\.\d+)+.*|\((x64|x86)\))$","",RegexOptions.IgnoreCase).Trim();
  if(label.Length>1&&label!=".."&&label.IndexOfAny(Path.GetInvalidFileNameChars())<0)
   foreach(var root in new[]{Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ApplicationData,Environment.SpecialFolder.CommonApplicationData,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86})
    candidates.Add(Path.Combine(Environment.GetFolderPath(root),label));
  remnants=candidates.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  Send("traces",new{r.name,paths=remnants});
 }
}
