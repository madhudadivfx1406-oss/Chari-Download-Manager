using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Serialization;using System.Web.Script.Serialization;

[Serializable] public sealed class RangePiece {
 public long Start,Length;
 [XmlIgnore] public long Received;
 [XmlIgnore] public readonly object Sync=new object();
}
[Serializable] public class Download {
 public List<RangePiece> Pieces=new List<RangePiece>();
 [XmlIgnore] public int DynamicSplits;
 public string Id=Guid.NewGuid().ToString("N"), Url="", Destination="", State="Queued", Error="", Validator="", FinalUrl="";
 public string MediaFormat="",MediaSelector="";
 [XmlIgnore] public long StreamOffset;
 [XmlIgnore] public bool SecondStream;
 public long Total=-1,ExpectedBrowserLength=0;public string BrowserTicket="",ExpectedBrowserMime="";
 public int Connections=8, Segments=0;
 public bool Ranges=false,AutoTune=true;
 [XmlIgnore] public long Received;
 [XmlIgnore] public double Speed; [XmlIgnore] public long[] ChunkBytes; [XmlIgnore] public int WorkersActive,TargetWorkers,TransientErrors; [XmlIgnore] public string Stage="Waiting";
}
public sealed class TransientTransferException:IOException { public TransientTransferException(string message,Exception inner=null):base(message,inner){} } public static class Engine {
 public static string Root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data");
 public static readonly object Gate=new object();

