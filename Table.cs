using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
partial class Desk{
 class Table:Control{
  public List<ListViewItem> Items=new List<ListViewItem>();
  public int Start,Selected=-1,PageSize=10;
  public int End{get{return Math.Min(Items.Count,Start+PageSize);}}
  public ListViewItem Pick{get{return Selected>=0&&Selected<Items.Count?Items[Selected]:null;}}
  public string[] Titles;public int[] Weights;
  public string[] Icons=new string[0],Hints=new string[0];
  public Func<int,int,bool> Allowed=(row,col)=>true;
  public Action<int,int> ActionClick;

  public Action<int,Point> Open;
  public Action HeaderChanged;
  public int IpOrder;
  public string NetworkFilter="";
  public bool NeedsStates{get{return IpOrder!=0||NetworkFilter!="";}}
  public bool Collecting;
  int HeaderAt(int x){
   if(HeaderChanged==null)return -1;
   int left=41,room=ActionLeft-left;
   for(int j=0;j<Weights.Length;j++){
    int right=left+room*Weights[j]/100;
    if(x>=left&&x<right)return j==2||j==3?j:-1;
    left=right;
   }
   return -1;
  }
  public void CycleIP(){
   IpOrder=IpOrder==0?1:IpOrder==1?-1:0;HeaderChanged();
  }
  public void SetNetwork(string filter){NetworkFilter=filter;HeaderChanged();}
  void NetworkMenu(int x){
   var menu=new DeskMenu{Font=normal,ForeColor=ink};
   foreach(var name in new[]{"Все"}.Concat(networkNames)){
    string filter=name=="Все"?"":name;
    var option=new ToolStripMenuItem(name){Checked=filter==NetworkFilter};
    option.Click+=delegate{SetNetwork(filter);};menu.Items.Add(option);
   }
   menu.Closed+=delegate{BeginInvoke(new Action(menu.Dispose));};
   menu.Show(this,new Point(Px(x),Px(Header)));
  }
  public bool Devices,Accounts,DirectoryUsers;
  public Func<string,bool> Starred;
  int hover=-1;
  const int Header=46,Footer=46;
  int RowHeight{get{return Math.Max(32,(Dip(Height)-Header-Footer-4)/PageSize);}}
  public Table(string[] titles,int[] weights){
   Titles=titles;Weights=weights;DoubleBuffered=true;ResizeRedraw=true;BackColor=paper;Dock=DockStyle.Fill;TabStop=true;
  }

