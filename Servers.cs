using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
partial class Desk {
 Sheet serverPage;
 Panel serverList;
 Sheet fullEditor;
 int editIndex=-1;
 void SetupServers(){
  serverPage=new Sheet("Настройки"){Tag=5,BackColor=paper};
  serverList=new Panel{Dock=DockStyle.Fill,BackColor=paper,AutoScroll=true};
  new ScrollSkin(serverList);
  serverPage.Controls.Add(serverList);
  tabs.Add(serverPage);
  resetEditor=ShowServerList;
  renders[5]=ShowServerList;
  ShowServerList();
  if(active<0&&EditSettings)tabs.SelectedTab=serverPage;
 }
 void ShowServerList(){
  if(fullEditor!=null){fullEditor.Dispose();fullEditor=null;}
  editIndex=-1;
  serverList.Visible=true;
  serverList.AutoScrollPosition=Point.Empty;
  serverList.SuspendLayout();
  while(serverList.Controls.Count>0)serverList.Controls[0].Dispose();
  serverList.Controls.Add(new Label{Text="НАСТРОЙКИ",Font=big,ForeColor=blue,Left=0,Top=26,AutoSize=true});
  var colors=new DialogCard{Left=4,Top=92,Width=680,Height=128,AccessibleName="Цветовая гамма"};
  colors.Controls.Add(new Label{Text="\uE790",Font=symbol,ForeColor=blue,Left=25,Top=15,Width=32,Height=32,TextAlign=ContentAlignment.MiddleCenter});
  colors.Controls.Add(new Label{Text="Цветовая гамма",Font=big,ForeColor=ink,Left=66,Top=15,AutoSize=true});
  var selection=new Label{Text=paletteLabels[scheme%6],Font=normal,ForeColor=muted,Left=365,Top=15,Width=285,Height=32,TextAlign=ContentAlignment.MiddleRight};
  colors.Controls.Add(selection);
  for(int j=0;j<6;j++){
   int index=j;
   var swatch=new PaletteChoice(index);
   swatch.Click+=delegate{ChooseScheme((night?6:0)+index);selection.Text=paletteLabels[scheme%6];};
   colors.Controls.Add(swatch);
  }
  serverList.Controls.Add(colors);
  AddZoomCard();
  AddNetworkCard(266,"\uE968","Маршрутизация","Маршрут через шлюз к одному компьютеру или подсети на 30 минут.","Настроить маршрут",brand,RouteDialog);
  AddNetworkCard(440,"\uE774","Временный IP-адрес","Второй IPv4 на этом компьютере на 15, 30 или 60 минут без смены шлюза.","Настроить IP-адрес",brand,TemporaryIpDialog);
  var group=new ProfileListCard(servers.Count);
  serverList.Controls.Add(group);
  if(EditSettings){
   var add=Btn("+   Добавить сервер",198,delegate{OpenEditor(servers.Count);});
   add.SetBounds(452,17,198,36);
   add.Enabled=servers.Count<Limit;add.BackColor=mint;group.Controls.Add(add);
  }
  for(int i=0;i<servers.Count;i++){
   int index=i;
   var row=new ServerLine(servers[i].Name);
   row.SetBounds(30,67+i*54,620,54);
   if(EditSettings){
    var pencil=(SoftButton)Btn("",35,delegate{OpenEditor(index);});
    var bin=(SoftButton)Btn("",35,async delegate{await DeleteServer(index);});
    pencil.AccessibleName="Изменить сервер";bin.AccessibleName="Удалить сервер";
    pencil.Glyph="\uE70F";bin.Glyph="\uE74D";pencil.BackColor=aqua;bin.BackColor=coral;
    pencil.SetBounds(538,10,35,35);bin.SetBounds(585,10,35,35);
    row.Controls.AddRange(new Control[]{pencil,bin});
   }
   group.Controls.Add(row);
  }
  var empty=new Label{Text="Серверы ещё не добавлены",Font=normal,ForeColor=ink,AutoSize=true,Left=30,Top=80,Visible=servers.Count==0};
  group.Controls.Add(empty);
  foreach(Control child in serverList.Controls)LayoutScale(child);
  var find=new FindBox{Left=Px(189),Top=Px(25)};
  serverList.Controls.Add(find);
  var lines=group.Controls.OfType<ServerLine>().ToArray();
  var cards=serverList.Controls.OfType<SettingsCard>().Where(c=>c!=group).OrderBy(c=>c.Top).ToArray();
  bool arranging=false;
  EventHandler arrange=delegate{
   if(arranging||group.IsDisposed||find.IsDisposed)return;
   arranging=true;
   serverList.SuspendLayout();
   try{
   int columns=serverList.ClientSize.Width>=Px(1384)?2:1;
   var offset=serverList.AutoScrollPosition;
   string query=find.Input.Text.Trim();
   bool paletteVisible=colors.AccessibleName.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0;
   colors.Visible=paletteVisible;
   colors.Width=Px(columns==2?1376:680);
   Func<int,Point> slot=i=>new Point(offset.X+Px(4+696*(i%columns)),offset.Y+Px((paletteVisible?236:92)+174*(i/columns)));
   int position=0,n=0;
   foreach(var card in cards){
    bool show=card.AccessibleName.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0;
    card.Visible=show;
    if(show)card.Location=slot(position++);
   }
   group.Location=slot(position);
   bool all=group.AccessibleName.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0;
   for(int i=0;i<lines.Length;i++){
    bool match=all||ServerMatches(servers[i],query);
    lines[i].Visible=match;if(match)lines[i].Top=Px(67+54*n++);
   }
   group.Visible=all||n>0||position==0&&!paletteVisible;
   group.Height=Px(ProfileListCard.CardHeight(n));
   empty.Text=query.Length==0?"Серверы ещё не добавлены":"Серверы не найдены";
   empty.Visible=n==0;
   }finally{serverList.ResumeLayout();arranging=false;}
  };
  find.Input.TextChanged+=delegate{serverList.AutoScrollPosition=Point.Empty;arrange(null,EventArgs.Empty);};
  serverList.ClientSizeChanged+=arrange;
  group.Disposed+=delegate{serverList.ClientSizeChanged-=arrange;};
  arrange(null,EventArgs.Empty);
  serverList.ResumeLayout();
 }
 class PaletteChoice:Button{
  readonly int index;
  public PaletteChoice(int i){
   index=i;AccessibleName=paletteLabels[i];DoubleBuffered=true;FlatStyle=FlatStyle.Flat;
   SetBounds(25+i*105,56,102,54);Cursor=Cursors.Default;BackColor=tile;
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);g.Clear(tile);
   bool selected=index==scheme%6;
   var color=Shade(palette[index]);
   if(selected||Focused&&ShowFocusCues){
    Box(g,selected?ink:muted,1,1,100,52,14);Box(g,tile,3,3,96,48,12);
   }
   Box(g,color,6,6,90,42,10);
   if(selected)Txt(g,"\uE73E",symbol,Contrast(color),6,6,90,42,true);
  }
 }
 class SettingsCard:DialogCard{
  public SettingsCard(int top,string glyph,string title,string hint){
   SetBounds(4,top,680,158);AccessibleName=title;
   Controls.Add(new Label{Text=glyph,Font=symbol,ForeColor=blue,Left=25,Top=15,Width=32,Height=32,TextAlign=ContentAlignment.MiddleCenter});
   Controls.Add(new Label{Text=title,Font=big,ForeColor=blue,Left=66,Top=15,AutoSize=true});
   if(hint!=null)Controls.Add(new Label{Text=hint,Font=normal,ForeColor=ink,Left=30,Top=55,Width=620,Height=42});
  }
 }
 class ProfileListCard:SettingsCard{
  public static int CardHeight(int count){return Math.Max(158,82+count*54);}
  public ProfileListCard(int count):base(614,"\uE968","Серверы    "+count+" из "+Limit,null){Height=CardHeight(count);}
 }
 class ZoomCard:SettingsCard{
  public ZoomCard():base(92,"\uE71E","Масштаб интерфейса","Размер текста, значков и окон DomainDesk."){}
 }
 class NetworkCard:SettingsCard{
  public NetworkCard(int top,string glyph,string title,string hint):base(top,glyph,title,hint){}
 }
 void AddNetworkCard(int top,string glyph,string title,string hint,string action,Color color,Action show){
  var card=new NetworkCard(top,glyph,title,hint);
  var open=Btn(action,240,delegate{show();});
  open.AccessibleName=title;open.BackColor=color;
  open.SetBounds(30,99,240,36);
  card.Controls.Add(open);
  serverList.Controls.Add(card);
 }
 static string ZoomCaption(int value){
  return value==0?"Авто ("+(autoDensity*100).ToString("0.#")+" %)":value+" %";
 }
 void AddZoomCard(){
  var card=new ZoomCard();
  int selected=zoomPercent;
  var pick=Btn(ZoomCaption(selected)+"  ▾",163,delegate{});
  pick.AccessibleName="Масштаб интерфейса";pick.BackColor=brand;
  var apply=Btn("Применить",131,delegate{
   if(selected==zoomPercent||!tabs.Enabled)return;
   try{
    Microsoft.Win32.Registry.SetValue(profileKey,"InterfacePercent",selected,Microsoft.Win32.RegistryValueKind.DWord);
   }catch(Exception ex){Failure("Масштаб не сохранён",ex.Message);return;}
   zoomMaximized=WindowState==FormWindowState.Maximized;
   zoomBounds=zoomMaximized?RestoreBounds:Bounds;
   requestedZoom=selected;
   Close();
  });
  apply.BackColor=aqua;apply.Enabled=false;
  pick.Click+=delegate{
   var menu=new DeskMenu{Font=normal,ForeColor=ink,ShowImageMargin=false,ShowCheckMargin=true};
   var area=Screen.FromControl(this).WorkingArea.Size;
   foreach(int option in new[]{0}.Concat(zoomSteps.Where(n=>ValidZoom(n,area)>0))){
    int value=option;
    var item=new ToolStripMenuItem(ZoomCaption(value)){Checked=value==selected,AutoSize=false,Size=new Size(pick.Width,Px(30))};
    item.Click+=delegate{selected=value;pick.Text=ZoomCaption(value)+"  ▾";apply.Enabled=selected!=zoomPercent;};
    menu.Items.Add(item);
   }
   menu.Closed+=delegate{if(!pick.IsDisposed)pick.BeginInvoke(new Action(menu.Dispose));};
   menu.Show(pick,new Point(0,pick.Height));
  };
  pick.SetBounds(30,99,240,36);apply.SetBounds(286,99,164,36);
  card.Controls.AddRange(new Control[]{pick,apply});
  serverList.Controls.Add(card);
 }
 class ServerLine:Panel{
  string title;
  public ServerLine(string name){title=name;AccessibleName=name;DoubleBuffered=true;ResizeRedraw=true;BackColor=tile;}
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);g.Clear(tile);
   Box(g,pale,0,0,Width,1,0);
   Txt(g,title,strong,ink,0,0,Width-100,Height);
  }
 }
 async Task DeleteServer(int i){
  Require(Grant.Settings);
  if(i<0||i>=servers.Count||!EditSettings)return;
  if(!ShowCommandNotice(this,NoticeKind.Force,"Удалить сервер?",servers[i].Name+" • Профиль будет удалён из DomainDesk.","Удалить"))return;
  var next=new List<Server>(servers);next.RemoveAt(i);
  int selected=i==active?Math.Min(i,next.Count-1):active-(i<active?1:0);
  try{Commit(next,selected);await ChangedServer();}
  catch(Exception ex){Failure("Ошибка удаления профиля",ex.Message);}
 }
 void RenameServer(int index,string name){
  Require(Grant.Settings);
  if(index<0||index>=servers.Count||String.IsNullOrWhiteSpace(name)||name.Trim().Length>48)throw new ArgumentException("Проверьте название сервера.");
  if(servers.Where((s,i)=>i!=index).Any(s=>String.Equals(s.Name,name.Trim(),StringComparison.OrdinalIgnoreCase)))throw new ArgumentException("Выберите уникальное название сервера.");
  var next=new List<Server>(servers);
  next[index]=next[index].Renamed(name);
  string oldEndpoint=endpoint;
  Commit(next,active);
  endpoint=oldEndpoint;
  UpdateHeader();ShowServerList();
  status.Text="Название сохранено • "+next[index].Name;

 }
 void OpenEditor(int position){
  Require(Grant.Settings);
  if(!EditSettings||position<0||position>servers.Count||position>=Limit)return;
  editIndex=position;
  bool fresh=position==servers.Count;
  var item=fresh?new Server{Title="",Domain=domain,Address="",Login=user,Dns=workstationDns}:servers[position];
  serverList.Visible=false;
  var form=fullEditor=new Sheet("Сервер"){BackColor=paper,AutoScroll=true};
  serverPage.Controls.Add(form);form.BringToFront();
  var back=Btn("‹   К списку",138,delegate{ShowServerList();});back.SetBounds(0,25,138,36);
  var title=new Label{Text=fresh?"НОВЫЙ СЕРВЕР":"ИЗМЕНЕНИЕ СЕРВЕРА",Font=big,ForeColor=blue,AutoSize=true,Left=164,Top=27};
  var card=new ServerCard{Data=fresh?null:item,Live=!fresh&&position==active};
  var fields=new ServerForm();
  form.Controls.AddRange(new Control[]{back,title,card,fields});
  string[] values={item.Title??item.Name,item.Domain,item.Address,item.Login,"",item.Dns};
  string[] labels={"Название сервера *","Домен Active Directory","Контроллер · IP или DNS-имя","Доменная учётная запись","Пароль доменной учётной записи","Резервный DNS · IPv4"};
  string[] glyphs={"\uE968","\uE774","\uE839","\uE77B","\uE72E","\uE701"};
  var inputs=new TextBox[6];
  var boxes=new EntryField[6];
  var captions=new Label[6];
  int[] order={0,1,2,5,3,4};
  for(int k=0;k<order.Length;k++){
   int j=order[k];
   captions[j]=new Label{BackColor=tile,Font=strong,ForeColor=ink,Text=labels[j],TextAlign=ContentAlignment.MiddleLeft};
   boxes[j]=new EntryField(glyphs[j],j==4){BackColor=tile,TabIndex=k};
   inputs[j]=boxes[j].Value;inputs[j].Text=values[j];inputs[j].AccessibleName=labels[j];
   fields.Controls.Add(captions[j]);fields.Controls.Add(boxes[j]);
  }
  TextBox alias=inputs[0],d=inputs[1],dc=inputs[2],u=inputs[3],p=inputs[4],ns=inputs[5];
  alias.MaxLength=48;
  var mode=new Tick{TabIndex=6,BackColor=tile,Font=normal,Text="Просмотр без запроса согласия (по политике Windows)",Checked=item.Silent,AutoSize=true};
  var save=Btn("Проверить и сохранить",232,delegate{});save.TabIndex=7;save.BackColor=aqua;
  var message=new Label{Font=normal,BackColor=tile,ForeColor=blue,Text=fresh?"* Укажите название, которое будет видно в списке серверов.":"Для смены названия пароль не нужен. Для изменения подключения введите доменный пароль."};
  Func<bool> renameOnly=()=>!fresh&&p.TextLength==0&&d.Text.Trim()==(item.Domain??"")&&dc.Text.Trim()==(item.Address??"")&&u.Text.Trim()==(item.Login??"")&&ns.Text.Trim()==(item.Dns??"")&&mode.Checked==item.Silent;
  Action refreshCaption=delegate{save.Text=renameOnly()?"Сохранить название":"Проверить и сохранить";};
  foreach(var input in inputs)input.TextChanged+=delegate{refreshCaption();};
  mode.CheckedChanged+=delegate{refreshCaption();};refreshCaption();
  var test=Btn("Проверить сеть",177,async delegate{
   Require(Grant.Settings);
   string name=d.Text.Trim().TrimEnd('.'),address=dc.Text.Trim().TrimEnd('.');
   if(!Host(name)||(address!=""&&!Host(address))){message.Text="Проверьте адреса.";return;}
   tabs.Enabled=false;message.Text="Проверка TCP 389…";
   try{var server=await Task.Run(()=>Probe(name,address));message.Text="Доступен TCP 389 на "+server+". Авторизация не проверялась.";}
   catch(Exception ex){message.Text=ex.Message;Failure("Ошибка проверки сети",ex.Message);}
   finally{tabs.Enabled=true;}
  });
  test.TabIndex=8;test.BackColor=lav;
  fields.Controls.AddRange(new Control[]{mode,save,test,message});
  LayoutScale(back);LayoutScale(title);
  Action size=delegate{
   int width=Math.Max(Px(775),form.ClientSize.Width-Px(4)),left=Math.Min(Px(375),(int)(width*.333));
   int margin=left+Px(22),panelWidth=width-margin;
   int cols=panelWidth>=Px(638)?2:1;
   int gap=Px(20),cell=(panelWidth-Px(54)-(cols-1)*gap)/cols;
   int step=Px(cols==2?89:71),top=Px(62)+step*(6/cols);
   int height=Math.Max(Px(533),top+Px(191));
   var pos=form.AutoScrollPosition;
   card.SetBounds(pos.X,pos.Y+Px(86),left,height);
   fields.SetBounds(pos.X+margin,pos.Y+Px(86),panelWidth,height);
   fields.SuspendLayout();
   for(int k=0;k<order.Length;k++){
    int j=order[k],x=Px(24)+(k%cols)*(cell+gap),y=Px(60)+(k/cols)*step;
    captions[j].SetBounds(x+Px(2),y,cell-Px(2),Px(22));
    boxes[j].SetBounds(x,y+Px(25),cell,Px(39));
    var input=inputs[j];
    input.SetBounds(Px(39),(boxes[j].Height-input.PreferredHeight)/2,cell-Px(52),input.PreferredHeight);
   }
   mode.Location=new Point(Px(25),top+Px(5));
   save.SetBounds(Px(24),top+Px(48),Px(232),Px(40));
   test.SetBounds(Px(270),top+Px(48),Px(177),Px(40));
   message.SetBounds(Px(26),top+Px(104),panelWidth-Px(56),height-top-Px(118));
   fields.ResumeLayout();
  };
  form.SizeChanged+=delegate{size();};size();alias.Focus();
  save.Click+=async delegate{
   Require(Grant.Settings);
   if(String.IsNullOrWhiteSpace(alias.Text)){message.Text="Введите название сервера.";alias.Focus();return;}
   if(servers.Where((s,i)=>i!=editIndex).Any(s=>String.Equals(s.Name,alias.Text.Trim(),StringComparison.OrdinalIgnoreCase))){message.Text="Выберите уникальное название сервера.";return;}
   if(renameOnly()){
    try{string renamed=alias.Text.Trim();RenameServer(editIndex,renamed);Record("Название сервера",renamed);}catch(Exception ex){if(!message.IsDisposed)message.Text=ex.Message;else Failure("Ошибка настроек",ex.Message);}
    return;
   }
   string newD=d.Text.Trim().TrimEnd('.'),newC=dc.Text.Trim().TrimEnd('.'),newU=u.Text.Trim();
   if(!Host(newD)||(newC!=""&&!Host(newC))||!System.Text.RegularExpressions.Regex.IsMatch(newU,@"^(?:[^\s\\@]+\\[^\s\\@]+|[^\s\\@]+@[^\s\\@]+)$")||p.TextLength==0){
    message.Text="Проверьте имя сервера, полное имя учётной записи и пароль.";return;
   }
   System.Net.IPAddress nsAddress;
   if(ns.Text.Trim()!=""&&(!System.Net.IPAddress.TryParse(ns.Text.Trim(),out nsAddress)||nsAddress.AddressFamily!=System.Net.Sockets.AddressFamily.InterNetwork)){
    message.Text="Проверьте IPv4-адрес резервного DNS.";return;
   }
   int index=editIndex;
   if(index<0||index>=Limit)return;
   string key=newC==""?newD:newC;
   if(servers.Where((s,i)=>i!=index).Any(s=>String.Equals(s.Address==""?s.Domain:s.Address,key,StringComparison.OrdinalIgnoreCase))){
    message.Text="Этот контроллер уже есть в списке.";return;
   }
   var candidate=new Server{Title=alias.Text.Trim(),Domain=newD,Address=newC,Login=newU,Password=p.Text,Dns=ns.Text.Trim(),Silent=mode.Checked};
   var old=Server.Current();string ep=endpoint;
   tabs.Enabled=false;message.Text="Проверка подключения…";
   try{
    candidate.Apply();
    try{await Task.Run(()=>Check());}finally{old.Apply();endpoint=ep;}
    var next=new List<Server>(servers);
    if(index==servers.Count)next.Add(candidate);else next[index]=candidate;
    Commit(next,index);
   }catch(Exception ex){
    message.Text="Настройки не сохранены. "+ex.Message;Failure("Ошибка настройки",candidate.Label+" • "+ex.Message);return;
   }finally{tabs.Enabled=true;}
   ShowServerList();
   await ChangedServer();
   Record("Настройка домена",localName+" • "+candidate.Label+" • "+user);
  };
}
}
