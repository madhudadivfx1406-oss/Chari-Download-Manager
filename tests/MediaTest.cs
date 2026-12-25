using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
class MediaTest {
 static void Check(bool ok){if(!ok)throw new Exception("Assertion failed");}
 static void Main(){
  string root=AppDomain.CurrentDomain.BaseDirectory;
  Engine.Root=Path.Combine(root,"Data");Directory.CreateDirectory(Engine.Root);
  const string id="abcdefghijk";
  Check(YouTube.VideoId("https://youtu.be/abcdefghijk?t=22")==id);
  Check(YouTube.VideoId("https://youtube.com/shorts/abcdefghijk")==id);
  Check(YouTube.VideoId("https://example.com/watch?v=abcdefghijk")==null);
  Check(!YouTube.FileName("../con:<?",id,"mp4").Contains("/"));
  foreach(string ext in new[]{"mp4","webm","mp3","m4a"}){
   var d=new Download{Url=YouTube.Url(id),MediaFormat=ext,MediaSelector=ext=="mp4"?"137+140":ext=="webm"?"248+251":ext=="mp3"?"251":"140",Destination=Path.Combine(root,"test file."+ext)};
   Engine.Save(new List<Download>{d});var item=Engine.Load()[0];Check(item.MediaSelector==d.MediaSelector&&item.MediaFormat==ext);
   Engine.Run(item,CancellationToken.None,()=>{});Check(item.State=="Complete"&&File.ReadAllText(item.Destination)=="fixture:"+d.MediaSelector);
   try{Engine.Run(item,CancellationToken.None,()=>{});throw new Exception("Overwrote file");}catch(IOException){}
  }
  var bad=new Download{Url=YouTube.Url(id),MediaFormat="mp4",MediaSelector="137+140",Destination=Path.Combine(root,"broken.mp4")};
  File.WriteAllText(Path.Combine(root,"MediaTools","missing"),"1");
  try{Engine.Run(bad,CancellationToken.None,()=>{});throw new Exception("Missing audio accepted");}catch(InvalidDataException){}
  Check(!File.Exists(bad.Destination));
  bad.MediaSelector="999";
  using(var cancel=new CancellationTokenSource(500)){
   try{Engine.Run(bad,cancel.Token,()=>{});throw new Exception("Cancellation failed");}catch(OperationCanceledException){}
  }
  Console.WriteLine("PASS simulated MP4, WebM, MP3, M4A handoff, persistence, no overwrite, track checks, cancellation");
 }
}