  public void BeginUpdate(){Selected=-1;hover=-1;}
  public void EndUpdate(){if(Start>=Items.Count)Start=0;Invalidate();}
  protected override void OnResize(EventArgs e){
   base.OnResize(e);int size=Math.Max(3,Math.Min(30,(Dip(Height)-Header-Footer-4)/40));
   if(size!=PageSize){PageSize=size;Start=Math.Max(0,Selected>=0?Selected/size*size:Start/size*size);}
  }
  int Slot{get{return Dip(Width)<940?29:33;}}
  int ActionLeft{get{return Dip(Width)-Icons.Length*Slot-13;}}
  int At(int y){return y<Header||y>=Dip(Height)-Footer-4?-1:Start+(y-Header)/RowHeight;}
  int IconAt(int x){return x<ActionLeft?-1:(x-ActionLeft)/Slot;}
  void Step(int page){Start=Math.Max(0,Math.Min(Math.Max(0,Items.Count-1)/PageSize,page))*PageSize;Selected=-1;hover=-1;Invalidate();}
  protected override void OnMouseWheel(MouseEventArgs e){Step(Start/PageSize-Math.Sign(e.Delta));}
  protected override void OnMouseMove(MouseEventArgs e){
   int r=At(Dip(e.Y));if(r>=End)r=-1;
   if(hover!=r){hover=r;Invalidate();}
   int col=IconAt(Dip(e.X));
   bool button=r>=0&&col>=0&&col<Icons.Length;
   Cursor=button||(Dip(e.Y)<Header&&HeaderAt(Dip(e.X))>=0)||Dip(e.Y)>Dip(Height)-Footer?Cursors.Hand:Cursors.Default;
  }
  protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){
   if(e.Button!=MouseButtons.Left)return;
   Focus();
   if(Dip(e.Y)<Header){
    if(e.Clicks==1){
     int header=HeaderAt(Dip(e.X));
     if(header==2)CycleIP();
     if(header==3)NetworkMenu(Dip(e.X));
    }
    return;
   }
   if(Dip(e.Y)>=Dip(Height)-Footer-4){
    if(Dip(e.X)>=14&&Dip(e.X)<14+Math.Min(7,Pages+2)*32){
     int key=(Dip(e.X)-14)/32;
     Step(key==0?Start/PageSize-1:key==Math.Min(6,Pages+1)?Start/PageSize+1:FirstPage+key-1);
    }return;
   }
   int r=At(Dip(e.Y));if(r<0||r>=End)return;
   Selected=r;Invalidate();
   int col=IconAt(Dip(e.X));
   if(col>=0&&col<Icons.Length){
    if(e.Clicks==1&&Allowed(r,col)&&ActionClick!=null)ActionClick(r,col);
   }else if(e.Clicks==2&&Open!=null)Open(r,e.Location);
  }
  protected override bool IsInputKey(Keys key){return key==Keys.Down||key==Keys.Up||base.IsInputKey(key);}
  protected override void OnKeyDown(KeyEventArgs e){
   if(e.KeyCode==Keys.Enter&&Selected>=0&&Open!=null)Open(Selected,new Point(100,Header+(Selected-Start+1)*RowHeight));
   if(e.KeyCode==Keys.PageDown||e.KeyCode==Keys.PageUp)Step(Start/PageSize+(e.KeyCode==Keys.PageUp?-1:1));
   if(Items.Count>0&&(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up)){
    Selected=Selected<0?Start:Math.Max(0,Math.Min(Items.Count-1,Selected+(e.KeyCode==Keys.Down?1:-1)));
    Start=Selected/PageSize*PageSize;Invalidate();
   }
  }
  int Pages{get{return Math.Max(1,(Items.Count+PageSize-1)/PageSize);}}
  int FirstPage{get{return Math.Max(0,Math.Min(Pages-5,Start/PageSize-2));}}
  static void DrawAction(Graphics g,string icon,int x,int y,int size,Color color){
   Box(g,color,x,y,size,size,8);
   float cx=x+size/2f,cy=y+size/2f;
   using(var pen=new Pen(Color.White,1.65f)){
    pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
    pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
    if(icon=="\uE7B3"){
     g.DrawBezier(pen,cx-9,cy,cx-4,cy-8,cx+4,cy-8,cx+9,cy);
     g.DrawBezier(pen,cx-9,cy,cx-4,cy+8,cx+4,cy+8,cx+9,cy);
     g.FillEllipse(Brushes.White,cx-2.6f,cy-2.6f,5.2f,5.2f);
    }else if(icon=="\uE7F4"){
     g.DrawRectangle(pen,cx-8,cy-7,16,11);
     g.DrawLine(pen,cx,cy+4,cx,cy+7);
     g.DrawLine(pen,cx-4,cy+7,cx+4,cy+7);
    }else if(icon=="\uE734"||icon=="\uE735"){
     var points=new PointF[10];
     for(int n=0;n<10;n++){
      double angle=n*Math.PI/5-Math.PI/2;float radius=n%2==0?9:4.4f;
      points[n]=new PointF(cx+radius*(float)Math.Cos(angle),cy+radius*(float)Math.Sin(angle));
     }
     if(icon=="\uE735")g.FillPolygon(Brushes.White,points);
     g.DrawPolygon(pen,points);
    }else Txt(g,icon,rowIcon,Color.White,x,y,size,size,true);
   }
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);int w=Width-4,h=Height-5;
   if(w<200||h<110)return;
   Shadow(g,0,0,w,h,18);
   Box(g,Color.White,0,0,w,h,18);
   Box(g,blue,0,0,w,Header,17);Box(g,blue,0,20,w,Header-20,0);
   int left=Devices?41:18,room=ActionLeft-left;
   int x=left;
   if(Devices)Txt(g,"\uE7F4",rowIcon,Color.White,12,0,23,Header,true);
   for(int j=0;j<Titles.Length;j++){
    int col=room*Weights[j]/100;
    string label=Titles[j].ToUpperInvariant();
    if(HeaderChanged!=null&&j==2)label=(col<95?"IP":label)+(IpOrder==1?" ↑":IpOrder==-1?" ↓":" ↕");
    if(HeaderChanged!=null&&j==3){
     if(NetworkFilter!=""){
      Box(g,lav,x-4,9,col-3,28,10);
      label=NetworkFilter;
     }
     Txt(g,label,col<102?mini:strong,Color.White,x,0,col-22,Header);
     Txt(g,"▾",strong,Color.White,x+col-22,0,16,Header,true);
    }else Txt(g,label,strong,Color.White,x,0,col-3,Header);
    x+=col;
   }
   for(int r=Start;r<End;r++){
    int y=Header+(r-Start)*RowHeight;bool on=Selected==r;
    var entry=Items[r];
    bool disabled=DirectoryUsers&&IsDirectoryDisabled(entry.Tag as string[]);
    if(disabled&&!on)Box(g,r==hover?Color.FromArgb(248,218,223):Color.FromArgb(255,237,239),0,y,w,RowHeight,0);
    else if(on||r==hover||r%2==1)Box(g,on?Color.FromArgb(108,92,181):r==hover?pale:Color.FromArgb(248,247,254),0,y,w,RowHeight,0);
    Color text=on?Color.White:disabled?Color.FromArgb(124,53,68):ink;
    x=left;
    if(disabled)Box(g,Color.FromArgb(196,63,80),0,y,4,RowHeight,0);
    if(Devices)Txt(g,on?"\uE73D":"\uE739",rowIcon,on?Color.White:lav,12,y,23,RowHeight,true);
    for(int j=0;j<Titles.Length;j++){
     int col=room*Weights[j]/100;
     string value=entry.SubItems[j].Text;
     if(disabled&&j==0){
      Box(g,Color.FromArgb(175,44,66),x,y+(RowHeight-23)/2,82,23,11);
      Txt(g,"Отключён",badge,Color.White,x,y,82,RowHeight,true);
      Txt(g,value,rowName,text,x+90,y,col-96,RowHeight);
     }else if((Devices&&(j==3||j==4))||(Accounts&&j>=2)){
      Color chip=Devices&&j==4&&Object.Equals(entry.SubItems[j].Tag,true)?Color.FromArgb(26,126,76):
       value=="В сети"||value=="Да"?Color.FromArgb(0,121,121):
       value=="Не в сети"||value=="Нет DNS"?Color.FromArgb(192,53,61):
       value=="Неизвестно"||value=="…"||value=="—"?Color.FromArgb(99,90,142):
       value=="Вход не выполнен"?blue:Color.FromArgb(168,78,9);
      int cw=Math.Min(col-5,Math.Max(36,Dip(TextRenderer.MeasureText(value,badge,Size.Empty,TextFormatFlags.NoPadding).Width)+16));
      Box(g,chip,x,y+(RowHeight-23)/2,cw,23,11);Txt(g,value,badge,Color.White,x+4,y,cw-8,RowHeight,true);
     }else{
      Txt(g,Devices&&j==5&&col<133&&value=="Контроллер домена"?"Контроллер":value,j==0?rowName:rowText,text,x,y,col-7,RowHeight);
     }
     x+=col;
    }
    for(int j=0;j<Icons.Length;j++){
     int size=Slot==29?24:26,cx=ActionLeft+j*Slot,cy=y+(RowHeight-size)/2;
     var color=Allowed(r,j)?(j==0?Color.FromArgb(41,161,95):j==1&&Devices?Color.FromArgb(0,153,154):Color.FromArgb(229,82,83)):Color.FromArgb(207,202,230);

     string icon=Devices&&j==2&&Starred!=null&&!Starred(entry.SubItems[1].Text)?"\uE734":Icons[j];
     DrawAction(g,icon,cx,cy,size,color);
    }
   }
   if(Items.Count==0)Txt(g,Collecting?"Проверяем состояние компьютеров…":"Нет записей",normal,ink,0,Header,w,h-Header-Footer,true);
   Box(g,pale,0,h-Footer,w,Footer,18);Box(g,pale,0,h-Footer,w,22,0);
   int last=Math.Min(6,Pages+1);
   for(int j=0;j<=last;j++){
    int p=FirstPage+j-1;
    if(j>0&&j<last&&p>=Pages)continue;
    bool selected=j>0&&j<last&&p==Start/PageSize;
    Box(g,selected?lav:Color.White,14+j*32,h-36,28,26,7);
    Txt(g,j==0?"‹":j==last?"›":(p+1).ToString(),strong,selected?Color.White:ink,14+j*32,h-36,28,26,true);
   }
   Txt(g,"Страница   "+(Start/PageSize+1)+"  из  "+Pages+"        •        Всего   "+Items.Count,normal,ink,w-275,h-Footer,263,Footer,true);
  }
 }
 class FilterBar:Panel{
  public TextBox Search=new TextBox{BorderStyle=BorderStyle.None,Font=normal,ForeColor=ink};
  public string Title;public string[] Choices;public int Mode;
  public Action Changed;
  public List<Button> Actions=new List<Button>();
  public Button Picker;

  public FilterBar(string title,string[] choices){
   DoubleBuffered=true;Title=title.ToUpperInvariant();Choices=choices;BackColor=paper;Dock=DockStyle.Top;Height=Px(91);ResizeRedraw=true;
   Controls.Add(Search);
  }
  public void Add(string glyph,string hint,Color color,EventHandler action){
   var b=(SoftButton)Btn("",36,action);b.Circle=true;b.Glyph=glyph;b.BackColor=color;b.AccessibleName=hint;
   Actions.Add(b);Controls.Add(b);
  }
  int start,seg,sw;
  public void Fit(){
   int Width=Dip(this.Width),Height=Dip(this.Height);
   sw=Math.Min(300,Math.Max(172,Width/4));Search.SetBounds(Px(Width-sw+31),Px(Height/2-9),Px(sw-85),Px(22));
   int x=Dip(TextRenderer.MeasureText(Title,big).Width)+17;
   foreach(var b in Actions){b.SetBounds(Px(x),Px(Height/2-18),Px(36),Px(36));x+=43;}
   if(Picker!=null){int pw=Math.Min(182,Math.Max(110,Width-sw-x-255));Picker.SetBounds(Px(x+4),Px(Height/2-17),Px(pw),Px(34));x+=pw+12;}
   seg=Choices.Length==0?0:Math.Min(325,Math.Max(0,Width-sw-x-26));
   start=x+(Width-sw-x-seg)/2;Invalidate();
  }
  protected override void OnResize(EventArgs e){base.OnResize(e);if(Choices!=null)Fit();}

  protected override void OnPaint(PaintEventArgs e){
   var g=Canvas(e.Graphics);int Width=Dip(this.Width),Height=Dip(this.Height);int y=Height/2;
   Txt(g,Title,big,blue,0,0,Width,Height);
   if(seg>=165){
    Box(g,lav,start,y-17,seg,34,16);
    for(int i=0;i<Choices.Length;i++){
     int w=seg/Choices.Length,x=start+i*w;
     if(i==Mode)Box(g,Color.White,x+4,y-13,w-8,26,12);
     Txt(g,w<91&&Choices[i]=="Контроллеры"?"КД":Choices[i],mini,i==Mode?blue:Color.White,x+3,y-16,w-6,32,true);
    }
   }
   Shadow(g,Width-sw,y-19,sw-2,37,12);
   Box(g,Color.White,Width-sw,y-19,sw-2,37,12);
   Txt(g,"\uE721",smallIcon,lav,Width-sw+3,y-18,28,36,true);
   if(Choices.Length>0)Txt(g,"\uE71C",smallIcon,lav,Width-53,y-18,24,36,true);
   Txt(g,"\uE711",smallIcon,lav,Width-28,y-18,23,36,true);
  }
  protected override void OnMouseDown(MouseEventArgs e){
   int Width=Dip(this.Width),Height=Dip(this.Height);if(Math.Abs(Dip(e.Y)-Height/2)>22)return;
   if(Dip(e.X)>Width-29)Search.Clear();
   else if(Dip(e.X)>Width-55&&Choices.Length>0){
    var menu=new DeskMenu();
    for(int i=0;i<Choices.Length;i++){int k=i;menu.Items.Add(Choices[i],null,delegate{Mode=k;Invalidate();if(Changed!=null)Changed();});}
    menu.Closed+=delegate{BeginInvoke(new Action(menu.Dispose));};menu.Show(this,e.Location);
   }else if(Dip(e.X)>Width-sw)Search.Focus();
   else if(seg>=165&&Dip(e.X)>=start&&Dip(e.X)<start+seg){Mode=Math.Min(Choices.Length-1,(Dip(e.X)-start)*Choices.Length/seg);Invalidate();if(Changed!=null)Changed();}
  }
 }
}
