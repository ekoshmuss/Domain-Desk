using System;
using System.Management;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
partial class Desk {
 class Volume {
  public string Name;
  public double Size,Free;
  public double? Busy;
  public double Used{get{return Percent(Size-Free,Size);}}
 }
 class Reading {
  public string Target,Error="",Warning="";
  public bool? Available;
  public DateTime Time;
  public double? Cpu,Memory;
  public double Total,Free;
  public List<Volume> Disks=new List<Volume>();
  public bool Denied;
 }
 static double Percent(double used,double total){
  return total<=0?0:Math.Min(100,Math.Max(0,used*100/total));
 }
 static string Storage(double bytes){
  double gb=bytes/1073741824d;
  return gb>=1024?(gb/1024).ToString("0.##")+" ТБ":gb.ToString("0.#")+" ГБ";
 }
 static void ReadWmi(ManagementScope scope,string query,Action<ManagementObject> read){
  var opts=new EnumerationOptions{ReturnImmediately=true,Rewindable=false,Timeout=TimeSpan.FromSeconds(7)};
  using(var search=new ManagementObjectSearcher(scope,new ObjectQuery(query),opts))
  using(var rows=search.Get())foreach(ManagementObject row in rows)using(row)read(row);
 }
 static string WmiMessage(Exception ex){
  uint code=unchecked((uint)ex.HResult);
  if(ex is UnauthorizedAccessException||code==0x80070005||code==0x80041003||code==0x8007052e)
   return "WMI • Нет доступа. Проверьте учётную запись и права чтения.";
  if(code==0x800706ba)return "WMI • RPC недоступен. Проверьте службу WMI и правила брандмауэра.";
  return "WMI • "+ex.Message.Trim()+" (0x"+code.ToString("X8")+")";
 }
 static Reading Resources(Server server,string target){
  var data=new Reading{Target=target,Available=true};
  try{
   var options=new ConnectionOptions{Authentication=AuthenticationLevel.PacketPrivacy,Impersonation=ImpersonationLevel.Impersonate,Timeout=TimeSpan.FromSeconds(8)};
   if(target!="."){
    if(!Host(target))throw new ArgumentException("Некорректный адрес контроллера.");
    options.Username=server.Login;options.Password=server.Password;
   }
   var scope=new ManagementScope(@"\\"+target+@"\root\cimv2",options);
   scope.Connect();
   var missing=new List<string>();
   try{
    ReadWmi(scope,"SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem",r=>{
     if(r["TotalVisibleMemorySize"]==null||r["FreePhysicalMemory"]==null)return;
     data.Total=Convert.ToDouble(r["TotalVisibleMemorySize"])*1024;
     data.Free=Convert.ToDouble(r["FreePhysicalMemory"])*1024;
     if(data.Total>0)data.Memory=Percent(data.Total-data.Free,data.Total);
    });
   }catch(Exception ex){missing.Add("ОЗУ — "+WmiMessage(ex));}
   try{
    ReadWmi(scope,"SELECT Name, Size, FreeSpace FROM Win32_LogicalDisk WHERE DriveType=3",r=>{
     if(r["Size"]==null||r["FreeSpace"]==null||Convert.ToDouble(r["Size"])<=0)return;
     data.Disks.Add(new Volume{Name=Convert.ToString(r["Name"]),Size=Convert.ToDouble(r["Size"]),Free=Convert.ToDouble(r["FreeSpace"])});
    });
   }catch(Exception ex){missing.Add("Диски — "+WmiMessage(ex));}
   try{
    ReadWmi(scope,"SELECT PercentProcessorTime FROM Win32_PerfFormattedData_PerfOS_Processor WHERE Name='_Total'",r=>{
     if(r["PercentProcessorTime"]!=null)data.Cpu=Percent(Convert.ToDouble(r["PercentProcessorTime"]),100);
    });
   }catch(ManagementException){}
   if(!data.Cpu.HasValue){
    try{
     var cpu=new List<double>();
     ReadWmi(scope,"SELECT LoadPercentage FROM Win32_Processor",r=>{if(r["LoadPercentage"]!=null)cpu.Add(Convert.ToDouble(r["LoadPercentage"]));});
     if(cpu.Count>0)data.Cpu=Percent(cpu.Average(),100);
    }catch(Exception ex){missing.Add("ЦП — "+WmiMessage(ex));}
   }
   if(data.Disks.Count>0)try{
    ReadWmi(scope,"SELECT Name, PercentIdleTime FROM Win32_PerfFormattedData_PerfDisk_LogicalDisk",r=>{
     var volume=data.Disks.FirstOrDefault(d=>String.Equals(d.Name,Convert.ToString(r["Name"]),StringComparison.OrdinalIgnoreCase));
     if(volume!=null&&r["PercentIdleTime"]!=null)volume.Busy=Percent(100-Convert.ToDouble(r["PercentIdleTime"]),100);
    });
   }catch(Exception ex){missing.Add("Активность дисков — "+WmiMessage(ex));}
   if(!data.Cpu.HasValue||!data.Memory.HasValue||data.Disks.Count==0||data.Disks.Any(d=>!d.Busy.HasValue))
    missing.Add("Часть счётчиков WMI недоступна.");
   data.Warning=String.Join("  ",missing);
  }catch(Exception ex){
   data.Warning=WmiMessage(ex);data.Denied=data.Warning.Contains("Нет доступа");
  }
  data.Time=DateTime.Now;
  return data;
 }
 Sheet monitoring;
 Timer monitorClock;
 FlowLayoutPanel cardStack;
 InfoStrip monitorInfo;
 readonly Dictionary<Server,ServerTile> tiles=new Dictionary<Server,ServerTile>();
 readonly HashSet<Server> loading=new HashSet<Server>();
 bool demoMonitor;
 FindBox dashboardFind;
 static bool ServerMatches(Server server,string query){
  return new[]{server.Name,server.Address,server.Domain}.Any(v=>(v??"").IndexOf(query.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0);
 }
 void FilterTiles(){
  cardStack.SuspendLayout();
  int count=0;
  foreach(var pair in tiles){
   bool match=ServerMatches(pair.Key,dashboardFind.Input.Text);
   pair.Value.Visible=match;if(match)count++;
  }
  var empty=cardStack.Controls["NoServersFound"];
  if(empty!=null)empty.Visible=count==0;
  cardStack.ResumeLayout();
 }
 class DashboardBody:Panel{
  protected override System.Drawing.Point ScrollToControl(Control activeControl){
   if(activeControl is MetricButton)return base.ScrollToControl(activeControl);
   return DisplayRectangle.Location;
  }
 }
 void OpenDashboard(bool demo){
  demoMonitor=demo;
  monitoring=new Sheet("Дашборд"){Tag=6,BackColor=paper};
  var bar=new Panel{Dock=DockStyle.Top,Height=88};
  var title=new Label{Text="ДАШБОРД",Font=big,ForeColor=blue,AutoSize=true,Left=0,Top=26};
  var refresh=(SoftButton)Btn("",36,async delegate{if(!demo){forceDashboard=true;await RefreshAD();}});
  refresh.Circle=true;refresh.Glyph="\uE72C";refresh.BackColor=lav;refresh.Location=new System.Drawing.Point(151,24);refresh.AccessibleName="Обновить все контроллеры";
  monitorInfo=new InfoStrip{Dock=DockStyle.Right,Width=231,ClockBadge=true,ForeColor=blue};
  dashboardPicker=Btn("Контроллер ▾",187,Choose);dashboardPicker.SetBounds(202,24,187,37);
  bar.Controls.AddRange(new Control[]{title,refresh,dashboardPicker,monitorInfo});
  LayoutScale(bar);
  dashboardFind=new FindBox{Left=Px(194),Top=Px(24)};
  bar.Controls.Add(dashboardFind);
  EventHandler position=delegate{
   dashboardPicker.Left=dashboardFind.Right+Px(9);
   monitorInfo.Visible=bar.Width>=dashboardPicker.Right+monitorInfo.Width+Px(8);
  };
  dashboardFind.SizeChanged+=position;bar.SizeChanged+=position;position(null,EventArgs.Empty);
  dashboardFind.Input.TextChanged+=delegate{FilterTiles();};
  overview=new SummaryStrip();overview.Attach(OpenMetric);
  if(ShowTab(Grant.DirectoryTab))overview.AttachUsers(OpenUserMetric);
  var subtitle=new Label{Text="СОСТОЯНИЕ СЕРВЕРОВ",Dock=DockStyle.Top,Height=Px(35),Font=strong,ForeColor=blue};
  cardStack=new FlowLayoutPanel{BackColor=paper,Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
  cardStack.ClientSizeChanged+=delegate{ResizeTiles();};

  var body=new DashboardBody{Dock=DockStyle.Fill,BackColor=paper};
  new ScrollSkin(body);new ScrollSkin(cardStack);
  body.Controls.Add(cardStack);body.Controls.Add(subtitle);body.Controls.Add(overview);
  monitoring.Controls.Add(body);monitoring.Controls.Add(bar);tabs.Add(monitoring);
  Action fit=delegate{
   overview.FitHeight();
   bool scrollAll=body.Height<overview.Height+subtitle.Height+Px(145);
   if(scrollAll==body.AutoScroll)return;
   body.SuspendLayout();
   body.AutoScrollPosition=System.Drawing.Point.Empty;
   cardStack.AutoScrollPosition=System.Drawing.Point.Empty;
   cardStack.AutoScroll=!scrollAll;
   cardStack.Dock=scrollAll?DockStyle.Top:DockStyle.Fill;
   cardStack.AutoSizeMode=AutoSizeMode.GrowAndShrink;
   cardStack.AutoSize=scrollAll;
   body.AutoScroll=scrollAll;
   body.ResumeLayout(true);
   body.AutoScrollPosition=System.Drawing.Point.Empty;
  };
  body.SizeChanged+=delegate{fit();};fit();
  monitorClock=new Timer{Interval=30000};
  monitorClock.Tick+=delegate{RefreshDashboard(false,true);};
  Disposed+=delegate{monitorClock.Dispose();};
  tabs.SelectedIndexChanged+=delegate{if(tabs.SelectedTab!=monitoring)monitorClock.Stop();};
  renders[6]=delegate{
   if(tabs.SelectedTab!=monitoring)return;
   RefreshUserMetrics();
   if(!tiles.Keys.SequenceEqual(servers)){
    foreach(var tile in tiles.Values)tile.Dispose();
    tiles.Clear();cardStack.Controls.Clear();
    foreach(var s in servers){
     var tile=new ServerTile(s);tiles.Add(s,tile);cardStack.Controls.Add(tile);
    }
   }
   if(servers.Count==0&&cardStack.Controls.Count==0)
    cardStack.Controls.Add(new Label{Text=EditSettings?"Добавьте контроллер в разделе «Настройки».":"Нет настроенных контроллеров.",AutoSize=true,Font=normal});
   if(servers.Count>0&&cardStack.Controls["NoServersFound"]==null)
    cardStack.Controls.Add(new Label{Name="NoServersFound",Text="Серверы не найдены",Font=normal,AutoSize=true,ForeColor=blue});
   FilterTiles();ResizeTiles();Summary();
   body.AutoScrollPosition=System.Drawing.Point.Empty;
   if(!demo&&Visible&&tabs.Enabled){
    monitorClock.Start();
    if(forceDashboard||lastDashboardGeneration!=generation||(DateTime.UtcNow-lastDashboard).TotalSeconds>=30)
     RefreshDashboard(forceDashboard);
   }
  };
 }
 void ResizeTiles(){
  int w=Math.Max(Px(580),cardStack.ClientSize.Width-Px(12)-SystemInformation.VerticalScrollBarWidth);
  foreach(var tile in tiles.Values)tile.Adapt(w);
 }
 void Summary(){

  monitorInfo.Text="Обновление каждые 30 с";UpdateSummary();
 }
 bool forceDashboard;
 int lastDashboardGeneration=-1;
 DateTime lastDashboard=DateTime.MinValue;
 async void RefreshDashboard(bool force,bool tick=false){
  if(demoMonitor||!Visible||!tabs.Enabled||tabs.SelectedTab!=monitoring||!ShowTab(Grant.Monitor))return;
  try{Require((Grant)0);}catch(Exception ex){monitorClock.Stop();Failure("Мониторинг",ex.Message);return;}
  forceDashboard=false;lastDashboardGeneration=generation;lastDashboard=DateTime.UtcNow;
  UpdateDaily();
  foreach(var pair in tiles.ToArray()){
   if(!force&&(DateTime.Now-pair.Value.Data.Time).TotalSeconds<15)continue;
   if(loading.Add(pair.Key))RefreshTile(pair.Key,pair.Value,force);
  }
  if(scanning||!catalogReady||loginScanPending||loginNetwork)return;
  if(tick&&!String.IsNullOrEmpty(endpoint)){
   int id=scanId;
   scanning=true;
   try{
    var rows=await Task.Run(()=>DirectoryRows(false));
    if(!ScanCurrent(id,monitoring))return;
    machines=rows;
    if(ShowTab(Grant.DirectoryTab)){
     var users=await Task.Run(()=>DirectoryRows(true));
     if(!ScanCurrent(id,monitoring))return;
     people=users;peopleReady=true;RefreshUserMetrics();
    }
    UpdateSummary();
   }catch(Exception ex){
    if(!ScanCurrent(id,monitoring))return;
    Failure("Ошибка Active Directory",ex.Message);
   }finally{if(id==scanId)scanning=false;}
  }
  await ScanMachines(monitoring,true);
 }
 async void RefreshTile(Server server,ServerTile tile,bool force){
  bool? old=tile.Data.Available;
  bool paused=tile.Data.Denied&&!force;
  tile.Busy=true;tile.Invalidate();
  try{
   string host=await Task.Run(()=>Probe(server.Domain,server.Address));
   if(IsDisposed||tile.IsDisposed||tabs.SelectedTab!=monitoring)return;
   if(servers.IndexOf(server)==active)Health(true);
   if(paused){
    tile.Display(new Reading{Target=host,Available=true,Denied=true,Time=DateTime.Now,Warning="WMI • Нет доступа. Для повтора нажмите кнопку обновления."});Summary();return;
   }
   tile.Display(new Reading{Target=host,Available=true});Summary();
   if(tabs.SelectedTab!=monitoring)return;
   var metrics=Task.Run(()=>Resources(server,host));
   if(await Task.WhenAny(metrics,Task.Delay(18000))!=metrics){
    if(!IsDisposed&&!tile.IsDisposed)tile.Display(new Reading{Target=host,Available=true,Time=DateTime.Now,Warning="WMI • Время ожидания истекло. Проверьте доступ к RPC."});
    await metrics;return;
   }
   if(!IsDisposed&&!tile.IsDisposed)tile.Display(await metrics);
  }catch(Exception ex){
   if(IsDisposed||tile.IsDisposed||tabs.SelectedTab!=monitoring)return;
   if(servers.IndexOf(server)==active)Health(false);
   tile.Display(new Reading{Target=server.Address,Available=false,Time=DateTime.Now,Error=ex.Message});
   if(old==true)Failure("Сервер недоступен",server.Label+" • "+ex.Message);
  }finally{
   loading.Remove(server);
   if(!IsDisposed&&!tile.IsDisposed){tile.Busy=false;tile.Invalidate();Summary();}
  }
 }
}
