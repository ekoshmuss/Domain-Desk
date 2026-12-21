using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading.Tasks;
using Microsoft.Win32;
partial class Desk {
 static readonly string[] operations={"Выключить компьютер","Перезагрузить компьютер","Сменить IP-адрес","Включить компьютер"};
 enum NoticeKind { Confirm,Force,Success,Info,Error }
 class CommandNotice:Form {
  readonly NoticeKind kind;
  readonly string heading;
  public CommandNotice(NoticeKind type,string title,string details,string action=""){
   kind=type;heading=title;Text=title;Font=normal;BackColor=paper;DoubleBuffered=true;
   FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
   bool ask=type==NoticeKind.Confirm||type==NoticeKind.Force;
   var body=new Label{Text=details,UseMnemonic=false,TextAlign=ContentAlignment.MiddleCenter,ForeColor=ink,Font=normal,Left=24,Top=168,Width=492};
   body.Height=Math.Max(44,Dip(body.GetPreferredSize(new Size(Px(492),0)).Height)+12);
   ClientSize=new Size(540,body.Bottom+82);Controls.Add(body);
   var close=Btn("×",32,delegate{DialogResult=DialogResult.Cancel;});
   close.SetBounds(496,11,32,32);close.BackColor=lav;((SoftButton)close).Surface=blue;((SoftButton)close).Glyph="\uE711";close.AccessibleName="Закрыть";Controls.Add(close);
   var cancel=Btn(ask?"Отмена":"Понятно",160,delegate{DialogResult=DialogResult.Cancel;});
   cancel.SetBounds(ask?74:190,Height-61,160,39);cancel.BackColor=ask?lav:blue;
   Controls.Add(cancel);CancelButton=cancel;ActiveControl=cancel;
   if(ask){
    var yes=Btn(action,218,delegate{DialogResult=DialogResult.Yes;});
    yes.SetBounds(248,Height-61,218,39);yes.BackColor=type==NoticeKind.Force?coral:blue;
    Controls.Add(yes);
   }else AcceptButton=cancel;
   LayoutScale(this);
   using(var path=new GraphicsPath()){
    path.AddArc(0,0,32,32,180,90);path.AddArc(Width-32,0,32,32,270,90);
    path.AddArc(Width-32,Height-32,32,32,0,90);path.AddArc(0,Height-32,32,32,90,90);
    path.CloseFigure();Region=new Region(path);
   }
  }
  protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ClassStyle|=0x20000;return cp;}}
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);var g=Canvas(e.Graphics);int Width=Dip(this.Width);
   Box(g,blue,0,0,Width,54,0);
   Txt(g,"\uE7F4",symbol,Color.White,20,0,32,54,true);
   Txt(g,kind==NoticeKind.Confirm||kind==NoticeKind.Force?"ПОДТВЕРЖДЕНИЕ":"РЕЗУЛЬТАТ",strong,Color.White,61,0,410,54);
   bool success=kind==NoticeKind.Success;
   Color accent=success?Color.FromArgb(44,180,109):kind==NoticeKind.Info?aqua:kind==NoticeKind.Confirm?lav:coral;
   Box(g,accent,244,72,52,52,26);
   if(success){
    using(var pen=new Pen(Color.White,5){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
     g.DrawLines(pen,new[]{new Point(257,98),new Point(266,107),new Point(283,89)});
   }else Txt(g,kind==NoticeKind.Info?"i":kind==NoticeKind.Confirm?"?":"!",big,Color.White,244,71,52,52,true);
   Txt(g,heading,big,ink,10,130,Width-20,38,true);
  }
 }
 static bool ShowCommandNotice(Form owner,NoticeKind kind,string title,string details,string action=""){
  using(var form=new CommandNotice(kind,title,details,action))return form.ShowDialog(owner)==DialogResult.Yes;
 }
 class ActionWindow:Form{
  public int Choice=-1;
  public Button[] Items;
  string host;
  bool commands;
  bool directory;
  public ActionWindow(string name,bool cmd,bool? disabled=null){
   directory=disabled.HasValue;
   host=name;commands=cmd;Font=normal;BackColor=paper;DoubleBuffered=true;KeyPreview=true;
   FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
   ClientSize=new Size(536,directory?250:cmd?298:202);Text=directory?"Пользователь AD":cmd?"Команды":"Подключение";
   string[] names=directory?new[]{"Переименовать","Изменить пароль",disabled.Value?"Включить пользователя":"Отключить пользователя","Разблокировать пользователя"}:cmd?operations:new[]{"Просмотр","Управление RDP"};
   Items=new Button[names.Length];
   for(int j=0;j<names.Length;j++){
    int k=j;
    var b=Btn(names[j],237,delegate{Choice=k;Close();});
    b.SetBounds(24+(j%2)*251,122+j/2*60,237,47);
    b.BackColor=cmd?new[]{coral,lav,blue,aqua}[j]:j==0?aqua:blue;
    if(directory){
     b.BackColor=j==0?blue:j==1?aqua:j==3?Color.SeaGreen:disabled.Value?blue:Color.FromArgb(193,57,68);
    }
    b.Enabled=directory?Can(Grant.Admin|Grant.DirectoryTab)&&(j!=3||!disabled.Value):cmd?Can(Grant.Execute):j==0?ViewAvailable:Can(Grant.Control);
    Items[j]=b;Controls.Add(b);
   }
   if(cmd&&Can(Grant.Execute)){
    var edit=Btn("MAC-адрес",124,delegate{Choice=4;Close();});
    edit.SetBounds(387,243,125,33);edit.BackColor=lav;Controls.Add(edit);
   }
   var close=Btn("×",31,delegate{Close();});close.SetBounds(492,12,32,32);close.AccessibleName="Закрыть";close.BackColor=lav;((SoftButton)close).Surface=blue;((SoftButton)close).Glyph="\uE711";Controls.Add(close);
   KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();};
   Deactivate+=delegate{if(Visible&&!Disposing&&Choice<0)BeginInvoke(new Action(Close));};
   LayoutScale(this);
   using(var path=new GraphicsPath()){
    path.AddArc(0,0,32,32,180,90);path.AddArc(Width-32,0,32,32,270,90);path.AddArc(Width-32,Height-32,32,32,0,90);path.AddArc(0,Height-32,32,32,90,90);path.CloseFigure();Region=new Region(path);
   }
  }
  protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ClassStyle|=0x20000;return cp;}}
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);var g=Canvas(e.Graphics);int Width=Dip(this.Width);Box(g,blue,0,0,Width,56,0);
   Txt(g,directory?"\uE77B":"\uE7F4",symbol,Color.White,20,0,32,56,true);
   Txt(g,directory?"ПОЛЬЗОВАТЕЛИ AD":commands?"КОМАНДЫ":"ПОДКЛЮЧЕНИЕ",strong,Color.White,61,0,405,56);
   Txt(g,host,big,ink,22,60,Width-44,53,true);
   if(commands&&Can(Grant.Execute)){
    string mac=KnownMac(host);
    Txt(g,mac==""?"MAC ещё не определён":"MAC   "+mac+(ReadSaved(host,"MAC")==""?"   •   Авто":"   •   Вручную"),normal,ink,24,242,353,35);
   }
  }
 }
 ActionWindow ConnectionMenu(string host){return new ActionWindow(host,false);}
 void ShowActions(string host,bool cmd){
  if(cmd)Require(Grant.Execute|Grant.Commands);
  var dialog=new ActionWindow(host,cmd){StartPosition=FormStartPosition.Manual};
  dialog.Location=PointToScreen(new Point((ClientSize.Width-dialog.Width)/2,(ClientSize.Height-dialog.Height)/2));
  dialog.FormClosed+=delegate{
   int action=dialog.Choice;
   if(action<0||IsDisposed||Disposing)return;
   BeginInvoke(new Action(async delegate{
    if(!tabs.Enabled||!machines.Any(r=>r[1]==host))return;
    if(cmd)await Manage(host,action);else await Connect(host,action==0);
   }));
  };
  dialog.Show(this);
 }
 static byte[] MagicPacket(string value){
  var text=value.Trim().Replace(":","").Replace("-","").ToUpperInvariant();
  if(text.Length!=12||text.Any(c=>!Uri.IsHexDigit(c)))throw new Exception("Введите MAC-адрес из шести пар символов.");
  var mac=PhysicalAddress.Parse(text).GetAddressBytes();
  if((mac[0]&1)!=0||mac.All(b=>b==0))throw new Exception("Неверный MAC-адрес компьютера.");
  var data=new byte[102];for(int i=0;i<data.Length;i++)data[i]=i<6?(byte)255:mac[i%6];return data;
 }
 static string MacKey(string host){return profileKey+@"\Wake\"+host.ToLowerInvariant();}

 static void Remember(string host,string mac){
  if(!Host(host))return;MagicPacket(mac);Registry.SetValue(MacKey(host),"MAC",NormalizeMac(mac));
 }
 static void Wake(string mac){
  var data=MagicPacket(mac);
  using(var udp=new UdpClient(AddressFamily.InterNetwork)){udp.EnableBroadcast=true;udp.Send(data,data.Length,new IPEndPoint(IPAddress.Broadcast,9));}
 }
 static bool RetryAfterWake(int code){
  return code==1722||code==1726||code==1753||code==53||code==67||code==1231;
 }
 async Task<SessionInfo> ViewSessions(string host,string target,Server profile){
  string mac=KnownMac(host);
  bool waking=false;
  if(mac!=""&&Can(Grant.Execute|Grant.Commands)){
   bool online=false;
   try{using(var ping=new Ping())online=(await ping.SendPingAsync(target,850)).Status==IPStatus.Success;}
   catch(PingException){}
   if(IsDisposed)throw new OperationCanceledException();
   if(!online){
    Require(Grant.Execute|Grant.Commands);
    Record("Пробуждение перед просмотром",host);
    try{Wake(mac);waking=true;status.Text="Пробуждение "+host+" • ожидание служб Windows…";}
    catch(SocketException e){Record("Ошибка Wake-on-LAN",host+" • "+e.Message);}
   }
  }
  if(!waking)status.Text="Запрос активных сеансов…";
  var timer=System.Diagnostics.Stopwatch.StartNew();
  while(true){
   if(IsDisposed)throw new OperationCanceledException();
   Require(Grant.View);
   try{
    var snapshot=await Task.Run(()=>ProfileSessions(target,profile,false));
    if(!waking||snapshot.Active.Count>0||timer.Elapsed.TotalSeconds>=15)return snapshot;
   }catch(System.ComponentModel.Win32Exception ex){
    if(!waking||!RetryAfterWake(ex.NativeErrorCode))throw;
    if(timer.Elapsed.TotalSeconds>=45)throw new Exception("Wake-on-LAN отправлен. Служба сеансов Windows не ответила. Проверьте питание, MAC-адрес и доступ RPC. Код "+ex.NativeErrorCode+".");
   }
   await Task.Delay(2000);
   if(!IsDisposed&&timer.Elapsed.TotalSeconds<6&&waking){
    Require(Grant.Execute|Grant.Commands);
    try{Wake(mac);}catch(SocketException){}
   }
  }
 }
 static ManagementScope Remote(Server s,string target,string host){
  if(!Host(target)||!Host(host))throw new ArgumentException("Неверное имя компьютера.");
  var options=new ConnectionOptions{Username=s.Login,Password=s.Password,Authentication=AuthenticationLevel.PacketPrivacy,Impersonation=ImpersonationLevel.Impersonate,EnablePrivileges=true,Timeout=TimeSpan.FromSeconds(10)};
  var scope=new ManagementScope(@"\\"+target+@"\root\cimv2",options);
  scope.Connect();
  bool match=false;
  ReadWmi(scope,"SELECT DNSHostName,Domain FROM Win32_ComputerSystem",r=>match=String.Equals(Convert.ToString(r["DNSHostName"])+"."+Convert.ToString(r["Domain"]),host,StringComparison.OrdinalIgnoreCase));
  if(!match)throw new Exception("Имя ПК не совпадает с записью AD. Команда отменена.");
  return scope;
 }
 class Nic{
  public string Path,Mac,IP,Mask,Gateway,Name,DhcpServer;
  public bool Dhcp;
  public override string ToString(){return Name+" • "+IP+" • "+Mac;}
 }
 static List<Nic> Adapters(ManagementScope scope){
  var nics=new List<Nic>();
  ReadWmi(scope,"SELECT * FROM Win32_NetworkAdapterConfiguration WHERE IPEnabled=True",r=>{
   var ips=r["IPAddress"] as string[];var masks=r["IPSubnet"] as string[];
   if(ips==null||masks==null||r["MACAddress"]==null)return;
   int i=Array.FindIndex(ips,x=>x.Contains("."));
   if(i<0||i>=masks.Length)return;
   var gateways=r["DefaultIPGateway"] as string[];
   nics.Add(new Nic{Path=r.Path.RelativePath,IP=ips[i],Mask=masks[i],Gateway=gateways==null?"":gateways.FirstOrDefault(x=>x.Contains("."))??"",Mac=r["MACAddress"].ToString(),Name=Convert.ToString(r["Description"]),Dhcp=Convert.ToBoolean(r["DHCPEnabled"]),DhcpServer=Convert.ToString(r["DHCPServer"])});
  });
  return nics;
 }
 static uint AddressValue(string s,string field){
  IPAddress addr;
  if(!IPAddress.TryParse(s,out addr)||addr.AddressFamily!=AddressFamily.InterNetwork||addr.ToString()!=s)throw new ArgumentException(field+" • укажите четыре числа от 0 до 255 через точку.");
  var b=addr.GetAddressBytes();return ((uint)b[0]<<24)|((uint)b[1]<<16)|((uint)b[2]<<8)|b[3];
 }
 static string Dotted(uint value){
  return new IPAddress(new byte[]{(byte)(value>>24),(byte)(value>>16),(byte)(value>>8),(byte)value}).ToString();
 }
 static string ValidateIP(Nic settings){
  if(settings.Dhcp)return "Параметры сети назначит DHCP-сервер.";
  uint a=AddressValue(settings.IP,"IPv4");
  int prefix;
  string mask=settings.Mask;
  if(mask.StartsWith("/"))mask=mask.Substring(1);
  if(int.TryParse(mask,out prefix)){
   if(prefix<1||prefix>30)throw new ArgumentException("Для этой настройки укажите префикс от /1 до /30.");
   settings.Mask=Dotted(uint.MaxValue<<(32-prefix));
  }
  uint m=AddressValue(settings.Mask,"Маска"),wild=~m;
  if(m==0||wild<3||(wild&(wild+1))!=0)throw new ArgumentException("Проверьте маску подсети. Пример 255.255.255.0 или /24.");
  prefix=0;
  for(uint bits=m;bits!=0;bits<<=1)prefix++;
  uint network=a&m,broadcast=network|wild;
  string range=Dotted(network+1)+" – "+Dotted(broadcast-1);
  if((a>>24)==127||(a>>24)>=224||(a>>24)==0)throw new ArgumentException("Укажите обычный IPv4-адрес компьютера.");
  if(a==network||a==broadcast)throw new ArgumentException("Нельзя назначить адрес сети или широковещательный адрес. Диапазон "+range+".");
  uint g=AddressValue(settings.Gateway,"Шлюз");
  if(a==g)throw new ArgumentException("Адрес шлюза совпадает с адресом компьютера.");
  if((g&m)!=network||g==network||g==broadcast||(g>>24)==127||(g>>24)>=224||(g>>24)==0)
   throw new ArgumentException("Шлюз "+settings.Gateway+" вне диапазона "+range+". Проверьте маску и шлюз целевого VLAN.");
  return "Подсеть "+Dotted(network)+"/"+prefix+"   •   "+range;
 }
 static uint Invoke(ManagementObject obj,string method,params object[] args){
  using(var input=obj.GetMethodParameters(method)){
   for(int i=0;i<args.Length;i+=2)input[(string)args[i]]=args[i+1];
   using(var output=obj.InvokeMethod(method,input,new InvokeMethodOptions{Timeout=TimeSpan.FromSeconds(15)})){
    if(output==null||output["ReturnValue"]==null)throw new Exception("Windows не вернула результат.");
    uint result=Convert.ToUInt32(output["ReturnValue"]);
    if(method=="Win32Shutdown"&&result==1191)throw new UsersLoggedOn();
    if(result!=0&&!(result==1&&method!="Win32Shutdown"))throw new Exception(method+" • код Windows "+result);
    return result;
   }
  }
 }
 static string UpdateIP(Server server,string host,ManagementScope scope,Nic change,out bool confirmed){
    confirmed=false;
  ValidateIP(change);
  using(var adapter=new ManagementObject(scope,new ManagementPath(change.Path),null)){
   adapter.Get();
   if(!String.Equals(Convert.ToString(adapter["MACAddress"]),change.Mac,StringComparison.OrdinalIgnoreCase))throw new Exception("Сетевой адаптер изменился.");
   if(change.Dhcp){
    uint code=Invoke(adapter,"EnableDHCP");
    return code==0?"Windows приняла настройку DHCP. Новый адрес не проверен.":"Для перехода на DHCP нужна перезагрузка.";
   }
   if(Invoke(adapter,"EnableStatic","IPAddress",new[]{change.IP},"SubnetMask",new[]{change.Mask})==1)return "Требуется перезагрузка. Установка шлюза не подтверждена.";
  }
  System.Threading.Thread.Sleep(1800);
  var after=Remote(server,change.IP,host);
  var nic=Adapters(after).FirstOrDefault(n=>n.IP==change.IP&&n.Mac==change.Mac);
  if(nic==null)throw new Exception("Не удалось подтвердить новый адрес адаптера.");
  using(var adapter=new ManagementObject(after,new ManagementPath(nic.Path),null)){
   if(Invoke(adapter,"SetGateways","DefaultIPGateway",new[]{change.Gateway},"GatewayCostMetric",new ushort[]{1})==1)return "Для применения шлюза нужна перезагрузка.";
  }
  var verified=Adapters(after).Any(n=>n.Mac==change.Mac&&!n.Dhcp&&n.IP==change.IP&&n.Mask==change.Mask&&n.Gateway==change.Gateway);
  confirmed=verified;
  return verified?"IPv4, маска и шлюз проверены.":"Настройки отправлены. Проверить все параметры не удалось.";
 }
 Nic NetworkForm(string host,List<Nic> adapters){
  if(adapters.Count==0)throw new Exception("Нет доступных сетевых адаптеров IPv4.");
  using(var f=NetworkDialog(host,adapters)){
   return f.ShowDialog(this)==DialogResult.OK?(Nic)f.Tag:null;
  }
 }
 Popup NetworkDialog(string host,List<Nic> adapters){
   var f=new Popup("Сменить IP-адрес • "+host,"\uE701",560,500);
   var drop=Btn("",510,delegate{});drop.SetBounds(25,98,510,38);drop.BackColor=blue;
   f.Caption("Сетевой адаптер",26,67,510,26,strong,ink);
   var dhcp=new Tick{Text="Получать IPv4 автоматически по DHCP",Width=510,Height=26,Left=25,Top=149};
   f.Controls.AddRange(new Control[]{drop,dhcp});
   var fields=new TextBox[3];
   fields[0]=f.Field("IPv4","\uE839",25,188,246);
   fields[1]=f.Field("Маска или префикс /24","\uE71C",289,188,246);
   fields[2]=f.Field("Основной шлюз","\uE774",25,270,510);
   dhcp.CheckedChanged+=delegate{foreach(var field in fields)field.Enabled=!dhcp.Checked;};
   Nic selected=null;
   var currentAddress=f.Caption("",26,397,508,32,mini,blue);
   Action<Nic> select=nic=>{
    currentAddress.Text="Сейчас   "+nic.IP+"   •   "+(nic.Dhcp?"DHCP-сервер   "+(String.IsNullOrEmpty(nic.DhcpServer)?"неизвестен":nic.DhcpServer):"Статический адрес");
    selected=nic;drop.Text=nic.ToString()+"  ▾";fields[0].Text=nic.IP;fields[1].Text=nic.Mask;fields[2].Text=nic.Gateway;dhcp.Checked=nic.Dhcp;
   };
   select(adapters[0]);
   drop.Click+=delegate{
    var menu=new DeskMenu();
    foreach(var nic in adapters){
     var option=new ToolStripMenuItem(nic.ToString().Replace("&","&&")){Checked=nic==selected};
     option.Click+=delegate{select(nic);};menu.Items.Add(option);
    }
    menu.Closed+=delegate{f.BeginInvoke(new Action(menu.Dispose));};menu.Show(drop,new Point(0,drop.Height));
   };
   var hint=f.Caption("",26,340,508,56,mini,ink);
   Func<Nic> readFields=()=>new Nic{Mac=selected.Mac,Path=selected.Path,IP=fields[0].Text.Trim(),Mask=fields[1].Text.Trim(),Gateway=fields[2].Text.Trim(),Dhcp=dhcp.Checked};
   EventHandler preview=delegate{
    try{
     hint.Text=ValidateIP(readFields())+"\r\nСмена IP не переключает VLAN. Проверьте маршрут и доступность адреса.";
     hint.ForeColor=ink;
    }catch(ArgumentException ex){hint.Text=ex.Message;hint.ForeColor=Color.Firebrick;}
   };
   foreach(var field in fields)field.TextChanged+=preview;
   dhcp.CheckedChanged+=preview;preview(null,EventArgs.Empty);
   var go=Btn("Продолжить",175,delegate{
    var change=readFields();
    try{ValidateIP(change);}catch(Exception ex){ShowCommandNotice(f,NoticeKind.Error,"Проверьте данные",ex.Message);return;}
    f.Tag=change;f.DialogResult=DialogResult.OK;
   });f.Actions(go);f.Finish();return f;
 }
 string WakeForm(string host){
  using(var f=WakeDialog(host,KnownMac(host),ReadSaved(host,"MAC")!=""))
   return f.ShowDialog(this)==DialogResult.OK?(string)f.Tag:null;
 }
 Popup WakeDialog(string host,string address,bool manual){
   var f=new Popup("Wake-on-LAN • "+host,"\uE7E8",490,335);
   var mac=f.Field("MAC-адрес · 00-11-22-33-44-55","\uE701",24,75,442);mac.Text=address;
   var go=Btn("Включить компьютер",225,delegate{
    try{MagicPacket(mac.Text);f.Tag=mac.Text.Trim();f.DialogResult=DialogResult.OK;}catch(Exception ex){ShowCommandNotice(f,NoticeKind.Error,"Проверьте данные",ex.Message);}
   });go.Location=new Point(238,222);
   var remember=Btn("Сохранить MAC",191,delegate{
    try{MagicPacket(mac.Text);Require(Grant.Execute|Grant.Commands);Remember(host,mac.Text.Trim());status.Text="MAC-адрес сохранён • "+host;f.DialogResult=DialogResult.Cancel;}
    catch(Exception ex){ShowCommandNotice(f,NoticeKind.Error,"Проверьте данные",ex.Message);}
   });remember.Location=new Point(24,222);remember.BackColor=lav;
   var automatic=Btn("Использовать автоматическое определение",439,delegate{
    Require(Grant.Execute|Grant.Commands);
    Registry.SetValue(MacKey(host),"MAC","");
    status.Text="Автоматическое определение MAC • "+host;
    f.DialogResult=DialogResult.Cancel;
   });
   automatic.Location=new Point(24,272);automatic.BackColor=blue;
   automatic.Enabled=manual;
   f.Caption("MAC сохранится для пробуждения этого ПК. Нужны поддержка Wake-on-LAN и доступ к той же локальной сети.",26,148,439,65,normal,ink);
   f.Controls.AddRange(new Control[]{go,remember,automatic});
   f.Finish();return f;
 }
 class UsersLoggedOn:Exception{
  public UsersLoggedOn():base("Windows 1191. На компьютере есть другие пользователи."){}
 }
 static int PowerFlags(int action,bool force){
  if(action!=0&&action!=1)throw new ArgumentOutOfRangeException("action");
  return (action==0?8:2)|(force?4:0);
 }
 static string PowerCommand(ManagementScope scope,int action,bool force){
  bool accepted=false;
  ReadWmi(scope,"SELECT * FROM Win32_OperatingSystem",r=>{
   Invoke(r,"Win32Shutdown","Flags",PowerFlags(action,force),"Reserved",0);
   accepted=true;
  });
  if(!accepted)throw new Exception("ОС не ответила.");
  return "Windows приняла команду.";
 }
 static bool RpcUnavailable(Exception ex){
  var native=ex as System.ComponentModel.Win32Exception;
  return ex.HResult==unchecked((int)0x800706BA)||native!=null&&native.NativeErrorCode==1722;
 }
 static string AlternateAddress(string host,string dns,string[] currentAddresses){
  IPAddress resolver;
  if(!IPAddress.TryParse(dns,out resolver)||resolver.AddressFamily!=AddressFamily.InterNetwork)return null;
  string candidate=DirectA(host,resolver);
  return currentAddresses.Contains(candidate)?null:candidate;
 }
 async Task<ManagementScope> NetworkScope(Server server,string host,string target){
  try{return await Task.Run(()=>Remote(server,target,host));}
  catch(Exception ex){if(!RpcUnavailable(ex))throw;}
  string[] addresses=await Task.Run(()=>{
   try{return Dns.GetHostAddresses(target).Where(ip=>ip.AddressFamily==AddressFamily.InterNetwork).Select(ip=>ip.ToString()).ToArray();}
   catch(SocketException){return new string[0];}
  });
  string detail="Сервер RPC недоступен. Адаптеры не прочитаны. Адрес не менялся.\r\nАдрес подключения: "+(addresses.Length==0?target:String.Join(", ",addresses));
  string alternative=null;
  try{alternative=await Task.Run(()=>AlternateAddress(host,server.Dns,addresses));}
  catch(Exception ex){detail+="\r\n"+ex.Message;}
  if(IsDisposed||Disposing)return null;
  if(alternative==null)throw new IOException(detail+"\r\nСверьте адрес с DNS и арендой DHCP. Проверьте маршрут между VLAN и доступ WMI/RPC.");
  Require(Grant.Execute|Grant.Commands);
  if(!ShowCommandNotice(this,NoticeKind.Confirm,"Другой адрес в DNS",host+"\r\n"+detail+"\r\nРезервный DNS вернул "+alternative+". Проверить этот адрес?","Проверить"))return null;
  Require(Grant.Execute|Grant.Commands);
  Record("Проверка адреса из резервного DNS",host+" • "+alternative);
  return await Task.Run(()=>Remote(server,alternative,host));
 }
 async Task Manage(string host,int action){
  Require(Grant.Execute|Grant.Commands);
  if(!Host(host)||!machines.Any(r=>r[1]==host)||active<0)return;
  var server=servers[active];string operation=operations[action==4?3:action];bool sent=false,forceConfirmed=false;
  tabs.Enabled=false;
  try{
   string outcome="";bool confirmed=false;
   if(action==3||action==4){
    string mac=KnownMac(host);
    if(action==4||mac==""){
     mac=WakeForm(host);if(mac==null)return;
     if(NormalizeMac(mac)!=KnownMac(host))Remember(host,mac);
    }
    Require(Grant.Execute|Grant.Commands);Record(operation,host);
    Wake(mac);outcome="Пакет Wake-on-LAN отправлен. Включение не подтверждено.";
   }else{
    status.Text="Проверка компьютера "+host+"…";
    var target=await Task.Run(()=>ResolveTarget(host,server.Dns));
    var scope=action==2?await NetworkScope(server,host,target):await Task.Run(()=>Remote(server,target,host));
    if(scope==null||IsDisposed||Disposing)return;
    Nic change=null;
    string prompt=host+"   /   "+target;
    if(action==2){
     prompt=host+"   /   "+scope.Path.Server;
     var adapters=await Task.Run(()=>Adapters(scope));
     change=NetworkForm(host,adapters);if(change==null)return;
     prompt+="\r\n"+change.Mac+"\r\n"+(change.Dhcp?"DHCP":change.IP+"   "+change.Mask+"   "+change.Gateway)+"\r\nСвязь с этим ПК может прерваться.";
    }else prompt+="\r\nАктивные пользователи могут потерять несохранённые изменения.";
    if(!ShowCommandNotice(this,NoticeKind.Confirm,operation+"?",prompt,action==0?"Выключить":action==1?"Перезагрузить":"Применить")){status.Text="Отменено";return;}
    Require(Grant.Execute|Grant.Commands);Record("Запрос • "+operation,host);sent=true;
    if(action==2){
     RememberAuto(host,change.Mac);outcome=await Task.Run(()=>UpdateIP(server,host,scope,change,out confirmed));
    }else{
     try{
      outcome=await Task.Run(()=>{
       try{var adapters=Adapters(scope);if(adapters.Count==1)RememberAuto(host,adapters[0].Mac);}catch(Exception){}
       return PowerCommand(scope,action,false);
      });
     }catch(UsersLoggedOn ex){
      sent=false;
      if(IsDisposed)return;
      Record("Отказ Windows 1191 • "+operation,host);
      string warning=host+"\r\n\r\n"+ex.Message+"\r\nПри принудительном завершении сеансов несохранённые данные будут потеряны.\r\n\r\n"+operation+" принудительно?";
      if(!ShowCommandNotice(this,NoticeKind.Force,"Завершить сеансы пользователей?",warning,"Принудительно")){
       status.Text="Команда отменена. Сеансы пользователей сохранены.";return;
      }
      Require(Grant.Execute|Grant.Commands);
      forceConfirmed=true;
      if(active<0||servers[active]!=server)throw new Exception("Выбран другой сервер. Повторите команду.");
     }
     if(forceConfirmed){
      var verified=await Task.Run(()=>Remote(server,target,host));
      if(IsDisposed)return;
      Require(Grant.Execute|Grant.Commands);
      Record("Принудительно • "+operation,host);sent=true;
      outcome=await Task.Run(()=>PowerCommand(verified,action,true));
     }
    }
   }
   stateCache.Remove(host);Record(operation,host+" • "+outcome);status.Text=host+" • "+outcome;
   if(action==0||action==1)confirmed=true;
   ShowCommandNotice(this,confirmed?NoticeKind.Success:NoticeKind.Info,confirmed?"Команда успешно выполнена":"Команда отправлена",operation+" • "+host+"\r\n"+outcome);
  }catch(Exception ex){Failure(operation,host+" • "+(sent?"Результат не подтверждён. ":"")+ex.Message);}
  finally{tabs.Enabled=true;}
 }
}
