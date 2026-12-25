using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

public sealed class MediaChoice {
 public string format, selector, label;
 public long bytes;
 public bool estimate;
 public override string ToString(){return label+"   |   "+(bytes>0?(estimate?"~":"")+MainForm.FormatBytes(bytes):"Size unknown");}
}
public sealed class MediaMenu {
 public string id, title;
 public List<MediaChoice> rows=new List<MediaChoice>();
}
public static class YouTube {
 const string Watch="https://www.youtube.com/watch?v=";
 static readonly string Tools=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"MediaTools");
 static bool Match(string s,string pattern){return Regex.IsMatch(s??"",pattern,RegexOptions.CultureInvariant);}
 public static string Url(string id){
  if(!Match(id,@"\A[A-Za-z0-9_-]{11}\z"))throw new InvalidDataException("Invalid YouTube video ID.");
  return Watch+id;
 }
 public static string VideoId(string link){
  Uri u;
  if(!Uri.TryCreate(link,UriKind.Absolute,out u)||u.Scheme!="https"||!u.IsDefaultPort||u.UserInfo!="")return null;
  string id=null;
  if(u.Host=="youtu.be")id=u.AbsolutePath.Trim('/');
  else if(u.Host=="www.youtube.com"||u.Host=="m.youtube.com"||u.Host=="youtube.com"){
   if(u.AbsolutePath=="/watch")id=Regex.Match(u.Query,@"[?&]v=([^&]*)").Groups[1].Value;
   else if(u.AbsolutePath.StartsWith("/shorts/",StringComparison.Ordinal))id=u.AbsolutePath.Substring(8).Trim('/');
  }
  return Match(id,@"\A[A-Za-z0-9_-]{11}\z")?id:null;
 }
 public static void Validate(string format,string selector){
  bool video=format=="mp4"||format=="webm";
  if((!video&&format!="mp3"&&format!="m4a")||
     !Match(selector,video?@"\A[0-9]{1,6}(?:-[0-9]{1,3})?(?:\+[0-9]{1,6}(?:-[0-9]{1,3})?)?\z":@"\A[0-9]{1,6}(?:-[0-9]{1,3})?\z"))
   throw new InvalidDataException("Invalid media selection. Refresh the player.");
 }
 public static string FileName(string title,string id,string format){
  Url(id);
  if(!Match(format,@"\A(mp4|webm|mp3|m4a)\z"))throw new InvalidDataException("Unknown format.");
  string name=Regex.Replace(title??"",@"[\\/:*?""<>|\p{Cc}\p{Cf}]"," ").Trim(' ','.');
  if(name.Length>112)name=name.Substring(0,112).TrimEnd();
  if(name.Length>0&&Char.IsHighSurrogate(name[name.Length-1]))name=name.Substring(0,name.Length-1);
  if(name==""||Regex.IsMatch(name,@"^(CON|AUX|NUL|PRN|LPT\d|COM\d)(\.|$)",RegexOptions.IgnoreCase))name="YouTube "+name;
  return name+" ["+id+"]."+format;
 }
 static string Text(Dictionary<string,object> d,string key){
  object value;return d.TryGetValue(key,out value)?Convert.ToString(value,CultureInfo.InvariantCulture)??"":"";
 }
 static double Number(Dictionary<string,object> d,string key){
  double n;return double.TryParse(Text(d,key),NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&n>0&&n<1e15?n:0;
 }
 static bool Clear(Dictionary<string,object> d){
  string drm=Text(d,"has_drm");
  return drm==""||drm=="False"||drm=="false"||drm=="0";
 }
 static long Size(Dictionary<string,object> f,double duration,ref bool estimate){
  long n=(long)Number(f,"filesize");if(n>0)return n;
  estimate=true;n=(long)Number(f,"filesize_approx");
  return n>0?n:(long)(Number(f,"tbr")*125*duration);
 }
 static bool Has(Dictionary<string,object> f,string codec){
  string c=Text(f,codec);return c!=""&&c!="none";
 }
 static string Codec(string value){
  if(value.StartsWith("avc"))return "H.264";
  if(value.StartsWith("av01"))return "AV1";
  if(value.StartsWith("vp9")||value.StartsWith("vp09"))return "VP9";
  return "Video";
 }
 public static MediaMenu Parse(string json,string id){
  Url(id);
  var root=new JavaScriptSerializer{MaxJsonLength=32*1024*1024}.Deserialize<Dictionary<string,object>>(json);
  string availability=Text(root,"availability"),live=Text(root,"live_status");
  if(Text(root,"id")!=id||!Clear(root)||Text(root,"is_live")=="True"||
   (availability!=""&&availability!="public"&&availability!="unlisted")||
   (live!=""&&live!="not_live"&&live!="was_live"))
    throw new InvalidDataException("Only available, unprotected recordings are supported.");
  var menu=new MediaMenu{id=id,title=Text(root,"title")};
  if(menu.title.Length>200)menu.title=menu.title.Substring(0,Char.IsHighSurrogate(menu.title[199])?199:200);
  double duration=Number(root,"duration");
  object raw;
  if(!root.TryGetValue("formats",out raw)||!(raw is System.Collections.IList))throw new InvalidDataException("Video formats unavailable.");
  var streams=((System.Collections.IList)raw).OfType<Dictionary<string,object>>().Where(f=>
   Clear(f)&&Match(Text(f,"format_id"),@"\A[0-9]{1,6}(?:-[0-9]{1,3})?\z")&&
   Match(Text(f,"protocol"),@"\A(https|http_dash_segments|m3u8_native)\z")).ToList();
  var audio=streams.Where(f=>Text(f,"vcodec")=="none"&&Has(f,"acodec")&&
   (Text(f,"ext")=="webm"||Text(f,"ext")=="m4a"))
   .OrderByDescending(f=>Number(f,"language_preference")).ThenByDescending(f=>Number(f,"abr")+Number(f,"tbr")).ToList();
  var aac=audio.FirstOrDefault(f=>Text(f,"ext")=="m4a");
  var opus=audio.FirstOrDefault(f=>Text(f,"ext")=="webm");
  var seen=new HashSet<string>();
  foreach(var v in streams.Where(f=>Has(f,"vcodec")&&Number(f,"height")>0)
    .OrderByDescending(f=>Number(f,"height")).ThenBy(f=>Text(f,"ext")!="mp4")
    .ThenByDescending(f=>Number(f,"fps")).ThenByDescending(f=>Number(f,"tbr"))){
   string ext=Text(v,"ext");
   if(ext!="mp4"&&ext!="webm")continue;
   var a=ext=="mp4"?aac:opus;
   bool split=!Has(v,"acodec");if(split&&a==null)continue;
   int h=(int)Number(v,"height"),fps=(int)Math.Round(Number(v,"fps"));
   string label=ext.ToUpperInvariant()+"  "+h+"p"+(fps>30?" "+fps+" fps":"")+"  "+Codec(Text(v,"vcodec"));
   if(!seen.Add(label))continue;
   bool approx=split;long n=Size(v,duration,ref approx);
   string sel=Text(v,"format_id");
   if(split){long extra=Size(a,duration,ref approx);n=n>0&&extra>0?n+extra:0;sel+="+"+Text(a,"format_id");}
   menu.rows.Add(new MediaChoice{format=ext,label=label,selector=sel,bytes=n,estimate=approx});
   if(menu.rows.Count>=48)break;
  }
  if(aac!=null){
   bool approx=false;long n=Size(aac,duration,ref approx);
   menu.rows.Add(new MediaChoice{format="m4a",label="M4A  Original audio",selector=Text(aac,"format_id"),bytes=n,estimate=approx});
  }
  if(audio.Count>0)menu.rows.Add(new MediaChoice{format="mp3",label="MP3  192 kbps",selector=Text(audio[0],"format_id"),bytes=(long)(duration*24000),estimate=true});
  if(menu.rows.Count==0)throw new InvalidDataException("No compatible audio or video files available.");
  return menu;
 }
 public static bool Ready(){return new[]{"yt-dlp.exe","ffmpeg.exe","ffprobe.exe","deno.exe"}.All(x=>File.Exists(Path.Combine(Tools,x)));}
 public static void CheckTools(){if(!Ready())throw new FileNotFoundException("Open Chari Setup from Start and select Install media tools.");}
 // Arguments are fixed constants, native paths, or strictly validated IDs. Never execute a shell.
 static string Quote(string value){if(value.Contains("\"")||value.EndsWith("\\"))throw new InvalidDataException("Invalid argument.");return "\""+value+"\"";}
 static void Stop(Process p){
  if(p.HasExited)return;
  try{
   var kill=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"taskkill.exe"),"/PID "+p.Id+" /T /F"){
    UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   using(var k=Process.Start(kill)){k.WaitForExit(4000);}
  }catch{}
  try{if(!p.HasExited)p.Kill();}catch{}
 }
 static string Execute(string exe,string cwd,IEnumerable<string> args,CancellationToken ct,int timeout,Action<string> progress){
  ct.ThrowIfCancellationRequested();
  var si=new ProcessStartInfo(Path.Combine(Tools,exe),String.Join(" ",args.Select(Quote))){
   WorkingDirectory=cwd,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
   StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
  si.EnvironmentVariables["PATH"]=Tools+";"+Environment.SystemDirectory+";"+Environment.GetFolderPath(Environment.SpecialFolder.Windows);
  var output=new StringBuilder();string error="";bool overflow=false;
  using(var p=new Process{StartInfo=si}){
   p.OutputDataReceived+=(s,e)=>{if(e.Data==null)return;if(progress!=null){progress(e.Data);return;}
    if(output.Length+e.Data.Length>32*1024*1024){overflow=true;return;}output.AppendLine(e.Data);};
   p.ErrorDataReceived+=(s,e)=>{if(!String.IsNullOrEmpty(e.Data))error=e.Data;};
   p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
   var clock=Stopwatch.StartNew();
   while(!p.WaitForExit(150)){
    if(ct.IsCancellationRequested||clock.ElapsedMilliseconds>timeout){
     Stop(p);ct.ThrowIfCancellationRequested();throw new TimeoutException("Media request timed out. Please retry.");
    }
   }
   p.WaitForExit();ct.ThrowIfCancellationRequested();
   if(overflow)throw new InvalidDataException("Media information is too large.");
   if(p.ExitCode!=0){
    error=Regex.Replace(error,@"https?://\S+","[URL]");
    throw new IOException(error.Length==0?exe+" could not finish. Check your connection and update the media tools.":error.Substring(0,Math.Min(300,error.Length)));
   }
   return output.ToString();
  }
 }
 static List<string> BaseArgs(){
  CheckTools();
  return new List<string>{"--ignore-config","--no-plugin-dirs","--no-playlist","--no-cache-dir","--no-warnings","--encoding","utf-8",
    "--socket-timeout","15","--retries","3","--no-js-runtimes","--js-runtimes","deno:"+Path.Combine(Tools,"deno.exe"),"--ffmpeg-location",Tools,
    "--match-filters","!is_live & live_status!=is_upcoming & !has_drm"};
 }
 public static MediaMenu Inspect(string id,CancellationToken ct){
  string link=Url(id);var args=BaseArgs();
  args.AddRange(new[]{"--skip-download","--dump-single-json","--",link});
  string data=Execute("yt-dlp.exe",Tools,args,ct,85000,null);
  if(String.IsNullOrWhiteSpace(data)||data.Trim()=="null")throw new InvalidDataException("No downloadable recording found. Live, scheduled and protected videos are unavailable.");
  return Parse(data,id);
 }
 static void Progress(Download d,string line){
  if(line.StartsWith("FINALIZE",StringComparison.Ordinal)){d.Stage="Processing audio and video";return;}
  string[] fields=line.Split('|');long n,total;
  if(fields.Length!=5||fields[0]!="CHARI"||!Int64.TryParse(fields[2],out n)||n<0)return;
  if(!Int64.TryParse(fields[3],out total))Int64.TryParse(fields[4],out total);
  string[] ids=d.MediaSelector.Split('+');
  bool second=ids.Length==2&&fields[1]==ids[1];
  d.Stage=ids.Length==1?"Downloading":second?"Downloading audio (2/2)":"Downloading video (1/2)";
  if(second&&!d.SecondStream){d.StreamOffset=d.Received;d.SecondStream=true;}
  Interlocked.Exchange(ref d.Received,d.StreamOffset+n);
  if(total>0&&(ids.Length==1||second))Interlocked.Exchange(ref d.Total,d.StreamOffset+total);
 }
 static void Verify(string path,string ext,CancellationToken ct){
  string data=Execute("ffprobe.exe",Tools,new[]{"-v","error","-protocol_whitelist","file","-show_entries","stream=codec_type,codec_name:format=format_name","-of","json",path},ct,30000,null);
  var info=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(data);
  var streams=((System.Collections.IList)info["streams"]).Cast<Dictionary<string,object>>();
  string container=Text((Dictionary<string,object>)info["format"],"format_name");
  bool video=ext=="mp4"||ext=="webm";
  if(!container.Split(',').Contains(ext=="m4a"?"mp4":ext)||
    !streams.Any(f=>Text(f,"codec_type")=="audio"&&(ext!="mp3"||Text(f,"codec_name")=="mp3"))||
    video!=streams.Any(f=>Text(f,"codec_type")=="video"))throw new InvalidDataException("Output is missing the requested media tracks or format.");
 }
 public static void Run(Download d,CancellationToken ct){
  string id=VideoId(d.Url);string link=Url(id);string ext=d.MediaFormat;
  Validate(ext,d.MediaSelector);
  Guid guid;
  if(!Guid.TryParseExact(d.Id,"N",out guid)||!Path.GetExtension(d.Destination).Equals("."+ext,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Destination must end in ."+ext);
  if(File.Exists(d.Destination))throw new IOException("Destination already exists.");
  string work=Path.Combine(Path.GetDirectoryName(d.Destination),".chari-"+d.Id);
  var args=BaseArgs();Directory.CreateDirectory(work);
  if((File.GetAttributes(work)&FileAttributes.ReparsePoint)!=0)throw new IOException("Invalid staging folder.");
  d.StreamOffset=0;d.SecondStream=false;d.Received=0;d.Stage="Checking video";d.WorkersActive=1;
  try{
   args.AddRange(new[]{"--continue","--no-overwrites","--abort-on-unavailable-fragments","--fragment-retries","5","--concurrent-fragments","4",
    "--newline","--progress","--progress-delta","0.4","--progress-template","download:CHARI|%(info.format_id)s|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s",
    "--progress-template","postprocess:FINALIZE","--format",d.MediaSelector,"--output","media.%(ext)s"});
   if(ext=="mp3")args.AddRange(new[]{"--extract-audio","--audio-format","mp3","--audio-quality","192K"});
   if(d.MediaSelector.Contains("+"))args.AddRange(new[]{"--merge-output-format",ext});
   args.AddRange(new[]{"--",link});
   Execute("yt-dlp.exe",work,args,ct,24*60*60*1000,line=>Progress(d,line));
   string final=Path.Combine(work,"media."+ext);
   if(!File.Exists(final)||new FileInfo(final).Length==0||(File.GetAttributes(final)&FileAttributes.ReparsePoint)!=0)throw new IOException("No completed "+ext+" file was produced.");
   d.Stage="Checking file";Verify(final,ext,ct);ct.ThrowIfCancellationRequested();
   long size=new FileInfo(final).Length;
   AttachmentProtection.MarkInternet(final,link);AttachmentProtection.CheckSavedFile(final,link);
   if(!File.Exists(final)||new FileInfo(final).Length!=size)throw new AttachmentSecurityException("Windows changed the saved media.");
   ct.ThrowIfCancellationRequested();File.Move(final,d.Destination);
   d.Total=d.Received=size;d.State="Complete";try{Directory.Delete(work,false);}catch(IOException){}catch(UnauthorizedAccessException){}
  }finally{d.WorkersActive=0;}
 }
}
