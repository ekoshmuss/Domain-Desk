using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Security.Principal;
using System.Threading.Tasks;
partial class Desk {
 Deck tabs=new Deck{Dock=DockStyle.Fill};
 List<string[]> machines=new List<string[]>(),people=new List<string[]>();
 HashSet<string> fav=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 InfoStrip status=new InfoStrip();
 Action[] renders=Enumerable.Repeat<Action>(delegate{},9).ToArray();
 void RenderCurrent(){if(tabs.SelectedTab!=null&&tabs.SelectedTab.Tag is int)renders[(int)tabs.SelectedTab.Tag]();}
 bool signOut;
 int requestedZoom=-1;
 Rectangle zoomBounds;
 bool zoomMaximized;
 Desk(bool preview=false,Desk previous=null){
  Font=normal;Text="DomainDesk "+BuildInfo.Version;StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(Px(1320),Px(780));MinimumSize=new Size(Math.Min(Px(956),Screen.PrimaryScreen.WorkingArea.Width),Math.Min(Px(600),Screen.PrimaryScreen.WorkingArea.Height));
  Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  Shell();SetupThemeAnimation();
  HandleCreated+=delegate{ThemeTitle();};
  FormClosed+=delegate{StopScan();if(toast!=null&&!toast.IsDisposed)toast.Close();};
  if(ShowTab(Grant.Favorites)&&File.Exists(stars))fav.UnionWith(File.ReadAllLines(stars));
  if(ShowTab(Grant.Monitor))OpenDashboard(preview);
  if(ShowTab(Grant.Favorites))Page("Избранное",3);
  if(ShowTab(Grant.Home))Page("Управление",0);
  if(ShowTab(Grant.Commands))Page("Команды",7);
  if(ShowTab(Grant.DirectoryTab))Page("Пользователи AD",1);
  if(ShowTab(Grant.Operators))AccountsPage();
  resetEditor=delegate{};
  if(ShowTab(Grant.ConfigTab))SetupServers();
  if(ShowTab(Grant.Events))Page("Журнал",2);
  UpdateHeader();Health(null);
  if(previous!=null){
   foreach(var pair in previous.daily)daily[pair.Key]=pair.Value;
   machines=previous.machines;people=previous.people;catalogReady=previous.catalogReady;peopleReady=previous.peopleReady;
   loginScanPending=previous.loginScanPending;
   stateCache=previous.stateCache;sleepEvents=previous.sleepEvents;
   status.Set(previous.status.Text,previous.status.Error);Health(previous.online);
   compact=previous.compact;expanded=previous.expanded;
   StartPosition=FormStartPosition.Manual;
   var rect=previous.zoomBounds;var area=Screen.FromRectangle(rect).WorkingArea;
   rect.Width=Math.Min(area.Width,Math.Max(rect.Width,MinimumSize.Width));
   rect.Height=Math.Min(area.Height,Math.Max(rect.Height,MinimumSize.Height));
   rect.X=Math.Max(area.Left,Math.Min(rect.X,area.Right-rect.Width));
   rect.Y=Math.Max(area.Top,Math.Min(rect.Y,area.Bottom-rect.Height));
   Bounds=rect;SizeRail();
   if(previous.zoomMaximized)WindowState=FormWindowState.Maximized;
   tabs.SelectedTab=serverPage;
  }
  if(previous!=null)announcedVersion=previous.announcedVersion;
  FinishLayout(preview);
 }
 void FinishLayout(bool preview){
  if(ShowTab(Grant.About))AboutPage(preview);
  tabs.SelectedIndexChanged+=delegate{
   if(scanning&&tabs.SelectedTab!=monitoring)status.Text="Показаны последние полученные данные.";
   StopScan();RenderCurrent();
  };
  if(tabs.TabCount==0){
   tabs.Visible=false;
   tabs.Parent.Controls.Add(new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,Text="Нет доступных вкладок. Обратитесь к администратору."});
   return;
  }
  RenderCurrent();

