using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;
partial class Desk {
 static string TicketPath{get{return config+".signin";}}
 static string RecoveryPath(Operator op){return config+".recovery-"+BitConverter.ToString(op.Salt).Replace("-","");}
 static void ForgetLogin(){File.Delete(TicketPath);}
 static void StoreToken(string path,byte[] bytes){
  var tmp=path+"."+Guid.NewGuid().ToString("N");
  try{
   File.WriteAllBytes(tmp,bytes);
   if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
  }finally{File.Delete(tmp);}
 }
 static byte[] Entropy(string purpose){using(var h=SHA256.Create())return h.ComputeHash(Encoding.UTF8.GetBytes("DomainDesk/"+purpose));}
 static void RememberLogin(string password){
  var derived=Key(password,current.Salt);
  try{
   using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
    w.Write(current.Name);w.Write(current.Salt);w.Write(derived);
    StoreToken(TicketPath,ProtectedData.Protect(stream.ToArray(),Entropy("signin"),DataProtectionScope.CurrentUser));
    Array.Clear(stream.GetBuffer(),0,(int)stream.Length);
   }
  }finally{Array.Clear(derived,0,derived.Length);}
 }
 static bool ResumeLogin(){
  if(!File.Exists(TicketPath))return false;
  try{
   var bytes=ProtectedData.Unprotect(File.ReadAllBytes(TicketPath),Entropy("signin"),DataProtectionScope.CurrentUser);
   try{
    using(var r=new BinaryReader(new MemoryStream(bytes))){
     string name=r.ReadString();var salt=r.ReadBytes(16);
     UnlockWith(File.ReadAllBytes(config),name,op=>{
      if(!salt.SequenceEqual(op.Salt))throw new CryptographicException();
      return r.ReadBytes(32);
     });
     return true;
    }
   }finally{Array.Clear(bytes,0,bytes.Length);}
  }catch(Exception){return false;}
 }
 static string NewCode(){
  string s=BitConverter.ToString(RandomBytes(16)).Replace("-","");
  return String.Join("-",Enumerable.Range(0,8).Select(i=>s.Substring(i*4,4)));
 }
 static byte[] CodeEntropy(string code){
  string clean=code.Replace("-","").Replace(" ","").Trim().ToUpperInvariant();
  if(clean.Length!=32||!clean.All(Uri.IsHexDigit))throw new CryptographicException();
  return Entropy("recovery/"+clean);
 }
 static void ProtectRecovery(Operator op,string password,string code){
  var derived=Key(password,op.Salt);
  try{StoreToken(RecoveryPath(op),ProtectedData.Protect(derived,CodeEntropy(code),DataProtectionScope.CurrentUser));}
  finally{Array.Clear(derived,0,derived.Length);}
 }
 static void ResetPassword(string name,string code,string password){
  if(password.Length<8)throw new ArgumentException("Введите не менее 8 символов.");
  UnlockWith(File.ReadAllBytes(config),name,op=>{
   if(!File.Exists(RecoveryPath(op)))throw new CryptographicException();
   return ProtectedData.Unprotect(File.ReadAllBytes(RecoveryPath(op)),CodeEntropy(code),DataProtectionScope.CurrentUser);
  });
  var old=current;
  var replacement=NewOperator(current.Name,password,current.Rights);
  replacement.AcceptedTerms=old.AcceptedTerms;replacement.Appearance=old.Appearance;
  int index=accounts.IndexOf(old);
  ForgetLogin();
  accounts[index]=replacement;
  try{Save(false);}catch{accounts[index]=old;throw;}
  current=replacement;
  try{File.Delete(RecoveryPath(old));}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 static bool Login(){
  bool create=!File.Exists(config);
  if(!create&&ResumeLogin()){Record("Вход",localName+" • сохранённый вход");return true;}
  using(var f=new AccessWindow(InitialMode(config,legacy)))
   return f.ShowDialog()==DialogResult.OK;
 }
 static AccessMode InitialMode(string accountPath,string legacyPath){
  return File.Exists(accountPath)?AccessMode.Login:File.Exists(legacyPath)?AccessMode.Migrate:AccessMode.Create;
 }
 enum AccessMode{Login,Create,Migrate,Reset,Code}
 class EntryField:Panel{
  public TextBox Value;
  string glyph;
  public EntryField(string icon,bool mask){
   glyph=icon;DoubleBuffered=true;BackColor=paper;Size=new Size(412,42);
   Value=new TextBox{Left=44,Top=11,Width=350,Font=normal,ForeColor=ink,BackColor=tile,UseSystemPasswordChar=mask,BorderStyle=BorderStyle.None};
   Value.GotFocus+=delegate{Invalidate();};Value.LostFocus+=delegate{Invalidate();};Controls.Add(Value);
   MouseDown+=delegate{Value.Focus();};
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);Box(g,Value.Focused?lav:pale,0,0,Width,Height,11);
   Box(g,tile,1,1,Width-2,Height-2,10);
   Txt(g,glyph,smallIcon,blue,8,0,30,Height,true);
  }
 }
 class AccessWindow:Form{
  AccessMode mode;
  TextBox login,pass,again,code;
  Label message;
  CheckBox remember,renew;
  Button submit;
  bool busy;
  int y;
  public AccessWindow(AccessMode page){
   Font=normal;BackColor=paper;ForeColor=ink;Text="DomainDesk";DoubleBuffered=true;
   FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;AutoScaleMode=AutoScaleMode.None;
   Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
   FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
   Build(page,"","");
  }
  Label Caption(string value,int top,int height,Font font,Color color){
   var c=new Label{Text=value,Left=251,Top=top,Height=height,Width=416,ForeColor=color,Font=font,UseMnemonic=false};
   Controls.Add(c);return c;
  }
  TextBox Field(string caption,string glyph,bool mask){
   Caption(caption,y,20,strong,ink);
   var field=new EntryField(glyph,mask){Left=251,Top=y+22,TabIndex=y};
   field.Value.AccessibleName=caption;Controls.Add(field);y+=75;return field.Value;
  }
  CheckBox Option(string caption){
   var c=new Tick{Left=251,Top=y,Text=caption,Font=normal,AutoSize=true,TabIndex=y};
   Controls.Add(c);y+=26;return c;
  }
  void Link(string caption,Action act){
   var a=new LinkLabel{Text=caption,Left=251,Top=y,AutoSize=true,LinkColor=blue,ActiveLinkColor=ink,LinkBehavior=LinkBehavior.HoverUnderline,TabIndex=y};
   a.LinkClicked+=delegate{act();};Controls.Add(a);y+=26;
  }
  public void Build(AccessMode page,string name,string token){
   bool reposition=Visible;
   var center=new Point(Left+Width/2,Top+Height/2);
   SuspendLayout();AcceptButton=null;mode=page;
   while(Controls.Count>0)Controls[0].Dispose();
   login=pass=again=code=null;remember=renew=null;
   Controls.Add(new BrandPanel());
   bool reset=page==AccessMode.Reset,first=page==AccessMode.Create,signin=page==AccessMode.Login;
   string[] titles={"Вход в DomainDesk","Первый администратор","Перенос профиля","Сброс пароля","Код восстановления"};
   string[] subtitles={"Используйте логин и пароль приложения.","Создайте главную учётную запись с полным доступом к DomainDesk.","Задайте логин и введите прежний пароль приложения.","Введите личный код. Если кода нет, обратитесь к администратору DomainDesk.","Сохраните этот код отдельно от компьютера. Он понадобится для сброса пароля и больше не будет показан."};
   Caption(titles[(int)page],26,39,big,blue).Width=390;
   Caption(subtitles[(int)page],70,signin?32:56,normal,ink);
   y=signin?109:130;
   if(page==AccessMode.Code){
    code=Field("Личный код  •  "+name,"\uE8D7",false);code.ReadOnly=true;code.Text=token;
    code.Font=new Font("Consolas",10);code.Width=354;
    Link("Скопировать код",delegate{try{Clipboard.SetText(token);message.Text="Код скопирован в буфер обмена.";}catch(Exception){message.Text="Выделите код и нажмите Ctrl+C.";}});
    var done=Option("Я сохранил код восстановления");
    submit=Btn("Продолжить",412,delegate{if(done.Checked)DialogResult=DialogResult.OK;});
    submit.Enabled=false;done.CheckedChanged+=delegate{submit.Enabled=done.Checked;};
   }else{
    login=Field("Логин","\uE77B",false);login.Text=name;login.MaxLength=64;
    if(reset)code=Field("Код восстановления","\uE8D7",false);
    pass=Field(reset?"Новый пароль  •  от 8 символов":first?"Пароль  •  от 8 символов":"Пароль приложения","\uE72E",true);
    if(first||reset)again=Field("Повторите пароль","\uE72E",true);
    if(!reset){
     remember=Option("Сохранить данные для входа");
     Caption("Автовход для всех, кто пользуется этим профилем Windows.",y,37,mini,ink);y+=37;
    }
    if(signin){
     renew=Option("Получить новый код восстановления");
     y+=6;Link("Забыли пароль?",delegate{Build(AccessMode.Reset,login.Text.Trim(),"");});
    }
    if(reset)Link("Вернуться ко входу",delegate{Build(AccessMode.Login,login.Text.Trim(),"");});
    submit=Btn(first?"Создать администратора":reset?"Сменить пароль":"Войти",412,Submit);
   }
   y+=8;submit.SetBounds(251,y,412,42);submit.TabIndex=y;Controls.Add(submit);AcceptButton=submit;
   message=Caption("",y+51,44,normal,warning);
   var close=(SoftButton)Btn("×",30,delegate{Close();});
   close.SetBounds(657,12,30,30);close.Glyph="\uE711";close.AccessibleName="Закрыть";close.BackColor=lav;close.TabIndex=999;Controls.Add(close);
   ClientSize=new Size(701,y+102);LayoutScale(this);ResumeLayout(true);RoundWindow(this);
   if(reposition){
    var area=Screen.FromPoint(center).WorkingArea;
    Location=new Point(Math.Max(area.Left,Math.Min(area.Right-Width,center.X-Width/2)),Math.Max(area.Top,Math.Min(area.Bottom-Height,center.Y-Height/2)));
   }
   ActiveControl=login??code;
  }
  async void Submit(object sender,EventArgs args){
   if(busy)return;
   string name=login.Text.Trim(),password=pass.Text,token=code==null?"":code.Text;
   bool reset=mode==AccessMode.Reset,save=remember!=null&&remember.Checked,issue=renew!=null&&renew.Checked;
   try{
    if(name==""||password=="")throw new ArgumentException("Введите логин и пароль.");
    if(again!=null&&(password.Length<8||again.Text!=password))throw new ArgumentException("Пароли должны совпадать и содержать не менее 8 символов.");
    busy=true;Enabled=false;UseWaitCursor=true;message.Text="";
    string issued=null;
    await Task.Run(()=>{
     if(mode==AccessMode.Migrate){Unlock(File.ReadAllBytes(legacy),name,password,true);Save(true);}
     else if(mode==AccessMode.Create)Register(name,password);
     else if(reset)ResetPassword(name,token,password);
     else{
      var data=File.ReadAllBytes(config);Unlock(data,name,password);
      if(!data.Take(magic.Length).SequenceEqual(magic))Save(false);
     }
     if(issue||!File.Exists(RecoveryPath(current))){
      issued=NewCode();ProtectRecovery(current,password,issued);
     }
     if(save)RememberLogin(password);else ForgetLogin();
     Record(reset?"Сброс пароля":"Вход",localName);
    });
    busy=false;
    if(issued!=null)Build(AccessMode.Code,localName,issued);
    else DialogResult=DialogResult.OK;
   }catch(Exception ex){
    if((mode==AccessMode.Create||mode==AccessMode.Migrate)&&File.Exists(config))Build(AccessMode.Login,name,"");
    pass.Clear();if(again!=null)again.Clear();
    message.Text=ex is CryptographicException?(reset?"Неверный логин или код восстановления.":"Неверный логин или пароль."):ex.Message;
   }finally{busy=false;if(!IsDisposed){UseWaitCursor=false;Enabled=true;}}
  }
 }
}
