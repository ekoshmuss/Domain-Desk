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
  if(File.Exists(path)&&!String.Equals(sc.TargetPath,exe,StringComparison.OrdinalIgnoreCase)){
   if(create)throw new IOException("Имя ярлыка уже занято другим приложением. "+path);
   return;
  }
  if(!create){File.Delete(path);return;}
  sc.TargetPath=exe;sc.WorkingDirectory=home;sc.Description="DomainDesk";sc.IconLocation=exe+",0";sc.Save();
 }
 static void RemoveShortcut(string path){Shortcut(path,false);}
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
  static readonly Color purple=Color.FromArgb(111,96,184),ink=Color.FromArgb(73,63,134),lavender=Color.FromArgb(245,243,254),green=Color.FromArgb(42,175,113);
  static readonly Font text=new Font("Segoe UI",10),bold=new Font("Segoe UI",10,FontStyle.Bold),heading=new Font("Segoe UI",17,FontStyle.Bold);
  readonly string[] steps={"Приветствие","Соглашение","Ярлыки","Завершение"};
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
  public static bool Prompt(bool removeApp,string message){
   using(var form=new Form{Text="DomainDesk",Font=text,BackColor=lavender,ForeColor=ink,FormBorderStyle=FormBorderStyle.None,ClientSize=new Size(498,262),StartPosition=FormStartPosition.CenterScreen}){
    var head=new Label{Text=removeApp?"Удалить DomainDesk?":"Ошибка установки",Font=bold,ForeColor=Color.White,BackColor=purple,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(23,0,0,0),Dock=DockStyle.Top,Height=55};
    var panel=new Panel{Left=23,Top=75,Width=452,Height=100,AutoScroll=true};
    panel.Controls.Add(new Label{Text=message,UseMnemonic=false,AutoSize=true,MaximumSize=new Size(425,0)});
    var cancel=new StepButton{Text=removeApp?"Отмена":"Закрыть",BackColor=Color.White,ForeColor=purple,DialogResult=DialogResult.Cancel};
    cancel.SetBounds(removeApp?24:172,197,154,41);
    var yes=new StepButton{Text="Удалить",BackColor=Color.FromArgb(190,49,68),ForeColor=Color.White,DialogResult=DialogResult.Yes,Visible=removeApp};
    yes.SetBounds(305,197,169,41);
    form.Controls.AddRange(new Control[]{head,panel,cancel,yes});form.CancelButton=cancel;form.ActiveControl=cancel;
    using(var p=new GraphicsPath()){
     p.AddArc(0,0,32,32,180,90);p.AddArc(466,0,32,32,270,90);p.AddArc(466,230,32,32,0,90);p.AddArc(0,230,32,32,90,90);
     p.CloseFigure();form.Region=new Region(p);
    }
    return form.ShowDialog()==DialogResult.Yes;
   }
  }
  public Wizard(){
   Text="Установка DomainDesk "+BuildInfo.Version;ClientSize=new Size(756,465);
   Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
   BackColor=lavender;ForeColor=ink;Font=text;DoubleBuffered=true;StartPosition=FormStartPosition.CenterScreen;
   FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;AutoScaleMode=AutoScaleMode.None;
   title.Font=heading;title.SetBounds(247,39,492,48);body.SetBounds(250,103,460,194);
   hint.SetBounds(250,301,460,74);hint.ForeColor=purple;
   foreach(var item in new[]{title,body,hint}){item.UseMnemonic=false;Controls.Add(item);}
   agreement.SetBounds(250,98,462,193);
   agreement.Padding=new Padding(12,10,6,10);terms.Dock=DockStyle.Fill;
   agreement.Controls.Add(terms);Controls.Add(agreement);
   navigation.SetBounds(238,378,492,80);Controls.Add(navigation);
   agree.Text="Я принимаю условия пользовательского соглашения";
   start.Text="В меню «Пуск»";desktop.Text="На рабочем столе";launch.Text="Запустить DomainDesk";
   start.Checked=File.Exists(exe)?File.Exists(link):!LegacyInstalled||LegacyShortcut(legacyLink);desktop.Checked=File.Exists(exe)?File.Exists(desktopLink):LegacyShortcut(legacyDesktop);launch.Checked=true;
   foreach(var item in new[]{agree,start,desktop,launch}){
    item.SetBounds(250,item==agree?296:item==desktop?219:171,466,38);item.Font=bold;Controls.Add(item);
   }
   agree.CheckedChanged+=delegate{if(step==1)UpdateAgreement();};
   cancel.Text="Отмена";back.Text="Назад";cancel.SetBounds(6,17,104,42);back.SetBounds(212,17,108,42);next.SetBounds(333,17,142,42);
   foreach(var b in new[]{cancel,back,next}){b.BackColor=Color.White;b.ForeColor=purple;navigation.Controls.Add(b);}
   next.ForeColor=Color.White;cancel.Click+=delegate{Close();};back.Click+=delegate{ShowStep(step-1);};
   next.Click+=delegate{
    if(step==3){if(launch.Checked)try{Restart();}catch(Exception e){hint.Text=e.Message;return;}Close();return;}
    if(step==1&&!agree.Checked)return;
    if(step==2){
     if(!agree.Checked){ShowStep(1);return;}
     Enabled=false;UseWaitCursor=true;
     try{InstallForComputer(start.Checked,desktop.Checked);}
     catch(Exception e){hint.ForeColor=Color.Firebrick;hint.Text="Закройте DomainDesk и повторите установку. "+e.Message;return;}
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
  void ShowStep(int page){
   SuspendLayout();step=page;
   agree.Visible=step==1;start.Visible=desktop.Visible=step==2;launch.Visible=step==3;
   back.Visible=step==1||step==2;cancel.Visible=step!=3;next.Enabled=step!=1||agree.Checked;
   next.Text=step==3?"Готово":step==2?"Установить":"Далее  ›";next.BackColor=step==3?green:purple;
   title.Text=new[]{"Добро пожаловать в DomainDesk","Пользовательское соглашение","Где создать ярлыки?","Установка завершена"}[step];
   agreement.Visible=step==1;body.Visible=step!=1;
   body.Height=step==0?165:65;
   hint.Top=step==1?342:step==0?278:step==3?242:280;hint.Height=373-hint.Top;hint.ForeColor=purple;
   if(step==0){
    body.Text="Версия "+BuildInfo.Version+"    •    Год выпуска "+releaseYear+"\r\n\r\nМастер установит DomainDesk для всех пользователей компьютера. Windows запросит права администратора. Настройки каждого пользователя хранятся отдельно.";
    hint.Text="Перед установкой закройте DomainDesk. Существующие настройки и учётные записи сохранятся.";
   }else if(step==1){
    terms.Select(0,0);terms.ScrollToCaret();
    agreement.AutoScrollPosition=Point.Empty;UpdateAgreement();
   }else if(step==2){
    body.Text="Ярлыки будут доступны всем пользователям компьютера. Можно выбрать оба варианта.";
    hint.Text="Папка установки\r\n"+home;
   }else{
    body.Text="DomainDesk "+BuildInfo.Version+" установлен. "+(start.Checked&&desktop.Checked?"Ярлыки созданы в меню «Пуск» и на рабочем столе.":start.Checked?"Ярлык создан в меню «Пуск».":desktop.Checked?"Ярлык создан на рабочем столе.":"Файлы находятся в папке установки.");
    hint.Text="Чтобы получить новую версию, откройте «О приложении» и нажмите «Проверить обновление».";
   }
   ResumeLayout();Invalidate();
   ActiveControl=step==1?(Control)agree:step==2?start:(Control)next;
  }
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var b=new SolidBrush(purple))g.FillRectangle(b,0,0,211,Height);
   using(var logo=new Font("Segoe UI",16,FontStyle.Bold))g.DrawString("DomainDesk",logo,Brushes.White,25,39);
   g.DrawString("v"+BuildInfo.Version+"   /   "+releaseYear,text,Brushes.WhiteSmoke,27,79);
   for(int i=0;i<4;i++){
    int y=154+i*54;
    if(i<3)g.DrawLine(Pens.Lavender,39,y+26,39,y+54);
    using(var b=new SolidBrush(i<step?green:i==step?Color.White:Color.FromArgb(146,132,208)))g.FillEllipse(b,26,y,27,27);
    TextRenderer.DrawText(g,i<step?"✓":(i+1).ToString(),bold,new Rectangle(26,y,27,27),i==step?purple:Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    g.DrawString(steps[i],i==step?bold:text,Brushes.White,64,y+4);
   }
   g.DrawLine(Pens.Lavender,245,377,712,377);
  }
 }
}
