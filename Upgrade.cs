using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

partial class Setup {
 static void WaitForExit(int pid){
  Process parent;
  try{parent=Process.GetProcessById(pid);}catch(ArgumentException){return;}
  using(parent){
   if(!parent.WaitForExit(60000))throw new IOException("DomainDesk не закрылся. Повторите обновление.");
  }
 }
 static void Restart(){
  using(var child=Process.Start(new ProcessStartInfo(exe){WorkingDirectory=home,UseShellExecute=false})){
   if(child==null)throw new IOException("Не удалось запустить DomainDesk.");
  }
 }
 static void Cleanup(string file){
  try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 static string LegacyExe{get{return Path.Combine(legacyHome,"DomainDesk.exe");}}
 static bool LegacyInstalled{get{return File.Exists(LegacyExe)&&File.Exists(Path.Combine(legacyHome,"Uninstall.exe"));}}
 static bool LegacyShortcut(string path){
  if(!File.Exists(path))return false;
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  return String.Equals((string)shell.CreateShortcut(path).TargetPath,LegacyExe,StringComparison.OrdinalIgnoreCase);
 }
 static void RemoveLegacy(){
  if(!LegacyInstalled)return;
  try{
   using(var reg=Registry.CurrentUser.OpenSubKey(key)){
    if(reg==null||!String.Equals(reg.GetValue("DisplayIcon") as string,LegacyExe,StringComparison.OrdinalIgnoreCase))return;
   }
   if(LegacyShortcut(legacyLink))File.Delete(legacyLink);
   if(LegacyShortcut(legacyDesktop))File.Delete(legacyDesktop);
   Cleanup(LegacyExe);
   if(File.Exists(LegacyExe))return;
   Cleanup(Path.Combine(legacyHome,"Uninstall.exe"));
   Registry.CurrentUser.DeleteSubKeyTree(key,false);
  }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Runtime.InteropServices.COMException){}
 }
 static void InstallForComputer(bool start,bool desktop){
  Elevate("--machine-install-"+((start?1:0)+(desktop?2:0))+":"+Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(home)));
  RemoveLegacy();
 }
 static int Upgrade(int pid){
  WaitForExit(pid);
  try{
   if(File.Exists(exe)&&File.Exists(remove)){
    if(AssemblyName.GetAssemblyName(exe).Version<Assembly.GetExecutingAssembly().GetName().Version)
     Elevate("--machine-update");
    RemoveLegacy();
   }else if(LegacyInstalled){
    InstallForComputer(LegacyShortcut(legacyLink),LegacyShortcut(legacyDesktop));
   }else throw new IOException("Сначала установите DomainDesk.");
  }catch{
   // Never start a per-user executable from an elevated setup process.
   string previous=File.Exists(exe)||IsAdmin()?exe:LegacyExe;
   if(File.Exists(previous))try{using(var child=Process.Start(new ProcessStartInfo(previous){WorkingDirectory=Path.GetDirectoryName(previous),UseShellExecute=false})){} }catch{}
   throw;
  }
  Restart();
  return 0;
 }
}
