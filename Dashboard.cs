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
 enum Metric{PC,Controller,Online,NoReply,Offline,NoDns,Unknown}
 static readonly string[] networkNames={"В сети","Нет ответа","Не в сети","Нет DNS","Неизвестно"};
 FilterBar managementFilters;
 Sheet managementPage;
 void OpenMetric(Metric metric){
  if(!tabs.Enabled||!catalogReady||homeTable==null||!ShowTab(Grant.Home))return;
  managementFilters.Mode=metric==Metric.PC?1:metric==Metric.Controller?2:0;
  homeTable.NetworkFilter=(int)metric<2?"":networkNames[(int)metric-2];
  homeTable.IpOrder=0;homeTable.Start=0;
  managementFilters.Search.Clear();managementFilters.Invalidate();
  tabs.SelectedTab=managementPage;homeTable.Focus();
 }
 class MetricButton:Button{
  public bool Primary,Hot;
  public Color Accent;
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
   if(!Accent.IsEmpty){
    g.Clear(paper);
    Box(g,highlight?pale:Color.White,0,0,Width,Height,14);
    Box(g,Accent,12,15,10,10,5);
    Txt(g,Extra,Width<155?mini:strong,ink,29,5,Width-32,30);
    Txt(g,Text,big,ink,13,33,Width-35,34);
    if(Enabled)Txt(g,"\uE76C",smallIcon,blue,Width-27,33,20,34,true);
    return;
   }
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
  public readonly MetricButton[] Links=new MetricButton[7];
  int Gap{get{return Dip(Width)<900?8:14;}}
  int CardWidth{get{return (Dip(Width)-2*Gap-5)/3;}}
  public void Attach(Action<Metric> open){
   for(int i=0;i<Links.Length;i++){
    var metric=(Metric)i;
    var b=Links[i]=new MetricButton{Primary=i==0,TabIndex=i};
    if(i>=2)b.Accent=new[]{aqua,Color.FromArgb(230,135,44),coral,blue,Color.FromArgb(118,116,145)}[i-2];
    b.Click+=delegate{open(metric);};Controls.Add(b);
   }
   Arrange();
  }
  void Arrange(){
   if(Links[6]==null)return;
   int w=CardWidth,x=w+Gap+7;
   Links[0].SetBounds(Px(x),Px(51),Px(w-14),Px(63));Links[1].SetBounds(Px(x),Px(123),Px(w-14),Px(38));
   int cell=(Dip(Width)-4*Gap-5)/5;
   for(int i=2;i<7;i++)Links[i].SetBounds(Px((i-2)*(cell+Gap)),Px(182),Px(cell),Px(74));
  }
  protected override void OnResize(EventArgs e){base.OnResize(e);Arrange();}
  public void RefreshLinks(bool allowed){
   string[] values={Cards[1].Value,Cards[1].Note};
   for(int i=0;i<Links.Length;i++){
    var b=Links[i];b.Extra=i==0?Cards[1].Line:i==1?"":networkNames[i-2];
    b.Text=i<2?values[i]:Counts[i-2];b.AccessibleName=(i==1?"":b.Extra+"   ")+b.Text;
    b.Enabled=allowed;b.Cursor=allowed?Cursors.Hand:Cursors.Default;
   }
  }
  public class Tile{
   public string Title,Value,Line,Note,Icon;
   public Color Color;
  }
  public Tile[] Cards=new Tile[0];
  public string[] Counts;
  public SummaryStrip(){Height=Px(270);Dock=DockStyle.Top;DoubleBuffered=true;ResizeRedraw=true;BackColor=paper;}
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
    if(i!=1)Txt(g,t.Value,big,ink,x+14,53,w-25,36);
    if(i!=1)Txt(g,t.Line,normal,ink,x+14,89,w-22,25);
    Box(g,pale,x+14,119,w-28,1,0);
    if(i!=1)Txt(g,t.Note,mini,blue,x+14,126,w-22,32);
   }
  }
 }
 void UpdateSummary(){
  if(overview==null||overview.IsDisposed||tabs.SelectedTab!=monitoring)return;
  int up=tiles.Values.Count(t=>t.Data.Available==true),down=tiles.Values.Count(t=>t.Data.Available==false);
  int pcs=0,dc=0,stops=0;
  var counts=new int[networkNames.Length];
  var stats=Today();
  if(catalogReady)foreach(var row in machines){
   if(row[5]=="Компьютер"){
    pcs++;if(stats!=null&&stats.Stopped.Contains(row[1]))stops++;
   }else dc++;
   counts[NetworkIndex(row[1])]++;
  }
  string missing=active<0?"Выберите сервер":"Нет данных AD";
  bool events=stops>0;
  overview.Cards=new[]{
   new SummaryStrip.Tile{Title="Серверы",Value=up+" из "+tiles.Count,Line="Доступны",Note=tiles.Count==0?"Нет серверов":up+down<tiles.Count?"Проверка…":"Недоступны   "+down,Icon="\uE968",Color=down>0?coral:blue},
   new SummaryStrip.Tile{Title="Устройства AD",Value=catalogReady?pcs.ToString():"—",Line="Персональные ПК",Note=catalogReady?"Контроллеры   "+dc:missing,Icon="\uE7F4",Color=lav},
   new SummaryStrip.Tile{Title="Сегодня",Value=events?stops.ToString():stats==null?"—":stats.Average,Line=events?"Завершали работу":"Средняя доступность",Note=events?"С учётом перезапусков":"За время наблюдения",Icon="\uE9D9",Color=events?coral:mint}
  };
  overview.Counts=counts.Select(n=>catalogReady?n.ToString():"—").ToArray();
  overview.RefreshLinks(catalogReady&&homeTable!=null&&ShowTab(Grant.Home));
  overview.Invalidate();
 }
}
