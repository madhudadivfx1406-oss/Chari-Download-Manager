// A local protocol fixture. It never contacts YouTube or creates playable media.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Reflection;
class MediaFixture {
 static int Main(string[] args){
  string self=Assembly.GetExecutingAssembly().Location;
  if(Path.GetFileName(self)=="ffprobe.exe"){
   string ext=Path.GetExtension(args.Last());
   string audio=ext==".mp3"?"mp3":"aac";
   string container=ext==".m4a"?"mp4":ext.Substring(1);
   bool video=ext==".webm"||ext==".mp4";
   string streams=video?"{\"codec_type\":\"video\"},":"";
   streams+=File.Exists(Path.Combine(Path.GetDirectoryName(self),"missing"))?"{}":"{\"codec_type\":\"audio\",\"codec_name\":\""+audio+"\"}";
   Console.WriteLine("{\"streams\":["+streams+"],\"format\":{\"format_name\":\""+container+"\"}}");return 0;
  }
  if(!args.Contains("--ignore-config")||!args.Contains("--no-playlist")||args.Last()!="https://www.youtube.com/watch?v=abcdefghijk")return 2;
  if(args.Contains("--dump-single-json")){
   Console.WriteLine(File.ReadAllText(Path.Combine(Path.GetDirectoryName(self),"sample.json")));return 0;
  }
  string choice=args[Array.IndexOf(args,"--format")+1];
  if(choice=="999"){Thread.Sleep(30000);return 3;}
  string format=choice=="137+140"?"mp4":choice=="248+251"?"webm":choice=="140"?"m4a":"mp3";
  if(format=="mp3"&&(!args.Contains("--extract-audio")||!args.Contains("192K")))return 4;
  if(choice.Contains("+")&&(!args.Contains("--merge-output-format")||!args.Contains(format)))return 5;
  foreach(var part in choice.Split('+'))Console.WriteLine("CHARI|"+part+"|8000|8000|NA");
  Console.WriteLine("FINALIZE");
  File.WriteAllText("media."+format,"fixture:"+choice);
  return 0;
 }
}
