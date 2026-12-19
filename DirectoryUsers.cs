using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.DirectoryServices;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
partial class Desk {
 // The first four fields are visible. The remaining fields identify and protect the target.
 static readonly string[] personFields={"displayName","sAMAccountName","department","mail","objectGUID","userAccountControl","userPrincipalName","adminCount","isCriticalSystemObject"};
 const string computed="msDS-User-Account-Control-Computed";
 // Keep transient lockout state out of the snapshot used to protect edits.
 static readonly string[] directoryFields=personFields.Concat(new[]{computed}).ToArray();
 enum DirectoryState { Unknown,Active,Disabled,Locked }
 static DirectoryState UserState(string[] row){
  int flags,bits;
  if(row==null||row.Length<6||!Int32.TryParse(row[5],out flags)||flags<0)return DirectoryState.Unknown;
  if((flags&2)!=0)return DirectoryState.Disabled;
  if(row.Length!=directoryFields.Length||!Int32.TryParse(row[personFields.Length],out bits)||bits<0)return DirectoryState.Unknown;
  return (bits&0x10)!=0?DirectoryState.Locked:DirectoryState.Active;
 }
 static bool MatchesUser(string[] row,int mode){
  return mode==0||(int)UserState(row)==mode;
 }
 static int DirectoryFlags(string[] row,string login){
  int flags;Guid guid;
  if((row.Length!=personFields.Length&&row.Length!=directoryFields.Length)||!Guid.TryParseExact(row[4],"N",out guid)||guid==Guid.Empty||
     !Int32.TryParse(row[5],out flags)||(flags&512)==0||String.IsNullOrWhiteSpace(row[1]))
   throw new InvalidOperationException("Невозможно проверить запись. Обновите список пользователей AD.");
  string name=login.Split('\\').Last().Split('@')[0];
  if(row[7]=="1"||String.Equals(row[8],"TRUE",StringComparison.OrdinalIgnoreCase)||
     String.Equals(name,row[1],StringComparison.OrdinalIgnoreCase)||String.Equals(login,row[6],StringComparison.OrdinalIgnoreCase))
   throw new InvalidOperationException("Изменение защищённой записи или учётной записи подключения недоступно.");
  return flags;
 }
 static string ValidateDirectoryInput(bool password,string first,string second){
  if(password)return first.Length==0?"Введите новый пароль.":first!=second?"Пароли не совпадают.":"";
  if(first.Length==0||first.Length>256||first.Any(Char.IsControl))return "Введите отображаемое имя до 256 символов.";
  if(second.Length==0||second.Length>20||second.EndsWith(".")||second.Any(c=>Char.IsControl(c)||"\"/\\[]:;|=,+*?<>".Contains(c)))return "Проверьте логин. Допустимо до 20 символов.";
  return "";
 }
 class DirectoryInput:Form{
  readonly bool password;
  readonly string target;
  public readonly TextBox First,Second;
  public DirectoryInput(string[] row,bool reset){
   password=reset;target=row[1]+"   ·   "+domain;
   Font=normal;BackColor=paper;DoubleBuffered=true;Text=reset?"Изменить пароль":"Переименовать пользователя";
   FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
   ClientSize=new Size(468,355);
   var a=new EntryField(reset?"\uE72E":"\uE77B",reset){Left=28,Top=117,TabIndex=0};
   var b=new EntryField(reset?"\uE72E":"\uE8D4",reset){Left=28,Top=192,TabIndex=1};
   First=a.Value;Second=b.Value;
   if(!reset){First.Text=row[0];Second.Text=row[1];}
   var hint=new Label{Left=28,Top=239,Width=412,Height=43,Font=mini,ForeColor=ink,TextAlign=ContentAlignment.MiddleLeft,
    Text=reset?"Будет установлен новый пароль доменной учётной записи.":"Изменятся имя в списке и логин DOMAIN\\имя. Адрес входа UPN останется прежним."};
   var cancel=Btn("Отмена",145,delegate{DialogResult=DialogResult.Cancel;});
   cancel.SetBounds(28,292,145,40);cancel.BackColor=lav;cancel.TabIndex=3;CancelButton=cancel;
   var save=Btn(reset?"Изменить пароль":"Сохранить",252,delegate{
    if(!reset){First.Text=First.Text.Trim();Second.Text=Second.Text.Trim();}
    string error=ValidateDirectoryInput(reset,First.Text,Second.Text);
    if(error!=""){hint.Text=error;hint.ForeColor=Color.Firebrick;return;}
    DialogResult=DialogResult.OK;
   });
   save.SetBounds(188,292,252,40);save.TabIndex=2;AcceptButton=save;
   var close=(SoftButton)Btn("×",32,delegate{DialogResult=DialogResult.Cancel;});
   close.SetBounds(424,11,32,32);close.BackColor=lav;close.Surface=blue;close.Glyph="\uE711";close.AccessibleName="Закрыть";close.TabIndex=4;
   Controls.AddRange(new Control[]{a,b,hint,save,cancel,close});LayoutScale(this);
   using(var path=new GraphicsPath()){
    int d=Px(32);
    path.AddArc(0,0,d,d,180,90);path.AddArc(Width-d,0,d,d,270,90);path.AddArc(Width-d,Height-d,d,d,0,90);path.AddArc(0,Height-d,d,d,90,90);
    path.CloseFigure();Region=new Region(path);
   }
   Shown+=delegate{First.Focus();};
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);Box(g,blue,0,0,468,54,0);
   Txt(g,Text.ToUpperInvariant(),strong,Color.White,28,0,392,54);
   Txt(g,target,strong,blue,28,55,412,34);
   Txt(g,password?"Новый пароль":"Отображаемое имя",normal,ink,28,90,412,26);
   Txt(g,password?"Повторите пароль":"Логин (sAMAccountName)",normal,ink,28,165,412,26);
  }
 }
 static bool UnlockDirectoryUser(int flags,Func<object> read,Action clear){
  if((flags&2)!=0)throw new InvalidOperationException("Учётная запись отключена.");
  Func<bool> locked=delegate{
   int computed;
   if(!Int32.TryParse(Convert.ToString(read()),out computed)||computed<0)
    throw new InvalidOperationException("Контроллер не сообщил состояние блокировки.");
   return (computed&0x10)!=0;
  };
  if(!locked())return false;
  clear();
  if(locked())throw new InvalidOperationException("Контроллер по-прежнему сообщает о блокировке. Проверьте источник повторных попыток входа.");
  return true;
 }
 static bool WriteDirectoryUser(string[] row,int choice,string first,string second,string server,string login,string key){
  Require(Grant.Admin|Grant.DirectoryTab);
  int flags=DirectoryFlags(row,login);
  using(var entry=new DirectoryEntry("LDAP://"+server+"/<GUID="+BitConverter.ToString(new Guid(row[4]).ToByteArray()).Replace("-","")+">",login,key,
   AuthenticationTypes.Secure|AuthenticationTypes.Signing|AuthenticationTypes.Sealing|AuthenticationTypes.ServerBind)){
   entry.RefreshCache(personFields);
   var fresh=personFields.Select(p=>Convert.ToString(entry.Properties[p].Value)).ToArray();
   fresh[4]=entry.Guid.ToString("N");
   if(!String.Equals(entry.SchemaClassName,"user",StringComparison.OrdinalIgnoreCase)||!fresh.SequenceEqual(row.Take(personFields.Length))||DirectoryFlags(fresh,login)!=flags)
    throw new InvalidOperationException("Запись изменилась. Обновите список и повторите действие.");
   if(choice==3){
    return UnlockDirectoryUser(flags,delegate{
     entry.RefreshCache(new[]{computed});
     return entry.Properties[computed].Value;
    },delegate{
     entry.Properties["lockoutTime"].Value=0;
     entry.CommitChanges();
    });
   }
   byte[] bytes=null;
   try{
    if(choice==0){
     if(first!=row[0])entry.Properties["displayName"].Value=first;
     if(second!=row[1])entry.Properties["sAMAccountName"].Value=second;
    }else if(choice==1){
     bytes=Encoding.Unicode.GetBytes("\""+first+"\"");
     entry.Properties["unicodePwd"].Value=bytes;
    }else if(choice==2)entry.Properties["userAccountControl"].Value=flags^2;
    else throw new ArgumentOutOfRangeException();
    entry.CommitChanges();
    return true;
   }finally{if(bytes!=null)Array.Clear(bytes,0,bytes.Length);}
  }
 }
 async Task EditDirectoryUser(string[] row){
  if(!tabs.Enabled||active<0||String.IsNullOrEmpty(endpoint)||!people.Contains(row))return;
  string server=endpoint,login=user,key=secret;
  int stamp=generation;
  string target=server+" • "+row[1],action="Пользователь AD";
  bool busy=false,done=false;
  try{
   Require(Grant.Admin|Grant.DirectoryTab);
   bool disabled=(DirectoryFlags(row,login)&2)!=0;
   int choice;
   using(var menu=new ActionWindow(row[1]+"   ·   "+domain,false,disabled)){
    menu.ShowDialog(this);choice=menu.Choice;if(choice<0)return;
    action=menu.Items[choice].Text;
   }
   string first="",second="";
   if(choice<2){
    using(var dialog=new DirectoryInput(row,choice==1)){
     if(dialog.ShowDialog(this)!=DialogResult.OK)return;
     first=dialog.First.Text;
     if(choice==0){
      second=dialog.Second.Text;
      if(first==row[0]&&second==row[1])return;
      target+=" → "+second;
     }
    }
   }else if(choice==3){
    if(disabled||!ShowCommandNotice(this,NoticeKind.Confirm,"Разблокировать пользователя?",target+"\r\nПароль останется прежним.","Разблокировать"))return;
   }else if(!ShowCommandNotice(this,disabled?NoticeKind.Confirm:NoticeKind.Force,action+"?",target,disabled?"Включить":"Отключить"))return;
   if(stamp!=generation||server!=endpoint||!people.Contains(row))return;
   busy=true;Enabled=false;UseWaitCursor=true;
   try{
    done=await Task.Run(()=>WriteDirectoryUser(row,choice,first,second,server,login,key));
    first="";
    Record("AD • "+(done?action:"Блокировка отсутствует"),target);
    if(choice==3){
     row[personFields.Length]="0";
     renders[1]();
    }else if(choice==0||choice==2){
     people=await Task.Run(()=>DirectoryRows(true));
     renders[1]();
    }
   }finally{if(!IsDisposed){Enabled=true;UseWaitCursor=false;}}
   if(!IsDisposed)ShowCommandNotice(this,done?NoticeKind.Success:NoticeKind.Info,
    !done?"Пользователь не заблокирован":choice==3?"Пользователь разблокирован":"Изменения сохранены",target);
  }catch(Exception ex){
   if(IsDisposed)return;
   if(busy&&!done)try{Record("Ошибка AD • "+action,target+" • "+ex.HResult.ToString("X8"));}catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
   string detail=done?"Изменение принято. Проверьте журнал и обновите список.":ex is InvalidOperationException||ex is UnauthorizedAccessException?ex.Message:
    "Проверьте подключение, права в AD и требования домена. Код 0x"+ex.HResult.ToString("X8");
   ShowCommandNotice(this,done?NoticeKind.Info:NoticeKind.Error,done?"Требуется проверка":"Действие недоступно",target+"\r\n"+detail);
  }
 }
}
