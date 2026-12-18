using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.DirectoryServices;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Threading.Tasks;
partial class Desk {
 static void StorePrivate(string path,byte[] data,byte[] entropy){
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  StoreToken(path,ProtectedData.Protect(data,entropy,DataProtectionScope.CurrentUser));
 }
 static byte[] LoadPrivate(string path,byte[] entropy){
  return ProtectedData.Unprotect(File.ReadAllBytes(path),entropy,DataProtectionScope.CurrentUser);
 }
 static void CacheBundle(byte[] token,byte[] packet){
  CheckBundle(token,packet);
  StorePrivate(ActivationFile,token.Concat(packet).ToArray(),Entropy("Client/v1"));
 }
 static byte[] CachedKey(){
  try{
   if(!File.Exists(ActivationFile))return null;
   var cache=LoadPrivate(ActivationFile,Entropy("Client/v1"));
   var key=cache.Take(48).ToArray();CheckBundle(key,cache.Skip(48).ToArray());return key;
  }catch(CryptographicException){}catch(IOException){}catch(InvalidDataException){}
  return null;
 }
 class ActivationWindow:Popup{
  TextBox token;
  Label[] marks=new Label[4];
  Label report;
  Button start;
  bool running;
  int stage;
  readonly string[] steps={"Формат ключа","Подключение к GitHub","Проверка конфигурации","Сохранение на компьютере"};
  public byte[] Code,Packet;
  public ActivationWindow(byte[] saved):base("Domain Desktop Client","\uE8D7",586,462){
   ShowInTaskbar=true;StartPosition=FormStartPosition.CenterScreen;
   token=Field("Ключ активации от администратора","\uE72E",24,76,538,true);
   token.MaxLength=128;
   if(saved!=null)token.Text=TokenText(saved);
   var card=new DialogCard{Left=24,Top=163,Width=538,Height=161};Controls.Add(card);
   for(int i=0;i<4;i++){
    marks[i]=new Label{Left=15,Top=10+i*36,Width=34,Height=32,Font=symbol,TextAlign=ContentAlignment.MiddleCenter};
    card.Controls.Add(marks[i]);
    card.Controls.Add(new Label{Left=60,Top=10+i*36,Width=450,Height=32,Text=steps[i],Font=normal,TextAlign=ContentAlignment.MiddleLeft});
   }
   report=Caption("",25,333,536,55,normal,ink);
   start=Btn("Проверить ключ",216,async delegate{await Verify();});
   Actions(start);Finish();PaintSteps(-1,false);
   Shown+=async delegate{token.Focus();token.SelectAll();if(saved!=null)await Verify();};
   FormClosing+=(s,e)=>{if(running)e.Cancel=true;};
  }
  void PaintSteps(int index,bool error){
   stage=index;
   for(int i=0;i<4;i++){
    marks[i].ForeColor=i<index?Color.SeaGreen:i==index?(error?Color.Firebrick:blue):lav;
    marks[i].Text=i<index?"\uE73E":i==index?(error?"\uE711":"\uE895"):"\uECCA";
   }
  }
  async Task Verify(){
   if(running)return;
   running=true;start.Enabled=false;token.ReadOnly=true;report.Text="";
   using(var timer=new Timer{Interval=160}){
    int frame=0;
    timer.Tick+=delegate{if(stage>=0&&stage<4)marks[stage].Text=((char)(0xE052+frame++%60)).ToString();};
    timer.Start();
    try{
     PaintSteps(0,false);var key=ReadToken(token.Text);
     PaintSteps(1,false);var data=await Task.Run(()=>DownloadBundle(key));
     PaintSteps(2,false);await Task.Run(()=>CheckBundle(key,data));
     PaintSteps(3,false);await Task.Run(()=>CacheBundle(key,data));
     PaintSteps(4,false);Code=key;Packet=data;
     report.ForeColor=Color.SeaGreen;report.Text="Конфигурация сохранена. Введите логин и пароль.";
     await Task.Delay(600);running=false;DialogResult=DialogResult.OK;
    }catch(Exception ex){
     timer.Stop();PaintSteps(stage,true);report.ForeColor=Color.Firebrick;
     report.Text=ex is FormatException?"Проверьте ключ активации.":ex.Message;
    }finally{running=false;start.Enabled=true;token.ReadOnly=false;token.SelectAll();}
   }
  }
 }
 class ClientWindow:Popup{
  public ClientWindow(byte[] token,byte[] packet):base("Domain Desktop Client","\uE77B",474,377){
   ShowInTaskbar=true;StartPosition=FormStartPosition.CenterScreen;
   var name=Field("Логин приложения","\uE77B",26,76,422);
   var password=Field("Пароль приложения","\uE72E",26,157,422,true);
   var message=Caption("Используйте данные, выданные администратором.",28,230,418,46,mini,ink);
   bool running=false;
   FormClosing+=(s,e)=>{if(running)e.Cancel=true;};
   var change=new LinkLabel{Text="Ввести другой ключ",Left=27,Top=278,Font=normal,LinkColor=blue,AutoSize=true};
   change.LinkClicked+=delegate{DialogResult=DialogResult.Retry;};Controls.Add(change);
   var enter=Btn("Войти",190,async delegate{
    var login=name.Text.Trim();var pwd=password.Text;
    if(login.Length==0||pwd.Length==0){message.Text="Введите логин и пароль.";return;}
    running=true;Enabled=false;message.Text="Проверяем данные…";
    try{
     await Task.Run(()=>OpenProfile(token,packet,login,pwd));
     Record("Вход",localName+" • Client");running=false;DialogResult=DialogResult.OK;
    }catch(Exception ex){
     message.ForeColor=Color.Firebrick;message.Text=ex is CryptographicException?"Неверный логин или пароль.":ex.Message;
     password.Clear();
    }finally{running=false;Enabled=true;}
   });
   enter.BackColor=aqua;Actions(enter);Finish();Shown+=delegate{name.Focus();};
  }
 }
 static bool ClientLogin(){
  var saved=CachedKey();
  while(true){
   using(var activate=new ActivationWindow(saved)){
    if(activate.ShowDialog()!=DialogResult.OK)return false;
    using(var login=new ClientWindow(activate.Code,activate.Packet)){
     var result=login.ShowDialog();if(result!=DialogResult.Retry)return result==DialogResult.OK;
    }
   }
   saved=null;
  }
 }

