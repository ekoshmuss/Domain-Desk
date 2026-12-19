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
 Timer poll=new Timer{Interval=30000};
 bool probing;
 int generation;
 bool? online;
 Form toast;
 void Health(bool? ok){
  online=ok;if(rail!=null)rail.Invalidate();
  indicator.ForeColor=ok==true?Color.FromArgb(15,125,70):ok==false?Color.Firebrick:Color.SlateGray;
  indicator.Text=ok==true?"Сервер доступен":ok==false?"Сервер недоступен":active<0?"Контроллер не выбран":"Проверка сервера…";
 }
 class Notice:Form {public Notice(){DoubleBuffered=true;}protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ClassStyle|=0x20000;return cp;}} protected override bool ShowWithoutActivation{get{return true;}}}
 void ErrorNotice(string title,string detail){
  if(IsDisposed||Disposing)return;
  if(toast!=null&&!toast.IsDisposed)toast.Close();
  var area=Screen.FromControl(this).WorkingArea;
  int width=Math.Min(Px(430),area.Width-Px(24));
  int height=Math.Min(Px(300),Math.Max(Px(125),Px(76)+TextRenderer.MeasureText(detail,Font,new Size(width-Px(40),Px(1000)),TextFormatFlags.WordBreak).Height));
  var note=new Notice{FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,TopMost=true,ShowInTaskbar=false,BackColor=ink,Font=Font};
  note.Bounds=new Rectangle(area.Right-width-14,area.Bottom-height-14,width,height);
  note.Controls.Add(new Panel{Dock=DockStyle.Left,Width=5,BackColor=coral});
  note.Controls.Add(new Label{Text=title,AutoEllipsis=true,ForeColor=Color.White,Font=new Font(Font,FontStyle.Bold),Left=Px(20),Top=Px(14),Width=width-Px(70),Height=Px(26)});
  var body=new Label{Text=detail,ForeColor=Color.WhiteSmoke,Left=Px(20),Top=Px(46),Width=width-Px(38),Height=height-Px(54),AutoEllipsis=true,UseMnemonic=false};
  note.Controls.Add(body);
  var close=Btn("×",32,delegate{note.Close();});close.SetBounds(width-Px(43),Px(10),Px(32),Px(32));close.AccessibleName="Закрыть";((SoftButton)close).Glyph="\uE711";close.BackColor=note.BackColor;note.Controls.Add(close);
  var timer=new Timer{Interval=10000};timer.Tick+=delegate{note.Close();};note.FormClosed+=delegate{timer.Dispose();};
  RoundWindow(note);toast=note;note.Show();timer.Start();
 }
 void Failure(string title,string detail){
  status.Set(title+"  •  "+detail,true);
  ErrorNotice(title,detail);
  try{Record(title,detail);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 async Task MonitorServer(){
  if(probing||!tabs.Enabled||active<0)return;
  int stamp=generation;string name=domain,address=controller;
  probing=true;
  try{
   await Task.Run(()=>Probe(name,address));
   if(!IsDisposed&&stamp==generation&&tabs.Enabled){
    if(online==false){
     status.Text="Связь восстановлена. Нажмите «Обновить» для загрузки каталога.";
     if(toast!=null&&!toast.IsDisposed)toast.Close();
    }
    Health(true);
   }
  }catch(Exception ex){
   if(!IsDisposed&&stamp==generation&&tabs.Enabled){
    if(online!=false)Failure("Сервер недоступен",servers[active].Label+" • "+ex.Message);
    Health(false);
   }
  }finally{probing=false;}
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
  machines.Clear();people.Clear();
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
