using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

class ChariNativeHost {
 static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
 static byte[] ReadExact(Stream s,int n){byte[] b=new byte[n];int p=0,k;while(p<n&&(k=s.Read(b,p,n-p))>0)p+=k;if(p!=n)throw new EndOfStreamException();return b;}
 static void Reply(Stream s,object data){byte[] b=Encoding.UTF8.GetBytes(Json.Serialize(data));byte[] h=BitConverter.GetBytes(b.Length);s.Write(h,0,4);s.Write(b,0,b.Length);s.Flush();}
 public static void Run(string[] args){
  var input=Console.OpenStandardInput();var output=Console.OpenStandardOutput();
  try{
   string root=AppDomain.CurrentDomain.BaseDirectory;
   const string trusted="chrome-extension://accddcmpihfonooamjhobolpncikkbmj/";
   if(args.Length==0||args[0]!=trusted)throw new Exception("Unrecognized extension origin");
   int n=BitConverter.ToInt32(ReadExact(input,4),0);if(n<=0||n>32768)throw new Exception("Invalid request size");
   var msg=Json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(ReadExact(input,n)));
   string action=msg.ContainsKey("action")?msg["action"] as string:"";
   if(action=="ping"){try{using(var signal=EventWaitHandle.OpenExisting(@"Local\Chari_222_BrowserConnected")){signal.Set();}}catch(WaitHandleCannotBeOpenedException){}catch(UnauthorizedAccessException){}Reply(output,new {ok=true,version="2.2.2",torrentGrabber=true,mediaReady=YouTube.Ready()});return;}

   if(action=="youtube-list"||action=="youtube-save"){
    string id=msg["id"] as string;string watch=YouTube.Url(id);
    if(action=="youtube-list"){Reply(output,new {ok=true,menu=YouTube.Inspect(id,CancellationToken.None)});return;}
    string ext=msg["format"] as string,choice=msg["selector"] as string;
    YouTube.Validate(ext,choice);YouTube.CheckTools();
    string title=msg["title"] as string;long bytes;
    if(!Int64.TryParse(Convert.ToString(msg["bytes"]),out bytes)||bytes<0||bytes>10000000000000L)bytes=0;
    string dir=Path.Combine(root,"BrowserInbox");Directory.CreateDirectory(dir);
    string path=Path.Combine(dir,Guid.NewGuid().ToString("N"));
    File.WriteAllText(path+".tmp",Json.Serialize(new {kind="youtube",url=watch,name=YouTube.FileName(title,id,ext),format=ext,selector=choice,expected=bytes.ToString()}),new UTF8Encoding(false));
    File.Move(path+".tmp",path+".request");
    try{using(var mutex=Mutex.OpenExisting(@"Local\ChariDownloadManager_v222")){}}
    catch(WaitHandleCannotBeOpenedException){Process.Start(new ProcessStartInfo(Path.Combine(root,"ChariDownloadManager.exe")){UseShellExecute=true,WorkingDirectory=root});}
    Reply(output,new {ok=true,message="Choose where to save the file in Chari."});return;
   }
   string ticket=msg.ContainsKey("ticket")?msg["ticket"] as string:"";Guid gid;
   bool ticketValid=Guid.TryParseExact(ticket,"N",out gid);
   if(action=="status"||action=="cancel-ticket"){if(!ticketValid)throw new Exception("Invalid transfer ticket");string stat=Path.Combine(root,"BrowserStatus");Directory.CreateDirectory(stat);string p=Path.Combine(stat,ticket+".txt");string prior=Path.Combine(Path.GetDirectoryName(root.TrimEnd(Path.DirectorySeparatorChar)),"Chari-Download-Manager-v1.3","BrowserStatus",ticket+".txt");if(!File.Exists(p)&&File.Exists(prior))p=prior;string prior4=Path.Combine(Path.GetDirectoryName(root.TrimEnd(Path.DirectorySeparatorChar)),"Chari-Download-Manager-v1.4","BrowserStatus",ticket+".txt");if(!File.Exists(p)&&File.Exists(prior4))p=prior4;string prior5=Path.Combine(Path.GetDirectoryName(root.TrimEnd(Path.DirectorySeparatorChar)),"Chari-Download-Manager-v1.5","BrowserStatus",ticket+".txt");if(!File.Exists(p)&&File.Exists(prior5))p=prior5;if(action=="cancel-ticket"){if(!File.Exists(p)||File.ReadAllText(p).Trim()!="complete")File.WriteAllText(p,"cancelled");Reply(output,new {ok=true,state="cancelled"});return;}Reply(output,new {ok=true,state=File.Exists(p)?File.ReadAllText(p).Trim():"pending"});return;}
   if(action=="torrent"||action=="torrent-file"){
    string source=msg.ContainsKey("url")?msg["url"] as string:"";
    TorrentGrabber.Queue(source,action=="torrent-file");
    try{using(var mutex=Mutex.OpenExisting("Local\\ChariDownloadManager_v222")){}}catch(WaitHandleCannotBeOpenedException){Process.Start(new ProcessStartInfo(Path.Combine(root,"ChariDownloadManager.exe")){UseShellExecute=true,WorkingDirectory=root});}
    Reply(output,new {ok=true,message="Torrent sent to Chari. Confirm the destination."});return;
   }
   bool automatic=action=="auto-download";long expected=0;
   if(automatic&&(!ticketValid||!msg.ContainsKey("expected")||!Int64.TryParse(Convert.ToString(msg["expected"]),out expected)||expected< -1))throw new Exception("Missing or invalid browser download length");

   if(action!="download"&&!automatic)throw new Exception("Unknown request");
   var url=msg.ContainsKey("url")?msg["url"] as string:null;Uri u;
   if(String.IsNullOrWhiteSpace(url)||url.Length>8192||!Uri.TryCreate(url,UriKind.Absolute,out u)||(u.Scheme!="http"&&u.Scheme!="https")||!String.IsNullOrEmpty(u.UserInfo))throw new Exception("Only direct HTTP(S) links are accepted");
   if(u.AbsolutePath.EndsWith(".m3u8",StringComparison.OrdinalIgnoreCase)||u.AbsolutePath.EndsWith(".mpd",StringComparison.OrdinalIgnoreCase))throw new Exception("Streaming manifests are not supported");
   string mime=msg.ContainsKey("mime")?msg["mime"] as string:"";if(mime==null||mime.Length>200||mime.IndexOfAny(new[]{'\r','\n'})>=0)mime=""; string name=msg.ContainsKey("name")?msg["name"] as string:"";if(name==null||name.Length>200)name="";
   string inbox=Path.Combine(root,"BrowserInbox");Directory.CreateDirectory(inbox);
   string file=Path.Combine(inbox,Guid.NewGuid().ToString("N"));
   File.WriteAllText(file+".tmp",Json.Serialize(new {url=u.AbsoluteUri,name=name,ticket=automatic?ticket:"",expected=expected.ToString(),mime=mime}),new UTF8Encoding(false));File.Move(file+".tmp",file+".request");
   try{using(var mutex=Mutex.OpenExisting("Local\\ChariDownloadManager_v222")){}}catch(WaitHandleCannotBeOpenedException){Process.Start(new ProcessStartInfo(Path.Combine(root,"ChariDownloadManager.exe")){UseShellExecute=true,WorkingDirectory=root});}
   Reply(output,new {ok=true,message="Sent to Chari. Confirm the destination in the desktop app."});
  }catch(Exception ex){try{Reply(output,new {ok=false,error=ex.Message});}catch{}}
 }
}