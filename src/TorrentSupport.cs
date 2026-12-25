using System;
using System.Collections;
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
using System.Windows.Forms;
using System.Web.Script.Serialization;

public sealed class TorrentEngine : IDisposable {
 readonly string root, exe, session, secret; readonly int port; public int PeerListenPort{get;private set;} public bool IsRunning{get{try{return p!=null&&!p.HasExited;}catch{return false;}}} Process p; readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=16*1024*1024}; bool disposed;
 public TorrentEngine(string data, string binary=null, bool isolated=false){
  root=Path.GetFullPath(data);Directory.CreateDirectory(root);session=Path.Combine(root,"session.txt");if(!File.Exists(session))File.WriteAllText(session,"");
  exe=binary??BundledEngine.Ensure();if(!File.Exists(exe))throw new FileNotFoundException("Torrent engine not installed",exe);
  var l=new TcpListener(IPAddress.Loopback,0);l.Start();port=((IPEndPoint)l.LocalEndpoint).Port;l.Stop();secret=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N");
  string args="--no-conf=true --enable-rpc=true --rpc-listen-all=false --rpc-listen-port="+port+" --rpc-secret="+secret+" --rpc-allow-origin-all=false --rpc-save-upload-metadata=true --dir="+Quote(root)+" --input-file="+Quote(session)+" --save-session="+Quote(session)+" --save-session-interval=3 --continue=true --check-integrity=true --allow-overwrite=false --auto-file-renaming=false --file-allocation=none --max-concurrent-downloads=3 --max-download-result=1000 --bt-save-metadata=true --bt-max-peers=100 --bt-request-peer-speed-limit=2M --disk-cache=64M --bt-tracker-connect-timeout=10 --bt-tracker-timeout=30 --seed-time=0 --enable-dht=true --enable-dht6=false --bt-enable-lpd=false --dht-file-path="+Quote(Path.Combine(root,"dht.dat"))+" --summary-interval=0 --console-log-level=warn --log="+Quote(Path.Combine(root,"aria2.log"))+" --log-level=warn --stop-with-process="+Process.GetCurrentProcess().Id;
  PeerListenPort=FreePort();args+=" --listen-port="+PeerListenPort; if(isolated)args+=" --enable-dht=false --enable-peer-exchange=false --bt-enable-lpd=false";
  p=Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=root});
  try{Exception last=null;for(int i=0;i<30;i++){if(p.HasExited)throw new IOException("Torrent engine exited: "+p.ExitCode);try{Call("getVersion");return;}catch(Exception e){last=e;Thread.Sleep(100);}}throw new IOException("Torrent engine did not start",last);}catch{Dispose();throw;}
 }
 static int FreePort(){var l=new TcpListener(IPAddress.Loopback,0);l.Start();var n=((IPEndPoint)l.LocalEndpoint).Port;l.Stop();return n;}
 static string Quote(string s){return "\""+s.TrimEnd('\\')+"\"";}
 public object Call(string method,params object[] args){
  if(p==null||p.HasExited)throw new IOException("Torrent engine is not running.");
  var a=new List<object>{"token:"+secret};a.AddRange(args);
  var req=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+port+"/jsonrpc");req.Proxy=null;req.Method="POST";req.Timeout=1800;req.ReadWriteTimeout=1800;req.ContentType="application/json";
  var b=Encoding.UTF8.GetBytes(json.Serialize(new {jsonrpc="2.0",id=1,method="aria2."+method,@params=a}));req.ContentLength=b.Length;
  using(var st=req.GetRequestStream())st.Write(b,0,b.Length);
  using(var response=req.GetResponse())using(var rd=new StreamReader(response.GetResponseStream())){var d=(Dictionary<string,object>)json.DeserializeObject(rd.ReadToEnd());if(d.ContainsKey("error")){var err=(Dictionary<string,object>)d["error"];throw new IOException(Convert.ToString(err["message"]));}return d["result"];}
 }
 public static bool IsMagnet(string txt){return TorrentGrabber.Magnet(txt)!=null;}
 public string Add(string input,string dir){
  if(!Directory.Exists(dir))throw new IOException("Choose an existing destination folder.");
  var opt=new Dictionary<string,string>{{"dir",Path.GetFullPath(dir)},{"pause","true"},{"seed-time","0"},{"check-integrity","true"},{"allow-overwrite","false"},{"auto-file-renaming","false"}};
  string gid;
  if(IsMagnet(input))gid=Convert.ToString(Call("addUri",new object[]{new string[]{TorrentGrabber.Magnet(input)},opt}));
  else{if(!Path.GetExtension(input).Equals(".torrent",StringComparison.OrdinalIgnoreCase)||!File.Exists(input))throw new IOException("Choose a valid .torrent file or BitTorrent v1 magnet link.");var fi=new FileInfo(input);if(fi.Length<20||fi.Length>8*1024*1024)throw new IOException("Torrent metadata size is invalid.");gid=Convert.ToString(Call("addTorrent",new object[]{Convert.ToBase64String(File.ReadAllBytes(input)),new string[0],opt}));}
  Call("saveSession");return gid;
 }
 public static Dictionary<string,object> D(object x){return x as Dictionary<string,object>;}
 public static string S(Dictionary<string,object> d,string k){object v;return d!=null&&d.TryGetValue(k,out v)&&v!=null?Convert.ToString(v):"";}
 public static long N(Dictionary<string,object> d,string k){long n;return Int64.TryParse(S(d,k),out n)?n:0;}
 public static IEnumerable<Dictionary<string,object>> Rows(object x){var es=x as IEnumerable;if(es!=null)foreach(var z in es){var d=D(z);if(d!=null)yield return d;}}
 public Dictionary<string,object> Status(string id){return D(Call("tellStatus",id));}
 public List<Dictionary<string,object>> Snapshot(){string[] keys={"gid","status","totalLength","completedLength","downloadSpeed","uploadSpeed","connections","numSeeders","dir","errorMessage","bittorrent","files"};return Rows(Call("tellActive",new object[]{keys})).Concat(Rows(Call("tellWaiting",0,1000,keys))).Concat(Rows(Call("tellStopped",0,1000,keys))).ToList();}
 public void SetLimit(int dl,int ul){Call("changeGlobalOption",new Dictionary<string,string>{{"max-overall-download-limit",dl+"K"},{"max-overall-upload-limit",ul+"K"}});}
 public void Dispose(){if(disposed)return;disposed=true;if(p!=null){try{if(!p.HasExited){try{Call("saveSession");Call("shutdown");}catch{}if(!p.WaitForExit(12000)){try{Call("forceShutdown");}catch{}if(!p.WaitForExit(4000))p.Kill();}}}finally{p.Dispose();p=null;}}}
}
public sealed class TorrentPanel:UserControl{
 TorrentEngine engine;string dataRoot;bool attemptedRecovery;readonly ListView rows=new ListView();readonly TextBox magnet=new TextBox();readonly Label banner=new Label();readonly NumericUpDown down=new NumericUpDown(),up=new NumericUpDown();readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();bool shutdown;
 readonly Color navy=Color.FromArgb(21,39,66), blue=Color.FromArgb(30,110,204);
 public TorrentPanel(){
  dataRoot=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"TorrentData");engine=new TorrentEngine(dataRoot);
  Dock=DockStyle.Fill;Font=new Font("Segoe UI",10);BackColor=Color.FromArgb(241,245,249);
  var root=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=5,ColumnCount=1};root.RowStyles.Add(new RowStyle(SizeType.Absolute,58));root.RowStyles.Add(new RowStyle(SizeType.Absolute,48));root.RowStyles.Add(new RowStyle(SizeType.Absolute,48));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,36));Controls.Add(root);
  root.Controls.Add(new Label{Text="CHARI  |  BitTorrent",Dock=DockStyle.Fill,BackColor=navy,ForeColor=Color.White,Font=new Font("Segoe UI",20,FontStyle.Bold),Padding=new Padding(16,0,0,0),TextAlign=ContentAlignment.MiddleLeft},0,0);
  var add=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,Padding=new Padding(8,4,8,4)};add.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,80));add.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));add.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,130));add.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,145));add.Controls.Add(new Label{Text="Magnet",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,0);magnet.Dock=DockStyle.Fill;add.Controls.Add(magnet,1,0);add.Controls.Add(Button("Add magnet",()=>AddSource(magnet.Text.Trim()),true),2,0);add.Controls.Add(Button("Open .torrent",()=>{using(var f=new OpenFileDialog{Filter="Torrent files (*.torrent)|*.torrent",CheckFileExists=true})if(f.ShowDialog(this)==DialogResult.OK)AddSource(f.FileName);},false),3,0);root.Controls.Add(add,0,1);
  var bar=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,WrapContents=false,Padding=new Padding(8,2,0,0)};bar.Controls.Add(Button("Resume",()=>SelectedCommand("unpause"),true));bar.Controls.Add(Button("Pause",()=>SelectedCommand("pause"),false));bar.Controls.Add(Button("Pause all",()=>{engine.Call("pauseAll");engine.Call("saveSession");Tick();},false));bar.Controls.Add(Button("Remove entry",Remove,false));bar.Controls.Add(Button("Open folder",OpenFolder,false));
  bar.Controls.Add(new Label{Text="DL KiB/s",AutoSize=true,Padding=new Padding(4,9,0,0)});down.Maximum=100000;down.Width=84;bar.Controls.Add(down);bar.Controls.Add(new Label{Text="UL KiB/s",AutoSize=true,Padding=new Padding(4,9,0,0)});up.Maximum=100000;up.Width=84;up.Value=1024;bar.Controls.Add(up);bar.Controls.Add(Button("Apply limits",()=>{ApplyLimits();banner.Text="Limits applied (0 = unlimited)";},false));bar.Controls.Add(Button("Reconnect",()=>Reconnect(),false));root.Controls.Add(bar,0,2);
  rows.Dock=DockStyle.Fill;rows.View=View.Details;rows.FullRowSelect=true;rows.HideSelection=false;rows.MultiSelect=false;foreach(var x in new[]{Tuple.Create("Torrent",260),Tuple.Create("Status",110),Tuple.Create("Size",100),Tuple.Create("Progress",100),Tuple.Create("Download /s",115),Tuple.Create("Upload /s",105),Tuple.Create("Peers",75),Tuple.Create("Seeders",75),Tuple.Create("Destination / error",300)})rows.Columns.Add(x.Item1,x.Item2);root.Controls.Add(rows,0,3);banner.Dock=DockStyle.Fill;banner.BackColor=navy;banner.ForeColor=Color.White;banner.TextAlign=ContentAlignment.MiddleLeft;banner.Padding=new Padding(12,0,0,0);root.Controls.Add(banner,0,4);
  LoadLimits();engine.SetLimit((int)down.Value,(int)up.Value);timer.Interval=1200;timer.Tick+=(s,e)=>Tick();Tick();timer.Start();

 }
 Button Button(string name,Action a,bool strong){var b=new Button{Text=name,AutoSize=true,Height=33,Dock=DockStyle.None,FlatStyle=FlatStyle.Flat,BackColor=strong?blue:Color.White,ForeColor=strong?Color.White:navy,Margin=new Padding(3)};b.Click+=(s,e)=>{try{a();}catch(Exception x){MessageBox.Show(this,x.Message,"Chari Torrents",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};return b;}
 public void AddSource(string input){if(!TorrentEngine.IsMagnet(input)&&!(File.Exists(input)&&Path.GetExtension(input).Equals(".torrent",StringComparison.OrdinalIgnoreCase)))throw new IOException("Enter a valid magnet link or select a .torrent file.");
  using(var folder=new FolderBrowserDialog{Description="Choose a folder for the torrent. BitTorrent downloads may also upload pieces to peers.",SelectedPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),ShowNewFolderButton=true}){
   if(folder.ShowDialog(this)!=DialogResult.OK)return;
   var id=engine.Add(input,folder.SelectedPath);magnet.Clear();Tick();foreach(ListViewItem row in rows.Items)if(Convert.ToString(row.Tag)==id){row.Selected=true;row.EnsureVisible();}
   if(MessageBox.Show(this,"Torrent added to the queue. Start downloading now?","Chari Torrents",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes){engine.Call("unpause",id);engine.Call("saveSession");Tick();}
  }}
 string Id(){return rows.SelectedItems.Count>0?Convert.ToString(rows.SelectedItems[0].Tag):null;}
 void SelectedCommand(string cmd){var id=Id();if(id==null)return;engine.Call(cmd,id);engine.Call("saveSession");Tick();}
 void Remove(){var id=Id();if(id==null)return;if(MessageBox.Show(this,"Remove from torrent queue? Existing downloaded files will remain.","Chari Torrents",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;var status=TorrentEngine.S(engine.Status(id),"status");if(status=="complete"||status=="error"||status=="removed")engine.Call("removeDownloadResult",id);else{engine.Call("forceRemove",id);Thread.Sleep(200);try{engine.Call("removeDownloadResult",id);}catch{}}engine.Call("saveSession");Tick();}
 void OpenFolder(){var id=Id();if(id==null)return;var dir=TorrentEngine.S(engine.Status(id),"dir");if(Directory.Exists(dir))Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});}
 static string TorrentName(Dictionary<string,object> d){object b;var t=d.TryGetValue("bittorrent",out b)?TorrentEngine.D(b):null;var info=t!=null&&t.TryGetValue("info",out b)?TorrentEngine.D(b):null;if(info!=null&&!String.IsNullOrWhiteSpace(TorrentEngine.S(info,"name")))return TorrentEngine.S(info,"name");var files=d.TryGetValue("files",out b)?TorrentEngine.Rows(b):Enumerable.Empty<Dictionary<string,object>>();var f=files.FirstOrDefault();var n=TorrentEngine.S(f,"path");return String.IsNullOrWhiteSpace(n)?"Magnet metadata / "+TorrentEngine.S(d,"gid"):Path.GetFileName(n);}
 void LoadLimits(){try{var a=File.ReadAllText(Path.Combine(dataRoot,"limits.txt")).Split(',');int d,u;if(a.Length==2&&Int32.TryParse(a[0],out d)&&Int32.TryParse(a[1],out u)){down.Value=Math.Max(0,Math.Min(100000,d));up.Value=Math.Max(0,Math.Min(100000,u));}}catch{}}
 void ApplyLimits(){engine.SetLimit((int)down.Value,(int)up.Value);File.WriteAllText(Path.Combine(dataRoot,"limits.txt"),down.Value+","+up.Value);}
 void Reconnect(){if(engine.IsRunning){banner.Text="Torrent engine is already connected.";return;}engine.Dispose();engine=new TorrentEngine(dataRoot);engine.SetLimit((int)down.Value,(int)up.Value);attemptedRecovery=false;Tick();}
 void Tick(){try{if(!engine.IsRunning){if(!attemptedRecovery){attemptedRecovery=true;Reconnect();}else banner.Text="Torrent engine stopped; use Reconnect to recover saved transfers.";return;}var all=engine.Snapshot();rows.BeginUpdate();try{var selected=Id();var ids=new HashSet<string>(all.Select(v=>TorrentEngine.S(v,"gid")));for(int i=rows.Items.Count-1;i>=0;i--)if(!ids.Contains(Convert.ToString(rows.Items[i].Tag)))rows.Items.RemoveAt(i);var existing=rows.Items.Cast<ListViewItem>().ToDictionary(x=>Convert.ToString(x.Tag));foreach(var d in all){string id=TorrentEngine.S(d,"gid"),state=TorrentEngine.S(d,"status");long total=TorrentEngine.N(d,"totalLength"),done=TorrentEngine.N(d,"completedLength"),rate=TorrentEngine.N(d,"downloadSpeed");string[] vals={TorrentName(d),state,MainForm.FormatBytes(total),total>0?(100.0*done/total).ToString("0.0")+"%":"-",MainForm.FormatBytes(rate),MainForm.FormatBytes(TorrentEngine.N(d,"uploadSpeed")),TorrentEngine.S(d,"connections"),TorrentEngine.S(d,"numSeeders"),state=="error"?TorrentEngine.S(d,"errorMessage"):TorrentEngine.S(d,"dir")};ListViewItem r;if(!existing.TryGetValue(id,out r)){r=new ListViewItem(vals);r.Tag=id;rows.Items.Add(r);}else for(int i=0;i<vals.Length;i++)r.SubItems[i].Text=vals[i];r.ForeColor=state=="complete"?Color.SeaGreen:state=="error"?Color.Firebrick:navy;}banner.Text=all.Count+" transfers   |   Download "+MainForm.FormatBytes(all.Sum(x=>TorrentEngine.N(x,"downloadSpeed")))+"/s   |   Upload "+MainForm.FormatBytes(all.Sum(x=>TorrentEngine.N(x,"uploadSpeed")))+"/s   |   0 limit = unlimited";}finally{rows.EndUpdate();}}catch(Exception e){banner.Text="Torrent engine: "+e.Message;}}
 public void Shutdown(){if(shutdown)return;shutdown=true;timer.Stop();engine.Dispose();}
}
