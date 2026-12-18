using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Security.Principal;
using System.DirectoryServices;
using System.Windows.Forms;
using System.Drawing;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
partial class Desk {
 static string config=Path.Combine(folder,"account.bin"), legacy=Path.Combine(folder,"profile.bin");
 static string localName;
 static byte[] sessionKey,sessionSalt;
 static string domain,user,secret;
 static bool silent;
 static string controller="",endpoint,workstationDns="";
 [DllImport("Netapi32.dll",CharSet=CharSet.Unicode)]
 static extern int DsGetDcName(string computer,string name,IntPtr guid,string site,uint flags,out IntPtr info);
 [DllImport("Netapi32.dll")]static extern int NetApiBufferFree(IntPtr buffer);
 static string Locate(string name,string direct){
  if(!String.IsNullOrEmpty(direct))return direct;
  System.Net.IPAddress ip;
  if(System.Net.IPAddress.TryParse(name,out ip))return name;
  IntPtr info;
  if(DsGetDcName(null,name,IntPtr.Zero,null,0x40000210,out info)==0){
   try{
    string dc=Marshal.PtrToStringUni(Marshal.ReadIntPtr(info)).TrimStart('\\').TrimEnd('.');
    if(Host(dc))return dc;
   }finally{NetApiBufferFree(info);}
  }
  return name;
 }
 static string Probe(string name,string direct){
  string server=Locate(name,direct);
  System.Net.IPAddress[] addresses;
  try{addresses=System.Net.Dns.GetHostAddresses(server);}
  catch(System.Net.Sockets.SocketException){throw new Exception("DNS не находит "+server+". Проверьте VPN и внутренний DNS или укажите IP контроллера.");}
  foreach(var address in addresses){
   try{
    using(var client=new System.Net.Sockets.TcpClient(address.AddressFamily)){
     var operation=client.BeginConnect(address,389,null,null);
     using(var wait=operation.AsyncWaitHandle){
      if(!wait.WaitOne(3500))continue;
      client.EndConnect(operation);return server;
     }
    }
   }catch(System.Net.Sockets.SocketException){}
  }
  throw new Exception("Нет соединения с "+server+" по TCP 389. Проверьте адрес контроллера, VPN и доступ к LDAP.");
 }
 static DirectoryEntry Bind(string path){
  return new DirectoryEntry("LDAP://"+endpoint+"/"+path,user,secret,AuthenticationTypes.Secure|AuthenticationTypes.Signing|AuthenticationTypes.Sealing|AuthenticationTypes.ServerBind);
 }
 static byte[] Key(string password,byte[] salt){
  using(var k=new Rfc2898DeriveBytes(password,salt,200000,HashAlgorithmName.SHA256))return k.GetBytes(32);
 }
 static void UnlockLegacy(byte[] data,string name,string password,bool migrate=false){
  using(var b=new BinaryReader(new MemoryStream(data))){
   var salt=b.ReadBytes(16);var key=Key(password,salt);
   using(var r=new BinaryReader(new MemoryStream(ProtectedData.Unprotect(b.ReadBytes(data.Length-16),key,DataProtectionScope.CurrentUser)))){
    string d=r.ReadString(),u=r.ReadString(),p=r.ReadString();bool mode=r.ReadBoolean();
    string expected=migrate?name:r.ReadString();
    if(!String.Equals(expected,name,StringComparison.OrdinalIgnoreCase))throw new CryptographicException();
    controller=r.BaseStream.Position<r.BaseStream.Length?r.ReadString():"";
    workstationDns=r.BaseStream.Position<r.BaseStream.Length?r.ReadString():Convert.ToString(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\DomainDesk","WorkstationDns",""));
    localName=expected;sessionSalt=salt;sessionKey=key;domain=d;user=u;secret=p;silent=mode;ReadServers(r);
   }
  }
 }
 static void Save(bool create){
  Directory.CreateDirectory(folder);
  string temp=config+Guid.NewGuid().ToString("N");
  try{
   if(!create&&savedImage!=null&&!System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(config),savedImage))throw new IOException("Профиль изменён. Войдите заново.");
   var bytes=Encode();File.WriteAllBytes(temp,bytes);
   if(create)File.Move(temp,config);else File.Replace(temp,config,null);
   savedImage=bytes;
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static void Register(string name,string password){
  InitializeAdmin(name,password);savedImage=null;
  servers.Clear();active=-1;workstationDns=controller=domain=user=secret="";silent=false;Save(true);
 }
 static bool Host(string s){return s.Length<=253 && Regex.IsMatch(s,@"\A[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?(?:\.[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?)*\z");}
 static void Check(){
  endpoint=Probe(domain,controller);
  try{CheckDirectory();}
  catch(COMException e){
   string detail=e.ErrorCode==unchecked((int)0x8007052e)?"Сервер отклонил вход. Проверьте формат логина и состояние учётной записи.":e.Message;
   throw new Exception("LDAP на "+endpoint+" (0x"+e.ErrorCode.ToString("X8")+"). "+detail);
  }
 }
 static void CheckDirectory(){
  using(var root=Bind("RootDSE")){
   var dn=Convert.ToString(root.Properties["defaultNamingContext"].Value);
   if(String.IsNullOrEmpty(dn))throw new Exception("Домен не найден.");
   if(!String.IsNullOrEmpty(controller)&&!String.Equals(dn,"DC="+domain.Replace(".",",DC="),StringComparison.OrdinalIgnoreCase))
    throw new Exception("Контроллер обслуживает другой домен. Проверьте DNS-имя домена и адрес контроллера.");
   using(var entry=Bind(dn))using(var q=new DirectorySearcher(entry,"(objectClass=domainDNS)")){
    q.SearchScope=SearchScope.Base;
    if(q.FindOne()==null)throw new Exception("Нет доступа к каталогу.");
   }
  }
 }
 static bool Login(){
  if(!File.Exists(config)&&!Credentials(true,File.Exists(legacy)))return false;
  return Credentials(false,false);
 }
 static bool Credentials(bool create,bool migrate){
  using(var f=new Form{Text="DomainDesk",BackColor=Color.White,Font=new Font("Segoe UI",10),ClientSize=new Size(490,create&&!migrate?402:332),StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false}){
   f.Controls.Add(new Label{Text=create?"Создание локального входа":"Вход в DomainDesk",AutoSize=true,Left=24,Top=20,Font=new Font("Segoe UI",17,FontStyle.Bold),ForeColor=blue});
   f.Controls.Add(new Label{Text=migrate?"Задайте логин и введите прежний пароль приложения.":create?"Создайте учётную запись администратора приложения.":"Введите данные учётной записи приложения.",AutoSize=true,Left=28,Top=68});
   int y=108;
   Func<string,bool,TextBox> field=(caption,mask)=>{
    f.Controls.Add(new Label{Left=28,Top=y,AutoSize=true,Text=caption});
    var t=new TextBox{Left=30,Top=y+24,Width=430,UseSystemPasswordChar=mask};f.Controls.Add(t);y+=68;return t;
   };
   var login=field("Логин",false);login.MaxLength=64;
   var pass=field(create&&!migrate?"Пароль приложения (от 8 символов)":"Пароль приложения",true);
   var repeat=create&&!migrate?field("Повторите пароль",true):null;
   var ok=Btn(create?"Сохранить и перейти ко входу":"Войти",430,delegate{});
   ok.Location=new Point(30,y+8);f.Controls.Add(ok);f.AcceptButton=ok;
   f.FormClosing+=(s,e)=>{if(!ok.Enabled)e.Cancel=true;};
   ok.Click+=async delegate{
    string name=login.Text.Trim(),password=pass.Text;
    try{
     if(name.Length==0||password.Length==0)throw new Exception("Введите логин и пароль.");
     if(repeat!=null&&(password.Length<8||password!=repeat.Text))throw new Exception("Проверьте длину и совпадение паролей.");
     foreach(Control c in f.Controls)c.Enabled=false;
     await Task.Run(()=>{
      if(migrate){Unlock(File.ReadAllBytes(legacy),name,password,true);Save(true);}
      else if(create)Register(name,password);
      else {Unlock(File.ReadAllBytes(config),name,password);Record("Вход",localName);}
     });
     ok.Enabled=true;f.DialogResult=DialogResult.OK;
    }catch(Exception ex){
     foreach(Control c in f.Controls)c.Enabled=true;
     pass.Clear();if(repeat!=null)repeat.Clear();pass.Focus();
     MessageBox.Show(f,ex is CryptographicException?"Неверный логин или пароль приложения.":ex.Message,"DomainDesk");
    }
   };
   LoginTheme(f);return f.ShowDialog()==DialogResult.OK;
  }
 }
 [StructLayout(LayoutKind.Sequential)]struct Startup{public int cb;public IntPtr reserved,desktop,title;public int x,y,w,h,cx,cy,fill,flags;public short show,len;public IntPtr data,input,output,error;}
 [StructLayout(LayoutKind.Sequential)]struct Proc{public IntPtr process,thread;public int pid,tid;}
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool CreateProcessWithLogonW(string name,string dom,string pwd,int flags,string app,StringBuilder cmd,int options,IntPtr env,string dir,ref Startup startup,out Proc info);
 static string NamePart{get{return user.Substring(user.IndexOf('\\')+1);}}
 static string DomPart{get{return user.Contains("\\")?user.Split('\\')[0]:null;}}
 static void Launch(string args){
  const int STARTF_USESHOWWINDOW=1,SW_SHOWMAXIMIZED=3;
  var startup=new Startup{cb=Marshal.SizeOf(typeof(Startup)),flags=STARTF_USESHOWWINDOW,show=SW_SHOWMAXIMIZED};Proc proc;
  string exe=Path.Combine(Environment.SystemDirectory,"mstsc.exe");
  if(!CreateProcessWithLogonW(NamePart,DomPart,secret,2,exe,new StringBuilder("\""+exe+"\" "+args),0,IntPtr.Zero,Environment.SystemDirectory,ref startup,out proc))throw new System.ComponentModel.Win32Exception();
  CloseHandle(proc.thread);CloseHandle(proc.process);
 }
}
