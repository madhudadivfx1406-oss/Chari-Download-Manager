using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal static class Media {
 public static string[] Names={"yt-dlp.exe","ffmpeg.exe","ffprobe.exe","deno.exe"};
 public static bool Ready(Package p){return Names.All(n=>File.Exists(Path.Combine(p.Tools,n)));}
 static HttpWebResponse Get(string url){
  var request=(HttpWebRequest)WebRequest.Create(url);
  request.Timeout=20000;request.ReadWriteTimeout=30000;request.UserAgent="Chari-Setup/2.2.2";
  var response=(HttpWebResponse)request.GetResponse();
  if(response.ResponseUri.Scheme!="https"){response.Dispose();throw new IOException("Invalid release location.");}
  return response;
 }
 static string Read(string url){
  using(var r=Get(url))using(var sr=new StreamReader(r.GetResponseStream()))return sr.ReadToEnd();
 }
 static void Fetch(string url,string digest,string file,Action<string> progress){
  if(!Regex.IsMatch(digest,@"\A[a-fA-F0-9]{64}\z"))throw new IOException("No release checksum available.");
  using(var r=Get(url))using(var input=r.GetResponseStream())using(var output=File.Create(file)){
   int n;byte[] bytes=new byte[131072];long chunk=-1;
   while((n=input.Read(bytes,0,bytes.Length))>0){
    output.Write(bytes,0,n);long mb=output.Length/1048576;
    if(mb!=chunk){chunk=mb;progress("Downloading "+Path.GetFileName(file)+"   "+mb+" MB"+(r.ContentLength>0?" / "+r.ContentLength/1048576+" MB":""));}
   }
  }
  if(!String.Equals(Package.HashFile(file),digest,StringComparison.OrdinalIgnoreCase))throw new IOException("Media tool verification failed.");
 }
 static void Github(string repo,string asset,string file,Action<string> progress){
  progress("Checking "+asset+" ...");
  var data=new JavaScriptSerializer().DeserializeObject(Read("https://api.github.com/repos/"+repo+"/releases/latest")) as Dictionary<string,object>;
  var item=((object[])data["assets"]).Cast<Dictionary<string,object>>().Single(x=>(string)x["name"]==asset);
  string url=(string)item["browser_download_url"];
  if(!url.StartsWith("https://github.com/"+repo+"/releases/download/",StringComparison.Ordinal)||!url.EndsWith("/"+asset,StringComparison.Ordinal))throw new IOException("Unexpected download address.");
  Fetch(url,Convert.ToString(item["digest"]).Replace("sha256:",""),file,progress);
 }
 static void Expand(string zip,string folder,string name){
  using(var archive=ZipFile.OpenRead(zip))archive.Entries.Single(e=>e.Name==name).ExtractToFile(Path.Combine(folder,name));
 }
 public static void Install(Package p,Action<string> progress){
  if(Ready(p))return;
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  string staging=Path.Combine(p.Root,"media-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(staging);
  string ff=Path.Combine(staging,"ffmpeg.zip"),deno=Path.Combine(staging,"deno.zip");
  try{
   Github("yt-dlp/yt-dlp","yt-dlp.exe",Path.Combine(staging,"yt-dlp.exe"),progress);
   Github("denoland/deno","deno-x86_64-pc-windows-msvc.zip",deno,progress);
   Expand(deno,staging,"deno.exe");
   progress("Checking FFmpeg and FFprobe ...");
   const string url="https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";
   Fetch(url,Regex.Match(Read(url+".sha256"),@"\b[0-9a-fA-F]{64}\b").Value,ff,progress);
   Expand(ff,staging,"ffmpeg.exe");Expand(ff,staging,"ffprobe.exe");
   foreach(string name in Names)Package.Store(Path.Combine(p.Tools,name),s=>{using(var f=File.OpenRead(Path.Combine(staging,name)))f.CopyTo(s);});
  }finally{
   foreach(string name in Names.Concat(new[]{"deno.zip","ffmpeg.zip"})){
    string path=Path.Combine(staging,name);if(File.Exists(path))File.Delete(path);
   }
   Directory.Delete(staging,false);
  }
 }
}
