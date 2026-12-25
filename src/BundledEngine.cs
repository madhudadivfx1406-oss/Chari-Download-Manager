using System;
using System.IO;
using System.Security.Cryptography;
using System.Reflection;

public static class BundledEngine{
 const string Sha="BE2099C214F63A3CB4954B09A0BECD6E2E34660B886D4C898D260FEBFE9D70C2";
 static string Hash(string path){using(var h=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");}
 static void Extract(string resource,string target,string expected=null){
  if(File.Exists(target)){if(expected!=null&&Hash(target)!=expected)throw new IOException("Existing torrent engine failed its integrity check. Restore the original Chari engine.");return;}
  string tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{using(var src=typeof(BundledEngine).Assembly.GetManifestResourceStream(resource)){if(src==null)throw new IOException("Missing embedded engine resource "+resource);using(var dst=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))src.CopyTo(dst);}
    if(expected!=null&&Hash(tmp)!=expected)throw new IOException("Embedded engine failed its integrity check.");
    try{File.Move(tmp,target);}catch(IOException){if(!File.Exists(target)||(expected!=null&&Hash(target)!=expected))throw;}
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 public static string Ensure(){
  string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"TorrentEngine","aria2-1.37.0-win-64bit-build1");
  Directory.CreateDirectory(dir);
  string exe=Path.Combine(dir,"aria2c.exe");
  Extract("Chari.aria2.exe",exe,Sha);
  Extract("Chari.aria2.COPYING",Path.Combine(dir,"COPYING"));
  Extract("Chari.aria2.LICENSE.OpenSSL",Path.Combine(dir,"LICENSE.OpenSSL"));
  Extract("Chari.aria2.AUTHORS",Path.Combine(dir,"AUTHORS"));
  Extract("Chari.aria2.SOURCE",Path.Combine(dir,"SOURCE.txt"));
  return exe;
 }
}