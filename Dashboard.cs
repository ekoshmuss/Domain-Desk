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
 enum Metric{PC,Controller,Online,Offline}
 FilterBar managementFilters;
 Sheet managementPage;
 void OpenMetric(Metric metric){
  if(!tabs.Enabled||!catalogReady||homeTable==null||!ShowTab(Grant.Home))return;
  managementFilters.Mode=metric==Metric.PC?1:metric==Metric.Controller?2:0;
  homeTable.NetworkFilter=metric==Metric.Online?"В сети":metric==Metric.Offline?"Не в сети":"";
  homeTable.IpOrder=0;homeTable.Start=0;
  managementFilters.Search.Clear();managementFilters.Invalidate();
  tabs.SelectedTab=managementPage;homeTable.Focus();
 }
 class MetricButton:Button{
  public bool Primary,Hot;
  public string Extra="";
  public MetricButton(){
   DoubleBuffered=true;BackColor=Color.White;FlatStyle=FlatStyle.Flat;
   FlatAppearance.BorderSize=0;UseMnemonic=false;TabStop=true;
  }
  protected override void OnMouseEnter(EventArgs e){Hot=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){Hot=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);g.Clear(Color.White);
   bool highlight=Enabled&&(Hot||Focused);
   if(highlight)Box(g,paper,0,0,Width,Height,9);
   var color=highlight?blue:ink;
   int w=Width-(Enabled?27:12);
   if(Primary){
    Txt(g,Text,big,color,7,0,w,Extra==""?Height:34);
    if(Extra!="")Txt(g,Extra,normal,color,7,32,w,Height-32);
   }else Txt(g,Text,Width<201?mini:strong,color,7,0,w,Height);
   if(Enabled)Txt(g,"\uE76C",smallIcon,highlight?blue:lav,Width-23,0,20,Height,true);
  }
 }
 class SummaryStrip:Control{
  public readonly MetricButton[] Links=new MetricButton[4];
  int Gap{get{return Dip(Width)<900?8:14;}}
  int CardWidth{get{return (Dip(Width)-3*Gap-5)/4;}}
  public void Attach(Action<Metric> open){
   for(int i=0;i<Links.Length;i++){
    var metric=(Metric)i;
    var b=Links[i]=new MetricButton{Primary=i==0||i==2,TabIndex=i};
    b.Click+=delegate{open(metric);};Controls.Add(b);
   }
   Arrange();
  }
  void Arrange(){
   if(Links[3]==null)return;
   int w=CardWidth,x=w+Gap+7,y=x+w+Gap;
   Links[0].SetBounds(Px(x),Px(51),Px(w-14),Px(63));Links[1].SetBounds(Px(x),Px(123),Px(w-14),Px(38));
   Links[2].SetBounds(Px(y),Px(49),Px(w-14),Px(37));Links[3].SetBounds(Px(y),Px(86),Px(w-14),Px(31));
  }
  protected override void OnResize(EventArgs e){base.OnResize(e);Arrange();}
  public void RefreshLinks(bool allowed){
   string[] values={Cards[1].Value,Cards[1].Note,Cards[2].Value,Cards[2].Line};
   for(int i=0;i<Links.Length;i++){
    var b=Links[i];b.Extra=i==0?Cards[1].Line:"";
    b.Text=values[i];b.AccessibleName=(i==0?"Персональные ПК   ":"")+values[i];
    b.Enabled=allowed;b.Cursor=allowed?Cursors.Hand:Cursors.Default;
   }
  }
  public class Tile{
   public string Title,Value,Line,Note,Icon;
   public Color Color;
  }
  public Tile[] Cards=new Tile[0];
  public SummaryStrip(){Height=Px(190);Dock=DockStyle.Top;DoubleBuffered=true;ResizeRedraw=true;BackColor=paper;}
  protected override void OnPaint(PaintEventArgs e){
   if(Dip(this.Width)<450)return;
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);
   int gap=Gap;
   int w=CardWidth;
   for(int i=0;i<Cards.Length;i++){
    var t=Cards[i];int x=i*(w+gap);
    Shadow(g,x,0,w,167,17);
    Box(g,Color.White,x,0,w,167,17);
    Box(g,t.Color,x+13,14,31,31,10);
    Txt(g,t.Icon,smallIcon,Color.White,x+13,14,31,31,true);
    Txt(g,t.Title,w<211?mini:strong,ink,x+51,12,w-56,35);
    if(i!=1&&i!=2)Txt(g,t.Value,big,ink,x+14,53,w-25,36);
    if(i!=1&&i!=2)Txt(g,t.Line,normal,ink,x+14,89,w-22,25);
    Box(g,pale,x+14,119,w-28,1,0);
    if(i!=1)Txt(g,t.Note,mini,blue,x+14,126,w-22,32);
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
  overview.RefreshLinks(catalogReady&&homeTable!=null&&ShowTab(Grant.Home));
  overview.Invalidate();
 }
}