 public static string TicketPath(string ticket){Guid g;if(!Guid.TryParseExact(ticket,"N",out g))return null;string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"BrowserStatus");Directory.CreateDirectory(dir);return Path.Combine(dir,ticket+".txt");}
 public static string TicketState(string ticket){try{string p=TicketPath(ticket);return p!=null&&File.Exists(p)?File.ReadAllText(p).Trim():"pending";}catch{return "pending";}}
 public static void TicketSet(string ticket,string state){try{string p=TicketPath(ticket);if(p==null)return;if(TicketState(ticket)=="cancelled"&&state!="cancelled")return;string t=p+"."+Guid.NewGuid().ToString("N")+".tmp";File.WriteAllText(t,state);if(File.Exists(p))File.Replace(t,p,null);else File.Move(t,p);}catch{}}


 public static long ChunkLength(Download d,int i){lock(Gate){if(i<0||i>=d.Segments||d.Total<=0)return 0;if(d.Pieces!=null&&d.Pieces.Count==d.Segments)return Interlocked.Read(ref d.Pieces[i].Length);long unit=d.Total/d.Segments;return i==d.Segments-1?d.Total-unit*i:unit;}}
 public static long ChunkReceived(Download d,int i){lock(Gate){if(d.Pieces!=null&&d.Pieces.Count==d.Segments&&i>=0&&i<d.Pieces.Count)return Interlocked.Read(ref d.Pieces[i].Received);var snapshot=d.ChunkBytes;if(snapshot!=null&&i>=0&&i<snapshot.Length)return Interlocked.Read(ref snapshot[i]);return i>=0&&i<d.Segments?Len(Part(d,i)):0;}}
 public static void InitChunks(Download d){lock(Gate){int n=Math.Max(1,d.Segments);var a=new long[n];for(int i=0;i<n;i++){a[i]=Len(Part(d,i));if(d.Pieces!=null&&d.Pieces.Count==d.Segments&&i<d.Pieces.Count)Interlocked.Exchange(ref d.Pieces[i].Received,a[i]);}d.ChunkBytes=a;}}
 static void InitLayout(Download d,bool reuse){lock(Gate){
  if(!d.Ranges){d.Pieces=new List<RangePiece>();return;}
  if(!reuse||d.Pieces==null||d.Pieces.Count==0){d.Pieces=new List<RangePiece>();long unit=d.Total/d.Segments;for(int i=0;i<d.Segments;i++){long first=unit*i;d.Pieces.Add(new RangePiece{Start=first,Length=i==d.Segments-1?d.Total-first:unit});}}
  ValidateLayout(d);
 }}
 public static void ValidateLayout(Download d){lock(Gate){
  if(!d.Ranges)return;if(d.Pieces==null||d.Pieces.Count!=d.Segments||d.Segments<=0||d.Segments>512)throw new InvalidDataException("Invalid saved range layout. Existing pieces retained.");
  long end=0;foreach(var p in d.Pieces.OrderBy(x=>x.Start)){if(p.Start!=end||p.Length<=0||p.Length>d.Total-end)throw new InvalidDataException("Range layout has a gap, overlap or invalid size. Existing pieces retained.");end+=p.Length;}if(end!=d.Total)throw new InvalidDataException("Incomplete saved range layout.");
  for(int i=0;i<d.Pieces.Count;i++)if(Len(Part(d,i))>d.Pieces[i].Length)throw new InvalidDataException("Saved piece exceeds its expected range.");
 }}
 static int[] AssemblyOrder(Download d){lock(Gate){if(!d.Ranges)return Enumerable.Range(0,d.Segments).ToArray();ValidateLayout(d);return Enumerable.Range(0,d.Segments).OrderBy(i=>d.Pieces[i].Start).ToArray();}}
 // Split only in validated range transfers. A new piece has a stable independent ID;
 // the original piece is shortened at a byte boundary under its write lock.
 // The scheduler commits the layout before any new worker writes the detached tail.
 static int SplitActiveRange(Download d,int index){
  lock(Gate){if(d.Pieces.Count>=512||index<0||index>=d.Pieces.Count)return -1;var p=d.Pieces[index];lock(p.Sync){
   long done=Interlocked.Read(ref p.Received),remaining=p.Length-done;
   if(remaining<1024*1024)return -1;
   long tail=remaining/2,newLength=p.Length-tail,offset=p.Start+newLength;
   if(newLength<done||tail<512*1024)return -1;
   int id=d.Pieces.Count;d.Pieces.Add(new RangePiece{Start=offset,Length=tail});p.Length=newLength;d.Segments=d.Pieces.Count;Interlocked.Increment(ref d.DynamicSplits);return id;
  }}
 }

 static bool IsDrive(string url){Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u))return false;return u.Host.Equals("drive.google.com",StringComparison.OrdinalIgnoreCase)||u.Host.Equals("drive.usercontent.google.com",StringComparison.OrdinalIgnoreCase);}
 static bool StrongValidator(string v){return !String.IsNullOrEmpty(v)&&v.Length>=2&&v[0]=='"'&&v[v.Length-1]=='"';}
 public static bool SameResource(Download d,string final,string validator,long total){
  if(d.Total!=total||String.IsNullOrEmpty(validator)||validator!=d.Validator)return false;
  if(final==d.FinalUrl)return true;
  if(!StrongValidator(validator)||!IsDrive(d.Url))return false;
  Uri a,b;if(!Uri.TryCreate(d.FinalUrl,UriKind.Absolute,out a)||!Uri.TryCreate(final,UriKind.Absolute,out b))return false;
  return a.Scheme=="https"&&b.Scheme=="https"&&a.Host.Equals(b.Host,StringComparison.OrdinalIgnoreCase)&&a.AbsolutePath==b.AbsolutePath&&(a.Host=="drive.usercontent.google.com"||a.Host=="drive.google.com"||a.Host.EndsWith(".googleusercontent.com",StringComparison.OrdinalIgnoreCase));
 }
 public static int ChooseTarget(int current,int maximum,double rate,ref double bestRate,ref int bestWorkers,ref bool done){
  if(done||rate<=0)return current;
  if(bestRate<=0||rate>bestRate*1.05){bestRate=rate;bestWorkers=current;}
  else if(rate<bestRate*.85){done=true;return bestWorkers;}
  if(current<maximum)return Math.Min(maximum,current+4);
  done=true;return bestWorkers;
 }

 public static void Setup(){Directory.CreateDirectory(Root); ServicePointManager.DefaultConnectionLimit=32; ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072; }
 public static string Dir(Download d){return Path.Combine(Root,d.Id);}
 public static string Part(Download d,int i){return Path.Combine(Dir(d),i.ToString("D2")+".part");}
 public static long Len(string p){return File.Exists(p)?new FileInfo(p).Length:0;}
 public static void Save(List<Download> jobs){lock(Gate){var p=Path.Combine(Root,"queue.xml");var tmp=p+".tmp";using(var f=File.Create(tmp))new XmlSerializer(typeof(List<Download>)).Serialize(f,jobs);if(File.Exists(p))File.Replace(tmp,p,p+".bak");else File.Move(tmp,p);}}
 public static List<Download> Load(){foreach(var p in new[]{Path.Combine(Root,"queue.xml"),Path.Combine(Root,"queue.xml.bak")})try{using(var f=File.OpenRead(p)){var a=(List<Download>)new XmlSerializer(typeof(List<Download>)).Deserialize(f); foreach(var d in a){if(d.State=="Downloading" || d.State=="Queued"||d.State=="Pausing")d.State="Paused";d.Received=d.State=="Complete"?d.Total:Count(d);if(d.State!="Complete")InitChunks(d);}return a;}}catch{}return new List<Download>();}
 public static long Count(Download d){long n=0;for(int i=0;i<Math.Max(1,d.Segments);i++)n+=Len(Part(d,i));return n;}
 public static Uri ValidUrl(string url){Uri u;if(!Uri.TryCreate(url,UriKind.Absolute,out u)||(u.Scheme!="https"&&u.Scheme!="http")||!String.IsNullOrEmpty(u.UserInfo))throw new Exception("Enter a valid HTTP or HTTPS download URL without embedded credentials.");return u;}

 public static Uri CanonicalDriveUrl(Uri u){
  if(!IsDrive(u.AbsoluteUri))return u;
  string id="",resource="";var match=Regex.Match(u.AbsolutePath,@"/file/d/([a-zA-Z0-9_-]+)(?:/|$)");
  if(match.Success)id=match.Groups[1].Value;
  if(u.AbsolutePath=="/download"||u.AbsolutePath=="/uc"||match.Success){foreach(string part in u.Query.TrimStart('?').Split('&')){var pair=part.Split(new[]{'='},2);if(pair.Length!=2)continue;string key=Uri.UnescapeDataString(pair[0]),val=Uri.UnescapeDataString(pair[1]);if(key=="id"&&id=="")id=val;else if(key=="resourcekey")resource=val;}}
  if(!Regex.IsMatch(id,@"^[A-Za-z0-9_-]+$"))return u;
  string publicUrl="https://drive.usercontent.google.com/download?id="+id+"&export=download&confirm=t";
  if(Regex.IsMatch(resource,@"^[A-Za-z0-9_-]+$"))publicUrl+="&resourcekey="+resource;
  return new Uri(publicUrl);
 }

 static HttpWebRequest Req(string url){var u=CanonicalDriveUrl(ValidUrl(url));var r=(HttpWebRequest)WebRequest.Create(u);r.UserAgent="ChariDownloadManager/1.0";r.KeepAlive=true;r.ServicePoint.ConnectionLeaseTimeout=-1;r.AllowAutoRedirect=true;r.MaximumAutomaticRedirections=8;r.Timeout=15000;r.ReadWriteTimeout=20000;r.AutomaticDecompression=DecompressionMethods.None;r.Headers[HttpRequestHeader.AcceptEncoding]="identity";return r;}
 static string Validator(HttpWebResponse r){var tag=r.Headers["ETag"];if(!String.IsNullOrEmpty(tag)&&!tag.StartsWith("W/"))return tag;return r.Headers["Last-Modified"]??"";}
 static void CheckEncoding(HttpWebResponse r){CheckDownloadResponse(r);var enc=r.Headers["Content-Encoding"];if(!String.IsNullOrWhiteSpace(enc)&&!enc.Equals("identity",StringComparison.OrdinalIgnoreCase))throw new IOException("Server sent unsupported encoded content.");}
 public static string DescribeDrivePage(string page){
  if(page.IndexOf("quota exceeded",StringComparison.OrdinalIgnoreCase)>=0||page.IndexOf("too many users",StringComparison.OrdinalIgnoreCase)>=0||page.IndexOf("download quota",StringComparison.OrdinalIgnoreCase)>=0)return "Google Drive download quota exceeded. Saved pieces retained. Wait until Google allows the download again, or obtain an authorized alternative copy.";
  if(page.IndexOf("sign in",StringComparison.OrdinalIgnoreCase)>=0||page.IndexOf("access denied",StringComparison.OrdinalIgnoreCase)>=0)return "Google Drive requires authorized browser access; use the browser or an authorized public link.";
  return "Google Drive returned a web page instead of file bytes. Saved pieces retained; retry when the direct file is available.";
 }
 static string ReadDriveError(HttpWebResponse r){try{using(var stream=r.GetResponseStream())using(var reader=new StreamReader(stream,Encoding.UTF8)){var b=new char[16384];int n=reader.ReadBlock(b,0,b.Length);return DescribeDrivePage(new string(b,0,n));}}catch{return DescribeDrivePage("");}}
 static void CheckDownloadResponse(HttpWebResponse r){
  var host=r.ResponseUri.Host.ToLowerInvariant();
  var type=r.ContentType??"";
  if(host=="accounts.google.com" || host.EndsWith(".accounts.google.com"))throw new InvalidDataException("Google Drive requires sign-in. Open the file in your browser and obtain an authorized direct link. No file was downloaded.");
  if((host=="drive.google.com" || host=="drive.usercontent.google.com") && type.StartsWith("text/html",StringComparison.OrdinalIgnoreCase) && String.IsNullOrWhiteSpace(r.Headers["Content-Disposition"]))throw new InvalidDataException(ReadDriveError(r));
 }
 static Match ParseRange(HttpWebResponse r){return Regex.Match(r.Headers["Content-Range"]??"",@"^bytes (\d+)-(\d+)/(\d+)$",RegexOptions.IgnoreCase);}
 static void ResetParts(Download d){for(int i=0;i<Math.Max(1,d.Segments);i++){var p=Part(d,i);if(File.Exists(p))File.Delete(p);}}
 public static bool BrowserMimeMatches(string reported,string actual,bool attachment,long expected){
  string a=(actual??"").Split(';')[0].Trim().ToLowerInvariant(),b=(reported??"").Split(';')[0].Trim().ToLowerInvariant();
  if(a=="text/html"||a=="application/xhtml+xml")return attachment&&(a==b);
  if(b!=""&&b!="application/octet-stream"&&a!=""&&a!="application/octet-stream"&&a!=b)return false;
  return expected>=0||attachment||(a!=""&&b!=""&&a==b&&a!="application/octet-stream");
 }
 static void ValidateBrowserResponse(Download d,HttpWebResponse response){
  if(String.IsNullOrWhiteSpace(d.BrowserTicket))return;
  bool attachment=(response.Headers["Content-Disposition"]??"").IndexOf("attachment",StringComparison.OrdinalIgnoreCase)>=0;
  if(!BrowserMimeMatches(d.ExpectedBrowserMime,response.ContentType,attachment,d.ExpectedBrowserLength))throw new InvalidDataException("Direct file type could not be verified against the browser download. The original browser transfer is retained.");
 }
 static void Probe(Download d,CancellationToken ct,Action changed){
  var r=Req(d.Url);r.AddRange(0,0);long total=-1;bool ranges=false;string validator="",final="";
  using(ct.Register(()=>r.Abort()))using(var response=(HttpWebResponse)r.GetResponse()){
   CheckEncoding(response);ValidateBrowserResponse(d,response);validator=Validator(response);final=response.ResponseUri.AbsoluteUri;
   if(response.StatusCode==HttpStatusCode.PartialContent){var m=ParseRange(response);if(!m.Success||m.Groups[1].Value!="0"||m.Groups[2].Value!="0")throw new IOException("Invalid byte-range probe.");total=long.Parse(m.Groups[3].Value);ranges=total>0;}
   else if(response.StatusCode==HttpStatusCode.OK){total=response.ContentLength;}else throw new IOException("Unexpected server response "+response.StatusCode);
  }
  ct.ThrowIfCancellationRequested();
  if(!String.IsNullOrWhiteSpace(d.BrowserTicket)&&d.ExpectedBrowserLength>=0&&total!=d.ExpectedBrowserLength)throw new IOException("Browser download size does not match direct response; use the original browser download.");
  int requested=Math.Max(1,Math.Min(16,d.Connections));
  long chunkGoal=IsDrive(d.Url)?128L*1024*1024:64L*1024*1024;
  int chunkLimit=IsDrive(d.Url)?64:256;
  int segments=ranges?(int)Math.Max(1,Math.Min(chunkLimit,Math.Max(Math.Min(requested*(IsDrive(d.Url)?2:4),Math.Max(1,total/(256*1024))),(total+chunkGoal-1)/chunkGoal))):1;
  bool same=ranges&&d.Ranges&&d.Segments>=1&&d.Segments<=512&&SameResource(d,final,validator,total);
  if(same)segments=d.Segments;
  bool reuse=same&&segments==d.Segments;
  if(!reuse){ResetParts(d);d.Pieces=new List<RangePiece>();}
  d.Total=total;d.Segments=segments;d.Ranges=ranges;d.Validator=validator;d.FinalUrl=final;
  InitLayout(d,reuse);InitChunks(d);Interlocked.Exchange(ref d.Received,Count(d));d.Stage="Downloading";changed();
 }
 static int NetworkRead(Stream input,byte[] buffer){try{return input.Read(buffer,0,buffer.Length);}catch(IOException ex){throw new TransientTransferException("Connection interrupted during file read.",ex);}catch(WebException ex){throw new TransientTransferException("Connection interrupted during file read.",ex);}}
 static void CheckDisk(Download d){try{long remaining=Math.Max(0,d.Total-Count(d));if(d.Total<=0)return;var partsDrive=new DriveInfo(Path.GetPathRoot(Dir(d)));var destDrive=new DriveInfo(Path.GetPathRoot(d.Destination));if(partsDrive.Name.Equals(destDrive.Name,StringComparison.OrdinalIgnoreCase)){if(partsDrive.AvailableFreeSpace<remaining+d.Total)throw new IOException("Not enough disk space for remaining pieces and final file.");}else if(partsDrive.AvailableFreeSpace<remaining||destDrive.AvailableFreeSpace<d.Total)throw new IOException("Not enough space on the download or destination drive.");}catch(ArgumentException){}}
 static void Segment(Download d,int i,CancellationToken ct){
  RangePiece piece;lock(Gate){piece=d.Pieces[i];}
  string p=Part(d,i);
  for(int retry=0;retry<4;retry++){
   ct.ThrowIfCancellationRequested();long offset=Len(p),requestedTarget;
   lock(piece.Sync){requestedTarget=piece.Length;if(offset>requestedTarget)throw new InvalidDataException("Invalid partial file length.");if(offset==requestedTarget)return;}
   long first=piece.Start,last=first+requestedTarget-1;
   var r=Req(d.FinalUrl);r.AddRange(first+offset,last);if(!String.IsNullOrEmpty(d.Validator))r.Headers["If-Range"]=d.Validator;
   try{
    using(ct.Register(()=>r.Abort()))using(var res=(HttpWebResponse)r.GetResponse()){
     CheckEncoding(res);ValidateBrowserResponse(d,res);var m=ParseRange(res);
     if(res.StatusCode!=HttpStatusCode.PartialContent||!m.Success||long.Parse(m.Groups[1].Value)!=first+offset||long.Parse(m.Groups[2].Value)!=last||long.Parse(m.Groups[3].Value)!=d.Total||(!String.IsNullOrEmpty(d.Validator)&&Validator(res)!=d.Validator)||(res.ContentLength>=0&&res.ContentLength!=requestedTarget-offset))throw new InvalidDataException("Server changed file or refused the requested range. Saved pieces retained.");
     bool shortened=false;
     using(var input=res.GetResponseStream())using(var output=new FileStream(p,FileMode.Append,FileAccess.Write,FileShare.Read,262144,FileOptions.SequentialScan)){
      var buf=new byte[262144];int n;
      while(true){
       ct.ThrowIfCancellationRequested();
       lock(piece.Sync){if(output.Length>=piece.Length){shortened=piece.Length<requestedTarget;break;}}
       n=NetworkRead(input,buf);if(n<=0)break;
       lock(piece.Sync){
        long remaining=piece.Length-output.Length;if(remaining<0)throw new InvalidDataException("Piece length exceeded.");
        if(n>remaining&&piece.Length==requestedTarget)throw new InvalidDataException("Server returned too many bytes.");
        int write=(int)Math.Min(n,remaining);
        if(write>0){output.Write(buf,0,write);Interlocked.Add(ref d.Received,write);Interlocked.Add(ref piece.Received,write);}
        if(output.Length>=piece.Length&&piece.Length<requestedTarget){shortened=true;break;}
       }
      }
     }
     if(shortened)r.Abort(); // do not drain the detached tail on the old connection
    }
    lock(piece.Sync){if(Len(p)!=piece.Length)throw new TransientTransferException("Connection ended before all requested bytes arrived.");}
    return;
   }catch(InvalidDataException){throw;}catch(TransientTransferException){ct.ThrowIfCancellationRequested();lock(piece.Sync){if(Len(p)==piece.Length)return;}Interlocked.Increment(ref d.TransientErrors);if(retry==3)throw;if(ct.WaitHandle.WaitOne(500*(1<<retry)))ct.ThrowIfCancellationRequested();}
   catch(WebException ex){ct.ThrowIfCancellationRequested();var response=ex.Response as HttpWebResponse;if(response!=null){int status=(int)response.StatusCode;response.Close();if(status==429||status==403||status==401||status==503)throw new InvalidDataException("Server refused or limited the transfer (HTTP "+status+"). Partial data preserved; wait before retrying.");}lock(piece.Sync){if(Len(p)==piece.Length)return;}Interlocked.Increment(ref d.TransientErrors);if(retry==3)throw;if(ct.WaitHandle.WaitOne(500*(1<<retry)))ct.ThrowIfCancellationRequested();}
   catch(Exception){ct.ThrowIfCancellationRequested();throw;}
  }
 }
 static void Sequential(Download d,CancellationToken ct){
  var r=Req(d.FinalUrl);using(ct.Register(()=>r.Abort()))using(var res=(HttpWebResponse)r.GetResponse()){
   CheckEncoding(res);ValidateBrowserResponse(d,res);if(res.StatusCode!=HttpStatusCode.OK)throw new IOException("Unexpected sequential response");if(d.Total>=0&&res.ContentLength>=0&&d.Total!=res.ContentLength)throw new IOException("Server file size changed");
   using(var input=res.GetResponseStream())using(var output=new FileStream(Part(d,0),FileMode.Create,FileAccess.Write,FileShare.Read)){var b=new byte[262144];int n;while((n=NetworkRead(input,b))>0){ct.ThrowIfCancellationRequested();if(d.Total>=0&&output.Length+n>d.Total)throw new IOException("Server sent too many bytes.");output.Write(b,0,n);Interlocked.Add(ref d.Received,n);Interlocked.Add(ref d.ChunkBytes[0],n);}}
  }
  if(d.Total>=0&&Len(Part(d,0))!=d.Total)throw new TransientTransferException("Connection ended before the complete file arrived.");if(d.Total<0)d.Total=Len(Part(d,0));
 }
 public static void Run(Download d,CancellationToken ct,Action changed){
  if(!String.IsNullOrEmpty(d.MediaFormat)){YouTube.Run(d,ct);return;}
  d.TransientErrors=0;d.TargetWorkers=0;Directory.CreateDirectory(Dir(d));if(File.Exists(d.Destination))throw new IOException("Destination already exists. Choose a new file name.");
  Probe(d,ct,changed);CheckDisk(d);
  if(d.Ranges){using(var linked=CancellationTokenSource.CreateLinkedTokenSource(ct)){
   int limit=Math.Max(1,Math.Min(Math.Min(IsDrive(d.Url)?8:16,d.Connections),d.Segments)),initial=IsDrive(d.Url)?4:8;
   bool canSplit=!IsDrive(d.Url)&&d.AutoTune&&!String.IsNullOrEmpty(d.Validator);
   d.DynamicSplits=0;d.TargetWorkers=d.AutoTune&&limit>initial?initial:limit;
   var waiting=new List<int>(Enumerable.Range(0,d.Segments).Where(i=>ChunkReceived(d,i)<ChunkLength(d,i)));
   var active=new HashSet<int>();var sg=new object();
   double best=0;int bestWorkers=d.TargetWorkers;bool tuned=!d.AutoTune||limit<=initial;long prev=Interlocked.Read(ref d.Received);var watch=Stopwatch.StartNew();long lastMs=0;int busy=0;
   using(var tuner=new System.Threading.Timer(_=>{
    if(Interlocked.Exchange(ref busy,1)!=0)return;try{if(tuned||linked.IsCancellationRequested)return;long ms=watch.ElapsedMilliseconds;long now=Interlocked.Read(ref d.Received);double rate=Math.Max(0,(now-prev)*1000.0/Math.Max(1,ms-lastMs));prev=now;lastMs=ms;
    lock(sg){
     if(waiting.Count<d.TargetWorkers){tuned=true;return;}
     if(d.TransientErrors>0){tuned=true;Interlocked.Exchange(ref d.TargetWorkers,Math.Min(d.TargetWorkers,initial));Monitor.PulseAll(sg);return;}
     int cap=ChooseTarget(d.TargetWorkers,limit,rate,ref best,ref bestWorkers,ref tuned);Interlocked.Exchange(ref d.TargetWorkers,cap);Monitor.PulseAll(sg);
    }
    }finally{Interlocked.Exchange(ref busy,0);}
   },null,4000,4000)){
   var tasks=Enumerable.Range(0,limit).Select(w=>Task.Factory.StartNew(()=>{try{while(true){
    linked.Token.ThrowIfCancellationRequested();int i=-1;
    lock(sg){
     while(i<0){
      linked.Token.ThrowIfCancellationRequested();
      if(waiting.Count==0&&active.Count==0)return;
      if(w>=Thread.VolatileRead(ref d.TargetWorkers)){Monitor.Wait(sg,150);continue;}
      if(waiting.Count>0){
       i=waiting.OrderByDescending(j=>ChunkLength(d,j)-ChunkReceived(d,j)).ThenBy(j=>j).First();
       waiting.Remove(i);active.Add(i);break;
      }
      if(canSplit&&active.Count>0&&d.TransientErrors==0){
       foreach(int candidate in active.OrderByDescending(j=>ChunkLength(d,j)-ChunkReceived(d,j)).ToArray()){
        int newId=SplitActiveRange(d,candidate);if(newId<0)continue;
        // Commit geometry before a detached byte is fetched. The Gate is not held here.
        changed();i=newId;active.Add(i);Monitor.PulseAll(sg);break;
       }
       if(i>=0)break;
      }
      Monitor.Wait(sg,100);
     }
    }
    Interlocked.Increment(ref d.WorkersActive);
    try{Segment(d,i,linked.Token);}
    finally{Interlocked.Decrement(ref d.WorkersActive);lock(sg){active.Remove(i);Monitor.PulseAll(sg);}}
   }}catch{linked.Cancel();lock(sg)Monitor.PulseAll(sg);throw;}},CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default)).ToArray();
   try{Task.WaitAll(tasks);}catch(AggregateException ex){ct.ThrowIfCancellationRequested();var real=ex.Flatten().InnerExceptions.FirstOrDefault(x=>!(x is OperationCanceledException));throw real??ex;}
   }
  }}
  else {d.TargetWorkers=1;Interlocked.Increment(ref d.WorkersActive);try{for(int attempt=0;;attempt++){try{Sequential(d,ct);break;}catch(TransientTransferException){ct.ThrowIfCancellationRequested();if(attempt>=1)throw;ResetParts(d);InitChunks(d);Interlocked.Exchange(ref d.Received,0);Interlocked.Increment(ref d.TransientErrors);if(ct.WaitHandle.WaitOne(1000))ct.ThrowIfCancellationRequested();}}}finally{Interlocked.Decrement(ref d.WorkersActive);}}
  ct.ThrowIfCancellationRequested();
  if(Count(d)!=d.Total)throw new IOException("Final download size mismatch.");
  d.Stage="Assembling";string tmp=d.Destination+".chari-"+d.Id+".tmp";
  try{using(var o=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,1048576,FileOptions.SequentialScan)){foreach(int i in AssemblyOrder(d)){ct.ThrowIfCancellationRequested();if(File.Exists(Part(d,i)))using(var f=File.OpenRead(Part(d,i)))f.CopyTo(o,1048576);}o.Flush(true);}
   ct.ThrowIfCancellationRequested();if(Len(tmp)!=d.Total)throw new IOException("Assembly size mismatch.");AttachmentProtection.MarkInternet(tmp,d.Url);File.Move(tmp,d.Destination);try{AttachmentProtection.CheckSavedFile(d.Destination,d.Url);if(Len(d.Destination)!=d.Total)throw new AttachmentSecurityException("Windows removed or changed the downloaded file.");}catch(AttachmentSecurityException){if(File.Exists(d.Destination)){string blocked=d.Destination+".chari-blocked-"+d.Id;try{File.Move(d.Destination,blocked);}catch{}}throw;}ct.ThrowIfCancellationRequested();
  }catch{if(File.Exists(tmp))try{File.Delete(tmp);}catch{}throw;}
  d.State="Complete";d.Received=d.Total;changed();try{ResetParts(d);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
}

