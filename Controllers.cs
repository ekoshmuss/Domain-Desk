using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
partial class Desk {
 const int Limit=5;
 class Server {
  public string Domain,Address,Login,Password,Dns;
  public bool Silent;
  public string Title;
  public string Name{get{return String.IsNullOrWhiteSpace(Title)?(String.IsNullOrEmpty(Address)?Domain:Address):Title;}}
  public string Label {get{return Name+"   ·   "+(String.IsNullOrEmpty(Address)?Domain+" (автопоиск)":Address);}}
  public override string ToString(){return Label;}
  public void Apply(){
   domain=Domain;controller=Address;user=Login;secret=Password;workstationDns=Dns;silent=Silent;endpoint=null;
  }
  public static Server Current(){
   return new Server{Domain=domain,Address=controller,Login=user,Password=secret,Dns=workstationDns,Silent=silent};
  }
  public Server Renamed(string name){
   var copy=(Server)MemberwiseClone();copy.Title=name.Trim();return copy;
  }
  public void Write(BinaryWriter w){
   w.Write(Domain);w.Write(Address);w.Write(Login);w.Write(Password);w.Write(Dns??"");w.Write(Silent);
  }
  public static Server Read(BinaryReader r){
   return new Server{Domain=r.ReadString(),Address=r.ReadString(),Login=r.ReadString(),Password=r.ReadString(),Dns=r.ReadString(),Silent=r.ReadBoolean()};
  }
 }
 static List<Server> servers=new List<Server>();
 static int active=-1;
 static void WriteServers(BinaryWriter w){
  if(servers.Count>Limit)throw new InvalidDataException();
  if(servers.Count==0){
   // A legacy single-server profile may not have an explicit list yet.
   if(!String.IsNullOrEmpty(domain)){w.Write(1);w.Write(0);w.Write(Server.Current().Name);}
   return;
  }
  w.Write(servers.Count);w.Write(active);
  for(int i=0;i<servers.Count;i++)if(i!=active)servers[i].Write(w);
  foreach(var item in servers)w.Write(item.Name);
 }
 static void ReadServers(BinaryReader r){
  servers.Clear();active=-1;
  if(String.IsNullOrEmpty(domain))return;
  int count=1;active=0;
  if(r.BaseStream.Position<r.BaseStream.Length){count=r.ReadInt32();active=r.ReadInt32();}
  if(count<1||count>Limit||active<0||active>=count)throw new InvalidDataException();
  for(int i=0;i<count;i++)servers.Add(i==active?Server.Current():Server.Read(r));
  if(r.BaseStream.Position<r.BaseStream.Length)foreach(var item in servers)item.Title=r.ReadString();
 }
 static void Commit(List<Server> next,int index){
  if(next!=servers)Require(Grant.Settings);
  else Require((Grant)0);
  if(next.Count>Limit)throw new Exception("Можно добавить не более пяти контроллеров.");
  var previous=servers;int old=active;var saved=Server.Current();string ep=endpoint;
  try{
   servers=next;active=index;
   if(index<0){domain=controller=user=secret=workstationDns="";silent=false;endpoint=null;}
   else servers[index].Apply();
   Save(false);
  }catch{servers=previous;active=old;saved.Apply();endpoint=ep;throw;}
 }
 InfoStrip indicator=new InfoStrip{Dock=DockStyle.Right,HealthBadge=true};
 Label heading;
 Button selector;
 Action resetEditor;
 int generation;
 bool? online;
 Form toast;
 void Health(bool? ok){
  online=ok;if(rail!=null)rail.Invalidate();
  indicator.ForeColor=ok==true?Color.FromArgb(15,125,70):ok==false?Color.Firebrick:Color.SlateGray;
  indicator.Text=ok==true?"Сервер доступен":ok==false?"Сервер недоступен":active<0?"Контроллер не выбран":"Проверка сервера…";
 }
 class Notice:Form {
  readonly Timer animation=new Timer();
  readonly System.Diagnostics.Stopwatch elapsed=new System.Diagnostics.Stopwatch();
  readonly bool error;
  readonly string heading,description;
  readonly Bitmap logo=Brand.Image(Px(28));
  readonly Font titleFace=UiFont("Segoe UI",17,FontStyle.Bold);
  readonly int duration;
  int restingTop;
  double remaining=1;
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ClassStyle|=0x20000;return cp;}}
  public Notice(Rectangle area,bool isError,string title,string details,Action open){
   error=isError;heading=title;description=(details??"").Replace("\r"," ").Replace("\n"," ");
   duration=error?10000:20000;
   AutoScaleMode=AutoScaleMode.None;Text="DomainDesk";FormBorderStyle=FormBorderStyle.None;
   StartPosition=FormStartPosition.Manual;TopMost=true;ShowInTaskbar=false;Font=normal;
   BackColor=Color.White;DoubleBuffered=true;Cursor=Cursors.Hand;
   int width=Math.Min(Px(448),area.Width-28),height=Px(146);
   restingTop=area.Bottom-height-14;
   Bounds=new Rectangle(area.Right-width-14,restingTop,width,height);
   AccessibleName=heading+" • "+description;
   var link=new Label{Text=error?"Подробнее   →":"Проверить обновление   →",Font=strong,ForeColor=blue,
    TextAlign=ContentAlignment.MiddleLeft,Bounds=new Rectangle(Px(72),Px(104),Math.Min(Px(230),width-Px(95)),Px(29))};
   EventHandler click=delegate{if(!IsDisposed){Close();open();}};
   Click+=click;link.Click+=click;Controls.Add(link);
   var close=(SoftButton)Btn("",28,delegate{Close();});
   close.SetBounds(width-Px(38),Px(6),Px(28),Px(28));close.Glyph="\uE711";
   close.AccessibleName="Закрыть";close.BackColor=lav;close.Surface=blue;Controls.Add(close);
   CancelButton=close;
   RoundWindow(this,17);
   animation.Tick+=delegate{Advance(elapsed.ElapsedMilliseconds);};
   Disposed+=delegate{animation.Dispose();logo.Dispose();titleFace.Dispose();};
  }
  public void Present(){
   restingTop=Top;
   Advance(0);Show();elapsed.Start();animation.Start();
  }
  void Advance(long ms){
   if(ms>=duration){animation.Stop();Close();return;}
   remaining=1-(double)ms/duration;
   double t=SystemInformation.IsMenuAnimationEnabled?Math.Min(1,Math.Min(ms,duration-ms)/210.0):1;
   double visible=t*t*(3-2*t);
   Top=restingTop+(int)Math.Round(Px(12)*(1-visible));
   Opacity=Math.Max(.01,visible);
   animation.Interval=ms<230||duration-ms<310?15:60;
   Invalidate(new Rectangle(Width-Px(137),Px(113),Px(121),Px(10)));
  }
  public Rectangle RestingBounds{get{return new Rectangle(Left,restingTop,Width,Height);}}
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int w=Dip(Width);
   Box(g,blue,0,0,w+1,41,0);g.DrawImage(logo,14,7,27,27);
   Txt(g,"DomainDesk",strong,Color.White,50,0,w-105,41);
   Box(g,error?Color.FromArgb(255,235,238):Color.FromArgb(223,249,246),16,57,42,42,14);
   var deep=error?Color.FromArgb(189,51,71):Color.FromArgb(0,126,123);
   using(var pen=new Pen(deep,2)){
    pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
    if(error){
     g.DrawEllipse(pen,26,67,22,22);g.DrawLine(pen,37,72,37,79);Box(g,deep,36,82,3,3,1);
    }else{
     g.DrawLine(pen,37,67,37,82);g.DrawLine(pen,31,76,37,82);
     g.DrawLine(pen,43,76,37,82);g.DrawLine(pen,28,87,46,87);
    }
   }
   Txt(g,heading,titleFace,ink,72,48,w-88,30);
   Txt(g,description,normal,Color.FromArgb(101,94,129),72,76,w-90,25);
   int length=Math.Min(112,w-328);
   if(length>0){
    Box(g,pale,w-length-20,116,length,3,1);
    Box(g,error?coral:aqua,w-length-20,116,(int)Math.Round(length*remaining),3,1);
   }
  }
 }
 void ErrorNotice(string title,string detail){
  if(IsDisposed||Disposing)return;
  if(toast!=null&&!toast.IsDisposed)toast.Close();
  var area=Screen.FromControl(this).WorkingArea;
  if(updateNotice!=null&&!updateNotice.IsDisposed&&area.IntersectsWith(updateNotice.RestingBounds))
   area.Height=updateNotice.RestingBounds.Top-area.Top-Px(10);
  var note=new Notice(area,true,title,detail,delegate{
   if(IsDisposed||Disposing)return;
   if(IsIconic(Handle))ShowWindow(Handle,9);
   Activate();
   using(var dialog=new Popup("Подробности ошибки","\uE7BA",500,335)){
    var box=new RichTextBox{Left=22,Top=74,Width=456,Height=178,Font=normal,BackColor=Color.White,
     ForeColor=ink,ReadOnly=true,DetectUrls=false,BorderStyle=BorderStyle.None,Text=title+"\r\n\r\n"+detail};
    dialog.Controls.Add(box);
    var done=Btn("Закрыть",150,delegate{dialog.Close();});done.SetBounds(328,273,150,39);
    dialog.Controls.Add(done);dialog.Finish();dialog.ShowDialog(this);
   }
  });
  toast=note;note.Present();
 }
 void Failure(string title,string detail){
  status.Set(title+"  •  "+detail,true);
  ErrorNotice(title,detail);
  try{Record(title,detail);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void UpdateHeader(){
  rail.Invalidate();heading.Text="DomainDesk     /     "+localName+(active<0?"":"      ·      "+servers[active].Label);
  if(dashboardPicker!=null)dashboardPicker.Text=active<0?"Контроллер ▾":servers[active].Name+"  ▾";
  if(selector==null)return;
  selector.Text=active<0?"Контроллер ▾":servers[active].Name+"  ▾";
  selector.AutoEllipsis=true;
 }
 async Task ChangedServer(){
  generation++;Health(null);UpdateHeader();resetEditor();
  if(toast!=null&&!toast.IsDisposed)toast.Close();
  machines.Clear();people.Clear();stateCache.Clear();catalogReady=false;
  foreach(var update in syncButtons)update();
  foreach(int i in new[]{0,1,3,7})renders[i]();
  if(active>=0&&tabs.SelectedTab==serverPage)tabs.SelectedIndex=0;
  await RefreshAD();
 }
 void Choose(object sender,EventArgs e){
  var menu=new DeskMenu{MinimumSize=new Size(Math.Max(Px(238),((Control)sender).Width),0)};
  for(int i=0;i<servers.Count;i++){
   int index=i;
   var item=new ToolStripMenuItem(servers[i].Name.Replace("&","&&")){Checked=i==active};
   item.Click+=async delegate{
    if(active==index)return;
    try{Commit(servers,index);await ChangedServer();}
    catch(Exception ex){Failure("Ошибка переключения",ex.Message);}
   };
   menu.Items.Add(item);
  }
  if(ShowTab(Grant.ConfigTab)){
   if(servers.Count>0)menu.Items.Add(new ToolStripSeparator());
   menu.Items.Add("Настройки контроллеров",null,delegate{tabs.SelectedTab=tabs.TabPages.Find(t=>(int)t.Tag==5);});
  }
  if(menu.Items.Count==0)menu.Items.Add("Нет контроллеров").Enabled=false;
  menu.Closed+=delegate{BeginInvoke(new Action(menu.Dispose));};
  var anchor=(Control)sender;menu.Show(anchor,new Point(0,anchor.Height));
 }
}
