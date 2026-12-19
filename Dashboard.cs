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
   SummaryStrip.Legend(g,Primary?SummaryStrip.PcColor:SummaryStrip.DcColor,Extra,Text,0,Height/2,Width,Enabled);
  }
 }
 class SummaryStrip:Control{
  public readonly MetricButton[] Links=new MetricButton[7];
  int Trim{get{return Parent!=null&&Dip(Parent.ClientSize.Height)<660?48:0;}}
  public void FitHeight(){Height=Px(320-Trim);Arrange();Invalidate();}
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
   int w=CardWidth,left=LegendLeft(w);
   for(int i=0;i<2;i++)Links[i].SetBounds(Px(w+Gap+left),Px(84-Trim/2+i*47),Px(Math.Max(1,w-left-8)),Px(40));
   int cell=(Dip(Width)-4*Gap-5)/5;
   for(int i=2;i<7;i++)Links[i].SetBounds(Px((i-2)*(cell+Gap)),Px(232-Trim),Px(cell),Px(74));
  }
  protected override void OnResize(EventArgs e){base.OnResize(e);Arrange();}
  public void RefreshLinks(bool allowed){
   var devices=Cards[1];
   for(int i=0;i<Links.Length;i++){
    var b=Links[i];b.Extra=i<2?devices.Labels[i]:networkNames[i-2];
    b.Text=i<2?devices.Number(i):Counts[i-2];b.AccessibleName=b.Extra+"   "+b.Text;
    b.Enabled=allowed;b.Cursor=allowed?Cursors.Hand:Cursors.Default;
   }
  }
  public static readonly Color PcColor=Color.FromArgb(109,89,205),DcColor=Color.FromArgb(31,194,211);
  static readonly Color neutral=Color.FromArgb(224,229,240);
  public class Tile{
   public string Title,Value,Caption,Note,Icon;
   public string[] Labels;
   public int[] Parts;
   public Color First,Second;
   public bool Missing;
   public string Number(int index){return Missing?"—":Parts[index].ToString();}
  }
  public Tile[] Cards=new Tile[0];
  public string[] Counts;
  public SummaryStrip(){Height=Px(320);Dock=DockStyle.Top;DoubleBuffered=true;ResizeRedraw=true;BackColor=paper;}
  static int LegendLeft(int w){return Math.Max(88,Math.Min(186,w-169));}
  public static void Legend(Graphics g,Color dot,string label,string number,int x,int y,int width,bool arrow){
   bool compact=width<202;
   int right=x+width-(arrow?20:7),space=compact?14:18;
   int digits=Math.Min(width/3,Math.Max(26,number.Length*(compact?8:10)+4));
   Box(g,dot,x+1,y-5,10,10,5);
   Txt(g,label,compact?mini:normal,ink,x+space,y-16,right-x-space-digits,32);
   using(var face=UiFont("Segoe UI Semibold",compact?14:17))Txt(g,number,face,ink,right-digits,y-16,digits,32,true);
   if(arrow)Txt(g,"\uE76C",smallIcon,lav,right,y-16,18,32,true);
  }
  void Ring(Graphics g,Tile t,int x,int w){
   int space=LegendLeft(w),r=Math.Min(60-Trim/3,(space-24)*2/5),cx=x+space/2,cy=128-Trim/2;
   int total=t.Parts.Sum(),used=0;
   using(var pen=new Pen(neutral,Math.Max(8,r/4))){
    if(total==0)g.DrawEllipse(pen,cx-r,cy-r,r*2,r*2);
    for(int j=0;j<t.Parts.Length;j++){
     int part=t.Parts[j];if(part==0)continue;
     pen.Color=j==0?t.First:j==1?t.Second:neutral;
     if(part==total){g.DrawEllipse(pen,cx-r,cy-r,r*2,r*2);break;}
     float sweep=360f*part/total,gap=Math.Min(4,sweep*.22f);
     g.DrawArc(pen,cx-r,cy-r,2*r,2*r,-90+360f*used/total+gap/2,sweep-gap);
     used+=part;
    }
   }
   bool small=r<48;
   float size=small?18:t.Value.Length>5?23:28;
   int room=r*2-Math.Max(8,r/4);
   using(var face=UiFont("Segoe UI",size,FontStyle.Bold)){
    int actual=Dip(TextRenderer.MeasureText(t.Value,face,Size.Empty,TextFormatFlags.NoPadding).Width);
    if(actual>room)size=Math.Max(10,size*room/actual);
   }
   using(var face=UiFont("Segoe UI",size,FontStyle.Bold))
    Txt(g,t.Value,face,ink,cx-r,cy-(small?17:28),r*2,34,true);
   if(!small)Txt(g,t.Caption,mini,blue,cx-r+3,cy+6,r*2-6,21,true);
  }
  protected override void OnPaint(PaintEventArgs e){
   if(Dip(Width)<660)return;
   var g=Canvas(e.Graphics);int w=CardWidth;
   using(var title=UiFont("Segoe UI Semibold",17))
   for(int i=0;i<Cards.Length;i++){
    var t=Cards[i];int x=i*(w+Gap),left=LegendLeft(w);
    Shadow(g,x,0,w,215-Trim,18);Box(g,Color.White,x,0,w,215-Trim,18);
    Box(g,Color.FromArgb(30,t.First),x+18,16,34,34,10);
    Txt(g,t.Icon,symbol,t.First,x+18,16,34,34,true);
    Txt(g,t.Title,title,ink,x+63,14,w-72,36);
    Ring(g,t,x,w);
    Box(g,pale,x+left,127-Trim/2,w-left-12,1,0);
    if(i!=1)for(int j=0;j<2;j++)
     Legend(g,j==0?t.First:t.Second,t.Labels[j],t.Number(j),x+left,104-Trim/2+47*j,w-left-8,false);
    if(!String.IsNullOrEmpty(t.Note)){
     bool compact=w<370||Trim>0||t.Note.Length>24;
     Txt(g,t.Note,mini,blue,x+(compact?4:left),compact?183-Trim:167,w-(compact?8:left+6),26,compact);
    }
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
  int pendingServers=tiles.Count-up-down;
  int samples=stats==null?0:stats.Samples,ok=stats==null?0:stats.Online;
  string note=samples==0?"Нет проверок":"Проверок за сеанс: "+samples;
  if(stops>0)note="Проверок: "+samples+"  ·  Завершали работу: "+stops;
  overview.Cards=new[]{
   new SummaryStrip.Tile{Title="Серверы",Value=tiles.Count==0?"—":up+" из "+tiles.Count,Caption="доступны",
    Icon="\uE968",First=Color.FromArgb(13,180,169),Second=coral,Parts=new[]{up,down,pendingServers},
    Labels=new[]{"Доступны","Недоступны"},Note=tiles.Count==0?"Нет серверов":pendingServers>0?"Проверка: "+pendingServers:""},
   new SummaryStrip.Tile{Title="Устройства AD",Value=catalogReady?(pcs+dc).ToString():"—",Caption="устройств",
    Icon="\uE7F4",First=SummaryStrip.PcColor,Second=SummaryStrip.DcColor,Parts=new[]{pcs,dc},Missing=!catalogReady,
    Labels=new[]{"Компьютеры","Контроллеры"},Note=catalogReady?"":active<0?"Выберите сервер":"Нет данных AD"},
   new SummaryStrip.Tile{Title="Сегодня · проверки",Value=stats==null?"—":stats.Average,Caption="успешных",
    Icon="\uE9D9",First=Color.FromArgb(61,184,116),Second=Color.FromArgb(224,229,240),Parts=new[]{ok,samples-ok},
    Labels=new[]{"Успешно","Без связи"},Note=note}
  };
  overview.Counts=counts.Select(n=>catalogReady?n.ToString():"—").ToArray();
  overview.RefreshLinks(catalogReady&&homeTable!=null&&ShowTab(Grant.Home));
  overview.Invalidate();
 }
}
