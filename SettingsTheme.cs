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
   Txt(g,(BuildInfo.Client?"CLIENT   /   ":"ADMIN   /   ")+BuildInfo.Version,strong,pale,0,Height/2+54,Width,22,true);
  }
 }
 static void RoundWindow(Control f,int radius=16){
  int d=Px(radius*2);
  using(var p=new System.Drawing.Drawing2D.GraphicsPath()){
   p.AddArc(0,0,d,d,180,90);p.AddArc(f.Width-d,0,d,d,270,90);
   p.AddArc(f.Width-d,f.Height-d,d,d,0,90);p.AddArc(0,f.Height-d,d,d,90,90);
   p.CloseFigure();f.Region=new Region(p);
  }
 }
 class Tick:CheckBox{
  public Tick(){DoubleBuffered=true;Font=normal;ForeColor=ink;UseMnemonic=false;}
  public override Size GetPreferredSize(Size proposed){
   return new Size(TextRenderer.MeasureText(Text,Font).Width+Px(30),Px(24));
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);g.Clear(BackColor);
   int w=Dip(Width),h=Dip(Height),y=(h-17)/2;
   Box(g,!Enabled?pale:Checked?blue:lav,1,y,17,17,5);
   if(Checked)Txt(g,"\uE73E",smallIcon,Enabled?Color.White:lav,1,y,17,17,true);
   else Box(g,Color.White,2,y+1,15,15,4);
   Txt(g,Text,Font,Enabled?ink:Color.FromArgb(134,128,161),26,0,w-26,h);
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
  }
 }
 class MenuStyle:ToolStripProfessionalRenderer{
  public MenuStyle(){RoundedEdges=false;}
  protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(Color.White);}
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){}
  protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){}
  protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){
   using(var pen=new Pen(pale))e.Graphics.DrawLine(pen,Px(10),e.Item.Height/2,e.Item.Width-Px(10),e.Item.Height/2);
  }
  protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
   var state=e.Graphics.Save();var g=Canvas(e.Graphics);int w=Dip(Math.Min(e.Item.Width,e.ToolStrip.ClientSize.Width)),h=Dip(e.Item.Height);
   var option=e.Item as ToolStripMenuItem;
   bool check=option!=null&&option.Checked;
   Box(g,e.Item.Selected?pale:check?paper:Color.White,5,1,w-10,h-2,8);
   if(check){
    Box(g,blue,13,(h-18)/2,18,18,9);
    Txt(g,"\uE73E",smallIcon,Color.White,13,(h-18)/2,18,18,true);
   }
   Txt(g,e.Item.Text.Replace("&&","&"),check?strong:normal,e.Item.Enabled?check?blue:ink:lav,40,0,w-52,h);
   g.Restore(state);
  }
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){}
  protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){}
 }
 class DeskMenu:ContextMenuStrip{
  protected override void OnOpened(EventArgs e){RoundWindow(this,12);base.OnOpened(e);}
  protected override void OnSizeChanged(EventArgs e){
   base.OnSizeChanged(e);if(Width>Px(24)&&Height>Px(24))RoundWindow(this,12);
  }
  public DeskMenu(){
   Font=normal;ForeColor=ink;BackColor=Color.White;ShowImageMargin=false;ShowCheckMargin=true;Renderer=new MenuStyle();
   Padding=new Padding(0,Px(5),0,Px(5));MinimumSize=new Size(Px(182),0);
   ItemAdded+=(s,e)=>{if(e.Item.AutoSize)e.Item.Padding=new Padding(Px(12),Px(8),Px(15),Px(8));};
  }
 }
 class DialogCard:Panel{
  public DialogCard(){BackColor=Color.White;DoubleBuffered=true;}
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);g.Clear(paper);Box(g,Color.White,0,0,Dip(Width),Dip(Height),14);
  }
 }
 class Popup:Form{
  readonly string glyph;
  public Popup(string title,string icon,int w,int h){
   glyph=icon;Text=title;Font=normal;BackColor=paper;ForeColor=ink;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
   ShowInTaskbar=false;StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.None;ClientSize=new Size(w,h);
   var close=(SoftButton)Btn("×",32,delegate{DialogResult=DialogResult.Cancel;});
   close.SetBounds(w-45,12,32,32);close.BackColor=lav;close.Surface=blue;close.Glyph="\uE711";close.AccessibleName="Закрыть";close.TabIndex=100;
   Controls.Add(close);CancelButton=close;
  }
  public Label Caption(string title,int x,int y,int w,int h,Font face,Color color){
   var label=new Label{Text=title,Left=x,Top=y,Width=w,Height=h,Font=face,ForeColor=color,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft};
   Controls.Add(label);return label;
  }
  public TextBox Field(string title,string icon,int x,int y,int width,bool password=false){
   Caption(title,x+2,y,width,22,strong,ink);
   var input=new EntryField(icon,password){Left=x,Top=y+25,Width=width,TabIndex=Controls.Count};
   input.Value.Width=width-54;input.Value.AccessibleName=title;Controls.Add(input);return input.Value;
  }
  public void Actions(Button ok){
   var cancel=Btn("Отмена",130,delegate{DialogResult=DialogResult.Cancel;});
   cancel.BackColor=lav;cancel.SetBounds(24,Height-61,130,39);cancel.TabIndex=91;
   ok.SetBounds(Width-24-ok.Width,Height-61,ok.Width,39);ok.TabIndex=90;
   Controls.AddRange(new Control[]{cancel,ok});AcceptButton=ok;CancelButton=cancel;
  }
  public void Finish(){LayoutScale(this);RoundWindow(this);}
  protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ClassStyle|=0x20000;return cp;}}
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int w=Dip(Width);
   Box(g,blue,0,0,w,56,0);Txt(g,glyph,symbol,Color.White,18,0,34,56,true);
   Txt(g,Text.ToUpperInvariant(),strong,Color.White,62,0,w-121,56);
  }
 }
}
