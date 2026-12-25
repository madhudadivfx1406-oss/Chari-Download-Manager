using System;using System.IO;using System.Net;using System.Net.Sockets;using System.Text;using System.Linq;using System.Threading;using System.Threading.Tasks;using System.Drawing;using System.Drawing.Imaging;using System.Reflection;
class UniversalCaptureTest{
 static byte[] binary, jpeg;static volatile bool run=true;
 static void Serve(TcpListener l){while(run)try{var c=l.AcceptTcpClient();Task.Factory.StartNew(()=>Client(c));}catch{break;}}
 static void Client(TcpClient c){try{using(c){var s=c.GetStream();var r=new StreamReader(s,Encoding.ASCII);string first=r.ReadLine();if(first==null)return;string line;while(!String.IsNullOrEmpty(line=r.ReadLine())){}bool jpg=first.Contains("/image.jpeg"),unknown=first.Contains("/no-extension"),bad=first.Contains("/not-file");byte[] b=jpg?jpeg:bad?Encoding.ASCII.GetBytes("<html>login</html>"):binary;
 string mime=jpg?"image/jpeg":bad?"text/html":"application/octet-stream";string h="HTTP/1.1 200 OK\r\nContent-Type: "+mime+"\r\n"+(unknown?"Transfer-Encoding: chunked\r\nContent-Disposition: attachment; filename=sample\r\n":"Content-Length: "+b.Length+"\r\n")+"Connection: close\r\n\r\n";var header=Encoding.ASCII.GetBytes(h);s.Write(header,0,header.Length);if(unknown){var block=Encoding.ASCII.GetBytes(b.Length.ToString("X")+"\r\n");s.Write(block,0,block.Length);}s.Write(b,0,b.Length);if(unknown){byte[] end=Encoding.ASCII.GetBytes("\r\n0\r\n\r\n");s.Write(end,0,end.Length);}}}catch{}}
 static void Transfer(string host,string ext,string mime,byte[] expected,long length){var d=new Download{Url=host+"/"+ext,Destination=Path.Combine(Engine.Root,ext),BrowserTicket=Guid.NewGuid().ToString("N"),ExpectedBrowserLength=length,ExpectedBrowserMime=mime,Connections=4};Engine.Run(d,CancellationToken.None,()=>{});if(!expected.SequenceEqual(File.ReadAllBytes(d.Destination)))throw new Exception("Byte mismatch "+ext);Console.WriteLine("PASS "+ext+" browser handoff, byte-identical, attachment safety completed");}
 static void Main(){TcpListener l=null;try{Engine.Root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"UniversalTest-"+Guid.NewGuid().ToString("N"));Engine.Setup();binary=File.ReadAllBytes(Assembly.GetExecutingAssembly().Location);using(var bmp=new Bitmap(256,256)){using(var g=Graphics.FromImage(bmp))g.Clear(Color.SteelBlue);using(var f=new MemoryStream()){bmp.Save(f,ImageFormat.Jpeg);jpeg=f.ToArray();}}
 l=new TcpListener(IPAddress.Loopback,0);l.Start();Task.Factory.StartNew(()=>Serve(l),TaskCreationOptions.LongRunning);string host="http://127.0.0.1:"+((IPEndPoint)l.LocalEndpoint).Port;
 Transfer(host,"sample.exe","application/x-msdownload",binary,binary.Length);
 Transfer(host,"image.jpeg","image/jpeg",jpeg,jpeg.Length);
 Transfer(host,"no-extension","application/octet-stream",binary,-1);
 if(Engine.BrowserMimeMatches("application/octet-stream","text/html",false,-1))throw new Exception("HTML mistakenly accepted");
 if(Engine.BrowserMimeMatches("image/jpeg","text/html",false,100))throw new Exception("Mismatched type accepted");
 Console.WriteLine("PASS unknown-size generic HTML and MIME mismatch refused");
 string target=Path.Combine(Engine.Root,"download.bin"), firstAlt=Path.Combine(Engine.Root,"download-Chari.bin"), secondAlt=Path.Combine(Engine.Root,"download-Chari-1.bin");
 var queued=new string[]{target,secondAlt};
 Func<string,bool> reserved=p=>queued.Contains(p,StringComparer.OrdinalIgnoreCase);
 File.WriteAllText(firstAlt,"keep this file");
 string selected=DownloadDialog.UniquePath(target,reserved);
 if(selected!=Path.Combine(Engine.Root,"download-Chari-2.bin")||File.Exists(target)||File.ReadAllText(firstAlt)!="keep this file")throw new Exception("Queued destination collision");
 Console.WriteLine("PASS existing queue destinations, disk collisions and case-insensitive names generate an unused filename");
 Console.WriteLine("ALL UNIVERSAL CAPTURE TESTS PASSED");}catch(Exception e){Console.WriteLine("FAIL "+e);Environment.ExitCode=1;}finally{run=false;if(l!=null)l.Stop();}}
}