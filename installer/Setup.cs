using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Win32;

[assembly: AssemblyTitle("Chari Download Manager Setup")]
[assembly: AssemblyDescription("Chari for Windows with Chrome and Edge integration")]
[assembly: AssemblyProduct("Chari Download Manager")]
[assembly: AssemblyVersion("2.2.2.0")]
[assembly: AssemblyFileVersion("2.2.2.0")]

internal sealed class Wizard:Form {
 readonly Package pkg;
 readonly EventWaitHandle connected;
 readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=500};
 readonly Color ink=Color.FromArgb(18,35,57), muted=Color.FromArgb(68,88,109), green=Color.FromArgb(0,102,86), blue=Color.FromArgb(22,86,171);
 readonly Panel body=new Panel();
 Label status, connection;
 CheckBox desktop,media,open;
 Button start,cancel;
 bool busy,installed;
 readonly Dictionary<string,string> browsers=new Dictionary<string,string>();
 string SelectedBrowser;
 static string Locate(string name){
  string rel=name=="Edge"?@"Microsoft\Edge\Application\msedge.exe":@"Google\Chrome\Application\chrome.exe";
  foreach(var folder in new[]{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.LocalApplicationData}){
   var path=Path.Combine(Environment.GetFolderPath(folder),rel);
   if(File.Exists(path))return path;
  }
  return null;
 }
 static Font Face(float size,bool bold=false){return new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Point);}
 Label Line(Control parent,string text,int x,int y,int width,int height,float size,Color color,bool bold=false){
  var l=new Label{Text=text,Bounds=new Rectangle(x,y,width,height),Font=Face(size,bold),ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,AutoEllipsis=true};
  parent.Controls.Add(l);return l;
 }
 Button Btn(string caption,int x,int y,int w,Action click,bool primary=false){
  var b=new Button{Text=caption,Bounds=new Rectangle(x,y,w,39),FlatStyle=FlatStyle.Flat,BackColor=primary?blue:Color.FromArgb(230,237,247),ForeColor=primary?Color.White:ink,Font=Face(10,true),Cursor=Cursors.Hand,UseMnemonic=false};
  b.FlatAppearance.BorderSize=0;
  b.Click+=(s,e)=>{try{click();}catch(Exception ex){Warn(ex.Message);}};
  body.Controls.Add(b);return b;
 }
 CheckBox Check(string text,int y,bool value){
  var c=new CheckBox{Text=text,Bounds=new Rectangle(32,y,562,30),Font=Face(10),ForeColor=ink,Checked=value,UseMnemonic=false};
  body.Controls.Add(c);return c;
 }
 void Warn(string text){MessageBox.Show(this,text,Package.Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 public Wizard(Package package,EventWaitHandle signal){
  pkg=package;connected=signal;
  AutoScaleMode=AutoScaleMode.None;
  Text="Chari Setup";Font=Face(10);BackColor=Color.White;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
  ClientSize=new Size(624,525);StartPosition=FormStartPosition.CenterScreen;Icon=Icon.ExtractAssociatedIcon(Package.Current);
  var bar=new Panel{BackColor=ink,Bounds=new Rectangle(0,0,624,82)};
  var logo=new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(28,20,42,42)};
  bar.Controls.Add(logo);
  Line(bar,Package.Title,83,10,437,38,17,Color.White,true);
  Line(bar,"Windows 64-bit    /    Version "+Package.Version,85,46,420,22,9,Color.FromArgb(178,202,226));
  Line(bar,"SETUP",538,24,80,32,10,Color.FromArgb(105,228,194),true);
  Controls.Add(bar);body.Bounds=new Rectangle(0,82,624,443);body.BackColor=Color.White;Controls.Add(body);
  foreach(string name in new[]{"Edge","Chrome"}){var path=Locate(name);if(path!=null)browsers.Add(name,path);}
  SelectedBrowser=browsers.Keys.FirstOrDefault();
  FormClosing+=(s,e)=>{if(busy){e.Cancel=true;Warn("Please wait for setup to finish.");}};
  FormClosed+=(s,e)=>timer.Dispose();
  timer.Tick+=(s,e)=>{if(connected.WaitOne(0)&&connection!=null){connection.Text="Connected   •   Chari received a browser request.";connection.ForeColor=green;timer.Stop();}};
  Options();
 }
 void Options(){
  body.Controls.Clear();
  bool repair=File.Exists(pkg.Exe);
  Line(body,repair?"Manage Chari":"Install Chari for this account",29,14,565,40,16,ink,true);
  Line(body,"Includes direct downloads, Torrent & Magnet Grabber and the Chrome and Edge extension. Your browser will ask you to load it once.",31,56,559,52,10,muted);
  Line(body,"INSTALL LOCATION",32,120,510,20,8.5f,green,true);
  Line(body,pkg.Root,31,141,560,27,9.4f,ink);
  desktop=Check("Create a desktop shortcut",183,true);
  media=Check(Media.Ready(pkg)?"YouTube media tools already installed":"Install media tools for YouTube downloads (Internet required)",217,true);
  if(Media.Ready(pkg))media.Enabled=false;
  open=Check(SelectedBrowser==null?"Browser integration will be registered for Chrome and Edge":"Open browser extension settings after installation",251,SelectedBrowser!=null);
  open.Enabled=SelectedBrowser!=null;
  if(browsers.Count>1){
   open.Width=427;
   var box=new ComboBox{Bounds=new Rectangle(470,252,120,35),DropDownStyle=ComboBoxStyle.DropDownList};
   box.Items.AddRange(browsers.Keys.ToArray());box.SelectedIndex=0;
   box.SelectedIndexChanged+=(s,e)=>SelectedBrowser=box.Text;body.Controls.Add(box);
  }
  status=Line(body,"Setup connects Chrome and Edge to this copy of Chari. Windows default apps and existing download queues stay unchanged.",31,302,560,56,9.5f,muted);
  cancel=Btn("Cancel",304,382,110,Close);
  start=Btn(repair?"Repair / update":"Install Chari",425,382,165,Install,true);
  AcceptButton=start;
 }
 void UpdateStatus(string text){
  if(InvokeRequired){BeginInvoke(new Action<string>(UpdateStatus),text);return;}
  status.Text=text;
 }
 async void Install(){
  if(busy)return;
  busy=true;body.Enabled=false;
  bool wantMedia=media.Checked,shortcut=desktop.Checked,launch=open.Checked;
  try{
   Package.CheckClosed();connected.Reset();
   status.Text="Verifying Chari, the browser extension and the torrent engine ...";
   await Task.Run(()=>pkg.Extract());
   pkg.Register(shortcut);
   installed=true;
   string warning="";
   if(wantMedia&&!Media.Ready(pkg)){
    try{await Task.Run(()=>Media.Install(pkg,UpdateStatus));}
    catch(Exception error){warning=error.Message;}
   }
   Finish(warning);
   if(launch)OpenBrowser(SelectedBrowser);
  }catch(Exception ex){Warn(ex.Message);if(!installed)status.Text="Setup did not finish. Close any running copy of Chari and retry.";}
  finally{busy=false;body.Enabled=true;}
 }
 void OpenBrowser(string name){
  string uri=name=="Edge"?"edge://extensions/":"chrome://extensions/";
  Process.Start(new ProcessStartInfo(browsers[name],uri){UseShellExecute=true});
 }
 public void Finish(string warning){
  body.Controls.Clear();
  Line(body,"Chari is installed",29,8,565,40,16,ink,true);
  connection=Line(body,"Browser connection pending   •   Open the Chari extension to verify.",31,49,565,28,9.6f,blue,true);
  Line(body,"In Extensions, enable Developer mode. Click Load unpacked and choose this folder, even if a previous Chari copy is loaded from Downloads.",31,82,562,58,10,ink);
  var folder=new TextBox{Text=pkg.Extension,ReadOnly=true,BackColor=Color.White,Font=Face(9.5f),Bounds=new Rectangle(32,158,424,30)};
  body.Controls.Add(folder);
  Button copy=null;
  copy=Btn("Copy path",466,151,124,()=>{Clipboard.SetText(pkg.Extension);copy.Text="Copied";});
  int x=32;
  foreach(string key in browsers.Keys){var browser=key;Btn("Open "+key,x,203,136,()=>OpenBrowser(browser));x+=146;}
  Btn("Show folder",x,203,136,()=>Process.Start(new ProcessStartInfo(pkg.Extension){UseShellExecute=true}));
  Line(body,"Direct downloads and Torrent & Magnet Grabber are ready.",31,253,559,28,10,green,true);
  string info=Media.Ready(pkg)?"Media tools installed. Refresh your browser tabs to use Chari.":warning!=""?"Media tools could not be installed. "+warning:"Media tools are optional. Run Chari Setup again to install them.";
  status=Line(body,info,31,284,559,51,9.5f,warning!=""?Color.Maroon:muted);
  Line(body,"Windows Default apps lets you choose Chari for MAGNET and .torrent.",31,336,559,23,9,muted);
  Btn("Default apps",32,382,135,()=>Process.Start(new ProcessStartInfo("ms-settings:defaultapps?registeredAppUser=Chari%20Download%20Manager"){UseShellExecute=true}));
  Btn("Close",328,382,100,Close);
  AcceptButton=Btn("Launch Chari",438,382,152,()=>{Process.Start(new ProcessStartInfo(pkg.Exe){WorkingDirectory=pkg.Root,UseShellExecute=true});Close();},true);
  timer.Start();
 }
}
internal static class Program {
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  try{
   if(args.Length==1&&args[0]=="--uninstall"){Package.Uninstall();return 0;}
   if(args.Length!=0)return 2;
   bool own;
   using(var single=new Mutex(true,@"Local\ChariInstaller_222",out own)){
    if(!own){MessageBox.Show("Chari Setup is already open.");return 1;}
    using(var signal=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\Chari_222_BrowserConnected"))
    using(var wizard=new Wizard(new Package(),signal))Application.Run(wizard);
   }
   return 0;
  }catch(Exception ex){MessageBox.Show(ex.Message,"Chari Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
 }
}