public sealed class ChunkView:Panel {
 public Download Job;
 public ChunkView(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.White;Height=70;}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;var d=Job;if(d!=null&&!String.IsNullOrEmpty(d.MediaFormat)){TextRenderer.DrawText(g,"YouTube  |  "+d.MediaFormat.ToUpperInvariant()+"  |  "+(d.Error==""?"Source format "+d.MediaSelector:d.Error),Font,new Rectangle(8,5,Math.Max(1,Width-16),Math.Max(1,Height-5)),Color.SlateGray,TextFormatFlags.WordBreak);return;}if(d==null||d.Segments<1){TextRenderer.DrawText(g,"Select a download to inspect its chunks",Font,new Point(8,13),Color.SlateGray);return;}
  int n=d.Segments;int gap=3;int cols=Math.Min(n,Math.Max(8,(Width-16)/15));int rows=(n+cols-1)/cols;int w=Math.Max(3,(Width-16-(cols-1)*gap)/cols),h=Math.Max(2,Math.Min(12,(Height-12-(rows-1)*gap)/Math.Max(1,rows)));
  for(int i=0;i<n;i++){int x=8+(i%cols)*(w+gap),y=6+(i/cols)*(h+gap);if(y+h>Height)break;long target=Engine.ChunkLength(d,i),got=d.State=="Complete"?target:Engine.ChunkReceived(d,i);double ratio=target>0?Math.Max(0,Math.Min(1,got/(double)target)):0;using(var b=new SolidBrush(Color.FromArgb(226,232,240)))g.FillRectangle(b,x,y,w,h);if(ratio>0)using(var b=new SolidBrush(ratio>=1?Color.FromArgb(24,161,114):Color.FromArgb(37,114,210)))g.FillRectangle(b,x,y,Math.Max(1,(int)(w*ratio)),h);}
 }
}
public sealed class DownloadDialog:Form {
 public string Destination;public int Parts;public bool StartNow,Automatic;
 TextBox path=new TextBox();NumericUpDown count=new NumericUpDown();CheckBox auto=new CheckBox{Text="Auto-tune for stable throughput",Checked=true,AutoSize=true,Padding=new Padding(6,4,0,0)};
 readonly string media; readonly Func<string,bool> reserved; public DownloadDialog(string link,string name,long expected,int defaultParts,Func<string,bool> reserved=null,string media=""){ this.reserved=reserved;this.media=media;
  Text="New download | Chari";Size=new Size(660,330);MinimumSize=Size;MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10);BackColor=Color.FromArgb(248,250,252);
  var table=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(18),ColumnCount=2,RowCount=6};table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,110));
  for(int i=0;i<6;i++)table.RowStyles.Add(new RowStyle(i==2?SizeType.Percent:SizeType.Absolute,i==0?38:i==1?30:i==2?100:i==3?34:i==4?38:47));
  var title=new Label{Text="Download information",Font=new Font("Segoe UI",18,FontStyle.Bold),ForeColor=Color.FromArgb(20,35,61),Dock=DockStyle.Fill};table.Controls.Add(title,0,0);table.SetColumnSpan(title,2);
  var host=new Label{Text=Engine.ValidUrl(link).Host+"     |     "+(expected>0?MainForm.FormatBytes(expected):"Size checked when started"),Dock=DockStyle.Fill,ForeColor=Color.SlateGray};table.Controls.Add(host,0,1);table.SetColumnSpan(host,2);
  var desc=new Label{Text="Save as",Dock=DockStyle.Bottom,Font=new Font("Segoe UI",10,FontStyle.Bold)};table.Controls.Add(desc,0,2);
  path.Text=UniquePath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads",name),reserved);path.Dock=DockStyle.Fill;table.Controls.Add(path,0,3);
  var browse=new Button{Text="Browse…",Dock=DockStyle.Fill};browse.Click+=(s,e)=>{using(var d=new SaveFileDialog{FileName=Path.GetFileName(path.Text),InitialDirectory=Path.GetDirectoryName(path.Text),AddExtension=false,OverwritePrompt=true})if(d.ShowDialog(this)==DialogResult.OK)path.Text=d.FileName;};table.Controls.Add(browse,1,3);
  var options=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};options.Controls.Add(new Label{Text="Maximum connections",AutoSize=true,Padding=new Padding(0,5,0,0)});count.Minimum=1;count.Maximum=16;count.Value=Math.Max(1,Math.Min(16,defaultParts));count.Width=60;options.Controls.Add(count);options.Controls.Add(auto);table.Controls.Add(options,0,4);table.SetColumnSpan(options,2);
  if(media!=""){title.Text="Save YouTube file";host.Text="YouTube   |   "+media.ToUpperInvariant()+"   |   "+(expected>0?"About "+MainForm.FormatBytes(expected):"Size unknown");options.Controls.Clear();options.Controls.Add(new Label{Text="Save only media you have permission to download. Choose an NTFS folder.",AutoSize=true});}
  var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};var now=new Button{Text="Start download",BackColor=Color.FromArgb(25,111,201),ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Width=135,Height=35};var later=new Button{Text="Download later",Width=130,Height=35};var abort=new Button{Text="Cancel",Width=80,Height=35,DialogResult=DialogResult.Cancel};now.Click+=(s,e)=>Accept(true);later.Click+=(s,e)=>Accept(false);buttons.Controls.Add(now);buttons.Controls.Add(later);buttons.Controls.Add(abort);table.Controls.Add(buttons,0,5);table.SetColumnSpan(buttons,2);Controls.Add(table);AcceptButton=now;CancelButton=abort;
 }
 public static string UniquePath(string path,Func<string,bool> reserved=null){if(!File.Exists(path)&&!Directory.Exists(path)&&(reserved==null||!reserved(path)))return path;string dir=Path.GetDirectoryName(path),stem=Path.GetFileNameWithoutExtension(path),ext=Path.GetExtension(path);for(int i=0;i<10000;i++){string alt=Path.Combine(dir,stem+"-Chari"+(i==0?"":"-"+i)+ext);if(!File.Exists(alt)&&!Directory.Exists(alt)&&(reserved==null||!reserved(alt)))return alt;}throw new IOException("No available destination name.");} void Accept(bool start){try{string v=path.Text.Trim();if(!Path.IsPathRooted(v))throw new IOException("Use an absolute save path.");v=Path.GetFullPath(v);if(media!=""&&!Path.GetExtension(v).Equals("."+media,StringComparison.OrdinalIgnoreCase))throw new IOException("Use the selected file extension ."+media);if(!Directory.Exists(Path.GetDirectoryName(v)))throw new IOException("The destination folder does not exist.");if(File.Exists(v)||Directory.Exists(v)||(reserved!=null&&reserved(v))){v=UniquePath(v,reserved);path.Text=v;}Destination=v;Parts=(int)count.Value;StartNow=start;Automatic=auto.Checked;DialogResult=DialogResult.OK;Close();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Save destination",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
}
public class MainForm:Form {
 List<Download> jobs;ListView list=new ListView();TextBox url=new TextBox(),search=new TextBox();NumericUpDown connections=new NumericUpDown();Label status=new Label(),overview=new Label(),details=new Label(),detailTitle=new Label();ProgressBar progress=new ProgressBar();ChunkView chunks=new ChunkView();ListBox categories=new ListBox();System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 TorrentPanel torrents; readonly TabControl tabs=new TabControl(); readonly TabPage httpTab=new TabPage("Files and media"),torTab=new TabPage("Torrents / Magnets"); Download active;CancellationTokenSource cancel;long previous;DateTime last=DateTime.Now;Queue<Tuple<DateTime,long>> readings=new Queue<Tuple<DateTime,long>>();bool closing=false,browserDialog=false;
 static readonly Color Navy=Color.FromArgb(21,39,66),Blue=Color.FromArgb(30,110,204),Pale=Color.FromArgb(241,245,249),Muted=Color.FromArgb(91,112,135);
 public MainForm(){
  Text="Chari Download Manager 2.2.2";Size=new Size(1330,790);MinimumSize=new Size(900,590);StartPosition=FormStartPosition.CenterScreen;Font=new Font("Segoe UI",10);BackColor=Pale;
  jobs=Engine.Load();
  var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Margin=new Padding(0),Padding=new Padding(0)};root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,64));root.RowStyles.Add(new RowStyle(SizeType.Absolute,52));root.RowStyles.Add(new RowStyle(SizeType.Absolute,52));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
  var header=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Navy,Padding=new Padding(18,0,18,0),ColumnCount=2,Margin=new Padding(0)};header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,65));header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,35));
  header.Controls.Add(new Label{Text="CHARI  |  Download Manager",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Segoe UI",21,FontStyle.Bold),ForeColor=Color.White},0,0);overview.Dock=DockStyle.Fill;overview.TextAlign=ContentAlignment.MiddleRight;overview.ForeColor=Color.FromArgb(184,216,255);header.Controls.Add(overview,1,0);root.Controls.Add(header,0,0);
  var urlRow=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Color.White,Padding=new Padding(12,8,12,8),ColumnCount=6,RowCount=1,Margin=new Padding(0)};urlRow.RowStyles.Add(new RowStyle(SizeType.Percent,100));urlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,55));urlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));urlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,98));urlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,60));urlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,126));urlRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,75));
  urlRow.Controls.Add(new Label{Text="URL",TextAlign=ContentAlignment.MiddleLeft,Dock=DockStyle.Fill,ForeColor=Muted},0,0);url.Dock=DockStyle.Fill;url.Font=new Font("Segoe UI",11);urlRow.Controls.Add(url,1,0);urlRow.Controls.Add(new Label{Text="Connections",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleRight,ForeColor=Muted},2,0);connections.Minimum=1;connections.Maximum=16;connections.Value=16;connections.Dock=DockStyle.Fill;urlRow.Controls.Add(connections,3,0);urlRow.Controls.Add(MakeButton("Add URL",Add,true),4,0);urlRow.Controls.Add(MakeButton("Paste",()=>{if(Clipboard.ContainsText())url.Text=Clipboard.GetText();},false),5,0);root.Controls.Add(urlRow,0,1);
  var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,BackColor=Pale,Padding=new Padding(12,5,12,4),AutoScroll=true,WrapContents=false,Margin=new Padding(0)};Toolbar(bar,"Torrents",()=>ShowTorrents(),true);Toolbar(bar,"Resume",Resume,true);Toolbar(bar,"Pause",Pause,false);Toolbar(bar,"Start queue",StartQueue,false);Toolbar(bar,"Pause all",PauseAll,false);Toolbar(bar,"Open file",OpenFile,false);Toolbar(bar,"Open folder",OpenFolder,false);Toolbar(bar,"Remove",RemoveItem,false);Toolbar(bar,"Properties",Properties,false);Toolbar(bar,"Set connections",SetConnections,false);root.Controls.Add(bar,0,2);
  var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Padding=new Padding(10,0,10,8),Margin=new Padding(0)};body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  var side=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Color.White,RowCount=4,ColumnCount=1,Padding=new Padding(10),Margin=new Padding(0,0,8,0)};side.RowStyles.Add(new RowStyle(SizeType.Absolute,35));side.RowStyles.Add(new RowStyle(SizeType.Percent,100));side.RowStyles.Add(new RowStyle(SizeType.Absolute,25));side.RowStyles.Add(new RowStyle(SizeType.Absolute,32));var cl=new Label{Text="LIBRARY",Dock=DockStyle.Fill,ForeColor=Muted,Font=new Font("Segoe UI",10,FontStyle.Bold)};side.Controls.Add(cl,0,0);
  categories.BorderStyle=BorderStyle.None;categories.Dock=DockStyle.Fill;categories.Font=new Font("Segoe UI",11);categories.IntegralHeight=false;categories.Items.AddRange(new object[]{"All downloads","Active","Paused / queued","Completed","Failed","Video","Archives","Documents","Audio","Images","Programs","Other"});categories.SelectedIndex=0;categories.SelectedIndexChanged+=(s,e)=>RefreshList();side.Controls.Add(categories,0,1);side.Controls.Add(new Label{Text="Search downloads",Dock=DockStyle.Top,ForeColor=Muted},0,2);search.Dock=DockStyle.Bottom;search.TextChanged+=(s,e)=>RefreshList();side.Controls.Add(search,0,3);body.Controls.Add(side,0,0);
  var main=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,BackColor=Color.White,Margin=new Padding(0)};main.RowStyles.Add(new RowStyle(SizeType.Percent,100));main.RowStyles.Add(new RowStyle(SizeType.Absolute,186));
  list.Dock=DockStyle.Fill;list.View=View.Details;list.FullRowSelect=true;list.MultiSelect=false;list.HideSelection=false;list.BorderStyle=BorderStyle.None;list.GridLines=false;list.Font=new Font("Segoe UI",10);list.Columns.Add("File name",260);list.Columns.Add("Category",100);list.Columns.Add("Status",116);list.Columns.Add("Size",90);list.Columns.Add("Completed",105);list.Columns.Add("Speed / Mbps",170);list.Columns.Add("Time left",100);list.Columns.Add("Saved to / message",320);list.SelectedIndexChanged+=(s,e)=>RenderDetails();list.DoubleClick+=(s,e)=>Properties();main.Controls.Add(list,0,0);
  var info=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(12,8,12,6),BackColor=Color.White,Margin=new Padding(0)};info.RowStyles.Add(new RowStyle(SizeType.Absolute,29));info.RowStyles.Add(new RowStyle(SizeType.Absolute,26));info.RowStyles.Add(new RowStyle(SizeType.Absolute,25));info.RowStyles.Add(new RowStyle(SizeType.Percent,100));info.RowStyles.Add(new RowStyle(SizeType.Absolute,24));detailTitle.Font=new Font("Segoe UI",12,FontStyle.Bold);detailTitle.Dock=DockStyle.Fill;details.Dock=DockStyle.Fill;details.ForeColor=Muted;progress.Dock=DockStyle.Fill;progress.Margin=new Padding(0,4,0,4);progress.Maximum=1000;chunks.Dock=DockStyle.Fill;info.Controls.Add(detailTitle,0,0);info.Controls.Add(details,0,1);info.Controls.Add(progress,0,2);info.Controls.Add(chunks,0,3);info.Controls.Add(new Label{Text="CHUNK MAP     Green: complete     Blue: partial     Gray: waiting",ForeColor=Muted,Dock=DockStyle.Fill,Font=new Font("Segoe UI",9)},0,4);main.Controls.Add(info,0,1);body.Controls.Add(main,1,0);root.Controls.Add(body,0,3);
  status.Dock=DockStyle.Fill;status.BackColor=Navy;status.ForeColor=Color.White;status.Padding=new Padding(12,0,0,0);status.TextAlign=ContentAlignment.MiddleLeft;root.Controls.Add(status,0,4);tabs.Dock=DockStyle.Fill;tabs.Font=new Font("Segoe UI",11,FontStyle.Bold);tabs.Padding=new Point(18,6);httpTab.Controls.Add(root);tabs.TabPages.Add(httpTab);tabs.TabPages.Add(torTab);Controls.Add(tabs);tabs.SelectedIndexChanged+=(s,e)=>{if(tabs.SelectedTab==torTab)try{EnsureTorrents();}catch(Exception x){MessageBox.Show(this,x.Message,"Torrent engine",MessageBoxButtons.OK,MessageBoxIcon.Warning);tabs.SelectedTab=httpTab;}};
  RefreshList();timer.Interval=500;timer.Tick+=(s,e)=>{UpdateSpeed();RefreshList();if(active!=null&&Engine.TicketState(active.BrowserTicket)=="cancelled")cancel.Cancel();if(active==null&&!closing)Next();CheckBrowserInbox();};timer.Start();
  FormClosing+=(s,e)=>{if(active!=null){closing=true;PauseAll();e.Cancel=true;status.Text="Pausing safely before closing.";}else{Save();if(torrents!=null)torrents.Shutdown();}};
 }
 Button MakeButton(string label,Action action,bool strong){var b=new Button{Text=label,Dock=DockStyle.Fill,AutoSize=true,Height=34,FlatStyle=FlatStyle.Flat,BackColor=strong?Blue:Color.White,ForeColor=strong?Color.White:Navy,Padding=new Padding(8,0,8,0),Margin=new Padding(3)};b.FlatAppearance.BorderColor=strong?Blue:Color.FromArgb(205,216,229);b.Click+=(s,e)=>{try{action();}catch(Exception x){MessageBox.Show(this,x.Message,"Chari",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};return b;}
 void Toolbar(FlowLayoutPanel p,string text,Action a,bool strong){var b=MakeButton(text,a,strong);b.Dock=DockStyle.None;p.Controls.Add(b);}
 Download Selected(){return list.SelectedItems.Count==0?null:(Download)list.SelectedItems[0].Tag;}
 static string Category(Download d){string ext=Path.GetExtension(d.Destination).ToLowerInvariant();if(new[]{".mp4",".mov",".mkv",".avi",".webm",".mxf",".m4v"}.Contains(ext))return "Video";if(new[]{".zip",".rar",".7z",".tar",".gz"}.Contains(ext))return "Archives";if(new[]{".pdf",".doc",".docx",".xlsx",".pptx",".txt",".csv"}.Contains(ext))return "Documents";if(new[]{".wav",".mp3",".flac",".aac",".m4a",".ogg"}.Contains(ext))return "Audio";if(new[]{".png",".jpg",".jpeg",".webp",".tif",".tiff",".psd"}.Contains(ext))return "Images";if(new[]{".exe",".msi",".iso",".apk"}.Contains(ext))return "Programs";return "Other";}
 bool VisibleJob(Download d){string key=categories.SelectedItem as string??"All downloads";if(!String.IsNullOrWhiteSpace(search.Text)&&Path.GetFileName(d.Destination).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)<0)return false;if(key=="All downloads")return true;if(key=="Active")return d==active;if(key=="Paused / queued")return d.State=="Paused"||d.State=="Queued"||d.State=="Waiting";if(key=="Completed")return d.State=="Complete";if(key=="Failed")return d.State=="Failed"||d.State=="Blocked";return Category(d)==key;}
 void EnsureTorrents(){if(torrents==null||torrents.IsDisposed){torrents=new TorrentPanel();torrents.Dock=DockStyle.Fill;torTab.Controls.Add(torrents);}} void ShowTorrents(string source=""){EnsureTorrents();tabs.SelectedTab=torTab;if(source!="")torrents.AddSource(source);} void Add(){if(browserDialog)return;browserDialog=true;try{string source=url.Text.Trim();if(TorrentEngine.IsMagnet(source)){ShowTorrents(source);url.Clear();}else AddUrl(source,"");}finally{browserDialog=false;}}
 bool DestinationReserved(string path){return jobs.Any(j=>String.Equals(j.Destination,path,StringComparison.OrdinalIgnoreCase));}
 bool AddUrl(string link,string suggested,string ticket="",long expected=0,string mime="",string media="",string selector=""){
  Uri u=Engine.ValidUrl(link);
  string video=YouTube.VideoId(link);
  if(media!=""){YouTube.Validate(media,selector);YouTube.CheckTools();YouTube.Url(video);}
  else if(video!=null&&ticket==""){
   using(var picker=new MediaPicker(video)){
    if(picker.ShowDialog(this)!=DialogResult.OK)return false;
    var selected=picker.Choice;
    return AddUrl(YouTube.Url(video),YouTube.FileName(picker.VideoTitle,video,selected.format),"",selected.bytes,"",selected.format,selected.selector);
   }
  }
  string name=Uri.UnescapeDataString(u.Segments.LastOrDefault()??"download.bin").Trim('/');if(!String.IsNullOrWhiteSpace(suggested))name=Path.GetFileName(suggested);if(String.IsNullOrWhiteSpace(name)||name=="."||name==".."||name=="view"||name=="download")name="download.bin";foreach(char c in Path.GetInvalidFileNameChars())name=name.Replace(c,'_');
  using(var d=new DownloadDialog(link,name,expected,(int)connections.Value,DestinationReserved,media)){
   if(d.ShowDialog(this)!=DialogResult.OK||Engine.TicketState(ticket)=="cancelled")return false;
   if(DestinationReserved(d.Destination))throw new IOException("Destination changed while confirming. Please choose another name.");
   var job=new Download{Url=u.AbsoluteUri,Destination=d.Destination,MediaFormat=media,MediaSelector=selector,Total=media!=""&&expected>0?expected:-1,Connections=media!=""?4:d.Parts,AutoTune=media==""&&d.Automatic,BrowserTicket=ticket,ExpectedBrowserLength=expected,ExpectedBrowserMime=mime,State=d.StartNow?"Queued":"Waiting"};jobs.Add(job);Save();tabs.SelectedTab=httpTab;search.Clear();Engine.TicketSet(ticket,"accepted");url.Clear();categories.SelectedIndex=0;RefreshList();foreach(ListViewItem item in list.Items)if(item.Tag==job)item.Selected=true;if(d.StartNow)Next();return true;
  }
 }
 void CheckBrowserInbox(){
  if(closing||browserDialog)return;string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"BrowserInbox");if(!Directory.Exists(dir))return;
  string file=Directory.GetFiles(dir,"*.request").OrderBy(x=>File.GetCreationTimeUtc(x)).FirstOrDefault();if(file==null)return;browserDialog=true;string ticket="";
  try{if(DateTime.UtcNow-File.GetCreationTimeUtc(file)>TimeSpan.FromMinutes(10)||new FileInfo(file).Length>32768){File.Delete(file);return;}var d=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(file));File.Delete(file);ticket=d.ContainsKey("ticket")?d["ticket"]:"";long expected=0;if(d.ContainsKey("expected"))Int64.TryParse(d["expected"],out expected);if(Engine.TicketState(ticket)=="cancelled")return;string link=d.ContainsKey("url")?d["url"]:"";string name=d.ContainsKey("name")?d["name"]:"";if(d.ContainsKey("kind")&&d["kind"]=="youtube"){if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;Activate();AddUrl(link,name,"",expected,"",d["format"],d["selector"]);return;}if(d.ContainsKey("kind")&&d["kind"]=="torrent"){if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;Activate();ShowTorrents(link);return;}Engine.ValidUrl(link);if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;Activate();Engine.TicketSet(ticket,"confirming");if(!AddUrl(link,name,ticket,expected,d.ContainsKey("mime")?d["mime"]:""))Engine.TicketSet(ticket,"cancelled");}
  catch(Exception ex){Engine.TicketSet(ticket,"failed");MessageBox.Show(this,ex.Message,"Browser handoff",MessageBoxButtons.OK,MessageBoxIcon.Warning);}finally{browserDialog=false;}
 }
 void Save(){Engine.Save(jobs);}
 void Pause(){var d=Selected()??active;if(d==active&&active!=null){active.State="Pausing";cancel.Cancel();}else if(d!=null&&d.State=="Queued"){d.State="Waiting";Save();RefreshList();}}
 void PauseAll(){foreach(var j in jobs)if(j.State=="Queued")j.State="Waiting";if(active!=null){active.State="Pausing";cancel.Cancel();}Save();RefreshList();}
 void Resume(){var d=Selected();if(d==null||d==active||d.State=="Complete"||d.State=="Blocked")return;if(Engine.TicketState(d.BrowserTicket)=="cancelled"){MessageBox.Show(this,"The original browser download was restored. Add the direct URL again if you want to try a fresh transfer.");return;}d.State="Queued";d.Error="";Save();RefreshList();Next();}
 void StartQueue(){foreach(var d in jobs)if(d.State=="Waiting"||d.State=="Paused"){if(Engine.TicketState(d.BrowserTicket)!="cancelled"){d.State="Queued";d.Error="";}}Save();RefreshList();Next();}
 void OpenFile(){var d=Selected();if(d!=null&&d.State=="Complete"&&File.Exists(d.Destination))Process.Start(new ProcessStartInfo(d.Destination){UseShellExecute=true});}
 void OpenFolder(){var d=Selected();if(d!=null&&Directory.Exists(Path.GetDirectoryName(d.Destination)))Process.Start("explorer.exe","\""+Path.GetDirectoryName(d.Destination)+"\"");}
 void RemoveItem(){var d=Selected();if(d==null||d==active)return;if(MessageBox.Show(this,"Remove this entry from the queue? Saved files and partial data are kept.","Remove entry",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;Engine.TicketSet(d.BrowserTicket,"cancelled");jobs.Remove(d);Save();RefreshList();}
 void SetConnections(){var d=Selected();if(d!=null&&d.MediaFormat!=""){MessageBox.Show(this,"Media uses up to four simultaneous fragments when supported.");return;}if(d==null||d==active||d.State=="Complete"||d.State=="Blocked")return;d.Connections=(int)connections.Value;Save();RefreshList();MessageBox.Show(this,"Maximum connections updated to "+d.Connections+". Existing verified chunks are preserved.","Connections",MessageBoxButtons.OK,MessageBoxIcon.Information);}
 void Properties(){var d=Selected();if(d==null)return;MessageBox.Show(this,Path.GetFileName(d.Destination)+"\n\nCategory: "+Category(d)+"\nStatus: "+d.State+"\nSize: "+FormatBytes(d.Total)+"\nReceived: "+FormatBytes(d.Received)+"\nSource: "+Engine.ValidUrl(d.Url).Host+"\nSave location: "+d.Destination+(d.MediaFormat!=""?"\nMedia: "+d.MediaFormat.ToUpperInvariant()+" (source "+d.MediaSelector+")\nResume: When supported by the source":"\nMax connections: "+d.Connections+"\nChunks: "+d.Segments+"\nResume supported: "+(d.Ranges&&!String.IsNullOrEmpty(d.Validator)?"Yes":"Not confirmed"))+"\n"+d.Error,"Download properties",MessageBoxButtons.OK,MessageBoxIcon.Information);}
 void Next(){
  if(active!=null||closing)return;var d=jobs.FirstOrDefault(j=>j.State=="Queued");if(d==null)return;
  if(Engine.TicketState(d.BrowserTicket)=="cancelled"){d.State="Waiting";d.Error="Original browser download restored.";Save();return;}
  active=d;cancel=new CancellationTokenSource();var ct=cancel.Token;d.State="Downloading";d.Stage="Checking server";Engine.TicketSet(d.BrowserTicket,"accepted");d.Error="";d.Speed=0;previous=d.Received;last=DateTime.Now;readings.Clear();readings.Enqueue(Tuple.Create(last,previous));Save();
  Task.Factory.StartNew(()=>{string result="Complete",error="";try{Engine.Run(d,ct,()=>{Invoke(new Action(()=>{if(active==d)Save();}));});}catch(AttachmentSecurityException ex){result="Blocked";error=ex.Message;}catch(Exception ex){result=ct.IsCancellationRequested?"Paused":"Failed";error=ct.IsCancellationRequested&&!String.IsNullOrEmpty(d.MediaFormat)?"Paused. Resume will reuse partial media when available.":ct.IsCancellationRequested?(d.Ranges&&d.Validator!=""?"Resume available":"Starts over if server has no stable resume validator."):ex.Message;}
   BeginInvoke(new Action(()=>{d.State=result;d.Stage=result;Engine.TicketSet(d.BrowserTicket,result=="Complete"?"complete":result=="Blocked"?"blocked":result=="Failed"?"failed":"accepted");d.Error=error;d.Speed=0;active=null;cancel.Dispose();cancel=null;Save();RefreshList();if(closing)Close();else{if(result=="Complete"&&Path.GetExtension(d.Destination).Equals(".torrent",StringComparison.OrdinalIgnoreCase))try{ShowTorrents(d.Destination);}catch(Exception x){MessageBox.Show(this,x.Message,"Torrent import");}Next();}}));});
 }
 void UpdateSpeed(){if(active==null)return;var now=DateTime.Now;long rec=Interlocked.Read(ref active.Received);if(rec<previous)readings.Clear();readings.Enqueue(Tuple.Create(now,rec));while(readings.Count>2&&(now-readings.Peek().Item1).TotalSeconds>5)readings.Dequeue();var oldest=readings.Peek();active.Speed=active.Stage=="Assembling"?0:Math.Max(0,(rec-oldest.Item2)/Math.Max(.01,(now-oldest.Item1).TotalSeconds));previous=rec;last=now;}
 static string SpeedText(double rate){return rate>0?FormatBytes((long)rate)+"/s · "+(rate*8/1000000.0).ToString("0.0")+" Mbps":"0 Mbps";}
 public static string FormatBytes(long n){if(n<0)return "Unknown";string[] u={"B","KiB","MiB","GiB","TiB"};double v=n;int i=0;while(v>=1024&&i<u.Length-1){v/=1024;i++;}return v.ToString(i==0?"0":"0.0")+" "+u[i];}
 string Eta(Download d,long received){if(d.Speed<=0||d.Total<=received||d.Stage=="Assembling")return "—";double seconds=(d.Total-received)/d.Speed;return seconds>86400?"> 1 day":TimeSpan.FromSeconds(seconds).ToString(@"hh\:mm\:ss");}
 string Percentage(Download d,long rec){return d.State=="Complete"?"100%":d.Total>0?Math.Min(100,100.0*rec/d.Total).ToString("0.0")+"%":FormatBytes(rec);}
 void RefreshList(){
  list.BeginUpdate();
  try{
   var visible=jobs.Where(VisibleJob).ToList();var allowed=new HashSet<string>(visible.Select(x=>x.Id));
   for(int i=list.Items.Count-1;i>=0;i--)if(!allowed.Contains(((Download)list.Items[i].Tag).Id))list.Items.RemoveAt(i);
   var existing=list.Items.Cast<ListViewItem>().ToDictionary(x=>((Download)x.Tag).Id,x=>x);
   foreach(var d in visible){long r=Interlocked.Read(ref d.Received);string state=d==active&&d.Stage=="Assembling"?"Assembling":d.State;
    string[] vals={Path.GetFileName(d.Destination),Category(d),state,(d.MediaFormat!=""&&d.Total>0&&d.State!="Complete"?"~":"")+FormatBytes(d.Total),Percentage(d,r),d.Speed>0?SpeedText(d.Speed):"—",Eta(d,r),String.IsNullOrEmpty(d.Error)?d.Destination:d.Error};
    ListViewItem item;if(!existing.TryGetValue(d.Id,out item)){item=new ListViewItem(vals);item.Tag=d;list.Items.Add(item);}else for(int i=0;i<vals.Length;i++)if(item.SubItems[i].Text!=vals[i])item.SubItems[i].Text=vals[i];
    item.ForeColor=d.State=="Complete"?Color.FromArgb(20,133,99):(d.State=="Failed"||d.State=="Blocked")?Color.Firebrick:Navy;
   }
  }finally{list.EndUpdate();}
  overview.Text=jobs.Count+" files    |    "+jobs.Count(j=>j.State=="Complete")+" complete";if(!closing)status.Text=active==null?"Ready   •   Browser handoff enabled   •   Queue saved on disk":"Active: "+Path.GetFileName(active.Destination)+"   •   "+active.Stage+"   •   "+SpeedText(active.Speed);RenderDetails();
 }
 void RenderDetails(){var d=Selected()??active;if(d==null){detailTitle.Text="Transfer details";details.Text="Select a file or add a new download.";progress.Value=0;chunks.Job=null;chunks.Invalidate();return;}long rec=Interlocked.Read(ref d.Received);detailTitle.Text=Path.GetFileName(d.Destination)+"   ·   "+(d==active?d.Stage:d.State);int full=0;for(int i=0;i<d.Segments;i++)if(d.State=="Complete"||(Engine.ChunkLength(d,i)>0&&Engine.ChunkReceived(d,i)>=Engine.ChunkLength(d,i)))full++;details.Text=FormatBytes(rec)+" / "+FormatBytes(d.Total)+"    |    "+SpeedText(d.Speed)+"    |    ETA "+Eta(d,rec)+"    |    "+d.WorkersActive+"/"+(d.TargetWorkers>0?d.TargetWorkers:d.Connections)+" active (max "+d.Connections+")    |    "+full+"/"+d.Segments+" chunks complete"+(d.DynamicSplits>0?"  |  "+d.DynamicSplits+" redistributed":"");if(!String.IsNullOrEmpty(d.MediaFormat))details.Text=FormatBytes(rec)+" / "+(d.State=="Complete"?"":"~")+FormatBytes(d.Total)+"    |    "+SpeedText(d.Speed)+"    |    "+(d==active?d.Stage:d.State);progress.Value=d.Total>0?(int)Math.Max(0,Math.Min(1000,1000.0*rec/d.Total)):0;chunks.Job=d;chunks.Invalidate();}
}

public static class SelfTest{
 static byte[] data=new byte[4*1024*1024+123];static volatile bool run;static int rangeRequests,fullRequests;static int fixtureVersion=1;
 static void Serve(TcpListener listener){while(run)try{var c=listener.AcceptTcpClient();Task.Factory.StartNew(()=>Client(c));}catch{break;}}
 static void Client(TcpClient c){try{using(c){var s=c.GetStream();var reader=new StreamReader(s,Encoding.ASCII);string line=reader.ReadLine();if(line==null)return;bool no=line.Contains("/single");long from=0,to=data.Length-1;bool range=false;while(!String.IsNullOrEmpty(line=reader.ReadLine())){var m=Regex.Match(line,@"^Range: bytes=(\d+)-(\d+)$",RegexOptions.IgnoreCase);if(m.Success&&!no){from=long.Parse(m.Groups[1].Value);to=long.Parse(m.Groups[2].Value);range=true;}}if(range)Interlocked.Increment(ref rangeRequests);else Interlocked.Increment(ref fullRequests);var h="HTTP/1.1 "+(range?"206 Partial Content":"200 OK")+"\r\nContent-Length: "+(to-from+1)+"\r\nETag: \"chari-fixture-"+fixtureVersion+"\"\r\n"+(range?"Content-Range: bytes "+from+"-"+to+"/"+data.Length+"\r\n":"")+"Connection: close\r\n\r\n";var head=Encoding.ASCII.GetBytes(h);s.Write(head,0,head.Length);for(long i=from;i<=to;i+=16384){int n=(int)Math.Min(16384,to-i+1);s.Write(data,(int)i,n);Thread.Sleep(25);}}}catch{}}
 public static void Run(string report){var sb=new StringBuilder();try{new Random(8871).NextBytes(data);Engine.Root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"TestData-"+Guid.NewGuid().ToString("N"));Engine.Setup();var l=new TcpListener(IPAddress.Loopback,0);l.Start();run=true;Task.Factory.StartNew(()=>Serve(l),TaskCreationOptions.LongRunning);string baseUrl="http://127.0.0.1:"+((IPEndPoint)l.LocalEndpoint).Port;
 var d=new Download{Url=baseUrl+"/range",Destination=Path.Combine(Engine.Root,"segmented.bin"),Connections=8};var c=new CancellationTokenSource();var timer=new System.Threading.Timer(_=>c.Cancel(),null,350,Timeout.Infinite);try{Engine.Run(d,c.Token,()=>{});}catch(OperationCanceledException){}catch(WebException){if(!c.IsCancellationRequested)throw;}timer.Dispose();long partial=Engine.Count(d);if(partial<=0||partial>=data.Length)throw new Exception("Pause test did not leave partial data: "+partial);d.State="Paused";Engine.Save(new List<Download>{d});var loaded=Engine.Load()[0];int oldSegments=loaded.Segments;if(oldSegments<=8)throw new Exception("Adaptive chunks not enabled");loaded.Connections=4;if(loaded.Received!=partial)throw new Exception("Queue recovery failed");Engine.Run(loaded,CancellationToken.None,()=>{});if(loaded.Segments!=oldSegments)throw new Exception("Resume changed chunk layout");if(!data.SequenceEqual(File.ReadAllBytes(loaded.Destination)))throw new Exception("Segmented output mismatch");sb.AppendLine("PASS: adaptive chunk workers, persisted pause/resume, connection count change and byte equality. Partial bytes="+partial+", range requests="+rangeRequests);
 var d2=new Download{Url=baseUrl+"/single",Destination=Path.Combine(Engine.Root,"single.bin"),Connections=8};Engine.Run(d2,CancellationToken.None,()=>{});if(!data.SequenceEqual(File.ReadAllBytes(d2.Destination)))throw new Exception("Sequential output mismatch");sb.AppendLine("PASS: non-range sequential fallback + byte equality.");
 try{Engine.Run(d2,CancellationToken.None,()=>{});throw new Exception("Overwrite was not refused");}catch(IOException){sb.AppendLine("PASS: refuses existing destination.");}
 var d3=new Download{Url=baseUrl+"/range",Destination=Path.Combine(Engine.Root,"changed.bin"),Connections=8};
 var c3=new CancellationTokenSource();var timer3=new System.Threading.Timer(_=>{if(Engine.Count(d3)>256*1024)c3.Cancel();},null,100,50);
 try{Engine.Run(d3,c3.Token,()=>{});}catch(OperationCanceledException){}catch(WebException){if(!c3.IsCancellationRequested)throw;}finally{timer3.Dispose();}
 long stale=Engine.Count(d3);if(stale<=0||stale>=data.Length)throw new Exception("Stale test did not leave partial data: "+stale);
 new Random(78219).NextBytes(data);fixtureVersion++;
 Engine.Run(d3,CancellationToken.None,()=>{});if(!data.SequenceEqual(File.ReadAllBytes(d3.Destination)))throw new Exception("Stale partial mixed different versions");sb.AppendLine("PASS: same-size change with new ETag discards stale parts and produces correct bytes.");
 double best=0;int bestWorkers=8;bool done=false;int cap=Engine.ChooseTarget(8,16,100,ref best,ref bestWorkers,ref done);if(cap!=12)throw new Exception("Auto tune failed to ramp");cap=Engine.ChooseTarget(12,16,120,ref best,ref bestWorkers,ref done);if(cap!=16)throw new Exception("Auto tune failed to ramp to cap");cap=Engine.ChooseTarget(16,16,75,ref best,ref bestWorkers,ref done);if(cap!=12||!done)throw new Exception("Auto tune did not restore productive setting");sb.AppendLine("PASS: auto tuner ramps up and backs down when throughput drops.");var clean=Engine.CanonicalDriveUrl(new Uri("https://drive.usercontent.google.com/download?id=example123&export=download&authuser=1&confirm=t&uuid=old&at=old"));if(clean.Query.Contains("authuser")||clean.Query.Contains("uuid")||clean.Query.Contains("at=")||!clean.Query.Contains("id=example123"))throw new Exception("Drive URL normalization failed");sb.AppendLine("PASS: Drive link canonicalized without transient browser parameters.");if(!Engine.DescribeDrivePage("<html><title>Google Drive - Quota exceeded</title></html>").Contains("quota exceeded"))throw new Exception("Quota page classification failed");sb.AppendLine("PASS: quota-exceeded page identified without treating HTML as video.");run=false;l.Stop();sb.AppendLine("ALL TESTS PASSED");}catch(Exception ex){sb.AppendLine("FAIL: "+ex);Environment.ExitCode=1;}File.WriteAllText(report,sb.ToString());}
}
static class Program {[STAThread] static void Main(string[] args){if(TorrentGrabber.Handle(args))return;if(args.Length>0&&args[0].StartsWith("chrome-extension://",StringComparison.Ordinal)){ChariNativeHost.Run(args);return;}if(args.Length>=2&&args[0]=="--self-test"){SelfTest.Run(args[1]);return;}bool created; using(var m=new Mutex(true,@"Local\ChariDownloadManager_v222",out created)){if(!created)return;Engine.Setup();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm());}}}

