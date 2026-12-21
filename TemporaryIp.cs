using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Desk {
 // MIB_UNICASTIPADDRESS_ROW, Windows x64. Lifetimes are in seconds.
 [StructLayout(LayoutKind.Explicit,Size=80)]
 struct LocalIp {
  [FieldOffset(0)] public Sock4 Address;
  [FieldOffset(32)] public ulong Luid;
  [FieldOffset(40)] public uint Index;
  [FieldOffset(44)] public uint Origin;
  [FieldOffset(48)] public uint Suffix;
  [FieldOffset(52)] public uint Valid;
  [FieldOffset(56)] public uint Preferred;
  [FieldOffset(60)] public byte Prefix;
  [FieldOffset(64)] public uint State;
  [FieldOffset(72)] public long Stamp;
  public string Label{get{return Address+"/"+Prefix;}}
  public bool SameLease(LocalIp r){
   return Stamp!=0 && Stamp==r.Stamp && Luid==r.Luid && Address.Address==r.Address.Address &&
    Prefix==r.Prefix && r.Origin==1 && r.Suffix==1 && r.Valid<=3600;
  }
 }
 [DllImport("iphlpapi.dll")] static extern int GetUnicastIpAddressEntry(ref LocalIp row);
 [DllImport("iphlpapi.dll")] static extern int CreateUnicastIpAddressEntry(ref LocalIp row);
 [DllImport("iphlpapi.dll")] static extern int DeleteUnicastIpAddressEntry(ref LocalIp row);
 [DllImport("iphlpapi.dll")] static extern int ConvertInterfaceGuidToLuid(ref Guid guid,out ulong luid);
 static LocalIp IpInput(string ip,string mask,int minutes){
  uint value=AddressValue(ip,"IPv4");
  byte prefix=0;
  if(mask.Contains(".")){
   uint bits=AddressValue(mask,"Маска");
   while((bits&0x80000000)!=0){prefix++;bits<<=1;}
   if(bits!=0)throw new ArgumentException("Неверная маска подсети.");
  }else if(!byte.TryParse(mask.TrimStart('/'),out prefix))throw new ArgumentException("Укажите маску или длину префикса.");
  if(prefix>30||!PrivateRange(value,prefix))throw new ArgumentException("Укажите частный IPv4 и префикс сети до /30.");
  uint m=uint.MaxValue<<(32-prefix);
  if((value&m)==value||(value|m)==uint.MaxValue)throw new ArgumentException("Нужен адрес узла. Адрес сети и широковещательный адрес не подходят.");
  if(minutes!=15&&minutes!=30&&minutes!=60)throw new ArgumentException("Выберите 15, 30 или 60 минут.");
  return new LocalIp{Address=new Sock4(ip),Prefix=prefix,Valid=(uint)minutes*60,Preferred=(uint)minutes*60,Origin=1,Suffix=1};
 }
 static NetworkInterface[] LocalAdapters(){
  return NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up &&
   n.NetworkInterfaceType!=NetworkInterfaceType.Loopback && n.NetworkInterfaceType!=NetworkInterfaceType.Tunnel &&
   n.Supports(NetworkInterfaceComponent.IPv4) && n.GetIPProperties().UnicastAddresses.Any(a=>a.Address.AddressFamily==AddressFamily.InterNetwork)).ToArray();
 }
 static LocalIp PrepareIp(Guid id,string ip,string mask,int minutes){
  var row=IpInput(ip,mask,minutes);
  var adapters=LocalAdapters();
  var nic=adapters.FirstOrDefault(n=>new Guid(n.Id)==id);
  if(nic==null)throw new ArgumentException("Адаптер отключён. Откройте окно повторно.");
  var ipv4=nic.GetIPProperties().GetIPv4Properties();
  if(ipv4.IsDhcpEnabled)throw new ArgumentException("На этом адаптере включён DHCP. Выберите адаптер со статическим IPv4.");
  uint value=AddressValue(ip,"IPv4"),m=uint.MaxValue<<(32-row.Prefix);
  foreach(var adapter in adapters){
   var p=adapter.GetIPProperties();
   foreach(var a in p.UnicastAddresses){
    if(a.Address.AddressFamily!=AddressFamily.InterNetwork||a.IPv4Mask==null)continue;
    uint other=AddressValue(a.Address.ToString(),"IPv4"),bits=AddressValue(a.IPv4Mask.ToString(),"Маска");
    if(((value^other)&m&bits)==0)throw new ArgumentException("Подсеть уже подключена через "+adapter.Name+". Выберите другую сеть.");
   }
   if(p.GatewayAddresses.Any(g=>g.Address.ToString()==ip)||p.DnsAddresses.Any(a=>a.ToString()==ip))
    throw new ArgumentException("Адрес уже используется шлюзом или DNS-сервером.");
  }
  int error=ConvertInterfaceGuidToLuid(ref id,out row.Luid);
  if(error!=0)throw new Win32Exception(error);
  return row;
 }
 static int TemporaryIpWorker(string[] args){
  try{
   if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))return 5;
   if(args.Length!=8)return 87;
   Guid id=new Guid(args[3]);
   int minutes=int.Parse(args[6]);
   if(args[2]=="remove"){
    var saved=IpInput(args[4],args[5],minutes);
    saved.Stamp=long.Parse(args[7]);
    if(ConvertInterfaceGuidToLuid(ref id,out saved.Luid)!=0)return 1168;
    var actual=saved;
    if(GetUnicastIpAddressEntry(ref actual)!=0||!saved.SameLease(actual))return 1168;
    return DeleteUnicastIpAddressEntry(ref actual);
   }
   if(args[2]!="add"||args[7]!="0")return 87;
   var row=PrepareIp(id,args[4],args[5],minutes);
   int error=CreateUnicastIpAddressEntry(ref row);
   if(error!=0)return error;
   // Wait for Windows duplicate address detection. Never delete a replacement address.
   for(int i=0;i<24;i++){
    System.Threading.Thread.Sleep(500);
    var current=row;
    error=GetUnicastIpAddressEntry(ref current);
    if(error!=0)return error;
    if(i==0)row.Stamp=current.Stamp;
    if(!row.SameLease(current))return 1168;
    if(current.State==4)return 0;
    if(current.State==1&&i<23)continue;
    error=DeleteUnicastIpAddressEntry(ref current);
    return error!=0?error:current.State==2?52:1460;
   }
   return 1460;
  }catch(Win32Exception ex){return ex.NativeErrorCode;}catch{return 87;}
 }
 static LocalIp lease;
 static Guid leaseAdapter;
 static int UpdateIp(Guid id,LocalIp row,bool add){
  string args="--temporary-ip "+(add?"add ":"remove ")+id+" "+row.Address+" "+row.Prefix+" "+(add?row.Valid/60:30)+" "+row.Stamp;
  using(var p=Process.Start(new ProcessStartInfo(Application.ExecutablePath,args){UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory})){
   p.WaitForExit();return p.ExitCode;
  }
 }
 void TemporaryIpDialog(){
  try{
   var adapters=LocalAdapters();
   if(adapters.Length==0)throw new InvalidOperationException("Нет подключённых адаптеров IPv4.");
   var selected=adapters.FirstOrDefault(n=>!n.GetIPProperties().GetIPv4Properties().IsDhcpEnabled)??adapters[0];
   using(var f=new Popup("Временный IP-адрес","\uE774",620,497))
   using(var timer=new Timer{Interval=1000}){
    int minutes=30;
    bool busy=false;
    f.Caption("Сетевой адаптер",26,69,560,24,strong,ink);
    var pick=Btn("",572,delegate{});pick.SetBounds(24,98,572,38);
    Func<NetworkInterface,string> name=n=>n.Name+"   •   "+n.GetIPProperties().UnicastAddresses.First(a=>a.Address.AddressFamily==AddressFamily.InterNetwork).Address+
     (n.GetIPProperties().GetIPv4Properties().IsDhcpEnabled?"   •   DHCP":"");
    pick.Text=name(selected)+"   ▾";
    var ip=f.Field("Свободный IPv4","\uE774",24,152,203);
    var mask=f.Field("Маска или префикс","\uE968",239,152,202);mask.Text="255.255.255.0";
    f.Caption("Срок",455,152,141,22,strong,ink);
    var duration=Btn("30 мин   ▾",143,delegate{});duration.SetBounds(453,177,143,41);
    var message=f.Caption("",26,226,568,80,normal,ink);
    string hint="Используйте свободный адрес из другой подсети того же VLAN. Шлюз и DNS останутся прежними. Windows проверит конфликт при добавлении.";
    message.Text=hint;
    var add=Btn("Добавить адрес",205,delegate{});add.SetBounds(391,315,205,40);add.BackColor=aqua;
    f.Caption("Временный адрес этого сеанса",26,383,355,25,strong,ink);
    var status=f.Caption("",26,410,355,61,normal,blue);
    var remove=Btn("Удалить сейчас",190,delegate{});remove.SetBounds(406,405,190,40);remove.BackColor=coral;
    f.Controls.AddRange(new Control[]{pick,duration,add,remove});
    Action refresh=delegate{
     if(busy)return;
     var current=lease;
     int error=lease.Stamp==0?1168:GetUnicastIpAddressEntry(ref current);
     if(error==1168||error==0&&!lease.SameLease(current))lease=new LocalIp();
     bool active=lease.Stamp!=0;
     status.Text=!active?"Нет активного адреса":error!=0?"Статус недоступен":current.Label+"   •   "+(current.Valid/60)+":"+(current.Valid%60).ToString("00")+"\r\nИнтерфейс "+current.Index;
     remove.Enabled=EditSettings&&active&&error==0;
     add.Enabled=EditSettings&&!active&&!selected.GetIPProperties().GetIPv4Properties().IsDhcpEnabled;
    };
    Action reset=delegate{message.Text=selected.GetIPProperties().GetIPv4Properties().IsDhcpEnabled?"DHCP включён. Выберите адаптер со статическим IPv4.":hint;refresh();};
    pick.Click+=delegate{
     var menu=new DeskMenu();
     foreach(var adapter in adapters){
      var n=adapter;
      menu.Items.Add(name(n),null,delegate{selected=n;pick.Text=name(n)+"   ▾";reset();});
     }
     menu.Closed+=delegate{if(!pick.IsDisposed)pick.BeginInvoke(new Action(menu.Dispose));};
     menu.Show(pick,new Point(0,pick.Height));
    };
    duration.Click+=delegate{
     var menu=new DeskMenu();
     foreach(int value in new[]{15,30,60}){
      int m=value;
      menu.Items.Add(m+" мин",null,delegate{minutes=m;duration.Text=m+" мин   ▾";});
     }
     menu.Closed+=delegate{if(!duration.IsDisposed)duration.BeginInvoke(new Action(menu.Dispose));};
     menu.Show(duration,new Point(0,duration.Height));
    };
    Action<bool> change=async create=>{
     if(busy||!EditSettings)return;
     try{
      Require(Grant.Settings);
      var id=create?new Guid(selected.Id):leaseAdapter;
      var row=create?PrepareIp(id,ip.Text.Trim(),mask.Text.Trim(),minutes):lease;
      string detail=row.Label+"   •   "+(create?selected.Name+"   •   "+minutes+" мин":"интерфейс "+row.Index);
      if(!ShowCommandNotice(f,NoticeKind.Confirm,create?"Добавить временный IPv4?":"Удалить временный IPv4?",detail+"\r\n"+(create?"Windows добавит адрес на этом ПК. Используйте только свободный адрес.":"Соединения через этот адрес могут прерваться."),create?"Добавить":"Удалить"))return;
      busy=true;f.Enabled=false;message.Text=create?"Windows проверяет адрес…":"Удаление адреса…";
      int error=await Task.Run(()=>UpdateIp(id,row,create));
      if(error==52)throw new InvalidOperationException("Windows обнаружила конфликт. Временный адрес удалён. Выберите другой IPv4.");
      if(error==87)throw new InvalidOperationException("Проверьте параметры адреса и состояние адаптера.");
      if(error!=0)throw new Win32Exception(error);
      if(create){
       if(GetUnicastIpAddressEntry(ref row)!=0||row.State!=4||!row.SameLease(row))throw new InvalidOperationException("Не удалось подтвердить состояние адреса. Проверьте настройки Windows.");
       lease=row;leaseAdapter=id;
      }else lease=new LocalIp();
      Record(create?"Добавлен временный IPv4":"Удалён временный IPv4",detail);
      message.Text=create?"Адрес добавлен. Срок действия ограничен Windows и после выхода из приложения.":"Временный адрес удалён.";
     }catch(Exception ex){message.Text=ex.Message;}
     finally{busy=false;f.Enabled=true;refresh();}
    };
    add.Click+=delegate{change(true);};remove.Click+=delegate{change(false);};
    f.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy)e.Cancel=true;};
    timer.Tick+=delegate{refresh();};reset();timer.Start();
    f.Finish();f.ShowDialog(this);
   }
  }catch(Exception ex){ShowCommandNotice(this,NoticeKind.Error,"Временный IP-адрес",ex.Message);}
 }
}
