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
  public bool NeedsSession;
  public DateTime Time=DateTime.UtcNow;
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
    if(result.Status==IPStatus.Success){info.Network="В сети";info.Session="Проверка…";info.Detail="Ответ ICMP за "+result.RoundtripTime+" мс.";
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
  if(!stateCache.TryGetValue(row[1],out info)){item.SubItems[3].Text="Неизвестно";return;}
  item.UseItemStyleForSubItems=false;
  item.SubItems[2].Text=info.Address;item.SubItems[3].Text=info.Network;item.SubItems[4].Text=info.Session;
  item.SubItems[3].ForeColor=info.Network=="В сети"?Color.SeaGreen:info.Network=="Не в сети"?Color.Firebrick:Color.DarkGoldenrod;
  item.SubItems[4].Tag=info.Logins.Length>0;
 }
 Table homeTable;
 bool homeDirty;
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
  MachineInfo before;
  if(homeTable!=null&&homeTable.NeedsStates&&(!stateCache.TryGetValue(host,out before)||before.Address!=info.Address||before.Network!=info.Network))homeDirty=true;
  stateCache[host]=info;
  foreach(var list in machineLists){
   if(!list.Visible)continue;
   for(int i=list.Start;i<list.End;i++){
    var item=list.Items[i];var row=(string[])item.Tag;
    if(row[1]==host){PaintRow(item,row);list.Invalidate();}
   }
  }
 }
 readonly HashSet<string> pending=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 static readonly System.Threading.SemaphoreSlim wtsSlots=new System.Threading.SemaphoreSlim(3);
 async Task UpdateState(string host,int stamp,bool background){
  string dns=workstationDns;DateTime when;
  DateTime? sleep=sleepEvents.TryGetValue(host,out when)?(DateTime?)when:null;
  try{
   MachineInfo result;
   if(!background&&stateCache.TryGetValue(host,out result)&&result.NeedsSession&&(DateTime.UtcNow-result.Time).TotalSeconds<60)
    result.NeedsSession=false;
   else result=await Task.Run(()=>NetworkState(host,dns,sleep));
   if(IsDisposed||stamp!=generation||!tabs.Enabled)return;
   if(background&&monitoring!=null&&tabs.SelectedTab==monitoring){
    var today=Today();if(today!=null)today.Sample(result.Network);
   }
   result.NeedsSession=background&&result.Network=="В сети";
   ApplyState(host,result);
   if(background||result.Network!="В сети")return;
   if(active<0||active>=servers.Count)return;
   var profile=servers[active];
   string target=result.SessionTarget;
   if(wtsSlots.Wait(0)){
    var check=Task.Run(()=>{
     try{return Tuple.Create(ProfileSessions(target,profile,true),(Exception)null);}
     catch(Exception e){return Tuple.Create((SessionInfo)null,e);}
     finally{wtsSlots.Release();}
    });
    if(await Task.WhenAny(check,Task.Delay(8000))==check){
     var response=await check;
     if(response.Item2!=null)result.Session=SessionError(response.Item2);
     else result.SetSession(response.Item1);
    }else result.Session="Тайм-аут WTS";
   }else{
    result.Session="Ожидание WTS";
    result.Time=DateTime.UtcNow.AddSeconds(-55);
   }
   MachineInfo currentInfo;
   if(!IsDisposed&&stamp==generation&&stateCache.TryGetValue(host,out currentInfo)&&ReferenceEquals(currentInfo,result)){
    ApplyState(host,result);
   }
  }finally{pending.Remove(host);}
 }
 void StartStatus(){
  var timer=new Timer{Interval=450};
  timer.Tick+=delegate{
   if(!tabs.Enabled||IsDisposed)return;
   var list=machineLists.FirstOrDefault(x=>x.Visible);
   bool dashboard=monitoring!=null&&tabs.SelectedTab==monitoring&&catalogReady;
   if(list==null&&!dashboard)return;
   if(dashboard||(list==homeTable&&list.NeedsStates)){
    if(!dashboard&&homeDirty){
     var selected=list.Pick==null?null:list.Pick.Tag;
     renders[0]();
     if(selected!=null)list.Selected=list.Items.FindIndex(i=>ReferenceEquals(i.Tag,selected));
    }
    // Filtered rows can remain hidden until their status is known.
    foreach(var device in machines){
     if(backgroundPending>=4)break;
     var host=device[1];MachineInfo info;
     if(stateCache.TryGetValue(host,out info)&&(DateTime.UtcNow-info.Time).TotalSeconds<60)continue;
     if(!pending.Add(host))continue;
     RunStatus(host,generation,true);
    }
   }
   if(dashboard){UpdateSummary();return;}
   int first=list.Start;
   for(int i=first;i<list.End;i++){
    var item=list.Items[i];
    var row=(string[])item.Tag;
    string host=row[1];MachineInfo cached;
    if(stateCache.TryGetValue(host,out cached)){
     if(item.SubItems[2].Text!=cached.Address||item.SubItems[4].Text!=cached.Session){PaintRow(item,row);list.Invalidate();}
     if(!cached.NeedsSession&&(DateTime.UtcNow-cached.Time).TotalSeconds<60)continue;
    }
    if(pending.Count-backgroundPending>=3||!pending.Add(host))continue;
    RunStatus(host,generation);
   }
  };
  timer.Start();Disposed+=delegate{timer.Dispose();};
 }
 int backgroundPending;
 async void RunStatus(string host,int stamp,bool background=false){
  if(background)backgroundPending++;
  try{await UpdateState(host,stamp,background);}
  finally{if(background)backgroundPending--;}
 }
}
