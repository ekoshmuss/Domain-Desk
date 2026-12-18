using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Diagnostics.Eventing.Reader;
partial class Desk {
 Button dashboardPicker;
 bool catalogReady;
 SummaryStrip overview;
 readonly Dictionary<Server,DailyStats> daily=new Dictionary<Server,DailyStats>();
 class DailyStats {
  public DateTime Day=DateTime.Today,LastRead=DateTime.MinValue;
  public int Samples,Online;
  public HashSet<string> Stopped=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  public void Sample(string state){
   if(state=="В сети")Online++;
   else if(state!="Не в сети"&&state!="Нет ответа")return;
   Samples++;
  }
  public string Average{get{return Samples==0?"—":(Online*100d/Samples).ToString("0.#")+"%";}}
 }
 DailyStats Today(){
  if(active<0||active>=servers.Count)return null;
  var s=servers[active];DailyStats stats;
  if(!daily.TryGetValue(s,out stats)||stats.Day!=DateTime.Today)daily[s]=stats=new DailyStats();
  return stats;
 }
 static HashSet<string> ShutdownEvents(DateTime day){
  var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  try{
   var query=new EventLogQuery("ForwardedEvents",PathType.LogName,
    "*[System[Provider[@Name='Microsoft-Windows-Kernel-General'] and EventID=13 and TimeCreated[timediff(@SystemTime) <= 93600000]]]"){ReverseDirection=true};
   using(var reader=new EventLogReader(query)){
    while(true)using(var ev=reader.ReadEvent()){
     if(ev==null)break;
     if(ev.TimeCreated.HasValue&&ev.TimeCreated.Value.ToLocalTime().Date==day&&!String.IsNullOrWhiteSpace(ev.MachineName))
      names.Add(ev.MachineName.TrimEnd('.'));
    }
   }
  }catch(EventLogException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
  return names;
 }
 async void UpdateDaily(){
  var stats=Today();
  if(stats==null||!catalogReady||(DateTime.Now-stats.LastRead).TotalSeconds<25)return;
  stats.LastRead=DateTime.Now;
  var names=await Task.Run(()=>ShutdownEvents(stats.Day));
  if(IsDisposed||stats!=Today())return;
  stats.Stopped=names;UpdateSummary();
 }
 class SummaryStrip:Control{
  public class Tile{
   public string Title,Value,Line,Note,Icon;
   public Color Color;
  }
  public Tile[] Cards=new Tile[0];
  public SummaryStrip(){Height=190;Dock=DockStyle.Top;DoubleBuffered=true;ResizeRedraw=true;BackColor=paper;}
  protected override void OnPaint(PaintEventArgs e){
   if(Width<450)return;
   var g=e.Graphics;
   int gap=Width<900?8:14;
   int w=(Width-3*gap-5)/4;
   for(int i=0;i<Cards.Length;i++){
    var t=Cards[i];int x=i*(w+gap);
    Box(g,Color.FromArgb(226,221,247),x+2,3,w,167,17);
    Box(g,Color.White,x,0,w,167,17);
    Box(g,t.Color,x+13,14,31,31,10);
    Txt(g,t.Icon,smallIcon,Color.White,x+13,14,31,31,true);
    Txt(g,t.Title,w<211?mini:strong,ink,x+51,12,w-56,35);
    Txt(g,t.Value,big,ink,x+14,53,w-25,36);
    Txt(g,t.Line,normal,ink,x+14,89,w-22,25);
    Box(g,pale,x+14,119,w-28,1,0);
    Txt(g,t.Note,mini,blue,x+14,126,w-22,32);
   }
  }
 }
 void UpdateSummary(){
  if(overview==null||overview.IsDisposed||tabs.SelectedTab!=monitoring)return;
  int up=tiles.Values.Count(t=>t.Data.Available==true),down=tiles.Values.Count(t=>t.Data.Available==false);
  int pcs=0,dc=0,on=0,off=0,unknown=0,checkedRows=0,stops=0;
  var stats=Today();
  if(catalogReady)foreach(var row in machines){
   if(row[5]=="Компьютер"){
    pcs++;if(stats!=null&&stats.Stopped.Contains(row[1]))stops++;
   }else dc++;
   MachineInfo m;if(!stateCache.TryGetValue(row[1],out m))continue;
   checkedRows++;
   if(m.Network=="В сети")on++;else if(m.Network=="Не в сети")off++;else unknown++;
  }
  string missing=active<0?"Выберите сервер":"Нет данных AD";
  bool events=stops>0;
  overview.Cards=new[]{
   new SummaryStrip.Tile{Title="Серверы",Value=up+" из "+tiles.Count,Line="Доступны",Note=tiles.Count==0?"Нет серверов":up+down<tiles.Count?"Проверка…":"Недоступны   "+down,Icon="\uE968",Color=down>0?coral:blue},
   new SummaryStrip.Tile{Title="Устройства AD",Value=catalogReady?pcs.ToString():"—",Line="Персональные ПК",Note=catalogReady?"Контроллеры   "+dc:missing,Icon="\uE7F4",Color=lav},
   new SummaryStrip.Tile{Title="Сеть",Value=catalogReady?on+" в сети":"—",Line=catalogReady?"Не в сети   "+off:missing,Note=!catalogReady?"Без проверки":checkedRows<machines.Count?"Проверено   "+checkedRows+" / "+machines.Count:"Без ответа / DNS   "+unknown,Icon="\uE701",Color=aqua},
   new SummaryStrip.Tile{Title="Сегодня",Value=events?stops.ToString():stats==null?"—":stats.Average,Line=events?"Завершали работу":"Средняя доступность",Note=events?"С учётом перезапусков":"За время наблюдения",Icon="\uE9D9",Color=events?coral:mint}
  };
  overview.Invalidate();
 }
}
