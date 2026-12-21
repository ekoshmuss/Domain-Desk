using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;
using Microsoft.Win32;
partial class Setup {
 const string key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\DomainDesk";
 static RegistryKey machine=Registry.LocalMachine;
 static readonly string defaultHome=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"DomainDesk");
 static readonly string originalHome=Locations.Installed(machine,key,defaultHome);
 static string home=originalHome;
 static string legacyHome=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","DomainDesk");
 static string exe{get{return Path.Combine(home,"DomainDesk.exe");}}
 static string remove{get{return Path.Combine(home,"Uninstall.exe");}}
 static string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),"DomainDesk.lnk");
 static string legacyLink=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"DomainDesk.lnk");
 static string legacyDesktop=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"DomainDesk.lnk");
 static bool Same(string a,string b){return String.Equals(a.TrimEnd('\\'),b.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);}
 static string Destination(string value){
  string path=value.Trim().Replace('/','\\');
  if(path.Length<4||!Char.IsLetter(path[0])||path[1]!=':'||path[2]!='\\'||path.IndexOf(':',2)>=0)
   throw new IOException("Укажите полный путь к папке на локальном диске.");
  path=Path.GetFullPath(path).TrimEnd('\\');
  if(path.Length<4||path.Length>200||new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Fixed)
   throw new IOException("Выберите отдельную папку на локальном диске. Длина пути до 200 символов.");
  if(Same(path,legacyHome)||File.Exists(path))throw new IOException("Выберите другую папку для установки.");
  for(var dir=new DirectoryInfo(path);dir!=null;dir=dir.Parent){
   if(dir.Exists&&(dir.Attributes&FileAttributes.ReparsePoint)!=0)
    throw new IOException("Путь не должен содержать ссылки на другие папки.");
  }
  if(Directory.Exists(path)&&!Same(path,originalHome)&&Directory.GetFileSystemEntries(path).Length>0)
   throw new IOException("Папка занята. Выберите пустую папку или создайте новую.");
  return path;
 }
 static bool IsAdmin(){
  using(var id=System.Security.Principal.WindowsIdentity.GetCurrent())
   return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
 }
 static void MachineOperation(string operation){
  if(!IsAdmin())throw new UnauthorizedAccessException("Нужно подтверждение администратора Windows.");
  using(var gate=new System.Threading.Mutex(false,@"Global\DomainDesk.Install")){
   try{if(!gate.WaitOne(0))throw new IOException("Другая установка уже выполняется.");}
   catch(System.Threading.AbandonedMutexException){}
   try{
    int options=-1;
    const string installPrefix="--machine-install-";
    if(operation.StartsWith(installPrefix,StringComparison.Ordinal)){
     string[] parts=operation.Substring(installPrefix.Length).Split(':');
     if(parts.Length!=2||!Int32.TryParse(parts[0],out options)||options<0||options>3)
      throw new ArgumentException("Неверный режим установки.");
     home=Destination(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(parts[1])));
    }
    if(Directory.Exists(home)&&(File.GetAttributes(home)&FileAttributes.ReparsePoint)!=0)
     throw new IOException("Папка DomainDesk не должна быть ссылкой.");
    if(operation=="--machine-remove"){
     File.Delete(exe);RemoveShortcut(link);RemoveShortcut(desktopLink);
     machine.DeleteSubKeyTree(key,false);
     if(File.Exists(remove)){
      var retired=Path.Combine(home,Guid.NewGuid().ToString("N")+".tmp");
      File.Move(remove,retired);
      Cleanup(retired);
      if(File.Exists(retired)){MoveFileEx(retired,null,4);MoveFileEx(home,null,4);}
     }
     if(Directory.Exists(home)&&Directory.GetFileSystemEntries(home).Length==0)Directory.Delete(home);
    }else if(operation=="--machine-update"){
     if(!File.Exists(exe)||!File.Exists(remove))throw new IOException("Сначала установите DomainDesk.");
     Install(File.Exists(link),File.Exists(desktopLink),true);
    }else{
     if(options<0)throw new ArgumentException("Неверный режим установки.");
     Install((options&1)!=0,(options&2)!=0,false);
    }
   }finally{gate.ReleaseMutex();}
  }
 }
 [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern bool MoveFileEx(string existing,string destination,int flags);
 static void Elevate(string operation){
  if(IsAdmin()){MachineOperation(operation);return;}
  string path=Assembly.GetExecutingAssembly().Location;
  using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,operation=="--machine-remove"?FileShare.Read|FileShare.Delete:FileShare.Read))
  using(var worker=Process.Start(new ProcessStartInfo(path,operation){UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory})){
   if(worker==null)throw new IOException("Не удалось запустить мастер с правами администратора.");
   worker.WaitForExit();
   if(worker.ExitCode!=0)throw new IOException("Установка не завершена. Закройте DomainDesk во всех сеансах Windows и повторите попытку.");
  }
 }
 static void Extract(string file){
  using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("DomainDesk.exe"))
  using(var dest=File.Create(file))source.CopyTo(dest);
 }
 [STAThread] static int Main(string[] args){
  try{
   Application.EnableVisualStyles();
   if(args.Length==1&&args[0].StartsWith("--machine-")){MachineOperation(args[0]);return 0;}
   if(args.Length==2&&args[0]=="--update")return Upgrade(Int32.Parse(args[1]));
   if(args.Length==1&&args[0]=="--verify"){
    string tmp=Path.GetTempFileName();
    try{Extract(tmp);return System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(tmp),File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"DomainDesk.exe")))?0:1;}finally{File.Delete(tmp);}
   }
   if(args.Length==1&&args[0]=="/remove"){
    if(!Wizard.Prompt(true,"Программа и ярлыки будут удалены для всех пользователей компьютера. Настройки и журналы сохранятся."))return 0;
    Elevate("--machine-remove");
    return 0;
   }
   using(var wizard=new Wizard())wizard.ShowDialog();
   return 0;
  }catch(Exception e){Wizard.Prompt(false,e.Message);return 1;}
 }
}
