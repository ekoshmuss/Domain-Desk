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
 static int Upgrade(int pid){
  if(!File.Exists(exe)||!File.Exists(remove))throw new IOException("Установите DomainDesk для текущего пользователя.");
  string prefix=Path.Combine(home,Guid.NewGuid().ToString("N"));
  string app=prefix+".app",setup=prefix+".setup",old=prefix+".old",prior=prefix+".prior";
  bool exited=false,swapped=false,changed=false,started=false;
  try{
   WaitForExit(pid);exited=true;
   Extract(app);
   File.Copy(Assembly.GetExecutingAssembly().Location,setup);
   if(AssemblyName.GetAssemblyName(app).Version!=Assembly.GetExecutingAssembly().GetName().Version)
    throw new InvalidDataException("Версия приложения не совпадает с выпуском.");
   using(var mutex=new System.Threading.Mutex(false,@"Local\DomainDesk.Install")){
    try{if(!mutex.WaitOne(0))throw new IOException("Другое обновление уже запущено.");}
    catch(System.Threading.AbandonedMutexException){}
    try{
     if(AssemblyName.GetAssemblyName(exe).Version>=Assembly.GetExecutingAssembly().GetName().Version)
      throw new IOException("Эта или более новая версия уже установлена.");
     try{
      File.Replace(app,exe,old);swapped=true;
      File.Replace(setup,remove,prior);changed=true;
      Restart();started=true;
     }catch{
      try{if(changed)File.Replace(prior,remove,null);}
      finally{if(swapped)File.Replace(old,exe,null);}
      throw;
     }
     try{using(var reg=Registry.CurrentUser.OpenSubKey(key,true))if(reg!=null)reg.SetValue("DisplayVersion",BuildInfo.Version);}
     catch(UnauthorizedAccessException){}catch(IOException){}
    }finally{mutex.ReleaseMutex();}
   }
   return 0;
  }catch{
   if(exited&&!started&&File.Exists(exe))try{Restart();}catch{}
   throw;
  }finally{
   Cleanup(app);Cleanup(setup);
   if(started){Cleanup(old);Cleanup(prior);}
  }
 }
}
