using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

partial class Desk {
 [Flags] enum Grant { Control=1, View=2, Consent=4, Unattended=8, Settings=16, Admin=32, Home=64, DirectoryTab=128, Events=256, Favorites=512, Operators=1024, ConfigTab=2048, CustomTabs=4096, Monitor=8192, Commands=16384, About=32768, Execute=65536, All=131071 }
 class Operator {
  public string Name;
  public byte Appearance;
  public string AcceptedTerms="";
  public Grant Rights;
  public byte[] Salt,Wrapped;
  public bool Admin {get{return (Rights&Grant.Admin)!=0;}}
 }
 static List<Operator> accounts=new List<Operator>();
 static Operator current;
 static byte[] savedImage;
 static readonly byte[] magic=Encoding.ASCII.GetBytes("DDESK06!");
 static byte[] RandomBytes(int size){
  byte[] bytes=new byte[size];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);return bytes;
 }
 static bool Can(Grant need){return current!=null&&(current.Admin||(current.Rights&need)==need);}
 static Grant VisibleFor(Grant rights){
  if((rights&Grant.Admin)!=0)return Grant.All;
  if((rights&Grant.CustomTabs)!=0)return rights;
  return rights|Grant.Home|Grant.DirectoryTab|Grant.Events|Grant.Favorites|((rights&Grant.Settings)!=0?Grant.ConfigTab:0);
 }
 static bool ShowTab(Grant flag){return current!=null&&(VisibleFor(current.Rights)&flag)!=0;}
 static bool EditSettings{get{return Can(Grant.Settings)&&ShowTab(Grant.ConfigTab);}}
 static bool WithConsent {get{return Can(Grant.View|Grant.Consent);}}
 static bool WithoutConsent {get{return silent&&Can(Grant.View|Grant.Unattended);}}
 static bool ViewAvailable {get{return WithConsent||WithoutConsent;}}
 static void Require(Grant need){
  if(!Can(need))throw new UnauthorizedAccessException("Недостаточно прав в DomainDesk.");
  if(savedImage!=null&&!File.ReadAllBytes(config).SequenceEqual(savedImage))throw new UnauthorizedAccessException("Профиль изменён в другом окне. Войдите заново.");
 }
 static Operator NewOperator(string name,string password,Grant rights){
  if(String.IsNullOrWhiteSpace(name)||name.Length>64||name.Any(Char.IsControl))throw new Exception("Введите логин длиной до 64 символов.");
  if(password.Length<8)throw new Exception("Пароль должен содержать минимум 8 символов.");
  byte[] salt=RandomBytes(16);
  return new Operator{Name=name,Rights=rights,Salt=salt,Wrapped=ProtectedData.Protect(sessionKey,Key(password,salt),DataProtectionScope.CurrentUser)};
 }
 static void InitializeAdmin(string name,string password){
  sessionKey=RandomBytes(32);sessionSalt=RandomBytes(16);
  current=NewOperator(name,password,Grant.All);accounts=new List<Operator>{current};localName=name;
 }
 static byte[] Encode(){
  using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
   w.Write(magic);w.Write(accounts.Count);
   foreach(var op in accounts){
    w.Write(op.Name);w.Write(op.Salt);w.Write(op.Wrapped.Length);w.Write(op.Wrapped);
   }
   byte[] header=stream.ToArray();
   using(var inner=new MemoryStream()){
    using(var writer=new BinaryWriter(inner)){
     using(var sha=SHA256.Create())writer.Write(sha.ComputeHash(header));
     foreach(var op in accounts)writer.Write((int)op.Rights);
     writer.Write(domain??"");writer.Write(user??"");writer.Write(secret??"");writer.Write(silent);
     writer.Write(controller??"");writer.Write(workstationDns??"");WriteServers(writer);
     if(accounts.Any(person=>person.AcceptedTerms!=""||person.Appearance!=0)){
      writer.Write("Terms1");
      foreach(var person in accounts)writer.Write(person.AcceptedTerms);
      writer.Write("Appearance1");
      foreach(var person in accounts)writer.Write(person.Appearance);
     }
    }
    w.Write(ProtectedData.Protect(inner.ToArray(),sessionKey,DataProtectionScope.CurrentUser));
   }
   return stream.ToArray();
  }
 }
 static void Unlock(byte[] data,string name,string password,bool migrate=false){
  if(!data.Take(magic.Length).SequenceEqual(magic)){
   UnlockLegacy(data,name,password,migrate);
   InitializeAdmin(localName,password);savedImage=migrate?null:data;return;
  }
  UnlockWith(data,name,op=>Key(password,op.Salt));
 }
 static void UnlockWith(byte[] data,string name,Func<Operator,byte[]> derive){
  if(!data.Take(magic.Length).SequenceEqual(magic))throw new CryptographicException();
  using(var b=new BinaryReader(new MemoryStream(data))){
   b.ReadBytes(magic.Length);
   int n=b.ReadInt32();if(n<1||n>data.Length/32)throw new InvalidDataException();
   var users=new List<Operator>();
   for(int i=0;i<n;i++){
    var item=new Operator{Name=b.ReadString(),Salt=b.ReadBytes(16)};
    int len=b.ReadInt32();if(len<=0||len>data.Length)throw new InvalidDataException();
    item.Wrapped=b.ReadBytes(len);users.Add(item);
   }
   var op=users.SingleOrDefault(x=>String.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase));
   if(op==null)throw new CryptographicException();
   var derived=derive(op);
   byte[] key;
   try{key=ProtectedData.Unprotect(op.Wrapped,derived,DataProtectionScope.CurrentUser);}
   finally{Array.Clear(derived,0,derived.Length);}
   int offset=(int)b.BaseStream.Position;
   using(var r=new BinaryReader(new MemoryStream(ProtectedData.Unprotect(b.ReadBytes(data.Length-offset),key,DataProtectionScope.CurrentUser)))){
    using(var sha=SHA256.Create())if(!sha.ComputeHash(data,0,offset).SequenceEqual(r.ReadBytes(32)))throw new CryptographicException();
    foreach(var person in users){person.Rights=(Grant)r.ReadInt32();if(person.Admin)person.Rights=Grant.All;}
    domain=r.ReadString();user=r.ReadString();secret=r.ReadString();silent=r.ReadBoolean();
    controller=r.ReadString();workstationDns=r.ReadString();ReadServers(r);
    if(r.BaseStream.Position<r.BaseStream.Length){
     if(r.ReadString()!="Terms1")throw new InvalidDataException();
     foreach(var person in users)person.AcceptedTerms=r.ReadString();
     if(r.BaseStream.Position<r.BaseStream.Length){
      if(r.ReadString()!="Appearance1")throw new InvalidDataException();
      foreach(var person in users)person.Appearance=r.ReadByte();
     }
    }
    accounts=users;current=op;localName=op.Name;sessionKey=key;savedImage=data;
   }
  }
 }
 static void ChangeAccounts(Operator old,Operator replacement){
  Require(Grant.Admin);
  if(old!=null&&old.Admin)throw new Exception("Учётная запись администратора защищена.");
  if(replacement!=null){
   if(replacement.Admin)throw new UnauthorizedAccessException();
   if(accounts.Any(x=>x!=old&&String.Equals(x.Name,replacement.Name,StringComparison.OrdinalIgnoreCase)))throw new Exception("Этот логин уже используется.");
  }
  var previous=accounts;accounts=new List<Operator>(previous);
  try{
   if(old==null)accounts.Add(replacement);
   else if(replacement==null)accounts.Remove(old);
   else{
    replacement.AcceptedTerms=old.AcceptedTerms;replacement.Appearance=old.Appearance;
    accounts[accounts.IndexOf(old)]=replacement;
   }
   Save(false);
  }catch{accounts=previous;throw;}
 }
 void EditOperator(Operator old){
  Require(Grant.Admin);
  if(old!=null&&old.Admin)return;
  using(var f=OperatorDialog(old))f.ShowDialog(this);
 }
 Popup OperatorDialog(Operator old){
   var f=new Popup(old==null?"Новый пользователь":"Права пользователя","\uE77B",804,562);
   var login=f.Field("Логин приложения","\uE77B",24,72,216);login.MaxLength=64;
   if(old!=null){login.Text=old.Name;login.ReadOnly=true;login.ForeColor=blue;}
   var pass=f.Field(old==null?"Пароль · от 8 символов":"Новый пароль","\uE72E",254,72,256,true);
   var again=f.Field("Повторите пароль","\uE72E",524,72,256,true);
   f.Caption(old==null?"Назначьте права и выберите видимые разделы.":"Чтобы сохранить текущий пароль, оставьте оба поля пароля пустыми.",26,142,752,26,mini,blue);
   var rights=new DialogCard{Left=24,Top=178,Width=413,Height=304,TabIndex=10};
   var pages=new DialogCard{Left=451,Top=178,Width=329,Height=304,TabIndex=11};
   f.Controls.AddRange(new Control[]{rights,pages});
   foreach(var card in new[]{rights,pages}){
    card.Controls.Add(new Label{Text=card==rights?"Права доступа":"Видимые разделы",Left=19,Top=14,AutoSize=true,Font=strong,ForeColor=blue});
   }
   int y=46;
   var boxes=new Dictionary<Grant,CheckBox>();
   Action<Grant,string,int> box=(right,text,indent)=>{
    var cb=new Tick{Left=18+indent,Top=y,Width=384-indent,Height=26,TabIndex=y,Text=text,Checked=old!=null&&(old.Rights&right)!=0};
    boxes.Add(right,cb);rights.Controls.Add(cb);y+=30;
   };
   box(Grant.Control,"Управление RDP",0);box(Grant.View,"Просмотр RDP",0);
   box(Grant.Consent,"С запросом согласия",26);box(Grant.Unattended,"Без запроса согласия",26);
   box(Grant.Settings,"Настройка серверов и подключений",0);
   box(Grant.Execute,"Управление питанием и сетью ПК",0);
   var defaults=old==null?Grant.Home|Grant.DirectoryTab|Grant.Favorites|Grant.About:VisibleFor(old.Rights);
   int top=44;
   Action<Grant,string> tab=(right,title)=>{
    var cb=new Tick{Left=18,Top=top,Width=295,Height=25,TabIndex=top,Text=title,Checked=(defaults&right)!=0};
    boxes.Add(right,cb);pages.Controls.Add(cb);top+=28;
   };
   tab(Grant.Monitor,"Дашборд");tab(Grant.Favorites,"Избранное");
   tab(Grant.Home,"Управление");tab(Grant.Commands,"Команды");
   tab(Grant.DirectoryTab,"Пользователи AD");tab(Grant.Operators,"Пользователи");
   tab(Grant.ConfigTab,"Настройки");tab(Grant.Events,"Журнал");tab(Grant.About,"О приложении");
   boxes[Grant.Execute].CheckedChanged+=delegate{if(boxes[Grant.Execute].Checked)boxes[Grant.Commands].Checked=true;};
   boxes[Grant.Settings].CheckedChanged+=delegate{if(boxes[Grant.Settings].Checked)boxes[Grant.ConfigTab].Checked=true;};
   Action sync=delegate{boxes[Grant.Consent].Enabled=boxes[Grant.Unattended].Enabled=boxes[Grant.View].Checked;};
   boxes[Grant.View].CheckedChanged+=delegate{
    if(boxes[Grant.View].Checked&&!boxes[Grant.Unattended].Checked)boxes[Grant.Consent].Checked=true;
    sync();
   };sync();
   rights.Controls.Add(new Label{Text="Для просмотра без запроса нужны разрешения в профиле контроллера и политике Windows.",Left=20,Top=235,Width=373,Height=60,ForeColor=blue,Font=mini});
   f.Caption("Управлять пользователями может только администратор.",178,500,402,39,mini,blue);
   var save=Btn("Сохранить",185,delegate{
    try{
     Grant flags=Grant.CustomTabs;foreach(var pair in boxes)if(pair.Value.Checked&&pair.Value.Enabled)flags|=pair.Key;
     if((flags&Grant.View)!=0&&(flags&(Grant.Consent|Grant.Unattended))==0)throw new Exception("Выберите режим просмотра.");
     if(pass.Text!=again.Text)throw new Exception("Пароли не совпадают.");
     var next=old!=null&&pass.TextLength==0?new Operator{Name=old.Name,Salt=old.Salt,Wrapped=old.Wrapped,Rights=flags}:NewOperator(login.Text.Trim(),pass.Text,flags);
     ChangeAccounts(old,next);f.DialogResult=DialogResult.OK;
     Record(old==null?"Создан пользователь":"Изменён пользователь",next.Name+" • "+(int)flags);
    }catch(Exception ex){ShowCommandNotice(f,NoticeKind.Error,"Не удалось сохранить",ex.Message);}
   });
   save.BackColor=aqua;f.Actions(save);f.Finish();
   f.Shown+=delegate{(old==null?login:pass).Focus();};return f;
 }
 void AccountsPage(){
  var page=new Sheet("Пользователи"){BackColor=paper,Tag=4};
  var bar=new FilterBar(page.Text,new[]{"Все","Админы","Операторы"});
  var list=new Table(new[]{"Логин","Роль","Управление","Просмотр","С согл.","Без согл.","Настройки"},new[]{16,19,15,13,11,12,14}){Accounts=true};
  Action render=delegate{
   list.BeginUpdate();list.Items.Clear();
   foreach(var op in accounts){
    if(bar.Mode==1&&!op.Admin||bar.Mode==2&&op.Admin||op.Name.IndexOf(bar.Search.Text,StringComparison.OrdinalIgnoreCase)<0)continue;
    Func<Grant,string> yes=g=>(op.Rights&g)==g?"Да":"—";
    list.Items.Add(new ListViewItem(new[]{op.Name,op.Admin?"Администратор":"Пользователь",yes(Grant.Control),yes(Grant.View),yes(Grant.Consent),yes(Grant.Unattended),yes(Grant.Settings)}){Tag=op});
   }
   list.EndUpdate();
  };
  if(Can(Grant.Admin)){
   bar.Add("\uE710","Создать пользователя",mint,delegate{EditOperator(null);render();});
   list.Icons=new[]{"\uE70F","\uE74D"};list.Hints=new[]{"Изменить права","Удалить пользователя"};
   list.Allowed=(r,c)=>!((Operator)list.Items[r].Tag).Admin;
   list.ActionClick=(r,c)=>{
    var item=(Operator)list.Items[r].Tag;if(item.Admin)return;
    if(c==0)EditOperator(item);
    else if(ShowCommandNotice(this,NoticeKind.Force,"Удалить пользователя?",item.Name+" • Учётная запись DomainDesk","Удалить")){ChangeAccounts(item,null);Record("Удалён пользователь",item.Name);}
    render();
   };
   list.Open=(r,p)=>list.ActionClick(r,0);
  }
  bar.Add("\uE72C","Обновить",lav,delegate{render();});
  bar.Changed=delegate{list.Start=0;render();};bar.Search.TextChanged+=delegate{bar.Changed();};
  page.Controls.Add(list);page.Controls.Add(bar);tabs.Add(page);bar.Fit();renders[4]=render;render();
 }
}
