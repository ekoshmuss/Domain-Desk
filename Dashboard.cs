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
 static readonly string[] userFilters={"Все","Активные","Отключённые","Заблокированные"};
 Sheet directoryPage;
 FilterBar directoryFilters;
 Table directoryTable;
 bool peopleReady;
 void RefreshUserMetrics(){
  if(overview==null||overview.IsDisposed||overview.UserLinks==null)return;
  int[] counts=null;
  if(peopleReady&&ShowTab(Grant.DirectoryTab)){
   counts=new int[]{people.Count,0,0,0};
   foreach(var row in people){
    var state=UserState(row);
    if(state!=DirectoryState.Unknown)counts[(int)state]++;
   }
  }
  overview.SetUsers(counts);
 }
 void OpenUserMetric(int mode){
  if(!tabs.Enabled||!peopleReady||directoryPage==null||!ShowTab(Grant.DirectoryTab))return;
  directoryFilters.Mode=mode;directoryTable.Start=0;
  directoryFilters.Find.ShowInput(false);directoryFilters.Invalidate();
  tabs.SelectedTab=directoryPage;directoryTable.Focus();
 }
 void OpenMetric(Metric metric){
  if(!tabs.Enabled||!catalogReady||homeTable==null||!ShowTab(Grant.Home))return;
  managementFilters.Mode=metric==Metric.PC?1:metric==Metric.Controller?2:0;
  homeTable.NetworkFilter=(int)metric<2?"":networkNames[(int)metric-2];
  homeTable.ResetOrder();homeTable.Start=0;
  managementFilters.Search.Clear();managementFilters.Invalidate();
  tabs.SelectedTab=managementPage;homeTable.Focus();
 }
 class MetricButton:Button{
  public bool Primary,Hot,UserMetric;
  public Color Accent;
  public string Extra="",Glyph="",Percent="";
  public MetricButton(){
   DoubleBuffered=true;BackColor=tile;FlatStyle=FlatStyle.Flat;
   FlatAppearance.BorderSize=0;UseMnemonic=false;TabStop=true;
  }
  protected override void OnMouseEnter(EventArgs e){Hot=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){Hot=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);g.Clear(tile);
   bool highlight=Enabled&&(Hot||Focused);
   if(UserMetric){
    if(highlight)Box(g,paper,0,0,Width,Height,10);
    Box(g,Accent,6,10,8,8,4);
    Txt(g,Extra,mini,ink,19,0,Width-20,27);
    Txt(g,Text,big,ink,18,23,Width-42,Height-23);
    if(Enabled)Txt(g,"\uE76C",smallIcon,blue,Width-23,23,19,Height-23,true);
    return;
   }
   if(!Accent.IsEmpty){
    g.Clear(paper);
    Box(g,highlight?pale:tile,0,0,Width,Height,14);
    Txt(g,Glyph,smallIcon,Accent,8,6,21,28,true);
    Txt(g,Extra,Width<155?mini:strong,ink,31,5,Width-34,30);
    Txt(g,Text,big,ink,13,33,Width-35,34);
    if(Width>=134)Txt(g,Percent,mini,muted,Width-77,33,51,34,true);
    if(Enabled)Txt(g,"\uE76C",smallIcon,blue,Width-27,33,20,34,true);
    return;
   }
   if(highlight)Box(g,paper,0,0,Width,Height,9);
   SummaryStrip.Legend(g,Primary?SummaryStrip.PcColor:SummaryStrip.DcColor,Extra,Text,0,Height/2,Width,Enabled);
  }
 }
 class SummaryStrip:Control{
  public readonly MetricButton[] Links=new MetricButton[7];
  public MetricButton[] UserLinks;
  int[] userCounts;
  int UserTop{get{return 320-Trim;}}
  int UserHeading{get{return Math.Min(255,Math.Max(186,Dip(Width)/5));}}
  public void AttachUsers(Action<int> open){
   UserLinks=new MetricButton[4];
   Color[] colors={blue,success,coral,amber};
   for(int i=0;i<4;i++){
    int mode=i;
    var b=UserLinks[i]=new MetricButton{UserMetric=true,TabIndex=7+i,Accent=colors[i],Extra=i==0?"Всего":userFilters[i]};
    b.Click+=delegate{open(mode);};Controls.Add(b);
   }
   SetUsers(null);FitHeight();
  }
  public void SetUsers(int[] counts){
   userCounts=counts;
   for(int i=0;i<UserLinks.Length;i++){
    var b=UserLinks[i];b.Text=counts==null?"—":counts[i].ToString();
    b.AccessibleName="Пользователи AD · "+b.Extra+"   "+b.Text;
    b.Enabled=counts!=null;b.Cursor=b.Enabled?Cursors.Hand:Cursors.Default;
   }
   Invalidate();
  }
  int Trim{get{return Parent!=null&&Dip(Parent.ClientSize.Height)<572?48:0;}}
  public void FitHeight(){Height=Px(UserTop+(UserLinks==null?0:88));Arrange();Invalidate();}
  int Gap{get{return Dip(Width)<900?8:14;}}
  int CardWidth{get{return (Dip(Width)-2*Gap-5)/3;}}
  public void Attach(Action<Metric> open){
   for(int i=0;i<Links.Length;i++){
    var metric=(Metric)i;
    var b=Links[i]=new MetricButton{Primary=i==0,TabIndex=i};
    if(i>=2){
     b.Accent=new[]{success,amber,warning,blue,muted}[i-2];
     b.Glyph=new[]{"\uE701","\uE823","\uE8CD","\uE774","\uE9CE"}[i-2];
    }
    b.Click+=delegate{open(metric);};Controls.Add(b);
   }
   Arrange();
  }
  void Arrange(){
   if(Links[6]==null)return;
   int w=CardWidth,left=LegendLeft(w);
   for(int i=0;i<2;i++)Links[i].SetBounds(Px(w+Gap+left),Px(172-Trim/2+i*47),Px(Math.Max(1,w-left-8)),Px(40));
   int cell=(Dip(Width)-4*Gap-5)/5;
   for(int i=2;i<7;i++)Links[i].SetBounds(Px((i-2)*(cell+Gap)),0,Px(cell),Px(74));
   if(UserLinks!=null){
    int available=Math.Max(1,Dip(Width)-UserHeading-13);
    int[] edges={0,19,42,68,100};
    for(int i=0;i<4;i++){
     int x=UserHeading+available*edges[i]/100;
     UserLinks[i].SetBounds(Px(x+4),Px(UserTop+7),Px(Math.Max(1,UserHeading+available*edges[i+1]/100-x-7)),Px(60));
    }
   }
  }
  protected override void OnResize(EventArgs e){base.OnResize(e);Arrange();}
  public void RefreshLinks(bool allowed){
   var devices=Cards[1];
   for(int i=0;i<Links.Length;i++){
    var b=Links[i];b.Extra=i<2?devices.Labels[i]:networkNames[i-2];
    if(i>=2&&!devices.Missing&&devices.Parts.Sum()>0)b.Percent=(100d*int.Parse(Counts[i-2])/devices.Parts.Sum()).ToString("0.#")+"%";else b.Percent="";
    b.Text=i<2?devices.Number(i):Counts[i-2];b.AccessibleName=b.Extra+"   "+b.Text;
    b.Enabled=allowed;b.Cursor=allowed?Cursors.Hand:Cursors.Default;
   }
  }
  public static Color PcColor{get{return blue;}} public static Color DcColor{get{return amber;}}
  static Color neutral{get{return pale;}}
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
   int space=LegendLeft(w),r=Math.Min(55-Trim/3,(space-24)*2/5),cx=x+space/2,cy=212-Trim/2;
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
   if(UserLinks!=null){
    int y=UserTop,width=Dip(Width)-5;
    Shadow(g,0,y,width,74,16);Box(g,tile,0,y,width,74,16);
    int total=userCounts==null?0:userCounts[0],unknown=total;
    using(var pen=new Pen(neutral,6)){
     g.DrawEllipse(pen,17,y+17,40,40);
     float angle=-90;
     for(int i=1;i<4&&total>0;i++){
      unknown-=userCounts[i];
      float sweep=360f*userCounts[i]/total;
      if(sweep<=0)continue;
      pen.Color=UserLinks[i].Accent;
      g.DrawArc(pen,17,y+17,40,40,angle,sweep);
      angle+=sweep;
     }
    }
    Txt(g,"\uE716",symbol,blue,20,y+20,34,34,true);
    string note=userCounts==null?"Нет данных":unknown>0?"Нет данных: "+unknown:"";
    Txt(g,"Пользователи AD",UserHeading<200?mini:strong,ink,65,y+(note!=""?11:22),UserHeading-66,30);
    if(note!="")Txt(g,note,mini,blue,65,y+37,UserHeading-66,24);
    foreach(var b in UserLinks)Box(g,pale,Dip(b.Left)-4,y+14,1,46,0);
   }
   using(var title=UiFont("Segoe UI Semibold",17))
   for(int i=0;i<Cards.Length;i++){
    var t=Cards[i];int x=i*(w+Gap),left=LegendLeft(w);
    Shadow(g,x,88,w,215-Trim,18);Box(g,tile,x,88,w,215-Trim,18);
    Box(g,Color.FromArgb(30,t.First),x+18,104,34,34,10);
    Txt(g,t.Icon,symbol,t.First,x+18,104,34,34,true);
    Txt(g,t.Title,title,ink,x+63,102,w-72,36);
    Ring(g,t,x,w);
    Box(g,pale,x+left,215-Trim/2,w-left-12,1,0);
    if(i!=1)for(int j=0;j<2;j++)
     Legend(g,j==0?t.First:t.Second,t.Labels[j],t.Number(j),x+left,192-Trim/2+47*j,w-left-8,false);
    if(!String.IsNullOrEmpty(t.Note)){
     bool compact=w<370||Trim>0||t.Note.Length>24;
     Txt(g,t.Note,mini,blue,x+(compact?4:left),compact?273-Trim:255,w-(compact?8:left+6),26,compact);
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
    Icon="\uE968",First=blue,Second=coral,Parts=new[]{up,down,pendingServers},
    Labels=new[]{"Доступны","Недоступны"},Note=tiles.Count==0?"Нет серверов":pendingServers>0?"Проверка: "+pendingServers:""},
   new SummaryStrip.Tile{Title="Устройства AD",Value=catalogReady?(pcs+dc).ToString():"—",Caption="устройств",
    Icon="\uE7F4",First=SummaryStrip.PcColor,Second=SummaryStrip.DcColor,Parts=new[]{pcs,dc},Missing=!catalogReady,
    Labels=new[]{"Компьютеры","Контроллеры"},Note=catalogReady?"":active<0?"Выберите сервер":"Нет данных AD"},
   new SummaryStrip.Tile{Title="Сегодня · проверки",Value=stats==null?"—":stats.Average,Caption="успешных",
    Icon="\uE9D9",First=amber,Second=pale,Parts=new[]{ok,samples-ok},
    Labels=new[]{"Успешно","Без связи"},Note=note}
  };
  overview.Counts=counts.Select(n=>catalogReady?n.ToString():"—").ToArray();
  overview.RefreshLinks(catalogReady&&homeTable!=null&&ShowTab(Grant.Home));
  overview.Invalidate();
 }
}
