using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// All browser, command-line and manually pasted sources share the same validation.
public static class TorrentGrabber {
 public static string Magnet(string input){
  if(String.IsNullOrWhiteSpace(input)||input.Length>8192||
     !input.StartsWith("magnet:?",StringComparison.OrdinalIgnoreCase)||
     Regex.IsMatch(input,@"[\x00-\x1f\x7f""#]"))return null;
  var parts=input.Substring(8).Split('&');
  bool found=false;
  for(int i=0;i<parts.Length;i++){
   if(!parts[i].StartsWith("xt=",StringComparison.OrdinalIgnoreCase))continue;
   var xt=Uri.UnescapeDataString(parts[i].Substring(3));
   if(Regex.IsMatch(xt,@"\Aurn:btih:(?:[A-F0-9]{40}|[A-Z2-7]{32})\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)){
    parts[i]="xt=urn:btih:"+xt.Substring(9);found=true;
   }
  }
  return found?"magnet:?"+String.Join("&",parts):null;
 }
 public static string Validate(string source,bool file){
  if(!file){
   string link=Magnet(source);
   if(link==null)throw new InvalidDataException("Choose a BitTorrent v1 magnet link with a valid info hash.");
   return link;
  }
  if(String.IsNullOrEmpty(source)||source.Length>8192||!Regex.IsMatch(source,@"\A[A-Za-z]:[\\/]")||
     source.IndexOf(':',2)>=0||!Path.GetExtension(source).Equals(".torrent",StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException("Select a local .torrent file.");
  var f=new FileInfo(source);
  if(!f.Exists||f.Length<20||f.Length>8*1024*1024)throw new InvalidDataException("Torrent metadata is missing or has an invalid size.");
  return f.FullName;
 }
 public static void Queue(string source,bool file){
  var value=Validate(source,file);
  var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"BrowserInbox");
  Directory.CreateDirectory(dir);
  string name=Path.Combine(dir,Guid.NewGuid().ToString("N"));
  string request=new JavaScriptSerializer().Serialize(new {kind="torrent",url=value,name="",ticket="",expected="0"});
  File.WriteAllText(name+".tmp",request,new UTF8Encoding(false));
  File.Move(name+".tmp",name+".request");
 }
 public static bool Handle(string[] args){
  if(args.Length==0)return false;
  if(args[0]=="--check-torrent-engine"){
   try{BundledEngine.Ensure();}catch{Environment.ExitCode=1;}
   return true;
  }
  if(args[0]!="--open-magnet"&&args[0]!="--open-torrent")return false;
  if(args.Length!=2){Environment.ExitCode=2;return true;}
  try{Queue(args[1],args[0]=="--open-torrent");return false;}
  catch(Exception){Environment.ExitCode=2;return true;}
 }
}
