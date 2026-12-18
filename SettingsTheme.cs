using System;
using System.Drawing;
using System.Windows.Forms;
partial class Desk{
 class ServerCard:Panel{
  public Server Data;
  public bool Live;
  public ServerCard(){DoubleBuffered=true;BackColor=paper;ResizeRedraw=true;}
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);int w=Width-4;
   Shadow(g,0,0,w,Height-5,20);
   Box(g,blue,0,0,w,Height-5,20);
   Box(g,Color.FromArgb(149,135,212),w/2-55,32,110,110,55);
   Box(g,Color.FromArgb(77,63,147),w/2-47,40,94,94,47);
   using(var glyph=new Font("Segoe MDL2 Assets",31))Txt(g,"\uE839",glyph,Color.White,w/2-45,41,90,90,true);
   using(var title=new Font("Segoe UI",14,FontStyle.Bold))Txt(g,Data==null?"Новый контроллер":Data.Name,title,Color.White,12,160,w-24,34,true);
   string tag=Data==null?"Создание":Live?"Выбран":"Сохранён";
   Box(g,Live?mint:lav,w/2-54,205,108,25,13);Txt(g,tag,strong,Color.White,w/2-54,205,108,25,true);
   int top=263;
   string[] captions={"Адрес сервера","Резервный DNS","Режим просмотра"};
   string[] values=Data==null?new[]{"—","—","С согласием"}:new[]{String.IsNullOrEmpty(Data.Address)?"Автопоиск":Data.Address,String.IsNullOrEmpty(Data.Dns)?"Системный":Data.Dns,Data.Silent?"По политике Windows":"С согласием"};
   for(int i=0;i<3;i++){
    Txt(g,captions[i],mini,pale,23,top,w-46,20);Txt(g,values[i],strong,Color.White,23,top+21,w-46,24);
    top+=61;
   }
   Box(g,Color.FromArgb(155,140,219),22,Height-68,w-44,1,0);
   Txt(g,"Контроллеры     "+servers.Count+" из 5",strong,Color.White,22,Height-59,w-42,35);
  }
 }
 class ServerForm:Panel{
  public ServerForm(){DoubleBuffered=true;ResizeRedraw=true;BackColor=paper;}
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);
   Shadow(g,0,0,Width-4,Height-5,20);
   Box(g,Color.White,0,0,Width-4,Height-5,20);
   Box(g,blue,0,0,Width-4,46,18);Box(g,blue,0,23,Width-4,23,0);
   Txt(g,"ПАРАМЕТРЫ ПОДКЛЮЧЕНИЯ",strong,Color.White,24,0,Width-60,46);
   Txt(g,"\uE713",symbol,Color.White,Width-48,0,32,46,true);
  }
 }
 class BrandPanel:Panel{
  public BrandPanel(){Width=214;Dock=DockStyle.Left;BackColor=paper;DoubleBuffered=true;}
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);
   Box(g,blue,-20,0,Width+18,Height,22);
   Box(g,Color.FromArgb(139,124,210),57,Height/2-90,98,98,49);
   using(var font=new Font("Segoe MDL2 Assets",31))Txt(g,"\uE968",font,Color.White,57,Height/2-90,98,98,true);
   using(var brand=new Font("Segoe UI",14,FontStyle.Bold))Txt(g,"DOMAINDESK",brand,Color.White,0,Height/2+19,Width,34,true);
   Txt(g,"R D P    /    "+BuildInfo.Version,strong,pale,0,Height/2+54,Width,22,true);
  }
 }
 static void LoginTheme(Form f){
  DialogTheme(f);
  f.ClientSize=new Size(f.ClientSize.Width+214,f.ClientSize.Height);
  foreach(Control c in f.Controls)c.Left+=214;
  f.Controls.Add(new BrandPanel());
 }
 static void DialogTheme(Form f){
  f.BackColor=paper;f.ForeColor=ink;LayoutScale(f);
  foreach(Control c in f.Controls){
   if(c is TextBox){var field=(TextBox)c;field.BorderStyle=BorderStyle.FixedSingle;field.ForeColor=ink;}
   if(c is Button&&c.Text=="Отмена")c.BackColor=lav;
   if(c is CheckBox)c.ForeColor=ink;
  }
 }
}
