using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Reflection;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using System.Windows.Forms;

internal sealed class Package {
 public const string Id="accddcmpihfonooamjhobolpncikkbmj";
 public const string Version="2.2.2";
 public const string Title="Chari Download Manager";
 public static readonly string DefaultRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Chari Download Manager");
 public static string Current{get{return Assembly.GetExecutingAssembly().Location;}}
 public readonly string Root;
 public string Exe{get{return Path.Combine(Root,"ChariDownloadManager.exe");}}
 public string Setup{get{return Path.Combine(Root,"ChariSetup.exe");}}
 public string Extension{get{return Path.Combine(Root,"extension");}}
 public string Native{get{return Path.Combine(Root,"NativeHost.json");}}
 public string Tools{get{return Path.Combine(Root,"MediaTools");}}
 public readonly bool Test;
 readonly JavaScriptSerializer json=new JavaScriptSerializer();
 static readonly UTF8Encoding Utf=new UTF8Encoding(false);
 const string Host="com.chari.download_manager";
 const string Uninst=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\ChariDownloadManager";
 const string Caps=@"Software\Chari\DownloadManager\Capabilities";
 const string Torrent=@"TorrentEngine\aria2-1.37.0-win-64bit-build1";
 static readonly string[] HostPaths={@"Software\Microsoft\Edge\NativeMessagingHosts\"+Host,@"Software\Google\Chrome\NativeMessagingHosts\"+Host};
 public Package(string testRoot=null){Root=testRoot??DefaultRoot;Test=testRoot!=null;}
 public static string Quote(string path){return "\""+path+"\"";}
 public static string Hash(Stream stream){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");}
 public static string HashFile(string path){using(var f=File.OpenRead(path))return Hash(f);}
 public static void Store(string target,Action<Stream> write){
  string dir=Path.GetDirectoryName(target);Directory.CreateDirectory(dir);
  string temp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
  try{
   using(var dst=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){write(dst);dst.Flush(true);}
   if(File.Exists(target)){
    if(HashFile(target)==HashFile(temp))return;
    File.Replace(temp,target,null);
   }else File.Move(temp,target);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static void TextFile(string target,string value){Store(target,s=>{var b=Utf.GetBytes(value);s.Write(b,0,b.Length);});}
 static void Copy(string source,string target){if(!source.Equals(target,StringComparison.OrdinalIgnoreCase))Store(target,s=>{using(var f=File.OpenRead(source))f.CopyTo(s);});}
 public static void CheckClosed(){
  if(Process.GetProcessesByName("ChariDownloadManager").Length>0)throw new IOException("Close Chari Download Manager, then try again. Your queued downloads will be kept.");
 }
 IEnumerable<string> Payload(bool install){
  using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream("Chari.Package.zip")){
   if(data==null||Hash(data)!=BuildInfo.Sha)throw new InvalidDataException("Installer integrity check failed.");
   data.Position=0;
   using(var zip=new ZipArchive(data,ZipArchiveMode.Read)){
    foreach(var e in zip.Entries){
     if(e.Name=="")continue;
     string file=Path.GetFullPath(Path.Combine(Root,e.FullName));
     if(!file.StartsWith(Root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid package.");
     if(install)Store(file,dst=>{using(var src=e.Open())src.CopyTo(dst);});
     yield return file;
    }
   }
  }
 }
 public void Extract(){
  Directory.CreateDirectory(Root);
  foreach(var dir in new[]{Root,Extension,Tools,Path.Combine(Root,"TorrentEngine"),Path.Combine(Root,Torrent),Path.Combine(Root,"notices")})
   if(Directory.Exists(dir)&&(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("Choose a regular installation folder.");
  Payload(true).ToList();
  Copy(Current,Setup);
  var manifest=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(Extension,"manifest.json")));
  string id;
  using(var key=new MemoryStream(Convert.FromBase64String((string)manifest["key"]))){
   id=new string(Hash(key).Take(32).Select(c=>(char)('a'+Convert.ToInt32(c.ToString(),16))).ToArray());
  }
  if(id!=Id)throw new InvalidDataException("Browser extension ID mismatch.");
  TextFile(Native,json.Serialize(new {name=Host,description=Title,path=Exe,type="stdio",allowed_origins=new[]{"chrome-extension://"+Id+"/"}}));
  var si=new ProcessStartInfo(Exe,"--check-torrent-engine"){WorkingDirectory=Root,UseShellExecute=false,CreateNoWindow=true};
  using(var p=Process.Start(si)){
   if(!p.WaitForExit(30000)||p.ExitCode!=0)throw new InvalidDataException("The bundled torrent engine failed its check.");
  }
 }
 public Dictionary<string,string> Registration(){
  var keys=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(string sub in HostPaths)keys[sub+"|"]=Native;
  keys[Caps+"|ApplicationName"]=Title;
  keys[Caps+"|ApplicationDescription"]="Open magnet links and BitTorrent files with Chari.";
  keys[Caps+"|ApplicationIcon"]=Quote(Exe)+",0";
  foreach(string kind in new[]{"Magnet","Torrent"}){
   string id="Chari."+kind,sub=@"Software\Classes\"+id;
   keys[sub+"|"]="Chari "+kind;
   keys[sub+@"\DefaultIcon|"]=Quote(Exe)+",0";
   keys[sub+@"\shell\open\command|"]=Quote(Exe)+" --open-"+kind.ToLowerInvariant()+" \"%1\"";
   if(kind=="Magnet"){keys[sub+"|URL Protocol"]="";keys[Caps+@"\UrlAssociations|magnet"]=id;}
   else keys[Caps+@"\FileAssociations|.torrent"]=id;
  }
  keys[@"Software\RegisteredApplications|"+Title]=Caps;
  keys[Uninst+"|DisplayName"]=Title;
  keys[Uninst+"|DisplayVersion"]=Version;
  keys[Uninst+"|DisplayIcon"]=Exe;
  keys[Uninst+"|InstallLocation"]=Root;
  keys[Uninst+"|UninstallString"]=Quote(Setup)+" --uninstall";
  keys[Uninst+"|ModifyPath"]=Quote(Setup);
  return keys;
 }
 string Previous{get{return Path.Combine(Root,"PreviousHosts.json");}}
 string Menu{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),Title);}}
 string Desktop{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Title+".lnk");}}
 static void Link(string path,string target){
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic shortcut=shell.CreateShortcut(path);
  shortcut.TargetPath=target;shortcut.WorkingDirectory=Path.GetDirectoryName(target);shortcut.Arguments="";shortcut.Save();
 }
 static void RemoveLink(string path,string target){
  if(!File.Exists(path))return;
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic link=shell.CreateShortcut(path);
  if(String.Equals((string)link.TargetPath,target,StringComparison.OrdinalIgnoreCase))File.Delete(path);
 }
 public void Register(bool desktop){
  if(Test)throw new InvalidOperationException();
  if(!File.Exists(Previous)){
   var before=new Dictionary<string,string>();
   foreach(string k in HostPaths)using(var key=Registry.CurrentUser.OpenSubKey(k)){
    string old=key==null?null:key.GetValue("") as string;
    if(!String.IsNullOrEmpty(old)&&old!=Native)before[k]=old;
   }
   TextFile(Previous,json.Serialize(before));
  }
  foreach(var pair in Registration()){
   var k=pair.Key.Split('|');
   using(var key=Registry.CurrentUser.CreateSubKey(k[0])){
    key.SetValue(k[1],pair.Value,RegistryValueKind.String);
    if((string)key.GetValue(k[1])!=pair.Value)throw new IOException("Windows could not verify registration.");
   }
  }
  Link(Path.Combine(Menu,Title+".lnk"),Exe);Link(Path.Combine(Menu,"Chari Setup.lnk"),Setup);
  if(desktop)Link(Desktop,Exe);
 }
 public void Remove(){
  if(Test||Root!=DefaultRoot)throw new InvalidOperationException();
  CheckClosed();
  var previous=File.Exists(Previous)?json.Deserialize<Dictionary<string,string>>(File.ReadAllText(Previous)):new Dictionary<string,string>();
  var settings=Registration();
  foreach(var pair in settings){
   var split=pair.Key.Split('|');
   using(var key=Registry.CurrentUser.OpenSubKey(split[0],true)){
    if(key==null||key.GetValue(split[1]) as string!=pair.Value)continue;
    string old;
    if(HostPaths.Contains(split[0])&&previous.TryGetValue(split[0],out old)&&Path.IsPathRooted(old)&&File.Exists(old))key.SetValue(split[1],old);
    else key.DeleteValue(split[1],false);
   }
  }
  foreach(var path in settings.Keys.Select(x=>x.Split('|')[0]).Distinct().OrderByDescending(x=>x.Length)){
   bool empty;using(var key=Registry.CurrentUser.OpenSubKey(path))empty=key!=null&&key.ValueCount==0&&key.SubKeyCount==0;
   if(empty&&path!=@"Software\RegisteredApplications")Registry.CurrentUser.DeleteSubKey(path,false);
  }
  RemoveLink(Desktop,Exe);RemoveLink(Path.Combine(Menu,Title+".lnk"),Exe);RemoveLink(Path.Combine(Menu,"Chari Setup.lnk"),Setup);
  var files=Payload(false).Concat(new[]{Previous,Native,Setup})
   .Concat(Media.Names.Select(x=>Path.Combine(Tools,x)))
   .Concat(new[]{"aria2c.exe","AUTHORS","COPYING","LICENSE.OpenSSL","SOURCE.txt"}.Select(x=>Path.Combine(Root,Torrent,x))).ToList();
  foreach(string file in files)if(File.Exists(file))File.Delete(file);
  foreach(string dir in new[]{Menu,Extension,Tools,Path.Combine(Root,Torrent),Path.Combine(Root,"TorrentEngine"),Path.Combine(Root,"notices"),Root})
   if(Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);
 }
 public static void Uninstall(){

  CheckClosed();
  var pkg=new Package();
  if(Current.Equals(pkg.Setup,StringComparison.OrdinalIgnoreCase)){
   string temp=Path.Combine(Path.GetTempPath(),"Chari-Remove-"+Guid.NewGuid().ToString("N")+".exe");
   File.Copy(Current,temp);
   Process.Start(new ProcessStartInfo(temp,"--uninstall"){UseShellExecute=false});
  }else{
  if(MessageBox.Show("Remove Chari and its Windows integration? Your downloads and queues will stay on disk. Remove the unpacked extension from your browser separately.",Title,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   pkg.Remove();
   MessageBox.Show("Chari has been removed. Your download data was kept.",Title);
  }
 }
}
