using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Principal;
using System.DirectoryServices;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

partial class Desk : Form {
 static readonly string folder=Locations.Current(Locations.Root);
 static readonly string log=Path.Combine(folder,"events.tsv"), stars=Path.Combine(folder,"favorites.txt");
 static readonly string account=WindowsIdentity.GetCurrent().Name;
 static readonly Color blue=Color.FromArgb(111,96,184);
 static void Record(string action,string target=""){
  Directory.CreateDirectory(folder);
  File.AppendAllText(log,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"\t"+account+" / "+localName+"\t"+action+"\t"+target.Replace("\n"," ").Replace("\r"," ").Replace("\t"," ")+"\r\n");
 }
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool LogonUser(string user,string domain,string password,int type,int provider,out IntPtr token);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 static Button Btn(string title,int width,EventHandler click){
  var b=new SoftButton{Text=title,Width=width,Height=36,FlatStyle=FlatStyle.Flat,BackColor=blue,ForeColor=Color.White,Cursor=Cursors.Hand};
  b.FlatAppearance.BorderSize=0;b.Click+=click;return b;
 }
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr window);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr window);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr window);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr window,int command);
 [DllImport("user32.dll")]static extern IntPtr GetLastActivePopup(IntPtr owner);
 static string InstanceName(){
  using(var identity=WindowsIdentity.GetCurrent())return @"Local\DomainDesk."+identity.User.Value;
 }
 static void RestoreExisting(){
  using(var self=Process.GetCurrentProcess()){
   for(int attempt=0;attempt<60;attempt++){
    foreach(var other in Process.GetProcessesByName(self.ProcessName))using(other){
     try{
      if(other.Id==self.Id||other.SessionId!=self.SessionId)continue;
      var root=other.MainWindowHandle;
      if(root==IntPtr.Zero||!String.Equals(other.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))continue;
      const int SW_RESTORE=9;
      if(IsIconic(root))ShowWindowAsync(root,SW_RESTORE);
      var modal=GetLastActivePopup(root);
      var front=modal!=IntPtr.Zero&&IsWindowVisible(modal)?modal:root;
      if(front!=root&&IsIconic(front))ShowWindowAsync(front,SW_RESTORE);
      SetForegroundWindow(front);
      return;
     }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
    }
    System.Threading.Thread.Sleep(80);
   }
  }
 }
 [STAThread] static void Main(){
  var args=Environment.GetCommandLineArgs();
  if(args.Length>1&&args[1]=="--temporary-ip"){
   Environment.ExitCode=TemporaryIpWorker(args);return;
  }
  if(args.Length>1&&args[1]=="--temporary-route"){
   Environment.ExitCode=RouteWorker(args);return;
  }
  using(var gate=new System.Threading.Mutex(false,InstanceName())){
   bool acquired=false;
   try{
    try{acquired=gate.WaitOne(0);}catch(System.Threading.AbandonedMutexException){acquired=true;}
    if(!acquired){RestoreExisting();return;}
    RunDesk();
   }finally{if(acquired)gate.ReleaseMutex();}
  }
 }
 static void RunDesk(){
  ClearOldInstallers();
  Application.EnableVisualStyles();
  Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
  Application.ThreadException+=(s,e)=>{
   var window=Application.OpenForms.OfType<Desk>().FirstOrDefault();
   if(window!=null)window.Failure("Ошибка приложения",e.Exception.Message);
   else ShowCommandNotice(null,NoticeKind.Error,"Ошибка DomainDesk",e.Exception.Message);
  };
  while(Login()){
   if(!ConfirmTerms())return;
   Desk previous=null;
   while(true){
    using(var window=new Desk(false,previous)){
     Application.Run(window);
     if(window.requestedZoom<0){
      if(!window.signOut)return;
      break;
     }
     SetZoom(window.requestedZoom);
     previous=window;
    }
   }
   Array.Clear(sessionKey,0,sessionKey.Length);current=null;accounts.Clear();servers.Clear();active=-1;
   domain=user=secret=localName=endpoint=controller=workstationDns="";silent=false;savedImage=null;
  }
 }
 static string Read(SearchResult r,string field){return r.Properties.Contains(field)?r.Properties[field][0].ToString():"";}
 static List<string[]> DirectoryRows(bool people){
  var rows=new List<string[]>();
  using(var root=Bind("RootDSE"))
  using(var entry=Bind(root.Properties["defaultNamingContext"].Value.ToString()))
  using(var q=new DirectorySearcher(entry)){
   q.Filter=people?"(&(objectCategory=person)(objectClass=user))":"(&(objectCategory=computer)(dNSHostName=*)(!(userAccountControl:1.2.840.113556.1.4.803:=2)))";
   var fields=people?directoryFields:new[]{"name","dNSHostName","primaryGroupID"};
   q.PropertiesToLoad.AddRange(fields);q.PageSize=500;q.ClientTimeout=TimeSpan.FromSeconds(30);
   using(var results=q.FindAll())foreach(SearchResult r in results){
    var row=fields.Select(k=>Read(r,k)).ToArray();
    if(people){
     row[4]=r.Properties.Contains("objectGUID")?new Guid((byte[])r.Properties["objectGUID"][0]).ToString("N"):"";
    }else row=MachineRow(row[0],row[1],row[2]);
    rows.Add(row);
   }
  }
  return rows.OrderBy(r=>r[0]).ToList();
 }
 [StructLayout(LayoutKind.Sequential)] struct Session{public int Id; public IntPtr Name; public int State;}
 [DllImport("wtsapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr WTSOpenServer(string server);
 [DllImport("wtsapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool WTSEnumerateSessions(IntPtr server,int reserved,int version,out IntPtr data,out int count);
 [DllImport("wtsapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool WTSQuerySessionInformation(IntPtr server,int id,int info,out IntPtr value,out int size);
 [DllImport("wtsapi32.dll")]static extern void WTSFreeMemory(IntPtr data);
 [DllImport("wtsapi32.dll")]static extern void WTSCloseServer(IntPtr server);
 class SessionInfo {
  public readonly Dictionary<int,string> Active=new Dictionary<int,string>();
  public int ConsoleId=-1;
  public bool Disconnected;
  public void Add(int id,string station,int state,string login){
   if(id<=0||String.IsNullOrWhiteSpace(login))return;
   if(state==4){Disconnected=true;return;}
   if(state!=0)return;
   Active[id]=login;
   if(String.Equals(station,"Console",StringComparison.OrdinalIgnoreCase))ConsoleId=id;
  }
  public string Summary{
   get{
    if(Active.Count==0)return Disconnected?"Сеанс отключён":"Вход не выполнен";
    string name;
    if(!Active.TryGetValue(ConsoleId,out name))name=Active.OrderBy(x=>x.Key).First().Value;
    return name+(Active.Count>1?"  +"+(Active.Count-1):"");
   }
  }
 }
 static SessionInfo Sessions(string target,bool includeDisconnected){
  var result=new SessionInfo();
  IntPtr server=WTSOpenServer(target);
  if(server==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
  try{
   IntPtr data;int n;
   if(!WTSEnumerateSessions(server,0,1,out data,out n))throw new System.ComponentModel.Win32Exception();
   int error=0;
   try{for(int i=0;i<n;i++){
    var item=(Session)Marshal.PtrToStructure(IntPtr.Add(data,i*Marshal.SizeOf(typeof(Session))),typeof(Session));
    if(item.Id<=0||(item.State!=0&&(!includeDisconnected||item.State!=4)))continue;
    IntPtr value;int size;
    if(!WTSQuerySessionInformation(server,item.Id,5,out value,out size)){
     int code=Marshal.GetLastWin32Error();
     if(!includeDisconnected)throw new System.ComponentModel.Win32Exception(code);
     error=code;continue;
    }
    try{result.Add(item.Id,Marshal.PtrToStringUni(item.Name),item.State,Marshal.PtrToStringUni(value));}
    finally{WTSFreeMemory(value);}
   }}finally{WTSFreeMemory(data);}
   if(error!=0&&result.Active.Count==0)throw new System.ComponentModel.Win32Exception(error);
  }finally{WTSCloseServer(server);}
  return result;
 }
 static SessionInfo ProfileSessions(string target,Server profile,bool includeDisconnected){
  if(!Host(target)||profile==null)throw new ArgumentException("Проверьте имя компьютера и профиль контроллера.");
  int split=profile.Login.IndexOf('\\');
  string login=profile.Login.Substring(split+1),dom=split<0?null:profile.Login.Substring(0,split);
  IntPtr token;
  if(!LogonUser(login,dom,profile.Password,9,3,out token))throw new System.ComponentModel.Win32Exception();
  try{using(WindowsIdentity.Impersonate(token))return Sessions(target,includeDisconnected);}
  finally{CloseHandle(token);}
 }
}
