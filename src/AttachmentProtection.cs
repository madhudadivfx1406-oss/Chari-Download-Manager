using System;
using System.IO;
using System.Net;
using System.Text;
using System.Runtime.InteropServices; using System.Threading;
using Microsoft.Win32.SafeHandles;

public sealed class AttachmentSecurityException:IOException{
 public AttachmentSecurityException(string message,Exception inner=null):base(message,inner){}
}
[ComImport,Guid("73DB1241-1E85-4581-8E4F-A81E1D0F8C57"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAttachmentExecute{
 [PreserveSig]int SetClientTitle([MarshalAs(UnmanagedType.LPWStr)]string title);
 [PreserveSig]int SetClientGuid(ref Guid guid);
 [PreserveSig]int SetLocalPath([MarshalAs(UnmanagedType.LPWStr)]string path);
 [PreserveSig]int SetFileName([MarshalAs(UnmanagedType.LPWStr)]string name);
 [PreserveSig]int SetSource([MarshalAs(UnmanagedType.LPWStr)]string source);
 [PreserveSig]int SetReferrer([MarshalAs(UnmanagedType.LPWStr)]string refer);
 [PreserveSig]int CheckPolicy();
 [PreserveSig]int Prompt(IntPtr hwnd,int prompt,out int action);
 [PreserveSig]int Save();
}
public static class AttachmentProtection{
 static readonly Guid Clsid=new Guid("4125DD96-E03A-4103-8F70-E0597D803B9C");
 static readonly Guid Client=new Guid("A4763FB1-5FE8-4CEE-9D46-B9017F80A94B");
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
 public static void MarkInternet(string path,string source=null){
  string stream=Path.GetFullPath(path)+":Zone.Identifier";
  using(var handle=CreateFile(stream,0x40000000,7,IntPtr.Zero,2,0x80,IntPtr.Zero)){
   if(handle.IsInvalid)throw new AttachmentSecurityException("The destination filesystem cannot retain Windows internet-origin protection (error "+Marshal.GetLastWin32Error()+"). Choose an NTFS destination.");
   using(var f=new FileStream(handle,FileAccess.Write)){string zone="[ZoneTransfer]\r\nZoneId=3\r\n";Uri u;if(Uri.TryCreate(source,UriKind.Absolute,out u)&&(u.Scheme=="http"||u.Scheme=="https")){var clean=new UriBuilder(u){Query="",Fragment="",UserName="",Password=""};zone+="HostUrl="+clean.Uri.AbsoluteUri+"\r\n";}byte[] b=Encoding.UTF8.GetBytes(zone);f.Write(b,0,b.Length);f.Flush(true);}
  }
 }
 static void Check(int hr,string step){if(hr!=0)throw new AttachmentSecurityException("Windows attachment check did not approve "+step+" (0x"+hr.ToString("X8")+"). Review the security warning; Chari will not automatically retry.");}
 public static void CheckSavedFile(string path,string source){if(Thread.CurrentThread.GetApartmentState()==ApartmentState.STA){CheckSavedFileSta(path,source);return;}Exception failure=null;var th=new Thread(()=>{try{CheckSavedFileSta(path,source);}catch(Exception e){failure=e;}});th.SetApartmentState(ApartmentState.STA);th.IsBackground=true;th.Start();th.Join();if(failure!=null)throw failure;} static void CheckSavedFileSta(string path,string source){
  object obj=null;try{
   obj=Activator.CreateInstance(Type.GetTypeFromCLSID(Clsid,true));
   var ae=(IAttachmentExecute)obj;var id=Client;
   Check(ae.SetClientGuid(ref id),"client registration");Check(ae.SetClientTitle("Chari Download Manager"),"client title");
   Check(ae.SetLocalPath(path),"file path");
   Uri u;if(Uri.TryCreate(source,UriKind.Absolute,out u)){
    // Preserve provenance without persisting private signed URL query parameters.
    var sanitized=new UriBuilder(u){Query="",Fragment=""};Check(ae.SetSource(sanitized.Uri.AbsoluteUri),"source URL");
   }
   Check(ae.Save(),"the saved file");
   if(!File.Exists(path))throw new AttachmentSecurityException("Windows removed the downloaded file during its security check.");
   // Retain a conservative internet-zone marker even for browser handoffs to localhost or a trusted zone.
   MarkInternet(path,source);
  }catch(AttachmentSecurityException){throw;}catch(Exception ex){throw new AttachmentSecurityException("Windows could not validate the downloaded attachment.",ex);}finally{if(obj!=null&&Marshal.IsComObject(obj))Marshal.FinalReleaseComObject(obj);}
 }
}