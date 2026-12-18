using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;
using Microsoft.Win32;
partial class Setup {
#if CLIENT
 const string key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\DomainDeskClient";
 static string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","DomainDeskClient");
 static string exe=Path.Combine(home,"DomainDeskClient.exe"),remove=Path.Combine(home,"Uninstall.exe");
 static string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Domain Desktop Client.lnk");
#else
 const string key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\DomainDesk";
 static string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","DomainDesk");
 static string exe=Path.Combine(home,"DomainDesk.exe"), remove=Path.Combine(home,"Uninstall.exe");
 static string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"DomainDesk.lnk");
#endif
 static void Extract(string file){
  using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("DomainDesk.exe"))
  using(var dest=File.Create(file))source.CopyTo(dest);
 }
 [STAThread] static int Main(string[] args){
  try{
   Application.EnableVisualStyles();
   if(args.Length==2&&args[0]=="--update")return Upgrade(Int32.Parse(args[1]));
   if(args.Length==1&&args[0]=="--verify"){
    string tmp=Path.GetTempFileName();
    try{Extract(tmp);return System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(tmp),File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Path.GetFileName(exe))))?0:1;}finally{File.Delete(tmp);}
   }
   if(args.Length==1&&args[0]=="/remove"){
    if(!Wizard.Prompt(true,"Программа и её ярлыки будут удалены. Профиль, настройки и журнал сохранятся на этом компьютере."))return 0;
    File.Delete(exe);RemoveShortcut(link);RemoveShortcut(desktopLink);Registry.CurrentUser.DeleteSubKeyTree(key,false);
    if(File.Exists(remove))File.Move(remove,Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".tmp"));
    if(Directory.Exists(home)&&Directory.GetFileSystemEntries(home).Length==0)Directory.Delete(home);
    return 0;
   }
   using(var wizard=new Wizard())wizard.ShowDialog();
   return 0;
  }catch(Exception e){Wizard.Prompt(false,e.Message);return 1;}
 }
}