 static string IssuedFile(Operator op){return config+".issued-"+BitConverter.ToString(op.Salt).Replace("-","");}
 static void CheckIssued(Operator op){
  if(!op.Admin&&File.Exists(IssuedFile(op)))throw new InvalidOperationException("Сначала отзовите ключ пользователя в разделе «Настройки → Ключи Client».");
 }
 static byte[] ClientPayload(Operator op,IList<Server> profiles,int index,string delegatedLogin,string delegatedPassword,byte[] proof){
  if(op.Admin||profiles.Count<1||profiles.Count>Limit||index<0||index>=profiles.Count||proof.Length!=32)throw new InvalidDataException();
  using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
   w.Write("DDC1");w.Write(op.Name);w.Write((int)op.Rights);w.Write(delegatedLogin);w.Write(delegatedPassword);w.Write(proof);
   w.Write(profiles.Count);w.Write(index);
   foreach(var profile in profiles){
    w.Write(profile.Name);w.Write(profile.Domain);w.Write(profile.Address??"");w.Write(profile.Dns??"");w.Write(profile.Silent);
   }
   return stream.ToArray();
  }
 }
 class ClientProfile{
  public Operator Identity;
  public List<Server> Profiles=new List<Server>();
  public int Index;
  public string DomainLogin,DomainPassword;
  public byte[] Proof;
 }
 static ClientProfile ParseClient(byte[] data,string name){
  using(var r=new BinaryReader(new MemoryStream(data))){
   if(r.ReadString()!="DDC1")throw new InvalidDataException("Обновите Client.");
   var op=new Operator{Name=r.ReadString(),Rights=(Grant)r.ReadInt32()};
   if(!String.Equals(name,op.Name,StringComparison.OrdinalIgnoreCase)||op.Admin||(op.Rights&~Grant.All)!=0)throw new CryptographicException();
   var profile=new ClientProfile{Identity=op,DomainLogin=r.ReadString(),DomainPassword=r.ReadString(),Proof=r.ReadBytes(32)};
   int count=r.ReadInt32();profile.Index=r.ReadInt32();
   if(count<1||count>Limit||profile.Index<0||profile.Index>=count)throw new InvalidDataException();
   for(int i=0;i<count;i++){
    var item=new Server{Title=r.ReadString(),Domain=r.ReadString(),Address=r.ReadString(),Dns=r.ReadString(),Silent=r.ReadBoolean(),Login=profile.DomainLogin,Password=profile.DomainPassword};
    if(!Host(item.Domain)||(item.Address!=""&&!Host(item.Address)))throw new InvalidDataException();
    profile.Profiles.Add(item);
   }
   if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException();
   return profile;
  }
 }
 static ClientProfile linked;
 static void SaveClientSelection(){
  if(linked==null)throw new InvalidOperationException("Проверьте профиль Client.");
  using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
   w.Write(active);w.Write(servers.Count);
   foreach(var item in servers){w.Write(item.Name);item.Write(w);}
   StorePrivate(ActivationFile+".selection",stream.ToArray(),linked.Proof);
  }
 }
 static void OpenProfile(byte[] token,byte[] packet,string login,string password){
  var profile=ParseClient(DecryptBundle(token,packet,password),login);
  if(File.Exists(ActivationFile+".selection")){
   try{
    using(var r=new BinaryReader(new MemoryStream(LoadPrivate(ActivationFile+".selection",profile.Proof)))){
     int index=r.ReadInt32(),count=r.ReadInt32();
     if(count<0||count>Limit||index>=count||index<(count==0?-1:0))throw new InvalidDataException();
     if((profile.Identity.Rights&Grant.Settings)!=0){
      var list=new List<Server>();
      for(int i=0;i<count;i++){string title=r.ReadString();var item=Server.Read(r);item.Title=title;list.Add(item);}
      profile.Profiles=list;profile.Index=index;
     }else if(index>=0&&index<profile.Profiles.Count)profile.Index=index;
    }
   }catch(CryptographicException){}catch(IOException){}catch(InvalidDataException){}
  }
  if(BuildInfo.Client){
   string local=Path.Combine(folder,PublicName(token));
   log=local+".events.tsv";stars=local+".favorites.txt";
  }
  linked=profile;current=profile.Identity;accounts=new List<Operator>{current};localName=current.Name;
  servers=profile.Profiles;active=profile.Index;if(active>=0)servers[active].Apply();
  savedImage=null;sessionKey=RandomBytes(32);
 }