  if(!preview)Shown+=async delegate{if(!catalogReady)await RefreshAD();else RenderCurrent();};
 }
 async Task RefreshAD(bool manual=false){
  StopScan();loginNetwork=false;
  peopleReady=false;RefreshUserMetrics();
  if(String.IsNullOrEmpty(domain)){status.Text=EditSettings?"Домен не настроен. Откройте «Настройки».":"Домен не настроен. Обратитесь к администратору.";if(EditSettings)tabs.SelectedTab=tabs.TabPages.Find(t=>(int)t.Tag==5);return;}
  generation++;catalogReady=false;sleepEvents.Clear();Health(null);tabs.Enabled=false;status.Text="Чтение Active Directory…";endpoint=null;
  try{
   bool computers=ShowTab(Grant.Monitor)||ShowTab(Grant.Home)||ShowTab(Grant.Favorites)||ShowTab(Grant.Commands);
   var m=await Task.Run(()=>{if(computers||ShowTab(Grant.DirectoryTab))Check();else endpoint=Probe(domain,controller);return computers?DirectoryRows(false):new List<string[]>();});
   if(!ShowTab(Grant.Monitor)&&!ShowTab(Grant.Home)&&!ShowTab(Grant.Commands))m=m.Where(row=>fav.Contains(row[1])).ToList();
   Health(true);machines=m;catalogReady=true;people.Clear();renders[0]();
   var retained=new HashSet<string>(m.Select(r=>r[1]),StringComparer.OrdinalIgnoreCase);
   foreach(var host in stateCache.Keys.Where(h=>!retained.Contains(h)).ToArray())stateCache.Remove(host);
   if(computers)sleepEvents=await Task.Run(()=>ReadPowerEvents());
   if(ShowTab(Grant.DirectoryTab)){people=await Task.Run(()=>DirectoryRows(true));peopleReady=true;}
   status.Text="Компьютеров    "+machines.Count+"      Пользователей    "+people.Count+"      •      "+(!ViewAvailable?"Просмотр недоступен":WithoutConsent?(WithConsent?"Два режима просмотра":"Просмотр без запроса"):"Просмотр с согласием");
  }catch(Exception e){Health(endpoint!=null);Failure("Ошибка Active Directory",servers[active].Label+" • "+e.Message);}
  finally{tabs.Enabled=true;if(!IsDisposed)RenderCurrent();}
  if(IsDisposed||!catalogReady)return;
  if(loginScanPending){await ScanOnLogin();return;}
  if(manual&&!IsDisposed&&machineLists.Any(t=>t.Parent==tabs.SelectedTab))
   await ScanMachines(tabs.SelectedTab,false);
 }
 void Page(string title,int index){
  bool devices=index==0||index==3||index==7;
  var page=new Sheet(title){BackColor=paper,Tag=index};
  var bar=new FilterBar(title,devices?new[]{"Все","ПК","Контроллеры"}:index==2?new[]{"Все","Входы","Ошибки"}:userFilters);
  var find=bar.Search;
  var columns=index==1?new[]{"Имя","Логин","Отдел","Почта"}:index==2?new[]{"Дата и время","Windows / логин","Событие","Подробности"}:new[]{"Имя","DNS-имя","IP-адрес","Сеть","Сеанс","Тип"};
  var list=new Table(columns,devices?new[]{16,22,14,12,20,16}:index==2?new[]{20,20,23,37}:new[]{29,21,21,29}){Devices=devices,DirectoryUsers=index==1};
  if(index==0){homeTable=list;managementPage=page;managementFilters=bar;}
  if(index==1){directoryTable=list;directoryPage=page;directoryFilters=bar;}
  Action render=delegate{
   IEnumerable<string[]> rows=machines;
   if(index==1)rows=people.Where(r=>MatchesUser(r,bar.Mode));
   if(index==2){
    rows=File.Exists(log)?File.ReadLines(log).Reverse().Select(l=>l.Split('\t')).Where(r=>r.Length>=4):new string[0][];
    if(bar.Mode>0)rows=rows.Where(r=>bar.Mode==1?r[2]=="Вход":r[2].StartsWith("Ошибка"));
   }
   if(index==3)rows=machines.Where(r=>fav.Contains(r[1]));
   if(devices&&bar.Mode>0)rows=rows.Where(r=>(r[5]=="Компьютер")==(bar.Mode==1));
   if(index==0||index==7){
    list.Collecting=(scanning||loginNetwork)&&list.NeedsStates&&machines.Any(r=>!stateCache.ContainsKey(r[1]));
    if(list.NetworkFilter!="")rows=rows.Where(r=>MatchNetwork(r[1],list.NetworkFilter));
    if(list.SortColumn==2)rows=OrderByIP(rows,list.SortDirection);
   }
   list.BeginUpdate();list.Items.Clear();
   foreach(var row in rows)if((index==1?row.Take(4):row).Any(x=>x.IndexOf(find.Text,StringComparison.CurrentCultureIgnoreCase)>=0)||(devices&&MatchesStatus(row[1],find.Text))){
    var item=new ListViewItem(index==1?row.Take(4).ToArray():row){Tag=row};if(devices)PaintRow(item,row);list.Items.Add(item);
   }
   int column=list.SortColumn;
   if(column>=0&&column!=2){
    var ordered=list.SortDirection>0
     ?list.Items.OrderBy(item=>item.SubItems[column].Text,StringComparer.CurrentCultureIgnoreCase)
     :list.Items.OrderByDescending(item=>item.SubItems[column].Text,StringComparer.CurrentCultureIgnoreCase);
    list.Items=ordered.ToList();
   }
   list.EndUpdate();
  };
  renders[index]=render;bar.Changed=delegate{list.Start=0;render();};find.TextChanged+=delegate{bar.Changed();};
  if(index==1&&Can(Grant.Admin))list.Open=async (r,p)=>await EditDirectoryUser((string[])list.Items[r].Tag);
  if(index==0||index==7)list.HeaderChanged=bar.Changed;
  Action<int> toggle=r=>{
   string host=list.Items[r].SubItems[1].Text;bool added=fav.Add(host);if(!added)fav.Remove(host);
   File.WriteAllLines(stars,fav);status.Text=host+(added?" добавлен в избранное":" удалён из избранного");if(index==3)render();else list.Invalidate();
  };
  if(index==3&&ShowTab(Grant.Favorites))bar.Add("\uE738","Удалить из избранного",mint,delegate{
   if(list.Selected<0){status.Text="Выберите компьютер в таблице";return;}toggle(list.Selected);
  });
  bar.Add("\uE72C","Обновить",lav,async delegate{if(index==2)render();else await RefreshAD(devices);});
  if(devices){
   if(index==0)machineLists.Insert(0,list);else machineLists.Add(list);list.Starred=host=>fav.Contains(host);
   if(index==7){
    list.Icons=new[]{"\uE756"};list.Allowed=(r,c)=>Can(Grant.Execute);
    list.ActionClick=(r,c)=>ShowActions(list.Items[r].SubItems[1].Text,true);
    list.Open=(r,p)=>ShowActions(list.Items[r].SubItems[1].Text,true);
   }else{
   list.Icons=ShowTab(Grant.Favorites)?new[]{"\uE7B3","\uE7F4","\uE735"}:new[]{"\uE7B3","\uE7F4"};
   list.Hints=new[]{"Просмотр","Управление RDP","Добавить в избранное или убрать"};
   list.Allowed=(r,c)=>c==0?ViewAvailable:c==1?Can(Grant.Control):ShowTab(Grant.Favorites);
   list.ActionClick=async (r,c)=>{if(c==2)toggle(r);else await Connect(list.Items[r].SubItems[1].Text,c==0);};
   list.Open=(r,point)=>ShowActions(list.Items[r].SubItems[1].Text,false);
   }
   syncButtons.Add(delegate{list.Invalidate();});
   if(index==0||(!ShowTab(Grant.Home)&&selector==null)){
    selector=Btn("Контроллер ▾",155,Choose);selector.BackColor=brand;bar.Picker=selector;bar.Controls.Add(selector);
   }
  }
  page.Controls.Add(list);page.Controls.Add(bar);tabs.Add(page);bar.Fit();
 }
 readonly List<Action> syncButtons=new List<Action>();
 static int SelectSession(int count,Func<int> choose){
  if(count<1)throw new InvalidOperationException("Активных сеансов нет.");
  return count==1?0:choose();
 }
 static string RdpArguments(string target,int? session,bool unattended){
  return "/v:"+target+" /f"+(session.HasValue?" /shadow:"+session.Value+(unattended?" /noConsentPrompt":""):" /prompt");
 }
 static string ShadowControlArguments(string target,int session){
  if(!Host(target)||session<=0)throw new ArgumentException("Неверный компьютер или сеанс.");
  return "/v:"+target+" /f /shadow:"+session+" /control /noConsentPrompt";
 }
 static Popup ControlModes(string host){
  var f=new Popup("Управление RDP","\uE7F4",536,272);
  var name=f.Caption(host,24,64,488,40,big,ink);
  name.TextAlign=System.Drawing.ContentAlignment.MiddleCenter;
  name.AutoEllipsis=true;
  var regular=Btn("Обычное управление",237,delegate{f.DialogResult=DialogResult.Yes;});
  regular.SetBounds(24,115,237,47);f.Controls.Add(regular);
  var shadow=Btn("Теневое управление",237,delegate{f.DialogResult=DialogResult.OK;});
  shadow.SetBounds(275,115,237,47);shadow.BackColor=aqua;f.Controls.Add(shadow);
  f.Caption("Вход по RDP. Локальный экран может заблокироваться.",28,170,229,78,normal,ink).TextAlign=System.Drawing.ContentAlignment.TopCenter;
  f.Caption("Управление текущим сеансом без запроса согласия, согласно политике Windows.",279,170,229,86,normal,ink).TextAlign=System.Drawing.ContentAlignment.TopCenter;
  f.Finish();return f;
 }
 async Task Connect(string host,bool view){
  if(view&&!ViewAvailable)throw new UnauthorizedAccessException("Этот режим просмотра недоступен.");
  Require(view?Grant.View:Grant.Control);
  if(!Host(host))throw new Exception("Некорректное DNS-имя.");
  bool shadow=false;
  if(!view){
   using(var picker=ControlModes(host)){
    var choice=picker.ShowDialog(this);
    if(choice!=DialogResult.Yes&&choice!=DialogResult.OK)return;
    shadow=choice==DialogResult.OK;
   }
  }
  tabs.Enabled=false;
  string target=host;
  bool unattended=view&&WithoutConsent;
  string mode=view?"Просмотр":shadow?"Теневое управление":"Обычное управление RDP";
  try{
   status.Text="Поиск адреса "+host+"…";
   target=await Task.Run(()=>ResolveTarget(host,workstationDns));
   string label=target==host?host:host+" ("+target+")";
   string args;string detail=user+" • "+label;
   if(view||shadow){
    if(shadow){Require(Grant.Control);status.Text="Запрос активных сеансов…";}
    var profile=servers[active];
    var snapshot=shadow?await Task.Run(()=>ProfileSessions(target,profile,false)):await ViewSessions(host,target,profile);
    if(IsDisposed)return;
    var sessions=snapshot.Active;
    if(sessions.Count>0){
     MachineInfo existing;
     MachineInfo previous;
     existing=new MachineInfo();
     if(stateCache.TryGetValue(host,out previous))existing.Address=previous.Address;
     else if(target!=host)existing.Address=target;
     existing.SetSession(snapshot);
     existing.Network="В сети";existing.Detail="Подтверждено при запросе сеансов Windows.";ApplyState(host,existing);
    }
    var options=sessions.ToArray();
    int index=SelectSession(options.Length,delegate{
     using(var f=new Popup("Выбор сеанса • "+label,"\uE7F4",476,341)){
      var choices=new ListBox{BackColor=tile,ForeColor=ink,Left=24,Top=74,Width=428,Height=149,IntegralHeight=false,BorderStyle=BorderStyle.None,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=Px(36)};
      new ScrollSkin(choices);
      choices.DrawItem+=(sender,draw)=>{
       if(draw.Index<0)return;
       bool on=(draw.State&DrawItemState.Selected)!=0;
       var saveGraphics=draw.Graphics.Save();var g=Canvas(draw.Graphics);var b=draw.Bounds;
       Box(g,on?brand:tile,0,Dip(b.Y),Dip(b.Width),Dip(b.Height),10);
       Txt(g,choices.Items[draw.Index].ToString(),strong,on?onBrand:ink,13,Dip(b.Y),Dip(b.Width)-26,Dip(b.Height));
       g.Restore(saveGraphics);
      };
      foreach(var pair in options)choices.Items.Add(pair.Key+"   /   "+pair.Value);
      choices.SelectedIndex=0;f.Controls.Add(choices);
      Tick consent=null;
      if(shadow)f.Caption("Без запроса согласия, согласно политике Windows.",24,232,428,32,normal,ink);
      else{
       consent=new Tick{Left=24,Top=236,Width=428,Height=26,Text="Без запроса согласия",Checked=unattended,Enabled=WithConsent&&WithoutConsent};
       f.Controls.Add(consent);
      }
      var bStart=Btn(shadow?"Начать управление":"Начать просмотр",200,delegate{f.DialogResult=DialogResult.OK;});
      f.Actions(bStart);f.Finish();if(f.ShowDialog(this)!=DialogResult.OK)return -1;
      if(consent!=null)unattended=consent.Checked;
      return choices.SelectedIndex;
     }
    });
    if(index<0){status.Text="Отменено";return;}
    if(unattended&&!WithoutConsent)throw new UnauthorizedAccessException();
    var selected=options[index];
    if(view)mode=unattended?"Без запроса":"С согласием";
    detail+=" • "+selected.Key+" / "+selected.Value;
    args=shadow?ShadowControlArguments(target,selected.Key):RdpArguments(target,selected.Key,unattended);
   }else{
    if(!ShowCommandNotice(this,NoticeKind.Confirm,"Подключиться по RDP?",label+"\r\nЛокальный экран может заблокироваться.","Подключиться"))return;
    args=RdpArguments(target,null,false);
   }
   Require(view?(Grant.View|(unattended?Grant.Unattended:Grant.Consent)):Grant.Control);
   Record("Запрос • "+mode,detail);Launch(args);
   status.Text=shadow?"Запущен клиент теневого управления.":view?"Просмотр запущен. При паузе дождитесь разблокировки экрана или завершения запроса UAC.":"Клиент запущен    "+label;
   Record("Запуск mstsc • "+mode,detail);
  }catch(Exception e){string reason=DescribeConnectionError(e,target);Failure("Ошибка • "+mode,host+" • "+reason);}
  finally{tabs.Enabled=true;}
 }
}
