using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics.Eventing.Reader;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
partial class Desk {
 static string[] MachineRow(string name,string dns,string group){
  return new[]{name,dns,"…","…","…",group=="516"||group=="521"?"Контроллер домена":"Компьютер"};
 }
 class MachineInfo {
  public string Address="—",Network="Неизвестно",Session="Неизвестно",Detail="";
  public string SessionTarget="",Logins="";
  public void SetSession(SessionInfo sessions){
   Session=sessions.Summary;Logins=String.Join(" ",sessions.Active.Values);
  }
 }
 List<Table> machineLists=new List<Table>();
 Dictionary<string,MachineInfo> stateCache=new Dictionary<string,MachineInfo>(StringComparer.OrdinalIgnoreCase);
 Dictionary<string,DateTime> sleepEvents=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
 static Dictionary<string,DateTime> ReadPowerEvents(){
  var sleeping=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  try{
   var query=new EventLogQuery("ForwardedEvents",PathType.LogName,
    "*[System[TimeCreated[timediff(@SystemTime) <= 86400000] and ((Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=42 or EventID=107 or EventID=41)) or (Provider[@Name='Microsoft-Windows-Kernel-General'] and (EventID=12 or EventID=13)) or (Provider[@Name='Microsoft-Windows-Power-Troubleshooter'] and EventID=1))]]"){ReverseDirection=true};
   using(var reader=new EventLogReader(query)){
    for(int i=0;i<5000;i++)using(var ev=reader.ReadEvent()){
     if(ev==null)break;
     if(!String.IsNullOrEmpty(ev.MachineName)&&seen.Add(ev.MachineName)&&ev.Id==42&&ev.TimeCreated.HasValue)
      sleeping[ev.MachineName]=ev.TimeCreated.Value;
    }
   }
  }catch(EventLogException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
  return sleeping;
 }
 static string SessionError(Exception ex){
  var win=ex as System.ComponentModel.Win32Exception;
  if(win==null)return "Ошибка WTS";
  switch(win.NativeErrorCode){
   case 5:case 1314:return "Нет доступа";
   case 1326:case 1909:return "Ошибка входа";
   case 1722:case 1726:case 1753:return "RPC недоступен";
   case 53:case 67:return "Нет связи";
   default:return "WTS "+win.NativeErrorCode;
  }
 }
 static void NoReply(MachineInfo info,DateTime? sleep){
  info.Network="Нет ответа";
  info.Detail="ICMP без ответа. Возможны выключение, спящий режим или фильтрация ICMP.";
  if(sleep.HasValue){
   info.Session="Сон по журналу";
   info.Detail+=" Последний переход в спящий режим по журналу Windows — "+sleep.Value.ToString("g")+".";
  }
 }
 static MachineInfo NetworkState(string host,string dns,DateTime? sleep){
  var info=new MachineInfo();
  try{
   if(!Host(host))throw new Exception("Неверное DNS-имя.");
   var target=ResolveTarget(host,dns);IPAddress ip;
   if(!IPAddress.TryParse(target,out ip)){
    var addresses=Dns.GetHostAddresses(target);
    ip=addresses.FirstOrDefault(x=>x.AddressFamily==AddressFamily.InterNetwork)??addresses.FirstOrDefault();
   }
   if(ip==null)throw new Exception("Не удалось определить IP-адрес.");
   info.Address=ip.ToString();info.SessionTarget=target;
   using(var ping=new Ping()){
    var result=ping.Send(ip,950);
    if(result.Status==IPStatus.Success){info.Network="В сети";info.Session="Не проверен";info.Detail="Ответ ICMP за "+result.RoundtripTime+" мс.";
     if(ip.Equals(result.Address))LearnOnline(host,ip,info);}
    else if(result.Status==IPStatus.DestinationHostUnreachable||result.Status==IPStatus.DestinationNetworkUnreachable){
     NoReply(info,sleep);info.Network="Не в сети";
    }else NoReply(info,sleep);
   }
  }catch(Exception e){info.Detail=e.Message;if(info.Address=="—")info.Network="Нет DNS";}
  return info;
 }
 bool MatchesStatus(string host,string text){
  MachineInfo info;
  return stateCache.TryGetValue(host,out info)&&(info.Address+" "+info.Network+" "+info.Session+" "+info.Logins).IndexOf(text,StringComparison.CurrentCultureIgnoreCase)>=0;
 }
 void PaintRow(ListViewItem item,string[] row){
  MachineInfo info;
  if(!stateCache.TryGetValue(row[1],out info)){item.SubItems[2].Text="—";item.SubItems[3].Text="Неизвестно";item.SubItems[4].Text="Не проверен";return;}
  item.UseItemStyleForSubItems=false;
  item.SubItems[2].Text=info.Address;item.SubItems[3].Text=info.Network;item.SubItems[4].Text=info.Session;
  item.SubItems[3].ForeColor=info.Network=="В сети"?Color.SeaGreen:info.Network=="Не в сети"?Color.Firebrick:Color.DarkGoldenrod;
  item.SubItems[4].Tag=info.Logins.Length>0;
 }
 Table homeTable;
 int NetworkIndex(string host){
  MachineInfo info;
  int index=stateCache.TryGetValue(host,out info)?Array.IndexOf(networkNames,info.Network):-1;
  return index<0?networkNames.Length-1:index;
 }
 bool MatchNetwork(string host,string filter){return networkNames[NetworkIndex(host)]==filter;}
 string AddressKey(string host){
  MachineInfo info;IPAddress address;
  if(!stateCache.TryGetValue(host,out info)||!IPAddress.TryParse(info.Address,out address))return null;
  return (address.AddressFamily==AddressFamily.InterNetwork?"4":"6")+BitConverter.ToString(address.GetAddressBytes());
 }
 IEnumerable<string[]> OrderByIP(IEnumerable<string[]> rows,int order){
  var keyed=rows.Select(row=>new {Row=row,Address=AddressKey(row[1])}).OrderBy(x=>x.Address==null);
  return (order>0?keyed.ThenBy(x=>x.Address,StringComparer.Ordinal):keyed.ThenByDescending(x=>x.Address,StringComparer.Ordinal)).Select(x=>x.Row);
 }
 void ApplyState(string host,MachineInfo info){
  stateCache[host]=info;
  foreach(var list in machineLists){
   if(!list.Visible)continue;
   for(int i=list.Start;i<list.End;i++){
    var item=list.Items[i];var row=(string[])item.Tag;
    if(row[1]==host){PaintRow(item,row);list.Invalidate();}
   }
  }
 }
 static readonly System.Threading.SemaphoreSlim wtsSlots=new System.Threading.SemaphoreSlim(3);
 Func<string,string,DateTime?,Task<MachineInfo>> readNetwork=(host,dns,sleep)=>Task.Run(()=>NetworkState(host,dns,sleep));
 Func<string,Server,Task<SessionInfo>> readSession=(target,profile)=>Task.Run(()=>ProfileSessions(target,profile,true));
 async Task<Tuple<SessionInfo,Exception>> SessionRequest(string target,Server profile){
  try{return Tuple.Create(await readSession(target,profile).ConfigureAwait(false),(Exception)null);}
  catch(Exception ex){return Tuple.Create((SessionInfo)null,ex);}
  finally{wtsSlots.Release();}
 }
 int scanId;
 bool scanning;
 void StopScan(){scanId++;scanning=false;}
 bool ScanCurrent(int id,Sheet page){
  return !IsDisposed&&id==scanId&&tabs.Enabled&&tabs.SelectedTab==page;
 }
 static void KeepLastSession(MachineInfo result,MachineInfo previous){
  if(previous!=null&&previous.Network=="В сети"&&result.Network=="В сети"&&previous.Address==result.Address){
   result.Session=previous.Session;result.Logins=previous.Logins;
  }
 }
 static string[] ScanHosts(IEnumerable<string[]> rows,HashSet<string> favorites,bool onlyFavorites){
  return rows.Select(r=>r[1]).Where(h=>!onlyFavorites||favorites.Contains(h)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 }
 bool loginScanPending=true,loginNetwork;
 async Task ScanOnLogin(){
  if(!loginScanPending||IsDisposed||!catalogReady||active<0)return;
  loginScanPending=false;
  var hosts=new Queue<string>(ScanHosts(machines,fav,false));
  if(hosts.Count==0)return;
  int stamp=generation;
  Func<bool> valid=()=>!IsDisposed&&generation==stamp;
  var onlineHosts=new Queue<string>();
  loginNetwork=true;
  try{
   Func<Task> network=async delegate{
    while(valid()&&hosts.Count!=0){
     string host=hosts.Dequeue();DateTime when;
     DateTime? sleep=sleepEvents.TryGetValue(host,out when)?(DateTime?)when:null;
     var info=await readNetwork(host,workstationDns,sleep);
     if(!valid())return;
     if(info.Network=="В сети"&&machineLists.Count!=0)onlineHosts.Enqueue(host);
     ApplyState(host,info);
     if(monitoring!=null&&tabs.SelectedTab==monitoring){
      var today=Today();if(today!=null)today.Sample(info.Network);
      if(hosts.Count%10==0)UpdateSummary();
     }
    }
   };
   await Task.WhenAll(Enumerable.Range(0,4).Select(i=>network()));
   if(!valid())return;
   loginNetwork=false;
   UpdateSummary();
   RepaintDeviceList();
   Func<Task> sessions=async delegate{
    while(valid()&&onlineHosts.Count!=0){
     string host=onlineHosts.Dequeue();MachineInfo info;
     if(!stateCache.TryGetValue(host,out info)||info.Network!="В сети")continue;
     await ReadHostSession(host,info,valid);
    }
   };
   await Task.WhenAll(Enumerable.Range(0,3).Select(i=>sessions()));
   if(valid())RepaintDeviceList();
  }catch(Exception ex){
   if(valid())Failure("Проверка устройств",ex.Message);
  }finally{if(valid())loginNetwork=false;}
 }
 void RepaintDeviceList(){
  var table=machineLists.FirstOrDefault(t=>t.Parent==tabs.SelectedTab);
  if(table==null)return;
  var selected=table.Pick==null?null:table.Pick.Tag;
  RenderCurrent();
  if(selected!=null)table.Selected=table.Items.FindIndex(i=>ReferenceEquals(i.Tag,selected));
 }
 async Task ScanMachines(Sheet page,bool dashboard){
  if(scanning||!catalogReady||active<0||page==null||page!=tabs.SelectedTab||!tabs.Enabled||IsDisposed)return;
  if(dashboard?page!=monitoring:!machineLists.Any(t=>t.Parent==page))return;
  var queue=new Queue<string>(ScanHosts(machines,fav,(int)page.Tag==3));
  if(queue.Count==0)return;
  int id=++scanId;
  scanning=true;
  try{
   if(!dashboard)status.Text="Проверка сети и сеансов…";
   await Task.WhenAll(Enumerable.Range(0,dashboard?4:3).Select(i=>ScanWorker(queue,id,page,dashboard)));
   if(!ScanCurrent(id,page))return;
   if(dashboard)UpdateSummary();
   else{
    scanning=false;
    RepaintDeviceList();
    status.Text="Сеть и сеансы обновлены   •   "+DateTime.Now.ToString("HH:mm:ss");
   }
  }catch(Exception ex){
   if(ScanCurrent(id,page))Failure("Проверка устройств",ex.Message);
  }finally{if(id==scanId)scanning=false;}
 }
 async Task ScanWorker(Queue<string> queue,int id,Sheet page,bool dashboard){
  while(queue.Count>0&&ScanCurrent(id,page)){
   string host=queue.Dequeue(),dns=workstationDns;DateTime when;
   DateTime? sleep=sleepEvents.TryGetValue(host,out when)?(DateTime?)when:null;
   var result=await readNetwork(host,dns,sleep);
   if(!ScanCurrent(id,page))return;
   if(dashboard){
    MachineInfo previous;stateCache.TryGetValue(host,out previous);
    KeepLastSession(result,previous);
    var today=Today();if(today!=null)today.Sample(result.Network);
    ApplyState(host,result);
    if(queue.Count%10==0)UpdateSummary();
    continue;
   }
   if(result.Network!="В сети"){ApplyState(host,result);continue;}
   ApplyState(host,result);
   await ReadHostSession(host,result,()=>ScanCurrent(id,page));
  }
 }
 async Task ReadHostSession(string host,MachineInfo info,Func<bool> valid){
  var profile=servers[active];
  Tuple<SessionInfo,Exception> response=null;
  if(await wtsSlots.WaitAsync(8000)){
   if(!valid()){wtsSlots.Release();return;}
   var check=SessionRequest(info.SessionTarget,profile);
   if(await Task.WhenAny(check,Task.Delay(8000))==check)response=await check;
  }
  MachineInfo latest;
  if(!valid()||!stateCache.TryGetValue(host,out latest)||latest.Network!="В сети"||latest.Address!=info.Address)return;
  if(response==null)latest.Session="Тайм-аут WTS";
  else if(response.Item2!=null)latest.Session=SessionError(response.Item2);
  else latest.SetSession(response.Item1);
  ApplyState(host,latest);
 }
}
