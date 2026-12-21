using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Desk {
 // Native x64 SOCKADDR_INET and MIB_IPFORWARD_ROW2.
 [StructLayout(LayoutKind.Explicit,Size=28)]
 struct Sock4 {
  [FieldOffset(0)] public ushort Family;
  [FieldOffset(4)] public uint Address;
  public Sock4(string ip):this(){Family=2;Address=BitConverter.ToUInt32(IPAddress.Parse(ip).GetAddressBytes(),0);}
  public override string ToString(){return new IPAddress(BitConverter.GetBytes(Address)).ToString();}
 }
 [StructLayout(LayoutKind.Explicit,Size=104)]
 struct RouteRow {
  [FieldOffset(0)] public ulong Luid;
  [FieldOffset(8)] public uint Index;
  [FieldOffset(12)] public Sock4 Destination;
  [FieldOffset(40)] public byte Prefix;
  [FieldOffset(44)] public Sock4 Hop;
  [FieldOffset(72)] public byte Site;
  [FieldOffset(76)] public uint Valid;
  [FieldOffset(80)] public uint Preferred;
  [FieldOffset(84)] public uint Metric;
  [FieldOffset(88)] public uint Protocol;
  [FieldOffset(95)] public byte Immortal;
  public string Network{get{return Destination+"/"+Prefix;}}
  public string PathText{get{return Network+"  →  "+(Hop.Address==0?"напрямую":Hop.ToString())+"  •  интерфейс "+Index;}}
  public bool Matches(RouteRow r){
   return r.Network==Network && r.Luid==Luid && r.Hop.Address==Hop.Address &&
    r.Metric==Metric && r.Protocol==3 && r.Immortal==0 && r.Valid>0 && r.Valid<=1800;
  }
 }
 [DllImport("iphlpapi.dll")] static extern int GetIpForwardTable2(ushort family,out IntPtr table);
 [DllImport("iphlpapi.dll")] static extern void FreeMibTable(IntPtr table);
 [DllImport("iphlpapi.dll")] static extern int GetBestRoute2(IntPtr luid,uint index,IntPtr src,ref Sock4 dst,uint flags,out RouteRow route,out Sock4 source);
 [DllImport("iphlpapi.dll")] static extern int CreateIpForwardEntry2(ref RouteRow route);
 [DllImport("iphlpapi.dll")] static extern int DeleteIpForwardEntry2(ref RouteRow route);
 static List<RouteRow> Routes(){
  IntPtr table;int err=GetIpForwardTable2(2,out table);
  if(err!=0)throw new Win32Exception(err);
  try{
   var rows=new List<RouteRow>();
   int n=Marshal.ReadInt32(table);
   for(int i=0;i<n;i++)rows.Add((RouteRow)Marshal.PtrToStructure(IntPtr.Add(table,8+i*104),typeof(RouteRow)));
   return rows;
  }finally{FreeMibTable(table);}
 }
 static bool PrivateRange(uint ip,byte prefix){
  return (prefix>=8 && ip>>24==10)||(prefix>=12 && ip>>20==0xac1)||(prefix>=16 && ip>>16==0xc0a8);
 }
 static RouteRow RouteInput(string host,string length,string gateway){
  uint ip=AddressValue(host,"Назначение"),gw=AddressValue(gateway,"Шлюз");
  byte p;
  if(!byte.TryParse(length.TrimStart('/'),out p)||p<1||p>32||!PrivateRange(ip,p))
   throw new ArgumentException("Укажите частную IPv4-сеть и длину префикса до 32. Для одного ПК укажите 32.");
  uint mask=uint.MaxValue<<(32-p);
  if(!PrivateRange(gw,32)||(gw&mask)==(ip&mask))throw new ArgumentException("Шлюз должен находиться в вашей локальной сети за пределами сети назначения.");
  return new RouteRow{Destination=new Sock4(Dotted(ip&mask)),Prefix=p,Site=p,Hop=new Sock4(gateway),Valid=1800,Preferred=1800,Protocol=3};
 }
 static RouteRow PlanRoute(string host,string length,string gateway){
  var plan=RouteInput(host,length,gateway);
  Sock4 source;RouteRow direct;
  if(GetBestRoute2(IntPtr.Zero,0,IntPtr.Zero,ref plan.Hop,0,out direct,out source)!=0||direct.Hop.Address!=0)
   throw new ArgumentException("До шлюза нет прямого маршрута. Проверьте адрес шлюза и подключение.");
  uint gw=AddressValue(gateway,"Шлюз"),ip=AddressValue(host,"Назначение"),mask=uint.MaxValue<<(32-plan.Prefix);
  bool local=false;
  foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
   if(nic.OperationalStatus!=OperationalStatus.Up||!nic.Supports(NetworkInterfaceComponent.IPv4))continue;
   var props=nic.GetIPProperties();
   foreach(var a in props.UnicastAddresses){
    if(a.Address.AddressFamily!=AddressFamily.InterNetwork||a.IPv4Mask==null)continue;
    uint own=AddressValue(a.Address.ToString(),"IPv4"),m=AddressValue(a.IPv4Mask.ToString(),"Маска");
    if(gw==own)throw new ArgumentException("Вместо шлюза указан адрес этого компьютера.");
    if(m==0)continue;
    if(((ip^own)&m&mask)==0)throw new ArgumentException("Сеть назначения пересекается с подключённой сетью "+nic.Name+".");
    if(props.GetIPv4Properties().Index==direct.Index && ((own^gw)&m)==0 && (gw&m)!=gw && (gw|m)!=uint.MaxValue)local=true;
   }
  }
  if(!local)throw new ArgumentException("Шлюз должен быть адресом маршрутизатора в подключённой подсети.");
  plan.Index=direct.Index;plan.Luid=direct.Luid;
  return plan;
 }
 static string CurrentPath(string host,RouteRow plan){
  var ip=new Sock4(host);Sock4 source;RouteRow current;
  if(GetBestRoute2(IntPtr.Zero,0,IntPtr.Zero,ref ip,0,out current,out source)!=0)return "Windows не нашла маршрут до "+host;
  return "Сейчас с "+source+"   •   "+current.PathText+"\r\n"+
   (current.Hop.Address==plan.Hop.Address && current.Index==plan.Index?"Шлюз уже используется. Новый маршрут не изменит путь к этому адресу.":
   current.Prefix>plan.Prefix?"Для этого адреса приоритет останется у более точного маршрута.":"Проверена таблица Windows. Доступность самого ПК не проверялась.");
 }
 static int RouteWorker(string[] args){
  try{
   if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))return 5;
   if(args.Length!=8)return 87;
   bool add=args[2]=="add";
   if(!add && args[2]!="remove")return 87;
   var row=add?PlanRoute(args[3],args[4],args[5]):RouteInput(args[3],args[4],args[5]);
   ulong luid=ulong.Parse(args[6]);uint metric=uint.Parse(args[7]);
   if(metric<20||metric>999||luid==0||row.Destination.ToString()!=args[3])return 87;
   row.Metric=metric;
   var table=Routes();
   if(add){
    if(row.Luid!=luid)return 1231;
    if(table.Any(r=>r.Network==row.Network))return 5010;
    return CreateIpForwardEntry2(ref row);
   }
   row.Luid=luid;
   foreach(var r in table){
    if(row.Matches(r)){var found=r;return DeleteIpForwardEntry2(ref found);}
   }
   return 1168;
  }catch(Win32Exception ex){return ex.NativeErrorCode;}catch{return 87;}
 }
 static readonly List<RouteRow> temporaryRoutes=new List<RouteRow>();
 static int ApplyRoute(RouteRow row,bool add){
  string args="--temporary-route "+(add?"add ":"remove ")+row.Destination+" "+row.Prefix+" "+row.Hop+" "+row.Luid+" "+row.Metric;
  using(var process=Process.Start(new ProcessStartInfo(Application.ExecutablePath,args){UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory})){
   process.WaitForExit();return process.ExitCode;
  }
 }
 class NetworkCard:Panel{
  public string Icon,Title,Hint;
  public Color Accent;
  public NetworkCard(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.White;}
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int w=Dip(Width)-4;
   g.Clear(paper);Shadow(g,0,0,w,78,14);Box(g,Color.White,0,0,w,78,14);
   Box(g,Color.FromArgb(24,Accent),16,18,42,42,12);
   Txt(g,Icon,symbol,Accent,16,18,42,42,true);
   Txt(g,Title,strong,ink,72,9,w-255,29);
   Txt(g,Hint,mini,ink,72,36,w-255,27);
  }
 }
 void AddNetworkCard(int top,string glyph,string title,string hint,Color color,Action show){
  var card=new NetworkCard{Left=0,Top=top,Height=84,Width=Math.Max(650,Dip(serverList.ClientSize.Width)-5),Icon=glyph,Title=title,Hint=hint,Accent=color};
  var open=Btn("Открыть",131,delegate{show();});
  open.AccessibleName=title;open.BackColor=color;
  open.SetBounds(card.Width-154,20,131,38);
  card.Controls.Add(open);
  open.Anchor=AnchorStyles.Top|AnchorStyles.Right;
  serverList.Controls.Add(card);card.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
 }
 void RouteDialog(){
  using(var f=new Popup("Маршрутизация","\uE968",632,486)){
   var host=f.Field("IPv4 устройства или сети","\uE968",24,74,229);
   var prefix=f.Field("Префикс","\uE71C",265,74,112);
   var gateway=f.Field("Локальный шлюз","\uE774",389,74,219);
   prefix.Text="32";
   f.Caption("/32 для одного ПК   •   /24 для подсети с маской 255.255.255.0",26,148,580,28,mini,blue);
   var info=f.Caption("",26,181,580,107,normal,ink);
   string hint="Проверка покажет путь Windows без изменения сети. Шлюз должен знать целевую подсеть, а у устройства должен быть обратный маршрут.";
   info.Text=hint;
   try{
    var defaults=Routes().Where(r=>r.Prefix==0 && r.Hop.Address!=0 && PrivateRange(AddressValue(r.Hop.ToString(),"IPv4"),32)).Select(r=>r.Hop.ToString()).Distinct().ToArray();
    if(defaults.Length==1)gateway.Text=defaults[0];
   }catch(Exception ex){info.Text=ex.Message;}
   var check=Btn("Проверить путь",200,delegate{});
   var add=Btn("Создать на 30 минут",244,delegate{});
   add.BackColor=aqua;
   var remove=Btn("Удалить маршрут  ▾",217,delegate{});
   check.SetBounds(24,296,200,40);add.SetBounds(364,296,244,40);remove.SetBounds(391,409,217,40);
   f.Controls.AddRange(new Control[]{check,add,remove});
   f.Caption("Маршруты этого сеанса",26,385,344,30,strong,ink);
   f.Caption("Можно удалить досрочно до выхода из приложения.",26,415,352,48,mini,blue);
   add.Enabled=remove.Enabled=EditSettings;
   bool busy=false;
   f.FormClosing+=delegate(object s,FormClosingEventArgs e){if(busy)e.Cancel=true;};
   foreach(var t in new[]{host,prefix,gateway})t.TextChanged+=delegate{info.Text=hint;};
   Func<RouteRow> preview=delegate{
    string ip=host.Text.Trim();
    var row=PlanRoute(ip,prefix.Text.Trim(),gateway.Text.Trim());
    info.Text="Выбрано   •   "+row.PathText+"\r\n"+CurrentPath(ip,row);
    return row;
   };
   check.Click+=delegate{try{preview();}catch(Exception ex){info.Text=ex.Message;}};
   Action<RouteRow,bool> change=async (row,create)=>{
    if(busy||!EditSettings)return;
    try{
     Require(Grant.Settings);
     string title=create?"Создать маршрут на 30 минут?":"Удалить временный маршрут?";
     if(!ShowCommandNotice(f,NoticeKind.Confirm,title,row.PathText+"\r\n"+(create?CurrentPath(host.Text.Trim(),row):"Изменится маршрут только на этом ПК."),create?"Создать":"Удалить"))return;
     busy=true;f.Enabled=false;
     int error=await Task.Run(()=>ApplyRoute(row,create));
     if(error==5010)throw new InvalidOperationException("Маршрут с таким префиксом уже существует. Замена отменена.");
     if(error!=0)throw new Win32Exception(error);
     if(create)temporaryRoutes.Add(row);else temporaryRoutes.RemoveAll(row.Matches);
     Record(create?"Добавлен маршрут на 30 минут":"Удалён временный маршрут",row.PathText);
     info.Text="Windows приняла команду. Проверяем результат…";
     if(Routes().Any(row.Matches)!=create){
      info.Text="Windows приняла команду, но изменение таблицы маршрутов не подтверждено. Проверьте путь.";
      return;
     }
     info.Text=(create?"Создан маршрут на 30 минут":"Маршрут удалён")+"\r\n"+row.PathText;
    }catch(Exception ex){info.Text=ex.Message;}
    finally{busy=false;f.Enabled=true;}
   };
   add.Click+=delegate{
    try{
     var row=preview();
     if(Routes().Any(r=>r.Network==row.Network)){info.Text+="\r\nМаршрут для этой сети уже есть. Замена не выполняется.";return;}
     row.Metric=(uint)new Random().Next(20,1000);
     change(row,true);
    }catch(Exception ex){info.Text=ex.Message;}
   };
   remove.Click+=delegate{
    try{
     var table=Routes();
     temporaryRoutes.RemoveAll(item=>!table.Any(item.Matches));
     if(temporaryRoutes.Count==0){info.Text="Нет активных маршрутов, созданных в этом сеансе.";return;}
     var menu=new DeskMenu();
     foreach(var item in temporaryRoutes){
      var row=table.First(item.Matches);
      menu.Items.Add(row.PathText+"   •   до "+((row.Valid+59)/60)+" мин",null,delegate{change(row,false);});
     }
     menu.Closed+=delegate{if(!remove.IsDisposed)remove.BeginInvoke(new Action(menu.Dispose));};
     menu.Show(remove,new Point(0,remove.Height));
    }catch(Exception ex){info.Text=ex.Message;}
   };
   f.Finish();f.ShowDialog(this);
  }
 }
}
