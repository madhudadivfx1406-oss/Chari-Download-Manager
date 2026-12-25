using System;using System.IO;using System.Net;using System.Net.Sockets;using System.Linq;using System.Text;using System.Text.RegularExpressions;using System.Threading;using System.Threading.Tasks;using System.Diagnostics;using System.Security.Cryptography;using System.Collections.Generic;using System.Reflection;
class DynamicRangeBench{
 static byte[] data=new byte[32*1024*1024];static volatile bool run=true;static int sockets,requests;static FieldInfo splits=typeof(Download).GetField("DynamicSplits"),pieces=typeof(Download).GetField("Pieces");
 static void Serve(TcpListener l){while(run)try{var c=l.AcceptTcpClient();Interlocked.Increment(ref sockets);Task.Factory.StartNew(()=>Client(c));}catch{break;}}
 static void Client(TcpClient c){try{using(c){var s=c.GetStream();s.ReadTimeout=15000;var r=new StreamReader(s,Encoding.ASCII);while(run){string first=r.ReadLine();if(first==null||first.Length==0)return;string line;long a=0,b=data.Length-1;bool range=false;while(!String.IsNullOrEmpty(line=r.ReadLine())){var m=Regex.Match(line,@"^Range: bytes=(\d+)-(\d+)$",RegexOptions.IgnoreCase);if(m.Success){a=Int64.Parse(m.Groups[1].Value);b=Int64.Parse(m.Groups[2].Value);range=true;}}Interlocked.Increment(ref requests);
 var header=Encoding.ASCII.GetBytes("HTTP/1.1 "+(range?"206 Partial Content":"200 OK")+"\r\nContent-Type: application/octet-stream\r\nContent-Length: "+(b-a+1)+"\r\nETag: \"dynamic-tail-fixture-v1\"\r\n"+(range?"Content-Range: bytes "+a+"-"+b+"/"+data.Length+"\r\n":"")+"Connection: keep-alive\r\n\r\n");s.Write(header,0,header.Length);
 bool slow=a==0&&b>65536;for(long p=a;p<=b;p+=16384){int n=(int)Math.Min(16384,b-p+1);s.Write(data,(int)p,n);if(slow)Thread.Sleep(100);}
 }}}catch{}}
 static int Splits(Download d){return splits==null?0:(int)splits.GetValue(d);}
 static int Pieces(Download d){if(pieces==null)return d.Segments;return ((System.Collections.IList)pieces.GetValue(d)).Count;}
 static string Hash(string f){using(var h=SHA256.Create())using(var s=File.OpenRead(f))return BitConverter.ToString(h.ComputeHash(s));}
 static string HashData(){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(data));}
 static void Main(string[] args){TcpListener l=null;try{
 Engine.Root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"DynamicBench-"+Guid.NewGuid().ToString("N"));Engine.Setup();new Random(5521).NextBytes(data);l=new TcpListener(IPAddress.Loopback,0);l.Start();Task.Factory.StartNew(()=>Serve(l),TaskCreationOptions.LongRunning);var host="http://127.0.0.1:"+((IPEndPoint)l.LocalEndpoint).Port;
 var d=new Download{Url=host+"/file",Destination=Path.Combine(Engine.Root,"tail.bin"),Connections=4,AutoTune=true};var sw=Stopwatch.StartNew();Engine.Run(d,CancellationToken.None,()=>{});sw.Stop();
 if(Hash(d.Destination)!=HashData())throw new Exception("Output hash mismatch");
 Console.WriteLine("TAIL PASS seconds="+sw.Elapsed.TotalSeconds.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+" bytes="+data.Length+" ranges="+d.Segments+" splits="+Splits(d)+" requests="+requests+" TCPconnections="+sockets);
 if(splits!=null&&Splits(d)<1)throw new Exception("Expected dynamic splitting did not occur");
 if(args.Contains("--resume")&&splits!=null){
 var q=new Download{Url=host+"/file",Destination=Path.Combine(Engine.Root,"split-resumed.bin"),Connections=4,AutoTune=true,State="Queued"};var ct=new CancellationTokenSource();
 try{Engine.Run(q,ct.Token,()=>{Engine.Save(new List<Download>{q});if(Splits(q)>0)ct.Cancel();});}catch(OperationCanceledException){}
 if(Splits(q)<1)throw new Exception("No split to interrupt");q.State="Paused";Engine.Save(new List<Download>{q});
 var loaded=Engine.Load()[0];if(Pieces(loaded)!=q.Segments||loaded.Segments<=16)throw new Exception("Persisted split layout missing");
 Engine.Run(loaded,CancellationToken.None,()=>Engine.Save(new List<Download>{loaded}));
 if(Hash(loaded.Destination)!=HashData())throw new Exception("Resumed split hash mismatch");
 Console.WriteLine("RESUME PASS: paused after committed split, reloaded "+loaded.Segments+" ranges, byte-identical final file");
 // Emulate a legacy 2.0.1 queue, whose uniform segments did not contain a Pieces XML field.
 var legacy=new Download{Url=host+"/file",FinalUrl=host+"/file",Validator="\"dynamic-tail-fixture-v1\"",Total=data.Length,Segments=16,Ranges=true,Destination=Path.Combine(Engine.Root,"legacy-resumed.bin"),Connections=4,AutoTune=true,State="Paused"};
 Directory.CreateDirectory(Engine.Dir(legacy));File.WriteAllBytes(Engine.Part(legacy,0),data.Take(262144).ToArray());
 Engine.Save(new List<Download>{legacy});var qp=Path.Combine(Engine.Root,"queue.xml");var doc=new System.Xml.XmlDocument();doc.Load(qp);var pn=doc.SelectSingleNode("//Pieces");if(pn!=null)pn.ParentNode.RemoveChild(pn);doc.Save(qp);
 var migrated=Engine.Load()[0];if(migrated.Received!=262144)throw new Exception("Legacy partial not restored");
 Engine.Run(migrated,CancellationToken.None,()=>Engine.Save(new List<Download>{migrated}));
 if(Hash(migrated.Destination)!=HashData())throw new Exception("Legacy migrated file hash mismatch");
 Console.WriteLine("LEGACY PASS: old uniform range queue kept its 262144 saved bytes and resumed correctly.");
 }
 }catch(Exception e){Console.WriteLine("FAIL "+e);Environment.ExitCode=1;}finally{run=false;if(l!=null)l.Stop();}}
}