#if !CLIENT
 static void ValidateDelegation(Server selected,string login,string password){
  if(String.IsNullOrEmpty(password)||login.Split('@').Length!=2||!login.EndsWith("@"+selected.Domain,StringComparison.OrdinalIgnoreCase)||
   login.Any(c=>Char.IsControl(c)||Char.IsWhiteSpace(c)||"\\()*".Contains(c)))throw new ArgumentException("Введите отдельную учётную запись в формате имя@домен и её пароль.");
  string server=Probe(selected.Domain,selected.Address);
  var flags=AuthenticationTypes.Secure|AuthenticationTypes.Signing|AuthenticationTypes.Sealing|AuthenticationTypes.ServerBind;
  using(var root=new DirectoryEntry("LDAP://"+server+"/RootDSE",login,password,flags)){
   string context=Convert.ToString(root.Properties["defaultNamingContext"].Value);
   if(!String.Equals(context,"DC="+selected.Domain.Replace(".",",DC="),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Контроллер обслуживает другой домен.");
   using(var entry=new DirectoryEntry("LDAP://"+server+"/"+context,login,password,flags))
   using(var search=new DirectorySearcher(entry)){
    search.Filter="(&(objectCategory=person)(objectClass=user)(userPrincipalName="+login+"))";
    search.PropertiesToLoad.AddRange(personFields);search.ClientTimeout=TimeSpan.FromSeconds(15);
    var hit=search.FindOne();
    if(hit==null)throw new InvalidOperationException("Проверьте UPN пользователя и права чтения каталога.");
    var row=personFields.Select(field=>Read(hit,field)).ToArray();
    row[4]=new Guid((byte[])hit.Properties["objectGUID"][0]).ToString("N");
    foreach(var profile in servers){
     if(String.Equals(profile.Login,login,StringComparison.OrdinalIgnoreCase)||profile.Password==password||
        (DirectoryFlags(row,profile.Login)&2)!=0)
      throw new InvalidOperationException("Используйте отдельную активную учётную запись с делегированными правами и собственным паролем.");
    }
   }
  }
 }
 static Button Selector(Popup f,string caption,int x,int width,string[] names,int initial,Action<int> changed){
  f.Caption(caption,x,71,width,22,strong,ink);
  var pick=Btn(names[initial]+"  ▾",width,delegate{});
  pick.SetBounds(x,97,width,38);f.Controls.Add(pick);int selected=initial;
  pick.Click+=delegate{
   var menu=new DeskMenu();
   for(int i=0;i<names.Length;i++){
    int n=i;
    var option=new ToolStripMenuItem(names[i].Replace("&","&&")){Checked=selected==i};
    option.Click+=delegate{selected=n;pick.Text=names[n]+"  ▾";changed(n);};
    menu.Items.Add(option);
   }
   menu.Closed+=delegate{if(!f.IsDisposed)f.BeginInvoke(new Action(menu.Dispose));};menu.Show(pick,new Point(0,pick.Height));
  };
  return pick;
 }
 void ManageAccess(){
  Require(Grant.Admin);
  var users=accounts.Where(a=>!a.Admin).ToArray();
  if(users.Length==0){ShowCommandNotice(this,NoticeKind.Info,"Добавьте пользователя","Создайте пользователя приложения и назначьте ему права.");return;}
  using(var f=IssueDialog(users))f.ShowDialog(this);
 }
 Popup IssueDialog(Operator[] users){
  var f=new Popup("Ключи Domain Desktop Client","\uE8D7",630,538);
  int who=0,which=Math.Max(0,active);
  var pass=f.Field("Пароль пользователя приложения","\uE72E",24,151,582,true);
  var login=f.Field("Делегированный логин AD · имя@домен","\uE77B",24,231,582);
  var pwd=f.Field("Пароль делегированной записи AD","\uE72E",24,311,582,true);
  var hint=f.Caption("",25,384,580,76,normal,ink);
  bool busy=false;
  f.FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
  var revoke=Btn("Отозвать ключ",157,delegate{});
  revoke.SetBounds(176,477,157,39);revoke.BackColor=Color.FromArgb(189,51,74);f.Controls.Add(revoke);
  var generate=Btn("Сгенерировать токен",248,delegate{});
  Action refresh=delegate{
   pass.Clear();pwd.Clear();login.Clear();hint.ForeColor=ink;
   revoke.Enabled=File.Exists(IssuedFile(users[who]));
   generate.Enabled=servers.Count>0;
   hint.Text=servers.Count==0?"Сначала добавьте сервер.":(revoke.Enabled?"Повторная выдача заменит действующий ключ. ":"")+
    "Включены серверы домена "+servers[which].Domain+". Укажите личную запись пользователя с минимальными правами.";
  };
  Selector(f,"Пользователь приложения",24,280,users.Select(a=>a.Name).ToArray(),0,n=>{who=n;refresh();});
  Selector(f,"Основной сервер",320,286,servers.Count==0?new[]{"Нет серверов"}:servers.Select(a=>a.Name).ToArray(),which,n=>{which=n;refresh();}).Enabled=servers.Count>0;
  Func<bool,Task> publish=async remove=>{
   if(busy)return;
   var op=users[who];var token=NewToken(op.Name);
   if((remove||revoke.Enabled)&&!ShowCommandNotice(f,NoticeKind.Force,remove?"Отозвать ключ?":"Заменить ключ?",op.Name+" • Старый ключ перестанет работать при следующей проверке. Для прекращения доступа в AD отключите делегированную запись.",remove?"Отозвать":"Заменить"))return;
   if(!remove&&!ShowCommandNotice(f,NoticeKind.Confirm,"Опубликовать конфигурацию?",
    op.Name+" • "+servers[which].Domain+"\r\nЗашифрованный файл с данными делегированной записи останется в истории публичной ветки GitHub. Владелец ключа и пароля приложения сможет использовать эту запись. Убедитесь, что ей назначены только необходимые права.","Опубликовать"))return;
   var name=login.Text.Trim();var domainPassword=pwd.Text;var appPassword=pass.Text;
   try{
    Require(Grant.Admin);
    busy=true;f.Enabled=false;f.UseWaitCursor=true;hint.ForeColor=blue;
    byte[] packet=null;
    if(!remove){
     if(domainPassword.Length>0&&domainPassword==appPassword)throw new ArgumentException("Пароли приложения и AD должны различаться.");
     hint.Text="Проверка пользователя и доступа к домену…";
     var selected=servers[which];
     var group=servers.Where(s=>String.Equals(s.Domain,selected.Domain,StringComparison.OrdinalIgnoreCase)).ToList();
     packet=await Task.Run(()=>{
      var derived=IssuanceKey(op,appPassword);
      ValidateDelegation(selected,name,domainPassword);
      var plain=ClientPayload(op,group,group.IndexOf(selected),name,domainPassword,RandomBytes(32));
      try{return EncryptBundle(token,op.Salt,derived,plain);}
      finally{Array.Clear(plain,0,plain.Length);Array.Clear(derived,0,derived.Length);}
     });
     StorePrivate(IssuedFile(op),token.Take(16).ToArray(),sessionKey);
    }
    hint.Text=remove?"Отзываем ключ в GitHub…":"Публикуем зашифрованную конфигурацию в GitHub…";
    await Task.Run(()=>PublishBundle(token,packet));
    if(remove)File.Delete(IssuedFile(op));
    busy=false;f.Enabled=true;f.UseWaitCursor=false;
    refresh();hint.Text=remove?"Ключ отозван.":"Конфигурация опубликована. Новый ключ готов.";
    if(!remove)ShowGenerated(f,TokenText(token));
    Record(remove?"Отзыв ключа Client":"Выдача ключа Client",op.Name);
   }catch(Exception ex){
    revoke.Enabled=File.Exists(IssuedFile(op));hint.Text=ex is System.Runtime.InteropServices.COMException?"Проверьте учётную запись AD, пароль и права доступа.":ex.Message;hint.ForeColor=Color.Firebrick;
   }finally{busy=false;f.Enabled=true;f.UseWaitCursor=false;}
  };
  generate.Click+=async delegate{await publish(false);};revoke.Click+=async delegate{await publish(true);};
  generate.BackColor=aqua;f.Actions(generate);f.Finish();refresh();return f;
 }
 static byte[] IssuanceKey(Operator op,string password){
  if(op.Admin||String.IsNullOrEmpty(password))throw new ArgumentException("Введите пароль пользователя приложения.");
  try{
   var derived=Key(password,op.Salt);
   var verified=ProtectedData.Unprotect(op.Wrapped,derived,DataProtectionScope.CurrentUser);
   if(!SameBytes(verified,sessionKey))throw new CryptographicException();
   Array.Clear(verified,0,verified.Length);
   return derived;
  }catch(CryptographicException){throw new ArgumentException("Неверный пароль пользователя приложения.");}
 }
 void ShowGenerated(Form owner,string value){
  using(var dialog=new Popup("Ключ активации Client","\uE8D7",624,306)){
   var field=dialog.Field("Ключ пользователя","\uE72E",24,75,576);
   field.Text=value;field.ReadOnly=true;
   dialog.Caption("Передайте ключ лично пользователю. Пароль приложения сообщите отдельно. Сохраните ключ до закрытия этого окна.",26,156,570,68,normal,ink);
   var copy=Btn("Скопировать ключ",204,delegate{
    try{Clipboard.SetText(value);field.SelectAll();field.Focus();dialog.Text="Ключ скопирован";dialog.Invalidate();}
    catch(Exception){field.SelectAll();field.Focus();}
   });
   dialog.Actions(copy);((Button)dialog.CancelButton).Text="Закрыть";dialog.Finish();dialog.ShowDialog(owner);
  }
 }
#endif
}
