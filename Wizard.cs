using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Setup {
 const string releaseYear="2026";
 static string desktopLink=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),"DomainDesk.lnk");
 static void Shortcut(string path,bool create){
  if(!create&&!File.Exists(path))return;
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic sc=shell.CreateShortcut(path);
  if(File.Exists(path)&&!String.Equals(sc.TargetPath,exe,StringComparison.OrdinalIgnoreCase)&&
     !String.Equals(sc.TargetPath,Path.Combine(originalHome,"DomainDesk.exe"),StringComparison.OrdinalIgnoreCase)){
   if(create)throw new IOException("Имя ярлыка уже занято другим приложением. "+path);
   return;
  }
  if(!create){File.Delete(path);return;}
  sc.TargetPath=exe;sc.WorkingDirectory=home;sc.Description="DomainDesk";sc.IconLocation=exe+",0";sc.Save();
 }
 static void RemoveShortcut(string path){Shortcut(path,false);}
 [System.Runtime.InteropServices.DllImport("shell32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern void SHChangeNotify(int change,uint flags,string path,IntPtr unused);
 static void Install(bool start,bool desktop,bool update){
  Directory.CreateDirectory(home);
  string prefix=Path.Combine(home,Guid.NewGuid().ToString("N"));
  string app=prefix+".app",setup=prefix+".setup",old=prefix+".old",prior=prefix+".prior";
  bool hadApp=File.Exists(exe),hadSetup=File.Exists(remove),swapped=false,changed=false,finished=false;
  bool hadLink=File.Exists(link),hadDesktop=File.Exists(desktopLink);
  try{
   var version=Assembly.GetExecutingAssembly().GetName().Version;
   if(hadApp){
    var previous=AssemblyName.GetAssemblyName(exe).Version;
    if(previous>version||update&&previous==version)throw new IOException("Эта или более новая версия уже установлена.");
   }
   Extract(app);
   if(AssemblyName.GetAssemblyName(app).Version!=version)throw new InvalidDataException("Версия приложения не совпадает с выпуском.");
   File.Copy(Assembly.GetExecutingAssembly().Location,setup);
   if(hadApp)File.Replace(app,exe,old);else File.Move(app,exe);
   swapped=true;
   if(hadSetup)File.Replace(setup,remove,prior);else File.Move(setup,remove);
   changed=true;
   if(!update){Shortcut(link,start);Shortcut(desktopLink,desktop);}
   using(var reg=machine.CreateSubKey(key)){
    reg.SetValue("DisplayName","DomainDesk");reg.SetValue("DisplayVersion",BuildInfo.Version);reg.SetValue("DisplayIcon",exe);
    reg.SetValue("InstallLocation",home);
    reg.SetValue("UninstallString","\""+remove+"\" /remove");
   }
   finished=true;
   if(update){
    foreach(var path in new[]{exe,remove,link,desktopLink})
     if(File.Exists(path))SHChangeNotify(0x2000,0x2005,path,IntPtr.Zero);
   }
  }catch{
   if(!update&&changed){
    try{Shortcut(link,hadLink);Shortcut(desktopLink,hadDesktop);}catch{}
   }
   try{if(changed){if(hadSetup)File.Replace(prior,remove,null);else Cleanup(remove);}}
   finally{if(swapped){if(hadApp)File.Replace(old,exe,null);else Cleanup(exe);}}
   throw;
  }finally{
   Cleanup(app);Cleanup(setup);
   if(finished){Cleanup(old);Cleanup(prior);}
  }
 }
 class Wizard:Form {
#if WIZARD_TEST
  protected override bool ShowWithoutActivation{get{return true;}}
#endif
  static readonly Color purple=Color.FromArgb(111,96,184),ink=Color.FromArgb(73,63,134),lavender=Color.FromArgb(245,243,254),green=Color.FromArgb(42,175,113);
  static readonly Font text=new Font("Segoe UI",14,GraphicsUnit.Pixel),bold=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel),heading=new Font("Segoe UI",22,FontStyle.Bold,GraphicsUnit.Pixel);
  readonly string[] steps={"Приветствие","Соглашение","Папка установки","Ярлыки","Завершение"};
  readonly TextBox destination=new TextBox{BorderStyle=BorderStyle.None,AccessibleName="Папка установки",Font=text,ForeColor=ink};
  readonly Panel pathBox=new Panel{BackColor=Color.White};
  readonly Button browse=new StepButton{Text="Обзор…",BackColor=purple,ForeColor=Color.White};
  readonly RadioButton fresh=new RadioButton{Text="Новый профиль — создать администратора",Font=bold};
  readonly RadioButton keep=new RadioButton{Text="Использовать сохранённый профиль",Font=bold};
  readonly bool existing;
  readonly Label title=new Label(),body=new Label(),hint=new Label();
  readonly Panel agreement=new Panel{AutoScroll=true,BackColor=Color.White};
  readonly RichTextBox terms=Agreement.Reader(text,ink,purple);
  readonly Panel navigation=new Panel();
  readonly CheckBox agree=new CheckBox(),start=new CheckBox(),desktop=new CheckBox(),launch=new CheckBox();
  readonly Button next=new StepButton(),back=new StepButton(),cancel=new StepButton();
  int step;
  class StepButton:Button{
   public StepButton(){DoubleBuffered=true;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Font=bold;Cursor=Cursors.Hand;}
   protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;g.Clear(lavender);g.SmoothingMode=SmoothingMode.AntiAlias;
    var fill=Enabled?(ClientRectangle.Contains(PointToClient(Cursor.Position))?ControlPaint.Dark(BackColor,.07f):BackColor):Color.FromArgb(224,219,242);
    using(var brush=new SolidBrush(fill)){
     g.FillRectangle(brush,9,0,Width-18,Height);g.FillRectangle(brush,0,9,Width,Height-18);
     foreach(int x in new[]{0,Width-18})foreach(int y in new[]{0,Height-18})g.FillEllipse(brush,x,y,18,18);
    }
    TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?ForeColor:Color.FromArgb(135,125,170),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(5,5,Width-10,Height-10));
   }
  }
  public static void Prompt(bool removeApp,string message){
   CheckBox purge;
   using(var form=CreatePrompt(removeApp,message,out purge))form.ShowDialog();
  }
  public static Form CreatePrompt(bool removeApp,string message,out CheckBox purge){
    int bottom=removeApp?317:230;
    var form=new Form{Text="DomainDesk",AutoScaleMode=AutoScaleMode.None,Font=text,BackColor=lavender,ForeColor=ink,FormBorderStyle=FormBorderStyle.None,ClientSize=new Size(498,bottom+32),StartPosition=FormStartPosition.CenterScreen};
    var head=new Label{Text=removeApp?"Удалить DomainDesk?":"Ошибка установки",Font=bold,ForeColor=Color.White,BackColor=purple,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(23,0,0,0),Dock=DockStyle.Top,Height=55};
    var panel=new Panel{Left=23,Top=75,Width=452,Height=removeApp?56:100,AutoScroll=true};
    panel.Controls.Add(new Label{Text=message,UseMnemonic=false,AutoSize=true,MaximumSize=new Size(425,0)});
    var cancel=new StepButton{Text=removeApp?"Отмена":"Закрыть",BackColor=Color.White,ForeColor=purple,DialogResult=DialogResult.Cancel};
    cancel.SetBounds(removeApp?24:172,bottom-33,154,41);
    var yes=new StepButton{Text="Удалить",BackColor=Color.FromArgb(190,49,68),ForeColor=Color.White,DialogResult=DialogResult.Yes,Visible=removeApp};
    yes.SetBounds(305,bottom-33,169,41);
    purge=null;
    if(removeApp){
     var option=new CheckBox{Text="Удалить все данные и настройки",AutoSize=true,Left=23,Top=140,Font=bold,TabIndex=0};
     purge=option;
     var note=new Label{Left=23,Top=178,Width=452,Height=92,Padding=new Padding(10,6,10,6),BackColor=Color.White,UseMnemonic=false};
     EventHandler describe=delegate{
      note.ForeColor=option.Checked?yes.BackColor:ink;
      note.Text=option.Checked
       ?"Все профили DomainDesk текущего пользователя Windows будут удалены без возможности восстановления, включая учётные записи приложения, серверы, журнал и избранное."
       :"Данные и настройки сохранятся. После переустановки вы сможете продолжить работу со своим профилем.";
     };
     option.CheckedChanged+=describe;describe(null,EventArgs.Empty);
     cancel.TabIndex=1;yes.TabIndex=2;
     form.Controls.AddRange(new Control[]{option,note});
    }
    form.Controls.AddRange(new Control[]{head,panel,cancel,yes});form.CancelButton=cancel;form.ActiveControl=cancel;
    using(var p=new GraphicsPath()){
     p.AddArc(0,0,32,32,180,90);p.AddArc(466,0,32,32,270,90);p.AddArc(466,bottom,32,32,0,90);p.AddArc(0,bottom,32,32,90,90);
     p.CloseFigure();form.Region=new Region(p);
    }
    return form;
  }
  public Wizard():this(Locations.HasData(Locations.Root)){}
  public Wizard(bool hasData){
   existing=hasData;
   AutoScaleMode=AutoScaleMode.None;
   Text="Установка DomainDesk "+BuildInfo.Version;ClientSize=new Size(756,465);
   Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
   BackColor=lavender;ForeColor=ink;Font=text;DoubleBuffered=true;StartPosition=FormStartPosition.CenterScreen;
   FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;AutoScaleMode=AutoScaleMode.None;
   title.Font=heading;title.SetBounds(247,29,492,46);body.SetBounds(250,91,462,165);
   hint.SetBounds(250,301,460,74);hint.ForeColor=purple;
   foreach(var item in new[]{title,body,hint}){item.UseMnemonic=false;Controls.Add(item);}
   agreement.SetBounds(250,84,462,201);
   agreement.Padding=new Padding(12,10,6,10);terms.Dock=DockStyle.Fill;
   agreement.Controls.Add(terms);Controls.Add(agreement);
   navigation.SetBounds(238,378,492,80);Controls.Add(navigation);
   pathBox.SetBounds(250,126,340,40);destination.SetBounds(12,10,316,20);
   destination.Text=originalHome;pathBox.Controls.Add(destination);
   browse.SetBounds(600,126,112,40);
   browse.Click+=delegate{
    using(var picker=new FolderBrowserDialog{Description="Выберите папку для DomainDesk",ShowNewFolderButton=true}){
     if(Directory.Exists(destination.Text))picker.SelectedPath=destination.Text;
     if(picker.ShowDialog(this)!=DialogResult.OK)return;
     string path=picker.SelectedPath;
     if(!Same(path,originalHome)&&!String.Equals(Path.GetFileName(path),"DomainDesk",StringComparison.OrdinalIgnoreCase)){
      try{if(path.Length<=3||Directory.GetFileSystemEntries(path).Length!=0)path=Path.Combine(path,"DomainDesk");}
      catch(UnauthorizedAccessException){path=Path.Combine(path,"DomainDesk");}
      catch(IOException ex){Prompt(false,ex.Message);return;}
     }
     destination.Text=path;destination.Select(path.Length,0);destination.ScrollToCaret();
    }
   };
   fresh.SetBounds(250,185,462,36);keep.SetBounds(250,228,462,36);
   fresh.Checked=!existing;
   fresh.CheckedChanged+=delegate{if(step==2)UpdateProfile();};
   keep.CheckedChanged+=delegate{if(step==2)UpdateProfile();};
   Controls.AddRange(new Control[]{pathBox,browse,fresh,keep});
   agree.Text="Я принимаю условия пользовательского соглашения";
   start.Text="В меню «Пуск»";desktop.Text="На рабочем столе";launch.Text="Запустить DomainDesk";
   start.Checked=File.Exists(exe)?File.Exists(link):!LegacyInstalled||LegacyShortcut(legacyLink);desktop.Checked=File.Exists(exe)?File.Exists(desktopLink):LegacyShortcut(legacyDesktop);launch.Checked=true;
   foreach(var item in new[]{agree,start,desktop,launch}){
    item.SetBounds(250,item==agree?291:item==desktop?216:item==launch?195:166,466,36);item.Font=bold;Controls.Add(item);
   }
   agree.CheckedChanged+=delegate{if(step==1)UpdateAgreement();};
   cancel.Text="Отмена";back.Text="Назад";cancel.SetBounds(6,17,104,42);back.SetBounds(212,17,108,42);next.SetBounds(333,17,142,42);
   foreach(var b in new[]{cancel,back,next}){b.BackColor=Color.White;b.ForeColor=purple;navigation.Controls.Add(b);}
   next.ForeColor=Color.White;cancel.Click+=delegate{Close();};back.Click+=delegate{ShowStep(step-1);};
   next.Click+=delegate{
    if(step==4){if(launch.Checked)try{Restart();}catch(Exception e){Prompt(false,e.Message);return;}Close();return;}
    if(step==1&&!agree.Checked)return;
    if(step==2){
     if(!fresh.Checked&&!keep.Checked)return;
     try{home=Destination(destination.Text);}
     catch(Exception e){Prompt(false,e.Message);destination.Focus();return;}
    }
    if(step==3){
     if(!agree.Checked){ShowStep(1);return;}
     Enabled=false;UseWaitCursor=true;
     try{
      InstallForComputer(start.Checked,desktop.Checked);
      if(existing&&fresh.Checked)Locations.StartNew(Locations.Root);
     }
     catch(Exception e){Enabled=true;UseWaitCursor=false;Prompt(false,e.Message);return;}
     finally{Enabled=true;UseWaitCursor=false;}
    }
    ShowStep(step+1);
   };
   AcceptButton=next;CancelButton=cancel;ShowStep(0);
  }
  void UpdateAgreement(){
   next.Enabled=agree.Checked;
   hint.Text=agree.Checked?"Условия приняты. Нажмите «Далее».":"Для продолжения примите условия соглашения.";
  }
  void UpdateProfile(){
   next.Enabled=fresh.Checked||keep.Checked;
   hint.Text=!existing?"При первом запуске создайте администратора DomainDesk. Затем добавьте сервер и пользователей.":
    fresh.Checked?"Прежние данные останутся отдельно. Новый профиль начнётся без пользователей, серверов и сохранённого входа.":
    keep.Checked?"Сохранятся пользователи, настройки серверов, журнал и избранное.":"На этом компьютере найден профиль текущего пользователя Windows. Выберите вариант для первого запуска.";
  }
  void ShowStep(int page){
   SuspendLayout();step=page;
   agree.Visible=step==1;start.Visible=desktop.Visible=step==3;launch.Visible=step==4;
   pathBox.Visible=browse.Visible=step==2;fresh.Visible=keep.Visible=step==2&&existing;
   back.Visible=step>0&&step<4;cancel.Visible=step!=4;next.Enabled=step!=1||agree.Checked;
   next.Text=step==4?"Готово":step==3?"Установить":"Далее  ›";next.BackColor=step==4?green:purple;
   title.Text=new[]{"Добро пожаловать в DomainDesk",Agreement.Title,"Папка установки","Где создать ярлыки?","Установка завершена"}[step];
   agreement.Visible=step==1;body.Visible=step!=1;
   body.Height=step==0?165:step==2?30:step==4?92:65;
   hint.Top=step==1?332:step==4?255:280;hint.Height=370-hint.Top;hint.ForeColor=purple;
   if(step==0){
    body.Text="Версия "+BuildInfo.Version+"    •    Год выпуска "+releaseYear+"\r\n\r\nМастер установит DomainDesk для всех пользователей компьютера. Windows запросит права администратора. Настройки каждого пользователя хранятся отдельно.";
    hint.Text="Перед установкой закройте DomainDesk. Папку установки можно изменить на следующем этапе.";
   }else if(step==1){
    terms.Select(0,0);terms.ScrollToCaret();
    agreement.AutoScrollPosition=Point.Empty;UpdateAgreement();
   }else if(step==2){
    body.Text="Введите полный путь или выберите папку.";UpdateProfile();
   }else if(step==3){
    body.Text="Ярлыки будут доступны всем пользователям компьютера. Можно выбрать оба варианта.";
    hint.Text="Папка установки\r\n"+home;
   }else{
    body.Text="DomainDesk "+BuildInfo.Version+" установлен. "+(start.Checked&&desktop.Checked?"Ярлыки созданы в меню «Пуск» и на рабочем столе.":start.Checked?"Ярлык создан в меню «Пуск».":desktop.Checked?"Ярлык создан на рабочем столе.":"Файлы находятся в папке установки.");
    hint.Text="Чтобы получить новую версию, откройте «О приложении» и нажмите «Проверить обновление».";
   }
   ResumeLayout();Invalidate();
   ActiveControl=step==1?(Control)agree:step==2?destination:step==3?(Control)start:next;
  }
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var b=new SolidBrush(purple))g.FillRectangle(b,0,0,211,Height);
   using(var mark=Brand.Image(40))g.DrawImage(mark,17,32,40,40);
   using(var logo=new Font("Segoe UI",19,FontStyle.Bold,GraphicsUnit.Pixel))g.DrawString("DomainDesk",logo,Brushes.White,62,39);
   g.DrawString("v"+BuildInfo.Version+"   /   "+releaseYear,text,Brushes.WhiteSmoke,27,79);
   for(int i=0;i<steps.Length;i++){
    int y=141+i*54;
    if(i<steps.Length-1)g.DrawLine(Pens.Lavender,39,y+26,39,y+54);
    using(var b=new SolidBrush(i<step?green:i==step?Color.White:Color.FromArgb(146,132,208)))g.FillEllipse(b,26,y,27,27);
    TextRenderer.DrawText(g,i<step?"✓":(i+1).ToString(),bold,new Rectangle(26,y,27,27),i==step?purple:Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    g.DrawString(steps[i],i==step?bold:text,Brushes.White,64,y+4);
   }
   g.DrawLine(Pens.Lavender,245,377,712,377);
  }
 }
}
