using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;
using Microsoft.Win32;
partial class Setup {
 const string key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\DomainDesk";
 static string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","DomainDesk");
 static string exe=Path.Combine(home,"DomainDesk.exe"), remove=Path.Combine(home,"Uninstall.exe");
 static string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"DomainDesk.lnk");
 static void Extract(string file){
  using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("DomainDesk.exe"))
  using(var dest=File.Create(file))source.CopyTo(dest);
 }
 [STAThread] static int Main(string[] args){
  try{
   if(args.Length==2&&args[0]=="--update")return Upgrade(Int32.Parse(args[1]));
   if(args.Length==1&&args[0]=="--verify"){
    string tmp=Path.GetTempFileName();
    try{Extract(tmp);return System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(tmp),File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"DomainDesk.exe")))?0:1;}finally{File.Delete(tmp);}
   }
   if(args.Length==1&&args[0]=="/remove"){
    if(MessageBox.Show("Удалить DomainDesk? Профиль и журнал сохранятся в %LocalAppData%\\DomainDesk.","DomainDesk",MessageBoxButtons.YesNo)!=DialogResult.Yes)return 0;
    File.Delete(exe);File.Delete(link);Registry.CurrentUser.DeleteSubKeyTree(key,false);
    if(File.Exists(remove))File.Move(remove,Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".tmp"));
    if(Directory.Exists(home)&&Directory.GetFileSystemEntries(home).Length==0)Directory.Delete(home);
    return 0;
   }
   if(MessageBox.Show("Установить DomainDesk для текущего пользователя?\n\n"+home+"\n\nЯрлык появится в меню «Пуск».","Установка DomainDesk",MessageBoxButtons.YesNo)!=DialogResult.Yes)return 0;
   Directory.CreateDirectory(home);
   Extract(exe);File.Copy(Application.ExecutablePath,remove,true);
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   dynamic shortcut=shell.CreateShortcut(link);shortcut.TargetPath=exe;shortcut.WorkingDirectory=home;shortcut.Save();
   using(var reg=Registry.CurrentUser.CreateSubKey(key)){
    reg.SetValue("DisplayName","DomainDesk");reg.SetValue("DisplayVersion",BuildInfo.Version);reg.SetValue("DisplayIcon",exe);
    reg.SetValue("UninstallString","\""+remove+"\" /remove");
   }
   if(MessageBox.Show("Установка завершена. Запустить DomainDesk?","DomainDesk",MessageBoxButtons.YesNo)==DialogResult.Yes)Process.Start(exe);
   return 0;
  }catch(Exception e){MessageBox.Show(e.Message,"DomainDesk");return 1;}
 }
}
